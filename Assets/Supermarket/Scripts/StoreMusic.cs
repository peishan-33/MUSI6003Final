using System.Collections;
using UnityEngine;

namespace Supermarket
{
    /// <summary>
    /// Background music as four stems, one centred on each corner of the store: the layout of
    /// Chowning's (1971) four loudspeakers, with the cashier in the middle.
    /// All four start on the same audio sample and loop together.
    /// The music plays from the very beginning, so the balance of the stems changes as the player
    /// walks the tour (and is heard through the closed door before entering). When the player
    /// reaches the checkout it starts again from the top, and the game begins.
    /// </summary>
    public class StoreMusic : MonoBehaviour
    {
        public GameFlow flow;
        public AutoDoor door;
        public AudioSource[] stems;         // front-left, front-right, back-left, back-right
        [Range(0f, 1f)] public float volume = 0.85f;
        public float fadeIn = 3f;
        public float restartFadeOut = 0.8f;
        public float restartFadeIn = 1.5f;

        DoorMuffle[] muffles;
        float level;
        float target = 1f;
        float fadeTime;

        void Start()
        {
            muffles = new DoorMuffle[stems.Length];
            for (int i = 0; i < stems.Length; i++)
            {
                var s = stems[i];
                if (s == null) continue;
                s.loop = true;
                s.volume = 0f;
                // Heard from outside through the closed door, the music is dull and quieter.
                muffles[i] = s.gameObject.AddComponent<DoorMuffle>();
                muffles[i].door = door;
                muffles[i].baseVolume = 0f;
            }
            fadeTime = fadeIn;
            PlayTogether();
            if (flow != null) flow.IntroFinished += OnIntroFinished;
        }

        void OnDestroy()
        {
            if (flow != null) flow.IntroFinished -= OnIntroFinished;
        }

        void OnIntroFinished()
        {
            StartCoroutine(Restart());
        }

        IEnumerator Restart()
        {
            target = 0f;
            fadeTime = restartFadeOut;
            while (level > 0.001f) yield return null;

            foreach (var s in stems)
                if (s != null) s.Stop();
            PlayTogether();

            target = 1f;
            fadeTime = restartFadeIn;
        }

        void PlayTogether()
        {
            double at = AudioSettings.dspTime + 0.3;
            foreach (var s in stems)
            {
                if (s == null || s.clip == null) continue;
                s.timeSamples = 0;
                s.PlayScheduled(at);
            }
        }

        void Update()
        {
            level = fadeTime <= 0f ? target : Mathf.MoveTowards(level, target, Time.deltaTime / fadeTime);
            for (int i = 0; i < stems.Length; i++)
                if (muffles[i] != null) muffles[i].baseVolume = volume * level;
        }
    }
}
