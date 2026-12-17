using System;
using System.Collections;
using UnityEngine;

namespace CheckoutDay6
{
    /// <summary>
    /// Everything the player does with their hands and body that is more than walking:
    /// picking a paper off a desk and holding it up to read, pocketing a key, pushing a door,
    /// climbing into a wardrobe or a crate and pulling it shut, lying down, falling over dead.
    ///
    /// Each action is a short choreography with a start, a middle and an end, run as a
    /// coroutine. Only one runs at a time; starting another, being hit or being teleported
    /// finishes the current one on the spot so the world is never left half-way.
    /// </summary>
    [RequireComponent(typeof(FirstPersonController))]
    public class PlayerActions : MonoBehaviour
    {
        /// <summary>A dim fill near the eyes while a paper or an item is held up, like eyes adjusting.</summary>
        public Light ReadLight;
        public float ReadLightIntensity = 0.5f;

        public bool Busy { get; private set; }
        /// <summary>A paper is in the hand, in front of the face.</summary>
        public bool HoldingPaper { get; private set; }
        /// <summary>The paper is up and readable; E puts it down.</summary>
        public bool NoteReady { get; private set; }
        public NoteInteractable CurrentNote => _note;
        /// <summary>A tray is in the hands; it stays there between actions.</summary>
        public bool Carrying => _tray != null;
        /// <summary>The crowbar as the player holds it. Only seen while it is being used.</summary>
        public Transform Crowbar;
        /// <summary>The master card, lying flat: its long side along X, its stripe toward -Z.</summary>
        public Transform Card;

        private FirstPersonController _p;
        private ViewArms _arms;
        private Transform _cam;
        private Coroutine _seq, _gesture;
        private Action _finishNow;

        private NoteInteractable _note;
        private Transform _tray;
        private Quaternion _trayTurn = Quaternion.identity;
        private Transform _home;
        private Vector3 _noteScale;
        private float _lean, _readLevel, _glow;
        private Material _glowMat;
        private NoteInteractable _glowNote;
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");
        private bool _wantRead;
        private HidingSpot _autoClose;
        private float _autoCloseAt;

        // Which hand does things (true = the left one) and which is the other. The player is
        // right-handed: the right hand reaches, takes and holds, the left carries the torch.
        private const bool H = false, O = true;

        // The hand frames in HandFrames are written for a left hand; these are the same
        // things for whichever hand is working, mirrored left to right when it is the right.
        private static Vector3 Side(Vector3 v) => H ? v : new Vector3(-v.x, v.y, v.z);
        private static Quaternion Side(Quaternion q) => H ? q : new Quaternion(q.x, -q.y, -q.z, q.w);
        private static readonly Quaternion HandOnPaper = Side(HandFrames.HandOnPaper);
        private static readonly Quaternion PaperInHand = Quaternion.Inverse(HandOnPaper);
        private static readonly Quaternion SlideUnder = Side(HandFrames.SlideUnder);
        private static Vector3 PaperGrip(Vector2 size) => Side(HandFrames.PaperGrip(size));

        private void Awake()
        {
            _p = GetComponent<FirstPersonController>();
            _arms = GetComponentInChildren<ViewArms>();
            _cam = _p.PlayerCamera != null ? _p.PlayerCamera.transform : GetComponentInChildren<Camera>().transform;
            _home = new GameObject("NoteHome").transform;
            if (ReadLight != null) ReadLight.enabled = false;
        }

        private void ApplyGlow(float k)
        {
            if (_glowMat == null) return;
            float lit = Mathf.Lerp(NoteInteractable.RestTone, 0.16f, k), own = Mathf.Lerp(0.002f, 0.62f, k);
            _glowMat.SetColor(BaseColorId, new Color(lit, lit, lit, 1f));
            _glowMat.SetColor(EmissionColorId, new Color(own, own * 0.97f, own * 0.9f, 1f));
        }

        private void OnDestroy()
        {
            if (_home != null) Destroy(_home.gameObject);
        }

        private void Update()
        {
            if (ReadLight != null)
            {
                _readLevel = Mathf.MoveTowards(_readLevel, _wantRead ? 1f : 0f, Time.deltaTime * 3.5f);
                ReadLight.enabled = _readLevel > 0.01f;
                // With the torch on there is light enough already.
                ReadLight.intensity = ReadLightIntensity * _readLevel * (_p.IsFlashlightOn ? 0.2f : 0.6f);
            }

            // A page held up to read is seen by its own even glow, and takes much less from
            // the lamps around it, so it is neither burnt out nor lost in the dark.
            bool reading = HoldingPaper && _note != null;
            if (reading && _glowNote != _note)
            {
                ApplyGlow(0f);
                _glowNote = _note;
                var r = _note.GetComponentInChildren<Renderer>();
                _glowMat = r != null ? r.material : null;
                if (_glowMat != null) _glowMat.EnableKeyword("_EMISSION");
            }
            _glow = Mathf.MoveTowards(_glow, reading ? 1f : 0f, Time.deltaTime * 2.6f);
            ApplyGlow(_glow);
            if (!reading && _glow <= 0f) { _glowNote = null; _glowMat = null; }

            if (_autoClose != null && Time.time >= _autoCloseAt)
            {
                if (!_autoClose.IsOccupied)
                {
                    _autoClose.SetOpen(0f, true, 0.7f);
                    GameAudio.Instance?.PlayFurniture(_autoClose.transform.position, true, 0.25f);
                }
                _autoClose = null;
            }
        }

        // ------------------------------------------------------------------ plumbing

        private void Play(IEnumerator body, Action finishNow)
        {
            Abort();
            _finishNow = finishNow;
            _seq = StartCoroutine(Wrap(body));
        }

        private IEnumerator Wrap(IEnumerator body)
        {
            Busy = true;
            yield return body;
            Busy = false;
            _seq = null;
            _finishNow = null;
        }

        /// <summary>
        /// Stop whatever is in progress and leave the world consistent: the paper back on the
        /// desk, the item in the pocket, the hands down, the camera upright.
        /// </summary>
        public void Abort()
        {
            if (_gesture != null) { StopCoroutine(_gesture); _gesture = null; }
            if (_seq != null) { StopCoroutine(_seq); _seq = null; }
            Busy = false;
            _knocking = false;
            _trayUp = 1f;
            var finish = _finishNow;
            _finishNow = null;
            finish?.Invoke();
            if (_note != null) DropNote(false);
            _lean = 0f;
            _wantRead = false;
            _p.Frozen = false;
            if (!_p.IsDead)
            {
                _p.ScriptCamOffset = Vector3.zero;
                _p.ScriptCamEuler = Vector3.zero;
            }
            if (_arms != null) { if (!Carrying) _arms.Release(H, 0.2f); _arms.Release(O, 0.2f); }
            if (GameAudio.Instance != null) GameAudio.Instance.Muffle = 0f;
        }

        private static float Smooth(float t) => t * t * (3f - 2f * t);
        private static float EaseOut(float t) => 1f - (1f - t) * (1f - t) * (1f - t);
        private static float EaseIn(float t) => t * t;

        private static IEnumerator Over(float seconds, Action<float> step)
        {
            float t = 0f;
            while (t < 1f)
            {
                t = Mathf.Min(1f, t + Time.deltaTime / Mathf.Max(0.01f, seconds));
                step(t);
                yield return null;
            }
        }

        private static Quaternion Frame(Vector3 fingers, Vector3 back) => Quaternion.LookRotation(fingers.normalized, back.normalized);

        private void YawPitchTo(Vector3 point, out float yaw, out float pitch)
        {
            Vector3 d = point - _cam.position;
            yaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
            pitch = -Mathf.Atan2(d.y, new Vector2(d.x, d.z).magnitude) * Mathf.Rad2Deg;
        }

        private void SetLean(float amount)
        {
            // The head stops short of whatever is in the way (a shelf, a wall).
            Vector3 full = transform.forward * 0.4f - Vector3.up * 0.2f;
            Vector3 eye = transform.position + Vector3.up * _p.CamHeight;
            if (amount > 0.001f && Physics.SphereCast(eye, 0.13f, full.normalized, out var hit, full.magnitude * amount + 0.06f, 1, QueryTriggerInteraction.Ignore))
                amount = Mathf.Min(amount, Mathf.Max(0f, hit.distance - 0.06f) / full.magnitude);
            _lean = amount;
            _p.ScriptCamOffset = new Vector3(0f, -0.2f * amount, 0.4f * amount);
        }

