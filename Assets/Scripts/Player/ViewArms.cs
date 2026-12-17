using System;
using UnityEngine;

namespace CheckoutDay6
{
    /// <summary>Which point of the hand a reach target refers to.</summary>
    public enum HandTool
    {
        Wrist,
        /// <summary>Middle of the palm: pushing, resting on a handle, carrying something small.</summary>
        Palm,
        /// <summary>Between the pads of the thumb and the index finger in the pinch pose.</summary>
        Pinch,
        /// <summary>Where a sheet is clamped between the thumb and the fingers in the paper pose.</summary>
        Paper
    }

    /// <summary>
    /// Named finger poses. Each one is baked at edit time from Unity's Humanoid muscle
    /// definition of the character (see HandPoseBaker), so every joint turns about its
    /// anatomical axis and stays inside the avatar's limits.
    /// </summary>
    public enum HandPose
    {
        /// <summary>Hanging at rest: a loose natural curl.</summary>
        Relaxed,
        /// <summary>Flat, for pushing.</summary>
        Open,
        /// <summary>Palm up, a shallow bowl for something small.</summary>
        Cup,
        /// <summary>Thumb and index pads together, the rest tucked.</summary>
        Pinch,
        /// <summary>Fingers flat behind a sheet, thumb across the front.</summary>
        Paper,
        /// <summary>Wrapped round something thick (the torch).</summary>
        Grip,
        /// <summary>Fingers hooked over an edge.</summary>
        Hook,
        /// <summary>Draped over a door lever.</summary>
        Lever,
        /// <summary>Closed on a small knob.</summary>
        Knob,
        /// <summary>An open hand on its way to take something: fingers loosely curved, as in the library's own "take documents" clip.</summary>
        Reach
    }

    /// <summary>
    /// Hand orientations used by the scripted moves, in one place so the editor's pose lab
    /// draws exactly what the game does. A hand frame has forward = the direction the straight
    /// fingers point and up = the back of the hand.
    /// </summary>
    public static class HandFrames
    {
        public static Quaternion Frame(Vector3 fingers, Vector3 back) => Quaternion.LookRotation(fingers.normalized, back.normalized);

        /// <summary>A sheet held up to read, in camera space: text toward the eyes, top edge leaning away.</summary>
        public static readonly Quaternion PaperCam = Quaternion.LookRotation(new Vector3(0f, 0.97f, 0.24f), new Vector3(0f, 0.24f, -0.97f));

        public static Vector3 PaperCentreCam(Vector2 size) => new Vector3(0.012f, -0.03f, 0.185f + size.y * 0.36f);

        /// <summary>
        /// The left hand on a sheet, in the sheet's own axes (x right, y out of the text
        /// face, z toward the top): it comes up from the bottom-left corner, fingers flat
        /// behind the page, thumb across the front.
        /// </summary>
        public static readonly Quaternion HandOnPaper = Frame(new Vector3(0.62f, 0f, 0.78f), new Vector3(0f, -1f, 0f));

        public static readonly Quaternion PaperInHand = Quaternion.Inverse(HandOnPaper);
        /// <summary>
        /// Taking a sheet off a surface: the same hold, but with the wrist tipped up off the
        /// surface so the fingers go in under the corner of the sheet like a spatula and the
        /// thumb comes down on top. Multiply a hand rotation by this.
        /// </summary>
        public static readonly Quaternion SlideUnder = Quaternion.AngleAxis(-28f, Vector3.right);

        /// <summary>Where on the sheet it is held, in the sheet's axes.</summary>
        public static Vector3 PaperGrip(Vector2 size) => new Vector3(-size.x * 0.5f + PaperGripFromCorner.x, 0f, -size.y * 0.5f + PaperGripFromCorner.y);

        /// <summary>
        /// The held point measured from the sheet's bottom-left corner. It is this close to
        /// the corner on purpose: the corner sits in the fork of the thumb, so only fingers
        /// are behind the sheet and only the thumb is in front of it. Any further in and the
        /// heel of the hand would have to pass through the paper.
        /// </summary>
        public static readonly Vector2 PaperGripFromCorner = new Vector2(0.0205f, 0.0257f);

        /// <summary>Coming down on something lying on a surface: palm down, fingers away from the body.</summary>
        public static Quaternion OverTable(Vector3 flatToward) => Frame(flatToward * 0.8f + Vector3.down * 0.6f, Vector3.up * 0.8f + flatToward * 0.6f);

        /// <summary>Something small shown on the open palm, in camera space.</summary>
        public static readonly Quaternion PalmShow = Frame(new Vector3(0.34f, 0.2f, 0.92f), new Vector3(-0.12f, -0.96f, 0.25f));

        public static readonly Vector3 PalmShowPos = new Vector3(-0.07f, -0.16f, 0.37f);

        /// <summary>On a door lever: fingers over the top, pointing at the door.</summary>
        public static Quaternion OnLever(Vector3 flatToward) => Frame(flatToward + Vector3.down * 0.3f, Vector3.up + flatToward * 0.3f);

        /// <summary>On a wardrobe knob: thumb up, as for a handshake.</summary>
        public static Quaternion OnKnob(Vector3 toward, Vector3 outward) => Frame(toward + Vector3.up * 0.12f, outward + Vector3.up * 0.25f);
    }

    /// <summary>
    /// The player's own arms, seen from the inside. A ready-made humanoid character hangs
    /// from the camera with its head shrunk away.
    ///
    /// Arms: limb IK on a bend plane (the trigonometric solver used by production limb-IK
    /// tools). The elbow goes on the side a pole direction asks for, the upper arm and the
    /// forearm are turned so the elbow hinge stays the model's own hinge, and the roll of the
    /// hand is shared between wrist and forearm the way Unity's Humanoid avatars do it for
    /// rigs without twist bones.
    ///
    /// Fingers: nothing is curled by formula. Each hand blends between poses baked from the
    /// avatar's Humanoid muscles.
    ///
    /// Goals are given in a rig-independent hand frame (see <see cref="HandFrames"/>),
    /// measured from the knuckles of the bind pose.
    /// </summary>
    /// <summary>Which library reach a hand movement borrows its path and timing from.</summary>
    public enum ReachStyle { Plain, Door, Lid, Table }

    /// <summary>
    /// How a hand gets from where it is to where it is going, lifted from a library animation
    /// clip: how far along the straight line it is at each moment, how far it bows off that
    /// line (upward, and outward from the body), how far the wrist has turned, and how wide
    /// the fingers are spread on the way (a hand opens wider than what it is going for and
    /// closes as it arrives). All of it is relative, so it fits a reach of any length to any
    /// target: the end points stay exactly where the game puts them.
    /// </summary>
    [Serializable]
    public class ReachProfile
    {
        public string Source;
        /// <summary>Seconds the reach takes in the clip.</summary>
        public float Seconds;
        public float[] Along, Up, Out, Turn;
        /// <summary>0 = the fingers as they end up, 1 = as open as the clip gets on the way.</summary>
        public float[] Open;
        public bool Valid => Along != null && Along.Length > 1;

