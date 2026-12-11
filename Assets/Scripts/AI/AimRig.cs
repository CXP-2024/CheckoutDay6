using UnityEngine;

namespace CheckoutDay6
{
    /// <summary>
    /// Raises a humanoid's right arm to point a handgun at a target, on top of whatever the
    /// Animator is playing. Works on any Humanoid rig: it straightens the arm toward its
    /// bind pose and swings the shoulder so the hand lies on the line to the target.
    /// </summary>
    [DefaultExecutionOrder(200)]
    public class AimRig : MonoBehaviour
    {
        public Animator Anim;
        /// <summary>Empty transform at the grip; +Z is the barrel, +Y the top of the gun.</summary>
        public Transform GunPivot;
        public Transform Muzzle;
        /// <summary>Grip position in the right hand's local space.</summary>
        public Vector3 GripLocal;
        public float BlendSpeed = 5f;

        [HideInInspector] public Vector3 TargetPosition;
        /// <summary>0 = arm follows the animation, 1 = arm fully raised at the target.</summary>
        [HideInInspector] public float Weight;

        public float CurrentWeight { get; private set; }

        private float _recoil, _recoilVel;

        /// <summary>The gun jumps: muzzle up, arm back, then both settle.</summary>
        public void Kick() => _recoilVel += 26f;

        private Transform _upper, _fore, _hand, _chest;
        private Quaternion _foreRest, _handRest;
        private bool _ready;

        private void Awake()
        {
            if (Anim == null) Anim = GetComponentInChildren<Animator>();
            if (Anim == null || !Anim.isHuman) return;
            _upper = Anim.GetBoneTransform(HumanBodyBones.RightUpperArm);
            _fore = Anim.GetBoneTransform(HumanBodyBones.RightLowerArm);
            _hand = Anim.GetBoneTransform(HumanBodyBones.RightHand);
            _chest = Anim.GetBoneTransform(HumanBodyBones.Chest);
            if (_upper == null || _fore == null || _hand == null) return;
            // The instance is saved in its bind pose, where the arm is straight.
            _foreRest = _fore.localRotation;
            _handRest = _hand.localRotation;
            _ready = true;
        }

        private void LateUpdate()
        {
            if (!_ready) return;
            CurrentWeight = Mathf.MoveTowards(CurrentWeight, Mathf.Clamp01(Weight), Time.deltaTime * BlendSpeed);
            float w = Mathf.SmoothStep(0f, 1f, CurrentWeight);
            _recoilVel += (-_recoil * 170f - _recoilVel * 17f) * Time.deltaTime;
            _recoil += _recoilVel * Time.deltaTime;

            if (w > 0.001f)
            {
                _fore.localRotation = Quaternion.Slerp(_fore.localRotation, _foreRest, w * 0.92f);
                _hand.localRotation = Quaternion.Slerp(_hand.localRotation, _handRest, w);

                Vector3 armDir = _hand.position - _upper.position;
                Vector3 aimDir = TargetPosition - _upper.position;
                if (armDir.sqrMagnitude > 1e-5f && aimDir.sqrMagnitude > 1e-5f)
                {
                    Quaternion swing = Quaternion.FromToRotation(armDir, aimDir);
                    _upper.rotation = Quaternion.Slerp(_upper.rotation, swing * _upper.rotation, w);
                }
                if (Mathf.Abs(_recoil) > 0.001f)
                    _upper.rotation = Quaternion.AngleAxis(-_recoil * 7f, transform.right) * _upper.rotation;
            }

            if (GunPivot != null)
            {
                GunPivot.position = _hand.TransformPoint(GripLocal);
                Vector3 along = (_hand.position - _fore.position).normalized;
                // Carried low: barrel continues the forearm, top of the gun facing forward.
                // Aimed: barrel on the target.
                Vector3 top = Vector3.Cross(along, transform.right);
                Quaternion carry = Quaternion.LookRotation(along, top.sqrMagnitude > 0.01f ? top : Vector3.up);
                Vector3 toTarget = TargetPosition - GunPivot.position;
                Quaternion aim = toTarget.sqrMagnitude > 1e-4f ? Quaternion.LookRotation(toTarget, Vector3.up) : carry;
                GunPivot.rotation = Quaternion.Slerp(carry, aim, w) * Quaternion.Euler(-_recoil * 16f, 0f, 0f);
            }
        }
    }
}