        /// <summary>
        /// Turn the body and tilt the head so the eyes are on a point. Worked out from where
        /// the eyes will be this frame (feet, height, lean), not from where the camera was
        /// last frame, so the view does not trail behind a lean.
        /// </summary>
        private void AimAt(Vector3 point, float yaw0, float pitch0, float s)
        {
            Vector3 flat = point - transform.position;
            flat.y = 0f;
            float yaw = flat.sqrMagnitude > 0.0004f ? Mathf.Atan2(flat.x, flat.z) * Mathf.Rad2Deg : transform.eulerAngles.y;
            float newYaw = Mathf.LerpAngle(yaw0, yaw, s);
            _p.SetRoot(transform.position, newYaw);
            Quaternion rot = Quaternion.Euler(0f, newYaw, 0f);
            Vector3 eye = transform.position + Vector3.up * _p.CamHeight + rot * _p.ScriptCamOffset;
            Vector3 d = point - eye;
            float along = Vector3.Dot(new Vector3(d.x, 0f, d.z), rot * Vector3.forward);
            float pitch = Mathf.Clamp(-Mathf.Atan2(d.y, Mathf.Max(0.06f, along)) * Mathf.Rad2Deg, -80f, 76f);
            _p.Pitch = Mathf.Lerp(pitch0, pitch, s);
        }

        /// <summary>How far to bend forward so the hand can get to a point; 0..1.</summary>
        private float LeanNeeded(Vector3 point, HandTool tool)
        {
            if (_arms == null) return 0f;
            Vector3 shoulder = _arms.Shoulder(H) - transform.TransformVector(_p.ScriptCamOffset);
            float reach = _arms.ToolReach(H, tool) * 0.94f;
            // Never lean so far that the eyes end up past the thing being reached for.
            Vector3 flat = point - transform.position;
            flat.y = 0f;
            float most = Mathf.Clamp01((flat.magnitude - 0.2f) / 0.4f);
            for (float a = 0f; a <= most + 0.001f; a += 0.1f)
            {
                Vector3 s = shoulder + transform.forward * (0.4f * a) - Vector3.up * (0.2f * a);
                if (Vector3.Distance(s, point) <= reach) return a;
            }
            return most;
        }

        /// <summary>
        /// Turn to face a point, shuffle up to it if it is out of arm's length and bend toward
        /// it. Leaves the player frozen (input ignored, still on the controller).
        /// </summary>
        private IEnumerator Approach(Vector3 point, HandTool tool, float seconds)
        {
            _p.Frozen = true;
            float yaw0 = transform.eulerAngles.y, pitch0 = _p.Pitch;
            float walked = 0f;
            float lean0 = _lean;
            yield return Over(seconds, k =>
            {
                Vector3 flat = point - transform.position;
                flat.y = 0f;
                // Close the distance on foot first: an arm is only so long.
                if (flat.magnitude > 0.62f && walked < 1.4f && _p.Controller.enabled)
                {
                    float step = Mathf.Min(flat.magnitude - 0.62f, 2.4f * Time.deltaTime);
                    _p.Controller.Move(flat.normalized * step + Vector3.down * 0.02f);
                    walked += step;
                }
                float s = Smooth(k);
                SetLean(Mathf.Lerp(lean0, LeanNeeded(point, tool), s));
                AimAt(point, yaw0, pitch0, s);
            });
        }

        // ------------------------------------------------------------------ paper

        /// <summary>Elbow low and a little out while a sheet is held up, so the forearm comes up from the bottom corner.</summary>
        private static readonly Vector3 ReadPole = Side(new Vector3(-0.45f, -0.85f, -0.3f));

        public void ReadNote(NoteInteractable note)
        {
            if (note == null || _note != null) return;
            var gm = GameManager.Instance;
            if (gm == null) return;
            Abort();
            _note = note;
            _home.SetPositionAndRotation(note.transform.position, note.transform.rotation);
            _noteScale = note.transform.localScale;
            gm.OpenNote(note);
            HoldingPaper = false;
            NoteReady = false;
            if (_arms == null)
            {
                NoteReady = true;
                return;
            }
            _seq = StartCoroutine(Wrap(LiftNote(note)));
        }

        private IEnumerator LiftNote(NoteInteractable note)
        {
            Transform sheet = note.transform;
            // Taken by the corner it will be held by, the way it will be held: fingers under
            // the sheet, thumb on top. Nothing has to change sides on the way up.
            Vector3 grip = PaperGrip(note.Size);
            Vector3 grab = sheet.TransformPoint(grip);

            yield return Approach(grab, HandTool.Paper, 0.3f);

            // The open hand comes in low beside the corner, slides its fingers under it, and
            // the thumb closes down on top.
            Quaternion under = sheet.rotation * HandOnPaper * SlideUnder;
            Vector3 out0 = under * Vector3.back * 0.07f + sheet.up * 0.02f;
            _arms.ReachWorld(H, _home, grab + out0, under, HandTool.Paper, HandPose.Reach, 0.32f, 0.04f);
            _arms.Style(H, ReachStyle.Table);
            yield return new WaitForSeconds(0.3f);
            _arms.ReachWorld(H, _home, grab, under, HandTool.Paper, HandPose.Reach, 0.14f, 0f);
            yield return new WaitForSeconds(0.12f);
            _arms.SetPose(H, HandPose.Paper);
            GameAudio.Instance?.PlayPaper();
            // The sheet is the hand's from the moment the thumb lands, held exactly as it lies.
            Quaternion asItLies = Quaternion.Inverse(HandOnPaper * SlideUnder);
            _arms.Hold(H, sheet, _arms.ToolLocal(H, HandTool.Paper) - asItLies * grip, asItLies, 0.08f, 0f);
            yield return new WaitForSeconds(0.14f);

            // Up to the face: text toward the eyes, top edge leaning away.
            HoldingPaper = true;
            _wantRead = true;
            // The hand turns palm-up as it rises; the sheet ends up between the thumb, in
            // front, and the fingers, flat behind it.
            Quaternion paperCam = HandFrames.PaperCam;
            Vector3 centreCam = Side(HandFrames.PaperCentreCam(note.Size));
            Vector3 q = PaperGrip(note.Size);
            Quaternion handCam = paperCam * HandOnPaper;
            // First the corner comes up off the surface: the hand levels out under the sheet
            // as it lifts, and the sheet settles onto the fingers over exactly that move, so
            // the two never cross.
            _arms.Regrip(H, _arms.ToolLocal(H, HandTool.Paper) - PaperInHand * q, PaperInHand, 0.18f);
            _arms.ReachWorld(H, _home, grab + _home.up * 0.04f, _home.rotation * HandOnPaper, HandTool.Paper, HandPose.Paper, 0.18f, 0f);
            yield return new WaitForSeconds(0.17f);
            // It comes up a touch too far and too upright, then settles back into the hand:
            // an arm does not stop dead.
            Quaternion past = paperCam * Quaternion.AngleAxis(-6f, Vector3.right);
            _arms.Reach(H, null, centreCam + paperCam * q + new Vector3(0f, 0.014f, -0.006f), past * HandOnPaper, HandTool.Paper, HandPose.Paper, 0.52f, 0.04f, ReadPole);
            float pitch0 = _p.Pitch, lean0 = _lean;
            yield return Over(0.5f, k =>
            {
                float s = Smooth(k);
                _p.Pitch = Mathf.Lerp(pitch0, Mathf.Clamp(pitch0, -6f, 12f), s);
                SetLean(Mathf.Lerp(lean0, 0f, s));
            });
            _arms.Reach(H, null, centreCam + paperCam * q, handCam, HandTool.Paper, HandPose.Paper, 0.3f, 0f, ReadPole);
            yield return new WaitForSeconds(0.24f);
            NoteReady = true;
        }