        public static float At(float[] v, float u)
        {
            if (v == null || v.Length == 0) return u;
            float x = Mathf.Clamp01(u) * (v.Length - 1);
            int i = Mathf.Min((int)x, v.Length - 2);
            return v.Length == 1 ? v[0] : Mathf.Lerp(v[i], v[i + 1], x - i);
        }
    }

    [DefaultExecutionOrder(300)]
    public class ViewArms : MonoBehaviour
    {
        [Serializable]
        public class PoseData
        {
            /// <summary>Local rotations, thumb to little finger, three joints each.</summary>
            public Quaternion[] Left = new Quaternion[15];
            public Quaternion[] Right = new Quaternion[15];
            /// <summary>The pose's own contact point in the hand frame, from the wrist.</summary>
            public Vector3 LeftTool, RightTool;
            public bool HasTool;
        }

        [Serializable]
        public class Arm
        {
            public Transform Upper, Fore, Hand;
            public Transform[] Thumb = new Transform[3];
            public Transform[] Index = new Transform[3];
            public Transform[] Middle = new Transform[3];
            public Transform[] Ring = new Transform[3];
            public Transform[] Little = new Transform[3];

            [NonSerialized] public bool Ready;
            [NonSerialized] public bool IsLeft;
            [NonSerialized] public Quaternion BindHand;
            [NonSerialized] public float L1, L2;
            [NonSerialized] public Quaternion UpperBasis, ForeBasis;
            [NonSerialized] public Vector3 ForeAxisLocal;
            [NonSerialized] public float BindBend, BindPlaneOff;
            [NonSerialized] public Quaternion FrameOffset;
            [NonSerialized] public Vector3 PalmLocal, PinchLocal, IndexKnuckle, LittleKnuckle;
            [NonSerialized] public float ThumbSide;
            [NonSerialized] public Transform[] Fingers;
            [NonSerialized] public Quaternion[] FingerBind, FingerNow;

            // Requested goal. Anchor null means camera space.
            [NonSerialized] public bool Overridden;
            [NonSerialized] public Transform Anchor;
            [NonSerialized] public Vector3 GoalPos;
            [NonSerialized] public Quaternion GoalRot = Quaternion.identity;
            [NonSerialized] public HandTool Tool;
            [NonSerialized] public HandPose GoalPose = HandPose.Relaxed;
            [NonSerialized] public bool GoalHasPole;
            [NonSerialized] public Vector3 GoalPole;

            // Blend from wherever the hand was when the goal changed.
            [NonSerialized] public Vector3 FromPosCam, FromPole;
            [NonSerialized] public Quaternion FromRotCam = Quaternion.identity;
            [NonSerialized] public float T = 1f, Dur = 0.3f, Arc;
            // A library reach shaping the current move, and the fingers it started with.
            [NonSerialized] public ReachProfile Profile;
            [NonSerialized] public Quaternion[] FingerFrom;

            // What was actually applied last frame, in camera space.
            [NonSerialized] public Vector3 WristCam, PoleCam;
            [NonSerialized] public Quaternion RotCam = Quaternion.identity;
            [NonSerialized] public float TwistDeg, ElbowDeg, WristDeg, WristDev, WristFlex;
            // Which way the forearm ran as last solved; how far round the elbow has been swung
            // to spare the wrist (degrees); and how hard the pose asked for was on the wrist
            // before it was limited (1 = at the end of its range), now and at its worst.
            [NonSerialized] public Vector3 ForeDir;
            [NonSerialized] public float Swivel, WristLoad, WristLoadPeak;
            [NonSerialized] public Transform Clavicle;
            [NonSerialized] public Quaternion ClavicleBind;

            // Something carried in this hand.
            [NonSerialized] public Transform Held;
            [NonSerialized] public Vector3 HeldLocalPos;
            [NonSerialized] public Quaternion HeldLocalRot = Quaternion.identity;
            [NonSerialized] public Vector3 HeldWorldPos;
            [NonSerialized] public Quaternion HeldWorldRot = Quaternion.identity;
            [NonSerialized] public float HeldT = 1f, HeldDur = 0.3f, HeldArc;
            [NonSerialized] public bool HeldToWorld;
            // Shifting the grip on what is carried, without letting go.
            [NonSerialized] public Vector3 RegripFromPos;
            [NonSerialized] public Quaternion RegripFromRot = Quaternion.identity;
            [NonSerialized] public float RegripT = 1f, RegripDur = 0.2f;
        }

        public Camera Cam;
        public FirstPersonController Player;
        /// <summary>Root of the character model; its axes tell palms-down from palms-up and front from back.</summary>
        public Transform Body;
        public Transform Head;
        public Arm Left = new Arm();
        public Arm Right = new Arm();
        /// <summary>Reaches lifted from library clips, indexed by <see cref="ReachStyle"/>; baked by the scene builder.</summary>
        public ReachProfile[] Profiles;
        /// <summary>Indexed by <see cref="HandPose"/>. Baked by the scene builder.</summary>
        public PoseData[] Poses;

        [Header("Solver")]
        /// <summary>How much of the hand's roll the forearm takes (the rest stays in the wrist).</summary>
        [Range(0f, 1f)] public float ForearmTwistShare = 0.55f;
        /// <summary>Where the elbow goes by default, in camera space, for the right arm (x is mirrored for the left).</summary>
        public Vector3 DefaultPole = new Vector3(0.5f, -0.85f, -0.3f);

        /// <summary>How far a shoulder comes forward on a reach at arm's length (metres).</summary>
        public float ShoulderGive = 0.07f;

        /// <summary>
        /// How far a wrist bends, in degrees: toward the palm, backward, sideways toward the
        /// little finger and sideways toward the thumb. Inside the ranges Unity's Humanoid
        /// rig gives a hand (80 up and down, 40 in and out), with the sideways ones narrowed
        /// to what a real wrist does. In between, the limit is the ellipse through them.
        /// </summary>
        public float WristFlexMax = 70f, WristExtendMax = 60f, WristUlnarMax = 30f, WristRadialMax = 18f;

