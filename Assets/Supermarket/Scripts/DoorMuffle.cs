using UnityEngine;

namespace Supermarket
{
    /// <summary>
    /// Makes a source sound as if heard through the closed door: while the door is shut and the
    /// source is on the other side of the front wall from the listener, it is low-passed and quieter.
    /// As soon as the door opens, or the source is on the listener's side, it is heard clean.
    /// </summary>
    [RequireComponent(typeof(AudioSource))]
    public class DoorMuffle : MonoBehaviour
    {
        public AutoDoor door;
        public float muffledCutoff = 900f;
        public float muffledVolume = 0.7f;
        public float fadeTime = 0.25f;
        public float baseVolume = 1f;       // the source's own level; the muffling is applied on top

        const float OpenCutoff = 22000f;

        AudioSource source;
        AudioLowPassFilter filter;
        AudioListener listener;
        float amount;

        void Awake()
        {
            source = GetComponent<AudioSource>();
            filter = GetComponent<AudioLowPassFilter>();
            if (filter == null) filter = gameObject.AddComponent<AudioLowPassFilter>();
            filter.cutoffFrequency = OpenCutoff;
        }

        void Update()
        {
            if (listener == null) listener = FindFirstObjectByType<AudioListener>();
            bool sourceOutside = transform.position.z < 0f;
            bool listenerOutside = listener != null && listener.transform.position.z < 0f;
            bool muffled = door != null && !door.IsOpen && sourceOutside != listenerOutside;

            amount = Mathf.MoveTowards(amount, muffled ? 1f : 0f, Time.deltaTime / Mathf.Max(0.01f, fadeTime));
            filter.cutoffFrequency = OpenCutoff * Mathf.Pow(muffledCutoff / OpenCutoff, amount);
            source.volume = baseVolume * Mathf.Lerp(1f, muffledVolume, amount);
        }
    }
}