        /// <summary>E while reading: put the paper back, or pocket it if it is one to keep.</summary>
        public void FinishNote()
        {
            if (_note == null || !NoteReady || Busy) return;
            var gm = GameManager.Instance;
            bool keep = _note.TakenAfterRead && gm != null && !gm.IsConsumed(_note.PersistId);
            NoteReady = false;
            if (_arms == null) { DropNote(true); return; }
            _seq = StartCoroutine(Wrap(keep ? PocketNote(_note) : ReturnNote(_note)));
        }

        private IEnumerator ReturnNote(NoteInteractable note)
        {
            // The hand keeps its hold and carries the sheet back to just above where it lay;
            // the sheet slides off the fingers onto the surface.
            Vector3 q = _home.TransformPoint(PaperGrip(note.Size));
            GameAudio.Instance?.PlayPaper();
            float yaw0 = transform.eulerAngles.y, pitch0 = _p.Pitch;
            float lean = LeanNeeded(q, HandTool.Paper);
            // Down the way it came up: level, a few centimetres above its place; then the
            // fingers tip down and away under the corner as the sheet settles flat.
            Quaternion under = _home.rotation * HandOnPaper * SlideUnder;
            _arms.ReachWorld(H, _home, q + _home.up * 0.04f, _home.rotation * HandOnPaper, HandTool.Paper, HandPose.Paper, 0.44f, 0.03f);
            _wantRead = false;
            yield return Over(0.44f, k =>
            {
                float s = Smooth(k);
                SetLean(lean * s);
                AimAt(_home.position, yaw0, pitch0, s);
            });
            Vector3 gripOnSheet = PaperGrip(note.Size);
            Quaternion asItLies = Quaternion.Inverse(HandOnPaper * SlideUnder);
            _arms.ReachWorld(H, _home, q, under, HandTool.Paper, HandPose.Paper, 0.18f, 0f);
            _arms.Regrip(H, _arms.ToolLocal(H, HandTool.Paper) - asItLies * gripOnSheet, asItLies, 0.18f);
            yield return new WaitForSeconds(0.18f);
            _arms.PutDown(H, _home.position, _home.rotation, 0.04f, 0f);
            yield return new WaitForSeconds(0.05f);
            HoldingPaper = false;
            // The thumb lets go and the fingers slide back out from under the corner.
            _arms.SetPose(H, HandPose.Open);
            yield return new WaitForSeconds(0.08f);
            _arms.ReachWorld(H, _home, q + under * Vector3.back * 0.07f + _home.up * 0.02f, under, HandTool.Paper, HandPose.Open, 0.16f, 0f);
            yield return new WaitForSeconds(0.14f);
            _arms.Release(H, 0.34f);
            DropNote(true);
            float lean1 = _lean;
            yield return Over(0.3f, k => SetLean(lean1 * (1f - Smooth(k))));
            _p.Frozen = false;
        }

        private IEnumerator PocketNote(NoteInteractable note)
        {
            Transform sheet = note.transform;
            GameAudio.Instance?.PlayPaper();
            // Fold it once, then down into the breast pocket.
            Vector3 scale = sheet.localScale;
            yield return Over(0.22f, k => sheet.localScale = new Vector3(scale.x, scale.y, scale.z * Mathf.Lerp(1f, 0.5f, Smooth(k))));
            _wantRead = false;
            Quaternion rot = Frame(Side(new Vector3(0.5f, -0.6f, -0.2f)), Side(new Vector3(-0.3f, 0.2f, 1f)));
            _arms.Reach(H, null, Side(new Vector3(-0.06f, -0.42f, 0.14f)), rot, HandTool.Paper, HandPose.Paper, 0.36f);
            yield return new WaitForSeconds(0.36f);
            HoldingPaper = false;
            _arms.Release(H, 0.3f);
            DropNote(true);
            _p.Frozen = false;
        }

        /// <summary>
        /// Ends the reading state. With <paramref name="completed"/> the game is told the
        /// paper was read (which may pocket it); otherwise it simply goes back where it was.
        /// </summary>
        private void DropNote(bool completed)
        {
            var note = _note;
            if (note == null) return;
            ClearNote(note);
            var gm = GameManager.Instance;
            if (gm == null) return;
            if (completed) gm.CloseNote();
            else gm.CancelNote();
        }

        private void ClearNote(NoteInteractable note)
        {
            _note = null;
            HoldingPaper = false;
            NoteReady = false;
            _wantRead = false;
            if (_arms != null)
            {
                if (_arms.HeldItem(H) == note.transform) _arms.Drop(H);
                _arms.Release(H, 0.25f);
            }
            note.transform.SetPositionAndRotation(_home.position, _home.rotation);
            note.transform.localScale = _noteScale;
            _p.Frozen = false;
        }

        /// <summary>The game closed the note by itself (a test, a scene change): tidy up without asking again.</summary>
        public void OnNoteClosedExternally()
        {
            if (_note == null) return;
            if (_seq != null) { StopCoroutine(_seq); _seq = null; Busy = false; }
            SetLean(0f);
            ClearNote(_note);
        }

        // ------------------------------------------------------------------ items

        public void Pickup(PickupInteractable item)
        {
            if (item == null) return;
            if (_arms == null || item.Carried == null)
            {
                GameAudio.Instance?.PlayPickup(item.Item);
                item.Vanish();
                return;
            }
            Play(TakeItem(item), () =>
            {
                if (_arms.HeldItem(H) == item.Carried) _arms.Drop(H);
                item.Vanish();
            });
        }

        private IEnumerator TakeItem(PickupInteractable item)
        {
            Transform thing = item.Carried;
            Vector3 point = thing.position;
            yield return Approach(point, HandTool.Palm, 0.28f);

            // Hand down onto it from above, fingers open.
            Vector3 flat = Vector3.ProjectOnPlane(point - _arms.Shoulder(H), Vector3.up).normalized;
            // Path, pace and finger timing from a library clip of a hand taking something off
            // a table: it swings in from the side and closes as it lands.
            _arms.ReachWorld(H, thing, point + Vector3.up * (item.GripSize + 0.012f), HandFrames.OverTable(flat), HandTool.Palm, HandPose.Knob, 0.36f, 0.05f);
            _arms.Style(H, ReachStyle.Table);
            yield return new WaitForSeconds(0.36f);
            GameAudio.Instance?.PlayPickup(item.Item);
            yield return new WaitForSeconds(0.09f);

            // Turn it over in the palm for a look.
            _wantRead = true;
            float side = _arms.ThumbSide(H);
            Vector3 rest = _arms.ToolLocal(H, HandTool.Palm) + Vector3.down * 0.006f;
            Quaternion lie = Quaternion.LookRotation(new Vector3(side * 0.5f, 0f, 0.86f), Vector3.down);
            _arms.Hold(H, thing, rest, lie, 0.3f, 0.02f);
            _arms.Reach(H, null, Side(HandFrames.PalmShowPos), Side(HandFrames.PalmShow), HandTool.Palm, HandPose.Cup, 0.42f, 0.03f);
            float pitch0 = _p.Pitch, lean0 = _lean;
            yield return Over(0.42f, k =>
            {
                float s = Smooth(k);
                _p.Pitch = Mathf.Lerp(pitch0, Mathf.Clamp(pitch0, -6f, 14f), s);
                SetLean(Mathf.Lerp(lean0, 0f, s));
            });
            _p.Frozen = false;
            yield return new WaitForSeconds(0.75f);

            // Into the pocket.
            _wantRead = false;
            _arms.Reach(H, null, Side(new Vector3(-0.2f, -0.5f, 0.1f)), Frame(Side(new Vector3(0.2f, -0.9f, 0.2f)), Side(new Vector3(-0.9f, 0f, 0.3f))), HandTool.Palm, HandPose.Knob, 0.34f);
            yield return new WaitForSeconds(0.34f);
            _arms.Drop(H);
            item.Vanish();
            _arms.Release(H, 0.25f);
        }

        // ------------------------------------------------------------------ doors

        /// <summary>
        /// A hand on the door handle while the leaf starts to move. Does not take control away
        /// from the player; it only helps them the last half-step if they are a little far.
        /// </summary>
        public void TouchDoor(DoorInteractable door, float seconds)
        {
            if (_arms == null || Busy || _note != null || _p.IsHiding || _p.Scripted || Carrying) return;
            if (_gesture != null) StopCoroutine(_gesture);
            _gesture = StartCoroutine(DoorGesture(door, seconds));
        }