        [Header("Torch")]
        /// <summary>
        /// Which hand carries the torch. The left: the right hand is the one that reaches
        /// for things. The carry values below are written for the right side of the view and
        /// mirrored when it is the left hand's.
        /// </summary>
        public bool TorchLeft = true;
        /// <summary>Model root: origin at the grip, +Z along the beam.</summary>
        public Transform Torch;
        /// <summary>Where the torch's grip point is carried, in camera space, and where it points.</summary>
        public Vector3 CarryPos = new Vector3(0.17f, -0.285f, 0.48f);
        public Vector2 CarryAim = new Vector2(-3f, -3.2f);
        /// <summary>Which way the right elbow goes while carrying the torch (camera space).</summary>
        public Vector3 CarryPole = new Vector3(0.8f, -0.6f, -0.2f);
        /// <summary>
        /// The torch is held the way a remote control is: its barrel runs under the base of the
        /// index finger and back across the palm to the heel of the hand, the fingers come up
        /// round it from below and the thumb lies on top by the switch. This is how far the
        /// barrel leans from the knuckle line toward the fingers.
        /// </summary>
        public float GripLean = 58f;
        /// <summary>Where the switch side of the barrel faces: 0 = out of the back of the hand, 90 = toward the thumb.</summary>
        public float GripTop = 110f;
        /// <summary>Radius of the barrel where it is held.</summary>
        public float TorchRadius = 0.027f;
        /// <summary>Nudge of the barrel in the hand frame (x toward the thumb, y out of the back of the hand, z along the fingers).</summary>
        public Vector3 GripOffset = Vector3.zero;
        public float SwayAmount = 0.022f;

        /// <summary>Set by the controller: the torch is switched on and held up.</summary>
        [NonSerialized] public bool TorchUp;

        private bool _torchWasUp;
        private float _torchShown;
        private MeshRenderer[] _torchLooks;
        private Quaternion _prevCamRot;
        private Vector2 _sway;
        private float _noise;

        public float ReachLength => Left.Ready ? Left.L1 + Left.L2 : 0.55f;

        private Arm Get(bool left) => left ? Left : Right;

        private void Awake()
        {
            Setup();
            SnapToRest(Left, true);
            SnapToRest(Right, false);
        }

        private void Setup()
        {
            if (Cam == null) Cam = GetComponentInParent<Camera>();
            if (Player == null) Player = GetComponentInParent<FirstPersonController>();
            // The camera sits where the head would be.
            if (Head != null) Head.localScale = Vector3.one * 0.0001f;
            Left.IsLeft = true;
            Right.IsLeft = false;
            Init(Left);
            Init(Right);
            if (Cam != null) _prevCamRot = Cam.transform.rotation;
        }

        /// <summary>
        /// The hand frame of a hand as it stands: forward along the fingers, up out of the back
        /// of the hand. Worked out from where the knuckles are, so it does not depend on how
        /// the rig's bones happen to be oriented.
        /// </summary>
        public static Quaternion HandFrameOf(Transform hand, Transform index0, Transform middle0, Transform little0, Vector3 bodyUp, out Vector3 thumbSide)
        {
            Vector3 f = (middle0.position - hand.position).normalized;
            thumbSide = index0.position - little0.position;
            thumbSide = (thumbSide - f * Vector3.Dot(thumbSide, f)).normalized;
            Vector3 back = Vector3.Cross(f, thumbSide).normalized;
            if (Vector3.Dot(back, bodyUp) < 0f) back = -back;
            return Quaternion.LookRotation(f, back);
        }

        private void Init(Arm a)
        {
            a.Ready = false;
            if (a.Upper == null || a.Fore == null || a.Hand == null || a.Middle[0] == null || a.Index[0] == null || a.Little[0] == null) return;
            a.BindHand = a.Hand.localRotation;
            // The collar bone, if the rig has one: it lets the shoulder come forward on a long reach.
            Transform up1 = a.Upper.parent;
            a.Clavicle = up1 != null && (up1.name.Contains("Clavicle") || up1.name.Contains("Shoulder") || up1.name.Contains("Collar")) ? up1 : null;
            if (a.Clavicle != null) a.ClavicleBind = a.Clavicle.localRotation;
            a.L1 = Vector3.Distance(a.Upper.position, a.Fore.position);
            a.L2 = Vector3.Distance(a.Fore.position, a.Hand.position);

            // The elbow's own hinge. If the model stands with its elbows a little bent, that
            // bend shows the plane; a dead straight arm bends forward, elbow tip to the back.
            Vector3 u0 = (a.Fore.position - a.Upper.position).normalized;
            Vector3 f0 = (a.Hand.position - a.Fore.position).normalized;
            Vector3 dir0 = (a.Hand.position - a.Upper.position).normalized;
            Vector3 backward = Body != null ? -Body.forward : -transform.forward;
            Vector3 assumed = Vector3.Cross(Vector3.ProjectOnPlane(backward, dir0).normalized, dir0).normalized;
            Vector3 measured = Vector3.Cross(u0, f0);
            a.BindBend = Vector3.Angle(u0, f0);
            a.BindPlaneOff = measured.sqrMagnitude > 1e-10f ? Vector3.Angle(measured, assumed) : 0f;
            Vector3 n0 = a.BindBend > 4f && a.BindPlaneOff < 60f ? measured.normalized : assumed;
            a.UpperBasis = Quaternion.Inverse(a.Upper.rotation) * Quaternion.LookRotation(u0, n0);
            a.ForeBasis = Quaternion.Inverse(a.Fore.rotation) * Quaternion.LookRotation(f0, n0);
            a.ForeAxisLocal = a.Fore.InverseTransformDirection(f0).normalized;

            Vector3 up = Body != null ? Body.up : Vector3.up;
            Quaternion frame = HandFrameOf(a.Hand, a.Index[0], a.Middle[0], a.Little[0], up, out Vector3 thumbSide);
            Vector3 f = frame * Vector3.forward, back = frame * Vector3.up;
            a.FrameOffset = Quaternion.Inverse(a.Hand.rotation) * frame;
            a.ThumbSide = Vector3.Dot(thumbSide, frame * Vector3.right) >= 0f ? 1f : -1f;

            Quaternion inv = Quaternion.Inverse(frame);
            Vector3 palm = a.Hand.position + (a.Middle[0].position - a.Hand.position) * 0.72f - back * 0.03f;
            a.PalmLocal = inv * (palm - a.Hand.position);
            Vector3 pinch = a.Index[0].position + f * 0.03f + thumbSide * 0.016f - back * 0.012f;
            a.PinchLocal = inv * (pinch - a.Hand.position);
            a.IndexKnuckle = inv * (a.Index[0].position - a.Hand.position);
            a.LittleKnuckle = inv * (a.Little[0].position - a.Hand.position);

            var chains = new[] { a.Thumb, a.Index, a.Middle, a.Ring, a.Little };
            a.Fingers = new Transform[15];
            a.FingerBind = new Quaternion[15];
            a.FingerNow = new Quaternion[15];
            for (int i = 0; i < 5; i++)
                for (int j = 0; j < 3; j++)
                {
                    Transform t = chains[i] != null && chains[i].Length > j ? chains[i][j] : null;
                    a.Fingers[i * 3 + j] = t;
                    a.FingerBind[i * 3 + j] = t != null ? t.localRotation : Quaternion.identity;
                }
            Quaternion[] start = PoseRotations(a, HandPose.Relaxed);
            for (int i = 0; i < 15; i++) a.FingerNow[i] = start[i];
            a.Ready = true;
        }

