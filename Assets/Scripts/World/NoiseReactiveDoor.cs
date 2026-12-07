using System.Collections;
using UnityEngine;

namespace CheckoutDay6
{
    /// <summary>
    /// Room 008: whatever is locked inside throws itself at the door when it hears someone
    /// walk past. Crouch-walking is quiet enough not to set it off. The banging is itself a
    /// loud sound event, so it pulls the inspector to this door.
    /// </summary>
    public class NoiseReactiveDoor : MonoBehaviour
    {
        public DoorInteractable Door;
        public float TriggerRadius = 3.4f;
        /// <summary>Sounds quieter than this (in metres of reach) are ignored.</summary>
        public float MinLoudness = 4f;
        public float Cooldown = 20f;
        public float BangNoiseRadius = 16f;
        [TextArea(2, 3)] public string FirstTimeLine = "（008 的门从里面被猛地撞了一下。）";

        public int BangCount { get; private set; }

        private float _readyAt;
        private bool _saidLine;
        private bool _running;

        private void OnEnable() => SoundEmitter.OnSoundEmitted += OnSound;
        private void OnDisable() => SoundEmitter.OnSoundEmitted -= OnSound;

        private void OnSound(SoundEvent e)
        {
            if (e.Category != SoundCategory.PlayerFootstep && e.Category != SoundCategory.PlayerHiding) return;
            if (e.Radius < MinLoudness) return;
            if ((e.Position - transform.position).sqrMagnitude > TriggerRadius * TriggerRadius) return;
            TriggerSoon(0.35f);
        }

        public void TriggerSoon(float delay)
        {
            if (_running || Time.time < _readyAt || !isActiveAndEnabled) return;
            StartCoroutine(Bang(delay));
        }

        private IEnumerator Bang(float delay)
        {
            _running = true;
            _readyAt = Time.time + Cooldown;
            yield return new WaitForSeconds(delay);

            int hits = Random.Range(2, 4);
            for (int i = 0; i < hits; i++)
            {
                BangCount++;
                GameAudio.Instance?.PlayBang(transform.position);
                SoundEmitter.Emit(transform.position, BangNoiseRadius, SoundCategory.InfectedNoise, gameObject);
                if (Door != null && Door.HingePivot != null)
                    Door.HingePivot.localRotation = Door.ClosedLocalRotation * Quaternion.Euler(0f, i % 2 == 0 ? 2.6f : -1.8f, 0f);
                if (!_saidLine && i == 0)
                {
                    _saidLine = true;
                    GameManager.Instance?.Say("", FirstTimeLine, 3.2f);
                }
                yield return new WaitForSeconds(Random.Range(0.28f, 0.5f));
            }
            // Whatever it is stays pressed against the door for a moment afterwards.
            yield return new WaitForSeconds(0.4f);
            GameAudio.Instance?.PlayGrowl(transform.position);
            _running = false;
        }
    }
}