        private IEnumerator DoorGesture(DoorInteractable door, float seconds)
        {
            Transform lever = door.LeverFacing(_cam.position);
            Vector3 grip = lever.position;
            float far = Vector3.Distance(_arms.Shoulder(H), grip) - _arms.ToolReach(H, HandTool.Palm);
            if (far > 0.05f) _p.AssistToward(grip, 0.7f, 0.4f);
            Vector3 flat = Vector3.ProjectOnPlane(grip - _arms.Shoulder(H), Vector3.up).normalized;
            // The reach itself comes from a library clip of a hand going for a door handle:
            // its path, its pace, and the fingers opening on the way and closing as they land.
            float reach = Mathf.Min(0.4f, seconds * 0.7f);
            _arms.ReachWorld(H, lever, grip + Vector3.up * 0.025f, HandFrames.OnLever(flat), HandTool.Palm, HandPose.Lever, reach, 0.02f);
            _arms.Style(H, ReachStyle.Door);
            yield return new WaitForSeconds(Mathf.Max(seconds, reach + 0.12f));
            _arms.Release(H, 0.38f);
            _gesture = null;
        }

        // ------------------------------------------------------------------ work

        private static readonly Vector2 TraySize = new Vector2(0.46f, 0.32f);
        /// <summary>Where a tray rides while the player walks with it: low and level, from the eyes.</summary>
        private static readonly Vector3 TrayCam = new Vector3(0f, -0.34f, 0.45f);

        /// <summary>The free hand when the right one is full.</summary>
        private bool Free => Carrying ? O : H;

        private IEnumerator Straighten(float seconds)
        {
            float lean = _lean;
            yield return Over(seconds, k => SetLean(lean * (1f - Smooth(k))));
            _p.Frozen = false;
        }

        /// <summary>Pick up a loaded tray with a hand at either end, and walk off with it.</summary>
        public void TakeTray(Transform tray)
        {
            if (tray == null || Carrying || _arms == null) return;
            Abort();
            _seq = StartCoroutine(Wrap(LiftTray(tray)));
        }

        private IEnumerator LiftTray(Transform tray)
        {
            // Which way round it is, seen from here: the hands go to the ends that are left and right.
            float turn = Mathf.Round(Mathf.DeltaAngle(tray.eulerAngles.y, transform.eulerAngles.y) / 180f) * 180f;
            Quaternion lies = tray.rotation * Quaternion.Euler(0f, turn, 0f);
            yield return Approach(tray.position, HandTool.Paper, 0.35f);
            _trayTurn = Quaternion.Euler(0f, -turn, 0f);
            foreach (bool left in BothHands)
            {
                Vector3 grab = tray.position + lies * TrayGrip(left);
                Quaternion under = lies * OnTray(left);
                _arms.ReachWorld(left, tray, grab + under * Vector3.back * 0.06f, under, HandTool.Paper, HandPose.Reach, 0.32f, 0.04f);
            }
            yield return new WaitForSeconds(0.32f);
            foreach (bool left in BothHands)
                _arms.ReachWorld(left, tray, tray.position + lies * TrayGrip(left), lies * OnTray(left), HandTool.Paper, HandPose.Paper, 0.14f, 0f, TrayPole(left));
            yield return new WaitForSeconds(0.16f);
            GameAudio.Instance?.PlayTray(tray.position);
            _trayRestPos = tray.position;
            _trayRestRot = tray.rotation;
            _trayUp = 0f;
            _trayYaw = transform.eulerAngles.y;
            _trayPull = -1f;
            _trayHeld[0] = _trayHeld[1] = true;
            _tray = tray;
            float pitch = _p.Pitch;
            float lean = _lean;
            yield return Over(0.7f, k =>
            {
                float e = Smooth(k);
                _trayUp = e;
                SetLean(lean * (1f - e));
                _p.Pitch = Mathf.Lerp(pitch, Mathf.Clamp(pitch, -5f, 10f), e);
            });
            _p.Frozen = false;
        }

        // The tray is moved by itself, level, and the hands keep hold of its ends. Never the other
        // way about: a hand that cannot quite get somewhere must not decide where the tray is.
        private static readonly bool[] BothHands = { H, O };
        private Vector3 _trayRestPos;
        private Quaternion _trayRestRot;
        /// <summary>0 = lying where it was taken from or is to be put, 1 = carried.</summary>
        private float _trayUp;
        private float _trayYaw, _trayPull, _traySpan;
        private readonly bool[] _trayHeld = new bool[2];

        private static Vector3 TrayGrip(bool left) => new Vector3((left ? -1f : 1f) * (TraySize.x * 0.5f - 0.03f), 0f, -0.05f);
        private static Quaternion OnTray(bool left) => left == H ? HandOnPaper : HandFrames.HandOnPaper;
        private static Vector3 TrayPole(bool left) => new Vector3(left ? -0.5f : 0.5f, -0.8f, -0.35f);

        private void CarriedPose(out Vector3 pos, out Quaternion rot)
        {
            // Arms trail a quick turn by a little, and the tray stays level whatever the eyes do.
            float yaw = transform.eulerAngles.y;
            _trayYaw = Mathf.LerpAngle(_trayYaw, yaw, 1f - Mathf.Exp(-Time.deltaTime * 16f));
            _trayYaw = yaw + Mathf.Clamp(Mathf.DeltaAngle(yaw, _trayYaw), -9f, 9f);
            Quaternion level = Quaternion.Euler(0f, _trayYaw, 0f);
            Vector3 offset = Quaternion.Euler(Mathf.Max(0f, _p.Pitch) * 0.45f, 0f, 0f) * TrayCam;
            Vector3 eye = _cam.position;

            // Up against a door or a wall the elbows bend and it comes in to the chest.
            Vector3 from = transform.position;
            from.y = eye.y + offset.y;
            // Counted from the hips, not the eyes: leaning in to knock brings the tray along.
            float ahead = Vector3.Dot(eye - transform.position, level * Vector3.forward) + offset.z;
            float reach = ahead + TraySize.y * 0.5f + 0.05f;
            float room = Physics.BoxCast(from, new Vector3(TraySize.x * 0.48f, 0.05f, 0.01f), level * Vector3.forward, out var hit, level, reach, 1, QueryTriggerInteraction.Ignore)
                ? hit.distance : reach;
            float pull = Mathf.Clamp(reach - room, 0f, Mathf.Max(0f, ahead - 0.16f));
            // In as fast as anyone walks into a door, out again at leisure. The camera answers a
            // lean one frame late, so after a hitch the short frame has the long one's move in it.
            float span = Mathf.Max(Time.deltaTime, _traySpan);
            _traySpan = Time.deltaTime;
            _trayPull = _trayPull < 0f ? pull : Mathf.MoveTowards(_trayPull, pull, pull > _trayPull ? span * 9f : Time.deltaTime * 0.9f);
            offset.z -= _trayPull;
            offset.y -= _trayPull * 0.25f;
            pos = eye + level * offset;
            rot = level * _trayTurn;
        }

        private void LateUpdate()
        {
            if (_tray == null || _arms == null) return;
            CarriedPose(out Vector3 pos, out Quaternion rot);
            if (_trayUp < 1f)
            {
                pos = Vector3.Lerp(_trayRestPos, pos, _trayUp) + Vector3.up * (0.05f * Mathf.Sin(_trayUp * Mathf.PI));
                rot = Quaternion.Slerp(_trayRestRot, rot, _trayUp);
            }
            _tray.SetPositionAndRotation(pos, rot);

            foreach (bool left in BothHands)
            {
                int i = left ? 1 : 0;
                // The left hand has the torch to hold when that is on, and doors to knock at.
                bool can = left == H || (!_p.IsFlashlightOn && !_knocking && !_p.IsDead);
                if (can && (!_trayHeld[i] || !_arms.On(left, _tray)))
                {
                    Quaternion lies = rot * Quaternion.Inverse(_trayTurn);
                    _arms.ReachWorld(left, _tray, pos + lies * TrayGrip(left), lies * OnTray(left), HandTool.Paper, HandPose.Paper, 0.3f, 0.02f, TrayPole(left));
                    _trayHeld[i] = true;
                }
                else if (!can && _trayHeld[i])
                {
                    if (_arms.On(left, _tray)) _arms.Release(left, 0.25f);
                    _trayHeld[i] = false;
                }
            }
        }