        private Quaternion[] PoseRotations(Arm a, HandPose pose)
        {
            int i = (int)pose;
            if (Poses == null || i >= Poses.Length || Poses[i] == null) return a.FingerBind;
            Quaternion[] r = a.IsLeft ? Poses[i].Left : Poses[i].Right;
            return r != null && r.Length == 15 ? r : a.FingerBind;
        }

        private Vector3 ToolLocal(Arm a, HandTool tool)
        {
            switch (tool)
            {
                case HandTool.Palm: return a.PalmLocal;
                case HandTool.Pinch: return PoseTool(a, HandPose.Pinch);
                case HandTool.Paper: return PoseTool(a, HandPose.Paper);
                default: return Vector3.zero;
            }
        }

        private Vector3 PoseTool(Arm a, HandPose pose)
        {
            int i = (int)pose;
            if (Poses == null || i >= Poses.Length || Poses[i] == null || !Poses[i].HasTool) return a.PinchLocal;
            return a.IsLeft ? Poses[i].LeftTool : Poses[i].RightTool;
        }

        // ------------------------------------------------------------------ requests

        /// <summary>
        /// Move a hand so that <paramref name="tool"/> lands on a point given in the anchor's
        /// local space (camera space when the anchor is null), with the hand frame turned to
        /// <paramref name="localRot"/> and the fingers in <paramref name="pose"/>. The hand
        /// keeps following the anchor afterwards. <paramref name="poleCam"/> says which way
        /// the elbow should go, in camera space; leave it out for down and out to the side.
        /// </summary>
        public void Reach(bool left, Transform anchor, Vector3 localPos, Quaternion localRot, HandTool tool, HandPose pose, float time, float arc = 0f, Vector3? poleCam = null)
        {
            var a = Get(left);
            StartBlend(a, time, arc);
            a.Overridden = true;
            a.Anchor = anchor;
            a.GoalPos = localPos;
            a.GoalRot = localRot;
            a.Tool = tool;
            a.GoalPose = pose;
            a.GoalHasPole = poleCam.HasValue;
            a.GoalPole = poleCam ?? Vector3.zero;
        }

        /// <summary>Same, with the target pose given in world space but tracked relative to the anchor.</summary>
        public void ReachWorld(bool left, Transform anchor, Vector3 worldPos, Quaternion worldRot, HandTool tool, HandPose pose, float time, float arc = 0f, Vector3? poleCam = null)
        {
            if (anchor == null) { anchor = Cam.transform; }
            Reach(left, anchor, anchor.InverseTransformPoint(worldPos), Quaternion.Inverse(anchor.rotation) * worldRot, tool, pose, time, arc, poleCam);
        }

        /// <summary>
        /// Shape the move just asked for like a library reach instead of a plain ease. Call
        /// right after <see cref="Reach"/>; it lasts until the next move.
        /// </summary>
        public void Style(bool left, ReachStyle style)
        {
            var a = Get(left);
            int i = (int)style;
            a.Profile = style != ReachStyle.Plain && Profiles != null && i < Profiles.Length && Profiles[i] != null && Profiles[i].Valid ? Profiles[i] : null;
            if (a.Profile == null || a.FingerNow == null) return;
            if (a.FingerFrom == null) a.FingerFrom = new Quaternion[15];
            Array.Copy(a.FingerNow, a.FingerFrom, 15);
        }

        /// <summary>How long the library takes over a reach of this style; <paramref name="fallback"/> when there is none.</summary>
        public float StyleSeconds(ReachStyle style, float fallback)
        {
            int i = (int)style;
            return Profiles != null && i < Profiles.Length && Profiles[i] != null && Profiles[i].Valid ? Profiles[i].Seconds : fallback;
        }

        /// <summary>Change what the fingers are doing without moving the hand.</summary>
        public void SetPose(bool left, HandPose pose)
        {
            Get(left).GoalPose = pose;
        }

        /// <summary>Let the hand go back to what it does by default (hang down, or carry the torch).</summary>
        public void Release(bool left, float time = 0.3f)
        {
            var a = Get(left);
            if (!a.Overridden) return;
            StartBlend(a, time, 0f);
            a.Overridden = false;
        }

        /// <summary>Is this hand holding on to, or on its way to, something on that object?</summary>
        public bool On(bool left, Transform anchor) => Get(left).Overridden && Get(left).Anchor == anchor;

        public bool Settled(bool left) => Get(left).T >= 1f;

        /// <summary>World position of a tool point as posed last frame.</summary>
        public Vector3 ToolWorld(bool left, HandTool tool)
        {
            var a = Get(left);
            Transform c = Cam.transform;
            return c.TransformPoint(a.WristCam) + c.rotation * a.RotCam * ToolLocal(a, tool);
        }

        public Vector3 Shoulder(bool left)
        {
            var a = Get(left);
            return a.Upper != null ? a.Upper.position : Cam.transform.position;
        }

        /// <summary>How far a tool point can get from the shoulder.</summary>
        public float ToolReach(bool left, HandTool tool)
        {
            var a = Get(left);
            return (a.L1 + a.L2) * 0.97f + ToolLocal(a, tool).magnitude * 0.8f;
        }

        public float ThumbSide(bool left) => Get(left).ThumbSide;
        public Vector3 ToolLocal(bool left, HandTool tool) => ToolLocal(Get(left), tool);
        /// <summary>Roll of the hand against the forearm, and how far the elbow is bent, as last solved (degrees).</summary>
        public float TwistDeg(bool left) => Get(left).TwistDeg;
        public float ElbowDeg(bool left) => Get(left).ElbowDeg;
        /// <summary>How far the hand is bent away from the line of the forearm, as last solved (degrees).</summary>
        public float WristDeg(bool left) => Get(left).WristDeg;
        /// <summary>Sideways wrist bend as last solved: positive toward the little finger (comfortable to about 25), negative toward the thumb (about 12).</summary>
        public float WristDev(bool left) => Get(left).WristDev;
        /// <summary>
        /// The hardest the wrist has been asked to bend since <see cref="ResetWristPeak"/>, as a
        /// share of its range in that direction; above 1 the hand was turned back into range.
        /// </summary>
        public float WristLoadPeak(bool left) => Get(left).WristLoadPeak;
        public float ElbowSwivel(bool left) => Get(left).Swivel;
        public void ResetWristPeak() { Left.WristLoadPeak = 0f; Right.WristLoadPeak = 0f; }
        /// <summary>Forward wrist bend as last solved: positive toward the palm, negative backward.</summary>
        public float WristFlex(bool left) => Get(left).WristFlex;

        /// <summary>
        /// Carry an object in the hand. It travels from where it is now to the pose given in
        /// the hand frame (relative to the wrist) over <paramref name="blend"/> seconds.
        /// </summary>
        public void Hold(bool left, Transform item, Vector3 handLocalPos, Quaternion handLocalRot, float blend, float arc = 0f)
        {
            var a = Get(left);
            a.Held = item;
            a.HeldLocalPos = handLocalPos;
            a.HeldLocalRot = handLocalRot;
            a.HeldWorldPos = item.position;
            a.HeldWorldRot = item.rotation;
            a.HeldT = 0f;
            a.HeldDur = Mathf.Max(0.01f, blend);
            a.HeldArc = arc;
            a.HeldToWorld = false;
            a.RegripT = 1f;
        }

