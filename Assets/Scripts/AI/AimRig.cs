using UnityEngine;

namespace CheckoutDay6
{
    /// <summary>
    /// Gun handling for a humanoid that carries a pistol in the right hand and a torch in the
    /// left. The stance, the raise and the recoil are library animation (the Animator's "Aim"
    /// and "Fire" states); this only does what an animation cannot know: it turns the upper
    /// body the last few degrees so the barrel is on the target, flips the muzzle for an
    /// instant when a shot goes off, and keeps the torch in the left palm with its light
    /// where the lens is.
    /// </summary>
    [DefaultExecutionOrder(200)]
    public class AimRig : MonoBehaviour
    {
        public Animator Anim;
        /// <summary>Child of the right hand, at the grip; +Z is the barrel, +Y the top of the gun.</summary>
        public Transform GunPivot;
        public Transform Muzzle;
        /// <summary>The torch's light. It stays under the character's root, which aims it; this moves it to the lens.</summary>
        public Light Torch;
        /// <summary>Child of the left hand, in the palm: where the torch is held.</summary>
        public Transform TorchGrip;
        public Transform TorchModel;
        /// <summary>How far ahead of the grip the lens is, along the torch.</summary>
        public float LensAhead = 0.1f;
        public float BlendSpeed = 5f;
        /// <summary>The most the upper body is turned to bring the barrel onto the target, in degrees.</summary>
        public float MaxCorrection = 32f;

        [HideInInspector] public Vector3 TargetPosition;
        /// <summary>0 = gun carried at the side, 1 = raised at the target.</summary>
        [HideInInspector] public float Weight;

        public float CurrentWeight { get; private set; }

        private static readonly int AimId = Animator.StringToHash("Aim");
        private static readonly int FireId = Animator.StringToHash("Fire");

        private static readonly int FireState = Animator.StringToHash("Fire");

        private Transform _chest;
        private Quaternion _gunRest;
        /// <summary>The turn that puts the barrel on the target, in the character's own frame.</summary>
        private Quaternion _turn = Quaternion.identity;
        private float _recoil, _recoilVel;
        private bool _ready;

        /// <summary>A shot: the arms take the library's recoil, the muzzle flips at once and settles.</summary>
        public void Kick()
        {
            _recoilVel += 30f;
            if (Anim != null) Anim.SetTrigger(FireId);
        }

        private bool Recoiling()
        {
            if (Anim == null) return false;
            if (Anim.GetCurrentAnimatorStateInfo(0).shortNameHash == FireState) return true;
            return Anim.IsInTransition(0) && Anim.GetNextAnimatorStateInfo(0).shortNameHash == FireState;
        }

        private void Awake() => Bind();

        public void Bind()
        {
            if (Anim == null) Anim = GetComponentInChildren<Animator>();
            if (Anim == null || !Anim.isHuman) return;
            _chest = Anim.GetBoneTransform(HumanBodyBones.UpperChest);
            if (_chest == null) _chest = Anim.GetBoneTransform(HumanBodyBones.Chest);
            if (_chest == null) _chest = Anim.GetBoneTransform(HumanBodyBones.Spine);
            if (GunPivot != null) _gunRest = GunPivot.localRotation;
            _ready = _chest != null;
        }

        private void LateUpdate()
        {
            if (Anim != null)
            {
                bool aim = Weight > 0.5f;
                Anim.SetBool(AimId, aim);
                // A shot asked for while the gun was coming down must not go off at the next raise.
                if (!aim) Anim.ResetTrigger(FireId);
            }
            Solve(Time.deltaTime);
        }

        /// <summary>Everything that follows the Animator in a frame. Public so the editor's pose renders use the same code.</summary>
        public void Solve(float dt)
        {
            if (!_ready) return;
            CurrentWeight = Mathf.MoveTowards(CurrentWeight, Mathf.Clamp01(Weight), dt * BlendSpeed);
            float w = Mathf.SmoothStep(0f, 1f, CurrentWeight);
            _recoilVel += (-_recoil * 260f - _recoilVel * 22f) * dt;
            _recoil += _recoilVel * dt;

            if (GunPivot != null)
            {
                GunPivot.localRotation = _gunRest;
                if (w > 0.001f)
                {
                    // Turn the chest, and with it both arms, until the barrel lies on the target.
                    // While a shot's recoil is playing the turn is held as it was: the kick is
                    // part of the pose then, and correcting it away would be undoing the shot.
                    Quaternion frame = transform.rotation;
                    if (!Recoiling())
                    {
                        Quaternion chestWas = _chest.rotation, turn = Quaternion.identity;
                        for (int i = 0; i < 3; i++)
                        {
                            Vector3 to = TargetPosition - GunPivot.position;
                            if (to.sqrMagnitude < 0.09f) break;
                            Quaternion.FromToRotation(GunPivot.forward, to).ToAngleAxis(out float angle, out Vector3 axis);
                            if (angle < 0.05f) break;
                            Quaternion step = Quaternion.AngleAxis(Mathf.Min(angle, MaxCorrection), axis);
                            _chest.rotation = step * _chest.rotation;
                            turn = step * turn;
                        }
                        _chest.rotation = chestWas;
                        Quaternion local = Quaternion.Inverse(frame) * turn * frame;
                        _turn = dt >= 0.5f ? local : Quaternion.Slerp(_turn, local, 1f - Mathf.Exp(-18f * dt));
                    }
                    Quaternion world = frame * _turn * Quaternion.Inverse(frame);
                    _chest.rotation = Quaternion.Slerp(Quaternion.identity, world, w) * _chest.rotation;
                }
                else _turn = Quaternion.identity;
                GunPivot.localRotation = _gunRest * Quaternion.Euler(-_recoil * 15f, 0f, 0f);
            }

            if (TorchGrip != null && Torch != null)
            {
                Quaternion beam = Torch.transform.rotation;
                if (TorchModel != null) TorchModel.SetPositionAndRotation(TorchGrip.position, beam);
                Torch.transform.position = TorchGrip.position + beam * Vector3.forward * LensAhead;
            }
        }
    }
}