        private bool _knocking;

        /// <summary>
        /// Set the tray down with its middle at a point: on a table by stooping to it, on the
        /// floor by going down on a knee. Run from inside a conversation.
        /// </summary>
        public IEnumerator PutTray(Vector3 where, float yaw)
        {
            var tray = _tray;
            if (tray == null) yield break;
            Busy = true;
            _p.Frozen = true;

            // Where the feet will be: let the controller walk there, see how far it got, and
            // then make the same move smoothly.
            Vector3 from = transform.position, flat = Vector3.ProjectOnPlane(where - from, Vector3.up);
            float step = Mathf.Clamp(flat.magnitude - 0.56f, -0.3f, 1.4f);
            Vector3 to = from;
            if (_p.Controller.enabled && flat.sqrMagnitude > 0.01f)
            {
                _p.Controller.Move(flat.normalized * step);
                to = transform.position;
                to.y = from.y;
            }
            _p.BeginScripted();
            _p.SetRoot(from, transform.eulerAngles.y);

            float yaw0 = transform.eulerAngles.y, pitch0 = _p.Pitch, cam0 = _p.CamHeight, lean0 = _lean;
            float low = Mathf.Clamp(where.y - from.y + 0.8f, 0.86f, cam0);
            float down = Mathf.Lerp(0.45f, 0.75f, Mathf.InverseLerp(1.5f, 0.86f, low));
            if (low < 1.1f) GameAudio.Instance?.PlayCloth(from);
            yield return Over(down, k =>
            {
                float e = Smooth(k);
                transform.position = Vector3.Lerp(from, to, e);
                _p.CamHeight = Mathf.Lerp(cam0, low, e);
                SetLean(Mathf.Lerp(lean0, 0.55f, e));
                AimAt(where, yaw0, pitch0, e);
            });

            // Square to the table, on whichever side the player has come up to it.
            Quaternion square = Quaternion.Euler(0f, yaw + Mathf.Round(Mathf.DeltaAngle(yaw, transform.eulerAngles.y) / 90f) * 90f + 3f, 0f);
            _trayRestPos = where;
            _trayRestRot = square * _trayTurn;
            yield return Over(0.6f, k =>
            {
                _trayUp = 1f - Smooth(k);
                AimAt(where, transform.eulerAngles.y, _p.Pitch, 0.2f);
            });
            _trayUp = 0f;
            yield return null;
            GameAudio.Instance?.PlayTray(where);
            tray.SetPositionAndRotation(_trayRestPos, _trayRestRot);
            _tray = null;
            foreach (bool left in BothHands) _arms.SetPose(left, HandPose.Open);
            yield return new WaitForSeconds(0.12f);
            foreach (bool left in BothHands) { _arms.Release(left, 0.45f); _trayHeld[left ? 1 : 0] = false; }

            float lean1 = _lean, pitch1 = _p.Pitch;
            yield return Over(low < 1.1f ? 0.7f : 0.45f, k =>
            {
                float e = Smooth(k);
                _p.CamHeight = Mathf.Lerp(low, cam0, e);
                SetLean(lean1 * (1f - e));
                _p.Pitch = Mathf.Lerp(pitch1, Mathf.Min(pitch1, 25f), e);
            });
            _p.EndScripted(true);
            _p.Frozen = false;
            Busy = false;
        }

        /// <summary>Three raps of the knuckles. With a tray in the right hand, the left does it.</summary>
        public IEnumerator Knock(DoorInteractable door)
        {
            Busy = true;
            bool hand = Free;
            _knocking = hand == O;
            float side = Vector3.Dot(transform.position - door.transform.position, door.transform.forward) >= 0f ? 1f : -1f;
            Vector3 into = -door.transform.forward * side;
            Vector3 spot = door.transform.position - into * 0.035f + Vector3.up * 1.36f + transform.right * (hand ? -0.12f : 0.12f);
            yield return Approach(spot, HandTool.Palm, 0.35f);
            Quaternion fist = Frame(into + Vector3.up * 0.75f, Vector3.up * 0.6f - into * 0.8f);
            _arms.ReachWorld(hand, door.transform, spot - into * 0.16f, fist, HandTool.Palm, HandPose.Knob, 0.3f, 0.03f);
            yield return new WaitForSeconds(0.3f);
            for (int i = 0; i < 3; i++)
            {
                _arms.ReachWorld(hand, door.transform, spot - into * 0.075f, fist, HandTool.Palm, HandPose.Knob, 0.08f);
                yield return new WaitForSeconds(0.08f);
                GameAudio.Instance?.PlayKnock(spot, 0.8f);
                _arms.ReachWorld(hand, door.transform, spot - into * 0.15f, fist, HandTool.Palm, HandPose.Knob, 0.13f);
                yield return new WaitForSeconds(0.17f);
            }
            _arms.Release(hand, 0.35f);
            _knocking = false;
            yield return Straighten(0.3f);
            Busy = false;
        }

        /// <summary>
        /// A hand goes to something, works at it for a while (turning it, if asked) and the
        /// thing happens. If the player is torn away first, it does not.
        /// </summary>
        public void Handle(Transform grip, float seconds, bool turning, Action done)
        {
            if (_arms == null || Carrying) { done?.Invoke(); return; }
            Play(Work(grip, seconds, turning, done), null);
        }

        private IEnumerator Work(Transform grip, float seconds, bool turning, Action done)
        {
            Vector3 point = grip.position;
            yield return Approach(point, HandTool.Palm, 0.32f);
            Vector3 toward = (point - _arms.Shoulder(H)).normalized;
            Vector3 flat = Vector3.ProjectOnPlane(toward, Vector3.up).normalized;
            Quaternion rot = toward.y > -0.25f ? HandFrames.OnKnob(toward, transform.right) : HandFrames.OverTable(flat);
            _home.SetPositionAndRotation(point, rot);
            _arms.Reach(H, _home, Vector3.zero, Quaternion.identity, HandTool.Palm, HandPose.Knob, 0.36f, 0.03f);
            _arms.Style(H, ReachStyle.Door);
            yield return new WaitForSeconds(0.38f);
            if (turning)
            {
                // Wrist round, let go, back, and again: nobody unscrews a thing in one turn.
                int turns = Mathf.Max(2, Mathf.RoundToInt(seconds / 0.45f));
                for (int i = 0; i < turns; i++)
                {
                    GameAudio.Instance?.PlayTwist(point);
                    yield return Over(seconds / turns * 0.62f, k => _home.rotation = rot * Quaternion.AngleAxis(Mathf.Lerp(-16f, 26f, Smooth(k)), Vector3.forward));
                    yield return Over(seconds / turns * 0.38f, k => _home.rotation = rot * Quaternion.AngleAxis(Mathf.Lerp(26f, -16f, Smooth(k)), Vector3.forward));
                }
            }
            else yield return new WaitForSeconds(seconds);
            done?.Invoke();
            _arms.Release(H, 0.35f);
            yield return Straighten(0.3f);
        }