        /// <summary>
        /// Change how the carried object sits in the hand, smoothly and in the hand's own
        /// space. Timed against a turn of the wrist it lets the object stay still in the
        /// world while the hand moves round it: a sheet stays flat on the table while the
        /// fingers under its corner level out.
        /// </summary>
        public void Regrip(bool left, Vector3 handLocalPos, Quaternion handLocalRot, float blend)
        {
            var a = Get(left);
            if (a.Held == null) return;
            HeldLocal(a, 0f, out a.RegripFromPos, out a.RegripFromRot);
            a.HeldLocalPos = handLocalPos;
            a.HeldLocalRot = handLocalRot;
            a.RegripT = 0f;
            a.RegripDur = Mathf.Max(0.01f, blend);
        }

        private static void HeldLocal(Arm a, float dt, out Vector3 pos, out Quaternion rot)
        {
            if (a.RegripT >= 1f) { pos = a.HeldLocalPos; rot = a.HeldLocalRot; return; }
            a.RegripT = Mathf.Min(1f, a.RegripT + dt / a.RegripDur);
            float k = a.RegripT * a.RegripT * (3f - 2f * a.RegripT);
            pos = Vector3.Lerp(a.RegripFromPos, a.HeldLocalPos, k);
            rot = Quaternion.Slerp(a.RegripFromRot, a.HeldLocalRot, k);
        }

        /// <summary>Put the carried object down at a world pose; it is let go when it gets there.</summary>
        public void PutDown(bool left, Vector3 worldPos, Quaternion worldRot, float blend, float arc = 0f)
        {
            var a = Get(left);
            if (a.Held == null) return;
            a.HeldWorldPos = worldPos;
            a.HeldWorldRot = worldRot;
            a.HeldT = 0f;
            a.HeldDur = Mathf.Max(0.01f, blend);
            a.HeldArc = arc;
            a.HeldToWorld = true;
        }

        /// <summary>Stop carrying, leaving the object wherever it is.</summary>
        public Transform Drop(bool left)
        {
            var a = Get(left);
            var item = a.Held;
            a.Held = null;
            return item;
        }

        public Transform HeldItem(bool left) => Get(left).Held;

        /// <summary>Everything back to the default pose at once (teleport, scene reset).</summary>
        public void ResetAll()
        {
            Left.Held = null;
            Right.Held = null;
            Left.Overridden = false;
            Right.Overridden = false;
            Left.T = 1f;
            Right.T = 1f;
        }

        private void StartBlend(Arm a, float time, float arc)
        {
            a.FromPosCam = a.WristCam;
            a.FromRotCam = a.RotCam;
            a.FromPole = a.PoleCam;
            a.T = 0f;
            a.Dur = Mathf.Max(0.01f, time);
            a.Arc = arc;
            a.Profile = null;
        }

        // ------------------------------------------------------------------ default poses

        private Vector3 PoleFor(bool left) => new Vector3(left ? -DefaultPole.x : DefaultPole.x, DefaultPole.y, DefaultPole.z);

        private void RestPose(bool left, out Vector3 posCam, out Quaternion rotCam)
        {
            float s = left ? -1f : 1f;
            posCam = new Vector3(0.27f * s, -0.66f, 0.03f);
            rotCam = HandFrames.Frame(new Vector3(0f, -0.9f, 0.4f), new Vector3(s, 0f, 0.25f));
        }

        private void SnapToRest(Arm a, bool left)
        {
            RestPose(left, out a.WristCam, out a.RotCam);
            a.PoleCam = PoleFor(left);
            a.FromPosCam = a.WristCam;
            a.FromRotCam = a.RotCam;
            a.FromPole = a.PoleCam;
            a.T = 1f;
        }

        /// <summary>Torch rotation in the hand frame, and where on the hand its grip sits.</summary>
        private void TorchGrip(Arm a, out Quaternion rot, out Vector3 pos)
        {
            float lean = GripLean * Mathf.Deg2Rad, roll = GripTop * Mathf.Deg2Rad;
            float side = a.ThumbSide;
            Vector3 beam = new Vector3(side * Mathf.Cos(lean), 0f, Mathf.Sin(lean));
            Vector3 thumbward = new Vector3(side * Mathf.Sin(lean), 0f, -Mathf.Cos(lean));
            rot = Quaternion.LookRotation(beam, Vector3.up * Mathf.Cos(roll) + thumbward * Mathf.Sin(roll));
            // The barrel's centre line passes its own radius below the skin, under the first
            // bone of the index finger; the hand sits a little forward of the torch's middle.
            pos = new Vector3(a.IndexKnuckle.x, a.IndexKnuckle.y - 0.011f - TorchRadius, a.IndexKnuckle.z + 0.018f) - beam * 0.02f
                  + new Vector3(GripOffset.x * side, GripOffset.y, GripOffset.z);
        }

        /// <summary>The held torch's barrel in a hand's own frame: a point on its centre line, its direction, its radius.</summary>
        public void TorchBarrel(bool left, out Vector3 pos, out Vector3 axis, out float radius)
        {
            TorchGrip(Get(left), out Quaternion rot, out pos);
            axis = rot * Vector3.forward;
            radius = TorchRadius;
        }

        /// <summary>Edit mode: measure the arms as they stand (bind pose) without posing anything.</summary>
        public void EditorMeasure()
        {
            Left.IsLeft = true;
            Right.IsLeft = false;
            Init(Left);
            Init(Right);
        }

        private void TorchCarry(Arm a, Vector3 posCam, Quaternion aim, out Vector3 wristCam, out Quaternion rotCam)
        {
            TorchGrip(a, out Quaternion grip, out Vector3 gripPos);
            rotCam = aim * Quaternion.Inverse(grip);
            wristCam = posCam - rotCam * gripPos;
        }

