using UnityEngine;

namespace Supermarket
{
    /// <summary>
    /// One place that decides how a positioned sound is rendered.
    /// Direction: the project's spatializer plugin (Steam Audio HRTF).
    /// Distance: Chowning (1971) - direct sound falls as 1/D, reverberant sound as 1/sqrt(D).
    /// The reverb send is taken after the 1/D rolloff, so a send of sqrt(D) gives 1/sqrt(D).
    /// </summary>
    public static class SpatialAudio
    {
        public const float MaxDistance = 30f;
        public const float ReverbSendAtOneMetre = 0.32f;

        /// <param name="referenceDistance">Distance in metres at which the source is at full level; beyond it the level is referenceDistance / D.</param>
        public static void Configure(AudioSource s, float referenceDistance = 1f)
        {
            s.playOnAwake = false;
            s.spatialBlend = 1f;
            s.spatialize = true;
            s.spatializePostEffects = false;
            s.dopplerLevel = 0f;
            s.spread = 0f;
            s.minDistance = 1f;
            s.maxDistance = MaxDistance;
            s.rolloffMode = AudioRolloffMode.Custom;
            s.SetCustomCurve(AudioSourceCurveType.CustomRolloff, DirectCurve(referenceDistance));
            s.SetCustomCurve(AudioSourceCurveType.ReverbZoneMix, ReverbCurve());
        }

        /// <summary>
        /// The room every positioned sound sends to. The tail is long enough to be heard,
        /// so that a customer walking away audibly gains reverberation as well as losing level.
        /// </summary>
        public static void ConfigureRoom(AudioReverbZone zone)
        {
            zone.reverbPreset = AudioReverbPreset.User;
            zone.room = -1000;
            zone.roomHF = -500;
            zone.roomLF = 0;
            zone.decayTime = 1.2f;          // seconds; the Room preset used before is 0.4
            zone.decayHFRatio = 0.6f;
            zone.reflections = -1200;
            zone.reflectionsDelay = 0.012f;
            zone.reverb = 200;              // level of the tail, in millibels
            zone.reverbDelay = 0.02f;
            zone.HFReference = 5000f;
            zone.LFReference = 250f;
            zone.diffusion = 100f;
            zone.density = 100f;
        }

        /// <summary>Sounds that belong to the player (own footsteps, UI): not positioned.</summary>
        public static void ConfigureHeadLocked(AudioSource s)
        {
            s.playOnAwake = false;
            s.spatialBlend = 0f;
            s.spatialize = false;
            s.reverbZoneMix = 0f;
        }

        static AnimationCurve DirectCurve(float reference)
        {
            return Sample(d => d <= reference ? 1f : reference / d);
        }

        static AnimationCurve ReverbCurve()
        {
            return Sample(d => Mathf.Min(1.1f, ReverbSendAtOneMetre * Mathf.Sqrt(Mathf.Max(d, 1f))));
        }

        static AnimationCurve Sample(System.Func<float, float> f)
        {
            const int n = 60;
            var keys = new Keyframe[n + 1];
            for (int i = 0; i <= n; i++)
            {
                float d = MaxDistance * i / n;
                keys[i] = new Keyframe((float)i / n, f(d));
            }
            var curve = new AnimationCurve(keys);
            for (int i = 0; i <= n; i++) curve.SmoothTangents(i, 0f);
            return curve;
        }
    }
}