        /// <summary>Down on one knee with a rag, until the stain has gone into it.</summary>
        public IEnumerator Wipe(StoryProp stain)
        {
            Busy = true;
            Vector3 c = stain.transform.position;
            Vector3 away = Vector3.ProjectOnPlane(transform.position - c, Vector3.up);
            away = away.sqrMagnitude < 0.01f ? -transform.forward : away.normalized;
            Vector3 from = transform.position, to = new Vector3(c.x, from.y, c.z) + away * 0.62f;
            float yaw0 = transform.eulerAngles.y, yaw1 = Mathf.Atan2(-away.x, -away.z) * Mathf.Rad2Deg;
            float pitch0 = _p.Pitch, cam0 = _p.CamHeight;
            if (_p.IsFlashlightOn) _p.SetFlashlight(false);
            _p.BeginScripted();
            GameAudio.Instance?.PlayCloth(c);
            yield return Over(0.8f, k =>
            {
                float s = Smooth(k);
                _p.SetRoot(Vector3.Lerp(from, to, s), Mathf.LerpAngle(yaw0, yaw1, s));
                _p.CamHeight = Mathf.Lerp(cam0, 0.84f, s);
                _p.Pitch = Mathf.Lerp(pitch0, 50f, s);
            });

            var rag = stain.Part;
            Renderer[] ragLook = Array.Empty<Renderer>();
            if (rag != null)
            {
                rag.gameObject.SetActive(true);
                ragLook = rag.GetComponentsInChildren<Renderer>();
                _arms.Hold(H, rag, _arms.ToolLocal(H, HandTool.Palm) + Vector3.down * 0.016f, Quaternion.identity, 0.02f, 0f);
            }
            Vector3 fwd = transform.forward, right = transform.right;
            Quaternion palm = Frame(fwd + Vector3.down * 0.12f, Vector3.up + fwd * 0.12f);
            _home.SetPositionAndRotation(c - fwd * 0.12f + Vector3.up * 0.035f, palm);
            _arms.Reach(H, _home, Vector3.zero, Quaternion.identity, HandTool.Palm, HandPose.Open, 0.4f, 0.02f);
            yield return new WaitForSeconds(0.4f);

            var look = stain.Glow;
            var mat = look != null ? look.material : null;
            Color full = mat != null ? mat.GetColor(BaseColorId) : Color.white;
            Color clean = ragLook.Length > 0 ? ragLook[0].material.GetColor(BaseColorId) : Color.white;
            float lastStroke = -1f;
            yield return Over(5.2f, k =>
            {
                float t = k * 5.2f;
                // Long strokes across, working slowly away from the knees.
                float x = Mathf.Sin(t * 5.4f) * 0.26f, z = -0.12f + 0.26f * k + Mathf.Cos(t * 10.8f) * 0.035f;
                _home.position = c + right * x + fwd * z + Vector3.up * 0.035f;
                _home.rotation = Quaternion.AngleAxis(x * 70f, Vector3.up) * palm;
                _p.Pitch = 50f + Mathf.Sin(t * 5.4f) * 0.8f - 5f * k;
                _p.ScriptCamOffset = new Vector3(x * 0.05f, 0f, 0f);
                float gone = Smooth(Mathf.Clamp01(k * 1.08f));
                if (mat != null) mat.SetColor(BaseColorId, new Color(full.r, full.g, full.b, full.a * (1f - gone)));
                foreach (var fold in ragLook) fold.material.SetColor(BaseColorId, Color.Lerp(clean, new Color(0.3f, 0.07f, 0.05f), gone * 0.9f));
                float stroke = Mathf.Floor(t * 5.4f / Mathf.PI);
                if (stroke > lastStroke) { lastStroke = stroke; GameAudio.Instance?.PlayWipe(c); }
            });
            _arms.Drop(H);
            if (rag != null) rag.gameObject.SetActive(false);
            _arms.Release(H, 0.4f);
            float cam1 = _p.CamHeight, pitch1 = _p.Pitch;
            yield return Over(0.75f, k =>
            {
                _p.CamHeight = Mathf.Lerp(cam1, _p.StandCamY, Smooth(k));
                _p.Pitch = Mathf.Lerp(pitch1, 34f, Smooth(k));
                _p.ScriptCamOffset = Vector3.zero;
            });
            _p.EndScripted(true);
            Busy = false;
        }

        /// <summary>The bar goes in beside the lock, and the player leans on it: once, twice, and it gives.</summary>
        public void Pry(Vector3 at, Action gives)
        {
            if (_arms == null || Crowbar == null) { gives?.Invoke(); return; }
            Play(Lever(at, gives), () => PutBarAway());
        }

        /// <summary>A card drawn down through a slot. The grip stands at the slot's mouth, its forward out of the wall.</summary>
        public void Swipe(Transform slot, Action done)
        {
            if (_arms == null || Card == null) { done?.Invoke(); return; }
            Play(Draw(slot, done), () =>
            {
                if (_arms.HeldItem(H) == Card) _arms.Drop(H);
                Card.gameObject.SetActive(false);
            });
        }

        private IEnumerator Draw(Transform slot, Action done)
        {
            Vector3 point = slot.position, outward = slot.forward, side = Vector3.Cross(Vector3.up, outward);
            yield return Approach(point + outward * 0.06f, HandTool.Pinch, 0.35f);
            // Held by its far edge between thumb and forefinger, the flat of it square to the wall.
            Quaternion hand = Frame(-outward + Vector3.down * 0.35f, (H ? side : -side) + Vector3.up * 0.5f);
            Quaternion card = Quaternion.LookRotation(outward, -side);
            Vector3 pinch = _arms.ToolLocal(H, HandTool.Pinch);
            Quaternion inHand = Quaternion.Inverse(hand) * card;
            Card.gameObject.SetActive(true);
            _arms.Hold(H, Card, pinch - inHand * new Vector3(0f, 0f, 0.016f), inHand, 0.01f, 0f);
            // The hand has the outer edge; the stripe is a card's depth further in.
            Vector3 top = point + outward * 0.043f + Vector3.up * 0.05f, foot = top + Vector3.down * 0.17f;
            _home.SetPositionAndRotation(top + outward * 0.05f, hand);
            _arms.Reach(H, _home, Vector3.zero, Quaternion.identity, HandTool.Pinch, HandPose.Pinch, 0.42f, 0.03f);
            yield return new WaitForSeconds(0.46f);
            yield return Over(0.16f, k => _home.position = Vector3.Lerp(top + outward * 0.05f, top, Smooth(k)));
            yield return Over(0.34f, k => _home.position = Vector3.Lerp(top, foot, Smooth(k)));
            done?.Invoke();
            yield return new WaitForSeconds(0.25f);
            _arms.Reach(H, null, Side(new Vector3(-0.26f, -0.55f, 0.16f)), Frame(new Vector3(0f, -0.7f, 0.6f), Vector3.right), HandTool.Pinch, HandPose.Pinch, 0.4f);
            yield return new WaitForSeconds(0.38f);
            _arms.Drop(H);
            Card.gameObject.SetActive(false);
            _arms.Release(H, 0.25f);
            yield return Straighten(0.25f);
        }

        private void PutBarAway()
        {
            if (_arms.HeldItem(H) == Crowbar) _arms.Drop(H);
            Crowbar.gameObject.SetActive(false);
        }

        private IEnumerator Lever(Vector3 point, Action gives)
        {
            yield return Approach(point, HandTool.Palm, 0.35f);
            Vector3 flat = Vector3.ProjectOnPlane(point - _cam.position, Vector3.up).normalized;
            Vector3 right = Vector3.Cross(Vector3.up, flat);
            // Held like a hammer, the bar runs on past the thumb: up and away, into the gap.
            Quaternion grip = Frame(flat * 0.72f + Vector3.down * 0.7f, H ? -right : right);
            float side = _arms.ThumbSide(H);
            Quaternion barInHand = Quaternion.LookRotation(Vector3.forward, Vector3.right * side);
            Crowbar.gameObject.SetActive(true);
            _arms.Hold(H, Crowbar, _arms.ToolLocal(H, HandTool.Palm) - barInHand * new Vector3(0f, 0.13f, 0f), barInHand, 0.01f, 0f);
            Vector3 barDir = grip * Vector3.right * side;
            Vector3 hand = point - barDir * 0.4f;
            _home.SetPositionAndRotation(hand, grip);
            _arms.Reach(H, _home, Vector3.zero, Quaternion.identity, HandTool.Palm, HandPose.Grip, 0.42f, 0.03f);
            yield return new WaitForSeconds(0.44f);
            GameAudio.Instance?.PlayPry(point, 0);
            for (int i = 0; i < 3; i++)
            {
                bool last = i == 2;
                float far = last ? 30f : 12f + i * 4f;
                GameAudio.Instance?.PlayPry(point, last ? 2 : 1);
                yield return Over(last ? 0.16f : 0.34f, k => Heave(hand, grip, right, point, far * (last ? EaseIn(k) : Smooth(k))));
                if (last)
                {
                    _p.AddKick(new Vector3(2.5f, 1.5f, 1f));
                    gives?.Invoke();
                }
                else
                {
                    _p.AddKick(new Vector3(0.8f, 0f, 0f));
                    yield return Over(0.3f, k => Heave(hand, grip, right, point, far * (1f - Smooth(k))));
                }
            }
            yield return new WaitForSeconds(0.2f);
            _arms.Reach(H, null, Side(new Vector3(-0.26f, -0.55f, 0.16f)), Frame(new Vector3(0f, -0.7f, 0.6f), Vector3.right), HandTool.Palm, HandPose.Grip, 0.4f);
            yield return new WaitForSeconds(0.38f);
            PutBarAway();
            _arms.Release(H, 0.25f);
            yield return Straighten(0.25f);
        }