        private void GoalFor(Arm a, bool left, out Vector3 wristWorld, out Quaternion rotWorld, out HandPose pose, out Vector3 poleCam)
        {
            Transform c = Cam.transform;
            poleCam = PoleFor(left);
            if (a.Overridden)
            {
                Transform anchor = a.Anchor != null ? a.Anchor : c;
                rotWorld = anchor.rotation * a.GoalRot;
                wristWorld = anchor.TransformPoint(a.GoalPos) - rotWorld * ToolLocal(a, a.Tool);
                pose = a.GoalPose;
                if (a.GoalHasPole) poleCam = a.GoalPole;
                return;
            }

            if (left == TorchLeft && TorchUp && Torch != null)
            {
                // Held low on its own side, pointing where the player looks but a beat behind.
                float m = TorchLeft ? -1f : 1f;
                float phase = Player != null ? Player.StridePhase * Mathf.PI * 2f : 0f;
                float w = Player != null ? Player.BobWeight : 0f;
                Vector3 pos = new Vector3(CarryPos.x * m, CarryPos.y, CarryPos.z) + new Vector3(Mathf.Sin(phase * 0.5f) * 0.006f, -Mathf.Cos(phase) * 0.008f, 0f) * w;
                float n1 = Mathf.PerlinNoise(_noise * 0.31f, 0.3f) - 0.5f, n2 = Mathf.PerlinNoise(0.7f, _noise * 0.27f) - 0.5f;
                Quaternion aim = Quaternion.Euler(CarryAim.x + _sway.x + n1 * 1.2f, CarryAim.y * m + _sway.y + n2 * 1.2f, 0f);
                TorchCarry(a, pos, aim, out Vector3 wristCam, out Quaternion rotCam);
                rotWorld = c.rotation * rotCam;
                wristWorld = c.TransformPoint(wristCam);
                pose = HandPose.Grip;
                poleCam = new Vector3(CarryPole.x * m, CarryPole.y, CarryPole.z);
                return;
            }

            RestPose(left, out Vector3 restPos, out Quaternion restRot);
            rotWorld = c.rotation * restRot;
            wristWorld = c.TransformPoint(restPos);
            pose = HandPose.Relaxed;
        }

        // ------------------------------------------------------------------ solve

        private void LateUpdate()
        {
            if (Cam == null) return;
            float dt = Time.deltaTime;
            Transform c = Cam.transform;

            // How fast the view is turning: the torch trails behind it.
            if (dt > 1e-5f)
            {
                Vector3 e = (Quaternion.Inverse(_prevCamRot) * c.rotation).eulerAngles;
                float dx = Mathf.DeltaAngle(0f, e.x) / dt, dy = Mathf.DeltaAngle(0f, e.y) / dt;
                Vector2 want = new Vector2(Mathf.Clamp(-dx * SwayAmount, -4f, 4f), Mathf.Clamp(-dy * SwayAmount, -5.5f, 5.5f));
                _sway = Vector2.Lerp(_sway, want, dt * 8f);
                _noise += dt;
            }
            _prevCamRot = c.rotation;

            // Put away, it is put away: the hand that carried it may have something else to do.
            if (_torchLooks == null && Torch != null) _torchLooks = Torch.GetComponentsInChildren<MeshRenderer>(true);
            _torchShown = TorchUp ? 0.4f : _torchShown - dt;
            if (_torchLooks != null)
                foreach (var r in _torchLooks) r.enabled = _torchShown > 0f;

            if (TorchUp != _torchWasUp)
            {
                _torchWasUp = TorchUp;
                if (!Get(TorchLeft).Overridden) StartBlend(Get(TorchLeft), 0.32f, 0f);
            }

            Pose(Left, true, dt);
            Pose(Right, false, dt);
            PlaceTorch();
        }

        private void PlaceTorch()
        {
            Arm hand = Get(TorchLeft);
            if (Torch == null || !hand.Ready) return;
            Transform c = Cam.transform;
            TorchGrip(hand, out Quaternion grip, out Vector3 gripPos);
            Quaternion rot = c.rotation * hand.RotCam;
            Torch.SetPositionAndRotation(c.TransformPoint(hand.WristCam) + rot * gripPos, rot * grip);
        }

        private void Pose(Arm a, bool left, float dt)
        {
            if (!a.Ready) return;
            Transform c = Cam.transform;
            GoalFor(a, left, out Vector3 goalWrist, out Quaternion goalRot, out HandPose pose, out Vector3 goalPole);

            a.T = Mathf.Min(1f, a.T + dt / a.Dur);
            float k = a.T * a.T * (3f - 2f * a.T);
            Vector3 from = c.TransformPoint(a.FromPosCam);
            Vector3 wrist = Vector3.Lerp(from, goalWrist, k) + c.up * (a.Arc * Mathf.Sin(k * Mathf.PI));
            Quaternion rot = Quaternion.Slerp(c.rotation * a.FromRotCam, goalRot, k);
            ReachProfile shape = a.T < 1f ? a.Profile : null;
            float chord = (goalWrist - from).magnitude;
            if (shape != null && chord > 0.01f)
            {
                // The library reach, laid along the line from where the hand was to where it
                // is going: time runs evenly, the clip itself carries the easing.
                Vector3 dir = (goalWrist - from) / chord;
                Vector3 upAxis = Vector3.ProjectOnPlane(Vector3.up, dir);
                if (upAxis.sqrMagnitude < 0.01f) upAxis = Vector3.ProjectOnPlane(-c.forward, dir);
                upAxis.Normalize();
                Vector3 outAxis = Vector3.Cross(upAxis, dir) * (left ? -1f : 1f);
                wrist = from + dir * (ReachProfile.At(shape.Along, a.T) * chord)
                        + (upAxis * ReachProfile.At(shape.Up, a.T) + outAxis * ReachProfile.At(shape.Out, a.T)) * chord;
                rot = Quaternion.Slerp(c.rotation * a.FromRotCam, goalRot, ReachProfile.At(shape.Turn, a.T));
                k = Mathf.Clamp01(ReachProfile.At(shape.Along, a.T));
            }
            Vector3 pole = Vector3.Slerp(a.FromPole.sqrMagnitude > 1e-6f ? a.FromPole : goalPole, goalPole, k);

            // Whatever the hand is holding or reaching with stays where it is while the wrist
            // is brought back into range.
            Vector3 pivot = Vector3.zero;
            if (a.Overridden) pivot = ToolLocal(a, a.Tool);
            else if (left == TorchLeft && TorchUp && Torch != null) TorchGrip(a, out _, out pivot);
            SolveNatural(a, left, ref wrist, ref rot, pole, pivot, a.Overridden && !a.GoalHasPole, dt);
            a.WristCam = c.InverseTransformPoint(wrist);
            a.RotCam = Quaternion.Inverse(c.rotation) * rot;
            a.PoleCam = pole;

            // Fingers ease toward the pose; a hand never snaps shut.
            Quaternion[] target = PoseRotations(a, pose), open = PoseRotations(a, HandPose.Open);
            float ease = 1f - Mathf.Exp(-dt * 14f);
            for (int i = 0; i < 15; i++)
            {
                if (a.Fingers[i] == null) continue;
                // On a library reach the fingers open and close when the clip's do.
                if (shape != null && shape.Open != null && shape.Open.Length > 1 && a.FingerFrom != null)
                {
                    float lead = Mathf.Clamp01(a.T / 0.3f);
                    Quaternion onTheWay = Quaternion.Slerp(target[i], open[i], ReachProfile.At(shape.Open, a.T));
                    a.FingerNow[i] = Quaternion.Slerp(a.FingerFrom[i], onTheWay, lead * lead * (3f - 2f * lead));
                }
                else
                    a.FingerNow[i] = Quaternion.Slerp(a.FingerNow[i], target[i], ease);
                a.Fingers[i].localRotation = a.FingerNow[i];
            }

            if (a.Held != null)
            {
                a.HeldT = Mathf.Min(1f, a.HeldT + dt / a.HeldDur);
                float h = a.HeldT * a.HeldT * (3f - 2f * a.HeldT);
                HeldLocal(a, dt, out Vector3 heldPos, out Quaternion heldRot);
                Vector3 inHandPos = wrist + rot * heldPos;
                Quaternion inHandRot = rot * heldRot;
                Vector3 lift = Vector3.up * (a.HeldArc * Mathf.Sin(h * Mathf.PI));
                if (a.HeldToWorld)
                {
                    a.Held.SetPositionAndRotation(Vector3.Lerp(inHandPos, a.HeldWorldPos, h) + lift, Quaternion.Slerp(inHandRot, a.HeldWorldRot, h));
                    if (a.HeldT >= 1f) a.Held = null;
                }
                else
                {
                    a.Held.SetPositionAndRotation(Vector3.Lerp(a.HeldWorldPos, inHandPos, h) + lift, Quaternion.Slerp(a.HeldWorldRot, inHandRot, h));
                }
            }
        }

