using UnityEngine;
using UnityEngine.InputSystem;

namespace Supermarket
{
    /// <summary>
    /// WASD moves the player, and holding Shift runs; the player never turns and always faces into the store (+Z),
    /// so directions learned during the walk-in stay valid for the whole game.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public class PlayerController : MonoBehaviour
    {
        public float speed = 2f;
        public float stepLength = 0.65f;
        public float runMultiplier = 1.8f;      // speed while Shift is held
        public float runStepMultiplier = 1.3f;  // strides are longer when running
        public AudioSource feet;
        public AudioClip[] stepClips;
        public AudioClip bumpClip;

        public bool Locked { get; private set; }

        CharacterController cc;
        float sinceStep;
        float bumpCooldown;
        int lastStep = -1;

        void Awake()
        {
            cc = GetComponent<CharacterController>();
        }

        void Update()
        {
            transform.rotation = Quaternion.identity;
            bumpCooldown -= Time.deltaTime;
            if (Locked) return;

            var kb = Keyboard.current;
            if (kb == null) return;

            Vector3 dir = Vector3.zero;
            if (kb.wKey.isPressed) dir.z += 1f;
            if (kb.sKey.isPressed) dir.z -= 1f;
            if (kb.dKey.isPressed) dir.x += 1f;
            if (kb.aKey.isPressed) dir.x -= 1f;
            if (dir.sqrMagnitude < 0.01f) return;
            dir.Normalize();

            bool running = kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed;
            float intended = speed * (running ? runMultiplier : 1f) * Time.deltaTime;
            Vector3 before = transform.position;
            cc.Move(dir * intended);
            Vector3 delta = transform.position - before;
            delta.y = 0f;
            float moved = delta.magnitude;

            sinceStep += moved;
            if (sinceStep >= stepLength * (running ? runStepMultiplier : 1f))
            {
                sinceStep = 0f;
                PlayStep();
            }

            if (moved < intended * 0.3f && bumpCooldown <= 0f)
            {
                bumpCooldown = 0.6f;
                if (feet != null && bumpClip != null) feet.PlayOneShot(bumpClip);
            }
        }

        void PlayStep()
        {
            if (feet == null || stepClips == null || stepClips.Length == 0) return;
            int i = Random.Range(0, stepClips.Length);
            if (stepClips.Length > 1 && i == lastStep) i = (i + 1) % stepClips.Length;
            lastStep = i;
            if (stepClips[i] != null) feet.PlayOneShot(stepClips[i], 0.6f);
        }

        /// <summary>Puts the player on a spot and stops all movement.</summary>
        public void LockAt(Vector3 position)
        {
            Locked = true;
            cc.enabled = false;
            transform.SetPositionAndRotation(position, Quaternion.identity);
        }
    }
}