        /// <summary>Swing the hand about the end of the bar: pulling back on it.</summary>
        private void Heave(Vector3 hand, Quaternion grip, Vector3 right, Vector3 pivot, float degrees)
        {
            Quaternion turn = Quaternion.AngleAxis(degrees, right);
            _home.SetPositionAndRotation(pivot + turn * (hand - pivot), turn * grip);
        }

        // ------------------------------------------------------------------ hiding

        public void PlayEnterHide(HidingSpot spot)
        {
            Play(spot.SpotType == HidingType.WoodenCrate ? EnterCrate(spot) : EnterWardrobe(spot), null);
        }

        public void PlayExitHide(HidingSpot spot)
        {
            Play(spot.SpotType == HidingType.WoodenCrate ? ExitCrate(spot) : ExitWardrobe(spot), () =>
            {
                // Cut short on the way out: put them outside and on their feet.
                if (!_p.Scripted) return;
                Vector3 pos = spot.ExitPoint != null ? spot.ExitPoint.position : transform.position;
                _p.SetRoot(pos, spot.ExitPoint != null ? spot.ExitPoint.eulerAngles.y : transform.eulerAngles.y);
                _p.Pitch = 0f;
                _p.CamHeight = _p.StandCamY;
                _p.EndScripted(true);
            });
        }

        private void GripLeaves(HidingSpot spot, bool inside, float time)
        {
            foreach (bool left in new[] { H, O })
            {
                Transform g = spot.Grip(inside, left);
                // Thumbs up, fingers hooked round the edge.
                Vector3 toward = (g.position - _arms.Shoulder(left)).normalized;
                Quaternion rot = HandFrames.OnKnob(toward, left ? -transform.right : transform.right);
                _arms.ReachWorld(left, g, g.position, rot, HandTool.Palm, HandPose.Knob, time, 0.02f);
            }
        }

        private void HideNoise(HidingSpot spot, float scale)
        {
            SoundEmitter.Emit(spot.transform.position, spot.EntryNoiseRadius * scale, SoundCategory.PlayerHiding, gameObject);
        }

        /// <summary>Walk the player from where they stand to a point, turning as they go.</summary>
        private IEnumerator MoveTo(Vector3 to, float yawTo, float pitchTo, float camTo, float seconds, float hop = 0f)
        {
            Vector3 from = transform.position;
            float yaw0 = transform.eulerAngles.y, pitch0 = _p.Pitch, cam0 = _p.CamHeight;
            yield return Over(seconds, k =>
            {
                float s = Smooth(k);
                _p.SetRoot(Vector3.Lerp(from, to, s), Mathf.LerpAngle(yaw0, yawTo, s));
                _p.Pitch = Mathf.Lerp(pitch0, pitchTo, s);
                _p.CamHeight = Mathf.Lerp(cam0, camTo, s) + hop * Mathf.Sin(k * Mathf.PI);
            });
        }

        private IEnumerator EnterWardrobe(HidingSpot spot)
        {
            bool seen = Threats.AnyoneSeesPlayer;
            _p.BeginScripted();
            float hideYaw = spot.HidePoint.eulerAngles.y;
            Vector3 front = spot.ExitPoint.position;

            // Step up to it and take both knobs.
            GripLeaves(spot, false, 0.3f);
            yield return MoveTo(front, hideYaw + 180f, 3f, _p.StandCamY, 0.3f);
            seen |= Threats.AnyoneSeesPlayer;

            spot.SetOpen(1f, true, 0.42f);
            GameAudio.Instance?.PlayFurniture(spot.transform.position, false);
            HideNoise(spot, 1f);
            yield return new WaitForSeconds(0.36f);
            seen |= Threats.AnyoneSeesPlayer;
            _arms.Release(H, 0.25f);
            _arms.Release(O, 0.25f);

            // In, turning round to face the room.
            GameAudio.Instance?.PlayFootstep(transform.position, false, false);
            yield return MoveTo(spot.HidePoint.position, hideYaw, 0f, spot.EyeHeight, 0.62f, 0.045f);
            seen |= Threats.AnyoneSeesPlayer;
            GameAudio.Instance?.PlayHide(spot.transform.position);

            // Pull the doors to from inside.
            GripLeaves(spot, true, 0.22f);
            yield return new WaitForSeconds(0.2f);
            spot.SetOpen(0f, true, 0.5f);
            GameAudio.Instance?.PlayFurniture(spot.transform.position, true, 0.3f);
            yield return new WaitForSeconds(0.46f);
            seen |= Threats.AnyoneSeesPlayer;
            _p.OnConcealed(seen);
            _arms.Release(H, 0.3f);
            _arms.Release(O, 0.3f);
            _p.EndScripted(false);
        }

        private IEnumerator ExitWardrobe(HidingSpot spot)
        {
            _p.BeginScripted();
            float hideYaw = spot.HidePoint.eulerAngles.y;
            float yaw0 = transform.eulerAngles.y, pitch0 = _p.Pitch;
            GripLeaves(spot, true, 0.16f);
            yield return Over(0.16f, k =>
            {
                _p.SetRoot(transform.position, Mathf.LerpAngle(yaw0, hideYaw, Smooth(k)));
                _p.Pitch = Mathf.Lerp(pitch0, 0f, Smooth(k));
            });
            spot.SetOpen(1f, true, 0.34f);
            GameAudio.Instance?.PlayFurniture(spot.transform.position, false);
            HideNoise(spot, 0.85f);
            yield return new WaitForSeconds(0.24f);
            _arms.Release(H, 0.3f);
            _arms.Release(O, 0.3f);
            GameAudio.Instance?.PlayFootstep(transform.position, false, false);
            yield return MoveTo(spot.ExitPoint.position, hideYaw, 0f, _p.StandCamY, 0.48f, 0.03f);
            _p.EndScripted(true);
            _autoClose = spot;
            _autoCloseAt = Time.time + 0.9f;
        }

        private IEnumerator EnterCrate(HidingSpot spot)
        {
            bool seen = Threats.AnyoneSeesPlayer;
            _p.BeginScripted();
            float hideYaw = spot.HidePoint.eulerAngles.y;
            Vector3 front = spot.ExitPoint.position;
            Transform outer = spot.Grip(false, H);

            // Up to the crate, eyes on the lid, one hand under its edge.
            Vector3 toLid = (outer.position - _arms.Shoulder(H)).normalized;
            _arms.ReachWorld(H, outer, outer.position, Frame(toLid + Vector3.down * 0.2f, Vector3.down + toLid * 0.3f), HandTool.Palm, HandPose.Hook, 0.34f, 0.03f);
            _arms.Style(H, ReachStyle.Lid);
            yield return MoveTo(front, hideYaw + 180f, 34f, _p.StandCamY, 0.34f);
            seen |= Threats.AnyoneSeesPlayer;

            spot.SetOpen(1f, true, 0.5f);
            GameAudio.Instance?.PlayFurniture(spot.transform.position, false, 0.5f);
            HideNoise(spot, 1f);
            yield return new WaitForSeconds(0.42f);
            seen |= Threats.AnyoneSeesPlayer;
            _arms.Release(H, 0.3f);

            // One leg over, then the other, turning to face out as the knees fold.
            Vector3 from = transform.position, to = spot.HidePoint.position;
            float yaw0 = transform.eulerAngles.y, pitch0 = _p.Pitch;
            GameAudio.Instance?.PlayFootstep(transform.position, false, false);
            bool second = false;
            yield return Over(0.85f, k =>
            {
                float s = Smooth(k);
                float turn = Smooth(Mathf.InverseLerp(0.4f, 1f, k));
                _p.SetRoot(Vector3.Lerp(from, to, Smooth(Mathf.InverseLerp(0f, 0.75f, k))), Mathf.LerpAngle(yaw0, hideYaw, turn));
                _p.Pitch = Mathf.Lerp(pitch0, 8f, s) + 10f * Mathf.Sin(k * Mathf.PI);
                // Rise to clear the side, then sink.
                float rise = Mathf.Sin(Mathf.InverseLerp(0f, 0.55f, k) * Mathf.PI) * 0.1f;
                _p.CamHeight = Mathf.Lerp(_p.StandCamY, 1.02f, Smooth(Mathf.InverseLerp(0.35f, 1f, k))) + rise;
                if (!second && k > 0.5f)
                {
                    second = true;
                    GameAudio.Instance?.PlayImpact(spot.transform.position, 0.3f, 1.2f);
                }
            });
            seen |= Threats.AnyoneSeesPlayer;
            GameAudio.Instance?.PlayHide(spot.transform.position);

            // Reach up and bring the lid down on top.
            Transform inner = spot.Grip(true, O);
            _arms.ReachWorld(O, inner, inner.position, Frame(transform.forward + Vector3.up * 0.5f, Vector3.down + transform.forward * 0.5f), HandTool.Palm, HandPose.Hook, 0.22f, 0.02f);
            yield return new WaitForSeconds(0.2f);
            spot.SetOpen(0f, true, 0.55f);
            GameAudio.Instance?.PlayFurniture(spot.transform.position, true, 0.4f);
            float cam0 = _p.CamHeight, pitch1 = _p.Pitch;
            yield return Over(0.52f, k =>
            {
                _p.CamHeight = Mathf.Lerp(cam0, spot.EyeHeight, Smooth(k));
                _p.Pitch = Mathf.Lerp(pitch1, 0f, Smooth(k));
                if (GameAudio.Instance != null) GameAudio.Instance.Muffle = 0.45f * k;
            });
            GameAudio.Instance?.PlayImpact(spot.transform.position, 0.35f, 0.8f);
            seen |= Threats.AnyoneSeesPlayer;
            _p.OnConcealed(seen);
            _arms.Release(O, 0.3f);
            _p.EndScripted(false);
        }