        /// <summary>
        /// Limb IK on a bend plane. The elbow goes on the circle of possible positions, on the
        /// side the pole asks for. Shoulder, elbow and wrist then define a plane; the upper
        /// arm and the forearm are turned so that the hinge they had in the bind pose is the
        /// normal of that plane, which keeps the elbow folding the way it was skinned to.
        /// Last, the hand takes its orientation and the forearm takes a share of its roll.
        /// </summary>
        private void Solve(Arm a, ref Vector3 wrist, Quaternion handFrame, Vector3 poleCam)
        {
            Transform c = Cam.transform;
            if (a.Clavicle != null)
            {
                // A real shoulder is not a fixed point: reaching for something at arm's
                // length brings it forward a few centimetres before the elbow locks straight.
                a.Clavicle.localRotation = a.ClavicleBind;
                Vector3 s0 = a.Upper.position, root = a.Clavicle.position;
                Vector3 far = wrist - s0;
                float over = far.magnitude - (a.L1 + a.L2) * 0.9f;
                if (over > 0f)
                {
                    Vector3 moved = s0 + far.normalized * Mathf.Min(over, ShoulderGive);
                    a.Clavicle.rotation = Quaternion.FromToRotation(s0 - root, moved - root) * a.Clavicle.rotation;
                }
            }
            Vector3 shoulder = a.Upper.position;
            Vector3 to = wrist - shoulder;
            float max = (a.L1 + a.L2) * 0.985f;
            float d = Mathf.Clamp(to.magnitude, Mathf.Abs(a.L1 - a.L2) + 0.04f, max);
            Vector3 dir = to.sqrMagnitude > 1e-8f ? to.normalized : c.forward;
            wrist = shoulder + dir * d;

            float proj = (a.L1 * a.L1 + d * d - a.L2 * a.L2) / (2f * d);
            float h = Mathf.Sqrt(Mathf.Max(0f, a.L1 * a.L1 - proj * proj));
            Vector3 pole = Vector3.ProjectOnPlane(c.TransformDirection(poleCam), dir);
            pole = pole.sqrMagnitude > 1e-6f ? pole.normalized : Vector3.ProjectOnPlane(-c.up, dir).normalized;
            Vector3 elbow = shoulder + dir * proj + pole * h;
            Vector3 normal = Vector3.Cross(pole, dir).normalized;

            Vector3 u = (elbow - shoulder).normalized, f = (wrist - elbow).normalized;
            a.ForeDir = f;
            a.Upper.rotation = Quaternion.LookRotation(u, normal) * Quaternion.Inverse(a.UpperBasis);
            a.Fore.rotation = Quaternion.LookRotation(f, normal) * Quaternion.Inverse(a.ForeBasis);
            a.ElbowDeg = Vector3.Angle(u, f);

            Quaternion want = handFrame * Quaternion.Inverse(a.FrameOffset);
            Quaternion rel = Quaternion.Inverse(a.Fore.rotation) * want * Quaternion.Inverse(a.BindHand);
            float twist = 2f * Mathf.Atan2(Vector3.Dot(new Vector3(rel.x, rel.y, rel.z), a.ForeAxisLocal), rel.w) * Mathf.Rad2Deg;
            twist = Mathf.DeltaAngle(0f, twist);
            a.TwistDeg = twist;
            a.WristDeg = Vector3.Angle(handFrame * Vector3.forward, f);
            // The same bend split the way a wrist has it: sideways toward the little finger
            // (positive) or the thumb, and forward toward the palm (positive) or back.
            Vector3 fl = Quaternion.Inverse(handFrame) * f;
            a.WristDev = Mathf.Atan2(fl.x * a.ThumbSide, fl.z) * Mathf.Rad2Deg;
            a.WristFlex = Mathf.Atan2(fl.y, fl.z) * Mathf.Rad2Deg;
            a.Fore.rotation = a.Fore.rotation * Quaternion.AngleAxis(twist * ForearmTwistShare, a.ForeAxisLocal);
            a.Hand.rotation = want;
        }

        /// <summary>
        /// The wrist as a joint with a range. The bend between forearm and hand is read in
        /// the hand's own frame (sideways and forward); past the last fifth of its range in
        /// that direction it is eased to a stop, and the hand frame that results is handed
        /// back. <paramref name="load"/> is how far through its range the pose asked for was.
        /// </summary>
        private Quaternion LimitWrist(Arm a, Quaternion handFrame, Vector3 foreDir, out float load)
        {
            Vector3 fl = Quaternion.Inverse(handFrame) * foreDir;
            // x: toward the little finger (+) or the thumb (-). y: toward the palm (+) or backward (-).
            float x = fl.x * a.ThumbSide, y = fl.y;
            float off = Mathf.Sqrt(x * x + y * y);
            load = 0f;
            if (off < 1e-4f) return handFrame;
            float swing = Mathf.Atan2(off, fl.z) * Mathf.Rad2Deg;
            x /= off;
            y /= off;
            float lx = x >= 0f ? WristUlnarMax : WristRadialMax, ly = y >= 0f ? WristFlexMax : WristExtendMax;
            float allowed = 1f / Mathf.Sqrt(x * x / (lx * lx) + y * y / (ly * ly));
            load = swing / allowed;
            const float knee = 0.8f;
            if (load <= knee) return handFrame;
            float eased = knee + (1f - knee) * (1f - Mathf.Exp(-(load - knee) / (1f - knee)));
            float to = eased * allowed * Mathf.Deg2Rad;
            var want = new Vector3(Mathf.Sin(to) * x * a.ThumbSide, Mathf.Sin(to) * y, Mathf.Cos(to));
            return Quaternion.FromToRotation(handFrame * want, foreDir) * handFrame;
        }

        /// <summary>
        /// Where on its circle the elbow should sit so the wrist has the least to do: the
        /// swivel angle of analytic arm IK. Tried every few degrees either side of where the
        /// pole puts it; going far from there costs a little, an elbow above the shoulder
        /// or tucked in across the chest costs a lot. Degrees about the shoulder-wrist line.
        /// </summary>
        private float BestSwivel(Arm a, bool left, Vector3 wrist, Quaternion handFrame, Vector3 poleCam)
        {
            Transform c = Cam.transform;
            Vector3 shoulder = a.Upper.position;
            Vector3 to = wrist - shoulder;
            if (to.sqrMagnitude < 1e-6f) return 0f;
            float d = Mathf.Clamp(to.magnitude, Mathf.Abs(a.L1 - a.L2) + 0.04f, (a.L1 + a.L2) * 0.985f);
            Vector3 dir = to.normalized;
            float proj = (a.L1 * a.L1 + d * d - a.L2 * a.L2) / (2f * d);
            float h = Mathf.Sqrt(Mathf.Max(0f, a.L1 * a.L1 - proj * proj));
            // An arm that is all but straight has no elbow to place.
            if (h < 0.03f) return 0f;
            Vector3 pole0 = Vector3.ProjectOnPlane(c.TransformDirection(poleCam), dir);
            if (pole0.sqrMagnitude < 1e-6f) return 0f;
            pole0.Normalize();
            Vector3 outward = c.right * (left ? -1f : 1f);
            float sign = Vector3.Dot(Vector3.Cross(dir, pole0), outward) >= 0f ? 1f : -1f;
            Vector3 end = shoulder + dir * d;
            float best = 0f, bestCost = float.MaxValue;
            for (float ang = -32f; ang <= 80.01f; ang += 8f)
            {
                Vector3 pole = Quaternion.AngleAxis(ang * sign, dir) * pole0;
                Vector3 elbow = shoulder + dir * proj + pole * h;
                LimitWrist(a, handFrame, (end - elbow).normalized, out float load);
                float cost = load * load + 0.25f * (ang / 60f) * (ang / 60f);
                float high = elbow.y - shoulder.y;
                if (high > 0f) cost += high * high / (0.08f * 0.08f);
                float across = -Vector3.Dot(elbow - shoulder, outward) - 0.04f;
                if (across > 0f) cost += across * across / (0.06f * 0.06f);
                if (cost < bestCost) { bestCost = cost; best = ang; }
            }
            return best * sign;
        }

        /// <summary>
        /// <see cref="Solve"/>, then the two things a real arm does that a bare limb solver
        /// does not: the elbow swings round to the side that is easiest on the wrist (only
        /// when nobody said where the elbow should go), and a wrist that would still be bent
        /// past its range is turned back into it about the point the hand is working with,
        /// so that point stays put.
        /// </summary>
        private void SolveNatural(Arm a, bool left, ref Vector3 wrist, ref Quaternion rot, Vector3 poleCam, Vector3 pivotLocal, bool freeElbow, float dt)
        {
            Transform c = Cam.transform;
            float want = freeElbow ? BestSwivel(a, left, wrist, rot, poleCam) : 0f;
            a.Swivel = dt > 0f ? Mathf.Lerp(a.Swivel, want, 1f - Mathf.Exp(-dt * 9f)) : want;
            if (Mathf.Abs(a.Swivel) > 0.05f)
            {
                Vector3 dir = wrist - a.Upper.position;
                if (dir.sqrMagnitude > 1e-6f)
                    poleCam = c.InverseTransformDirection(Quaternion.AngleAxis(a.Swivel, dir.normalized) * c.TransformDirection(poleCam));
            }

            Vector3 pivot = wrist + rot * pivotLocal;
            Solve(a, ref wrist, rot, poleCam);
            for (int i = 0; i < 3; i++)
            {
                Quaternion limited = LimitWrist(a, rot, a.ForeDir, out float load);
                if (i == 0)
                {
                    a.WristLoad = load;
                    a.WristLoadPeak = Mathf.Max(a.WristLoadPeak, load);
                }
                if (Quaternion.Angle(limited, rot) < 0.2f) break;
                rot = limited;
                wrist = pivot - rot * pivotLocal;
                Solve(a, ref wrist, rot, poleCam);
            }
        }

        // ------------------------------------------------------------------ editor previews

        /// <summary>Edit mode: get ready to be posed by hand (the pose lab, the scene builder).</summary>
        public void EditorSetup()
        {
            Setup();
            SnapToRest(Left, true);
            SnapToRest(Right, false);
        }

        /// <summary>Edit mode: put one hand somewhere at once, fingers included.</summary>
        public void EditorPose(bool left, Vector3 toolCam, Quaternion rotCam, HandTool tool, HandPose pose, Vector3? poleCam = null)
        {
            var a = Get(left);
            if (!a.Ready) return;
            Transform c = Cam.transform;
            Quaternion rot = c.rotation * rotCam;
            Vector3 wrist = c.TransformPoint(toolCam) - rot * ToolLocal(a, tool);
            Solve(a, ref wrist, rot, poleCam ?? PoleFor(left));
            a.WristCam = c.InverseTransformPoint(wrist);
            a.RotCam = rotCam;
            Quaternion[] target = PoseRotations(a, pose);
            for (int i = 0; i < 15; i++)
            {
                a.FingerNow[i] = target[i];
                if (a.Fingers[i] != null) a.Fingers[i].localRotation = target[i];
            }
        }

        /// <summary>Edit mode: the default pose of a hand (hanging, or carrying the torch).</summary>
        public void EditorDefault(bool left, bool torchUp)
        {
            var a = Get(left);
            if (!a.Ready) return;
            if (left == TorchLeft && torchUp && Torch != null)
            {
                float m = TorchLeft ? -1f : 1f;
                TorchCarry(a, new Vector3(CarryPos.x * m, CarryPos.y, CarryPos.z), Quaternion.Euler(CarryAim.x, CarryAim.y * m, 0f), out Vector3 wristCam, out Quaternion rotCam);
                EditorPose(left, wristCam, rotCam, HandTool.Wrist, HandPose.Grip, new Vector3(CarryPole.x * m, CarryPole.y, CarryPole.z));
            }
            else
            {
                RestPose(left, out Vector3 pos, out Quaternion rot);
                EditorPose(left, pos, rot, HandTool.Wrist, HandPose.Relaxed);
            }
            PlaceTorch();
        }

        /// <summary>Edit mode: where something held at a hand-frame pose is right now.</summary>
        public void EditorHeld(bool left, Transform item, Vector3 handLocalPos, Quaternion handLocalRot)
        {
            var a = Get(left);
            Transform c = Cam.transform;
            Quaternion rot = c.rotation * a.RotCam;
            item.SetPositionAndRotation(c.TransformPoint(a.WristCam) + rot * handLocalPos, rot * handLocalRot);
        }
    }
}