        private IEnumerator ExitCrate(HidingSpot spot)
        {
            _p.BeginScripted();
            float hideYaw = spot.HidePoint.eulerAngles.y;
            float yaw0 = transform.eulerAngles.y, pitch0 = _p.Pitch;
            Transform inner = spot.Grip(true, H);
            _arms.ReachWorld(H, inner, inner.position, Frame(transform.forward + Vector3.up * 0.4f, Vector3.down + transform.forward * 0.4f), HandTool.Palm, HandPose.Open, 0.18f, 0.02f);
            yield return Over(0.18f, k =>
            {
                _p.SetRoot(transform.position, Mathf.LerpAngle(yaw0, hideYaw, Smooth(k)));
                _p.Pitch = Mathf.Lerp(pitch0, -6f, Smooth(k));
            });

            // Shoulder the lid up and stand.
            spot.SetOpen(1f, true, 0.42f);
            GameAudio.Instance?.PlayFurniture(spot.transform.position, false, 0.5f);
            HideNoise(spot, 0.85f);
            float cam0 = _p.CamHeight;
            yield return Over(0.5f, k =>
            {
                _p.CamHeight = Mathf.Lerp(cam0, 1.46f, Smooth(k));
                _p.Pitch = Mathf.Lerp(-6f, 12f, Smooth(k));
                if (GameAudio.Instance != null) GameAudio.Instance.Muffle = 0.45f * (1f - k);
            });
            _arms.Release(H, 0.3f);

            GameAudio.Instance?.PlayFootstep(transform.position, false, false);
            yield return MoveTo(spot.ExitPoint.position, hideYaw, 0f, _p.StandCamY, 0.6f, 0.11f);
            GameAudio.Instance?.PlayFootstep(transform.position, false, false);
            _p.EndScripted(true);
            _autoClose = spot;
            _autoCloseAt = Time.time + 0.7f;
        }

        // ------------------------------------------------------------------ endings

        /// <summary>Sit, swing the legs up, head on the pillow, eyes on the ceiling.</summary>
        public void PlayLieDown(Transform pillow)
        {
            Play(LieDown(pillow), null);
        }

        private IEnumerator LieDown(Transform pillow)
        {
            _p.BeginScripted();
            if (_p.IsFlashlightOn) _p.SetFlashlight(false);
            Vector3 from = transform.position;
            Vector3 head = pillow.position;
            float yaw0 = transform.eulerAngles.y, pitch0 = _p.Pitch, cam0 = _p.CamHeight;
            float yaw1 = pillow.eulerAngles.y;
            Vector3 floorUnderHead = new Vector3(head.x, from.y, head.z);
            // Sit on the edge...
            Vector3 edge = Vector3.Lerp(from, floorUnderHead, 0.55f);
            yield return Over(0.9f, k =>
            {
                float s = Smooth(k);
                _p.SetRoot(Vector3.Lerp(from, edge, s), Mathf.LerpAngle(yaw0, yaw1, s * 0.6f));
                _p.Pitch = Mathf.Lerp(pitch0, 12f, s);
                _p.CamHeight = Mathf.Lerp(cam0, head.y - from.y + 0.62f, s);
            });
            // ...and down onto the back.
            float cam1 = _p.CamHeight, yaw2 = transform.eulerAngles.y;
            yield return Over(1.3f, k =>
            {
                float s = Smooth(k);
                _p.SetRoot(Vector3.Lerp(edge, floorUnderHead, s), Mathf.LerpAngle(yaw2, yaw1, s));
                _p.Pitch = Mathf.Lerp(12f, -72f, s);
                _p.CamHeight = Mathf.Lerp(cam1, head.y - from.y + 0.14f, s);
                _p.ScriptCamEuler = new Vector3(0f, 0f, 6f * Mathf.Sin(k * Mathf.PI));
            });
            // Stay there: the game is over and the screen is fading.
            while (true) yield return null;
        }

        /// <summary>Knocked off the feet for good: the camera goes down sideways and stays there.</summary>
        public void PlayDeath(Vector3 from)
        {
            Abort();
            _seq = StartCoroutine(Die(from));
        }

        private IEnumerator Die(Vector3 from)
        {
            _p.BeginScripted();
            // Fall away from the shot, toward whichever side has room.
            Vector3 away = from != Vector3.zero ? Vector3.ProjectOnPlane(transform.position - from, Vector3.up).normalized : -transform.forward;
            float side = Vector3.Dot(away, transform.right) >= 0f ? 1f : -1f;
            Vector3 chest = transform.position + Vector3.up * 0.6f;
            if (Physics.Raycast(chest, transform.right * side, 0.9f, 1, QueryTriggerInteraction.Ignore) &&
                !Physics.Raycast(chest, -transform.right * side, 0.9f, 1, QueryTriggerInteraction.Ignore)) side = -side;
            float room = Physics.Raycast(chest, transform.right * side, out var hit, 0.9f, 1, QueryTriggerInteraction.Ignore) ? Mathf.Max(0f, hit.distance - 0.3f) : 0.6f;
            float back = Physics.Raycast(chest, -transform.forward, out var hitB, 0.8f, 1, QueryTriggerInteraction.Ignore) ? Mathf.Max(0f, hitB.distance - 0.3f) : 0.5f;

            float cam0 = _p.CamHeight, pitch0 = _p.Pitch;
            bool landed = false;
            yield return Over(0.95f, k =>
            {
                // Knees first, then the rest all at once.
                float drop = k < 0.4f ? EaseOut(k / 0.4f) * 0.35f : 0.35f + EaseIn((k - 0.4f) / 0.6f) * 0.65f;
                _p.CamHeight = Mathf.Lerp(cam0, 0.2f, drop);
                _p.Pitch = Mathf.Lerp(pitch0, -8f, drop);
                _p.ScriptCamEuler = new Vector3(0f, 0f, -side * 74f * EaseIn(drop));
                _p.ScriptCamOffset = new Vector3(side * room * drop, 0f, -back * 0.6f * drop);
                if (!landed && k > 0.93f)
                {
                    landed = true;
                    GameAudio.Instance?.PlayImpact(transform.position, 0.9f, 0.6f);
                    _p.AddKick(new Vector3(4f, 0f, -side * 3f));
                }
                if (GameAudio.Instance != null) GameAudio.Instance.Muffle = 0.8f * drop;
            });
            _seq = null;
        }
    }
}
