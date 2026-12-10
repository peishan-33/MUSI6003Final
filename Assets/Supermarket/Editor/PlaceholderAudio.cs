using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Supermarket.EditorTools
{
    /// <summary>
    /// Writes simple synthetic stand-in sounds into Assets/Supermarket/Audio.
    /// A file that already exists is never touched, so replacing one with a real
    /// recording of the same name is safe.
    /// </summary>
    public static class PlaceholderAudio
    {
        public const string Folder = "Assets/Supermarket/Audio";
        const int Rate = 48000;

        public static AudioClip Clip(string name)
        {
            var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(Folder + "/" + name + ".wav");
            if (clip == null) Debug.LogWarning("Supermarket: missing sound " + name + ".wav");
            return clip;
        }

        public static AudioClip[] Clips(string prefix, int count)
        {
            var result = new AudioClip[count];
            for (int i = 0; i < count; i++) result[i] = Clip(prefix + "_" + (i + 1));
            return result;
        }

        public static void EnsureAll()
        {
            Directory.CreateDirectory(Folder);

            Write("door_open", DoorOpen());
            Write("beacon_loop", Beacon());
            Write("arrive", Notes(new[] { 523.25f, 659.25f, 783.99f, 1046.5f }, 0.12f, 0.5f));
            Write("wall_bump", Thud(110f, 0.25f, 7));
            for (int i = 1; i <= 3; i++)
            {
                Write("player_step_" + i, Step(70f + 8f * i, 900f, 10 + i));
                Write("customer_step_" + i, Step(140f + 15f * i, 2500f, 20 + i));
                Write("item_" + i, Item(1100f + 150f * i, 30 + i));
                Write("bagging_" + i, Crinkle(60 + i));
            }
            Write("scan", Beep(1900f, 0.11f));
            Write("pay", Notes(new[] { 1318.5f, 1760f }, 0.13f, 0.45f));
            Write("correct", Notes(new[] { 659.25f, 987.77f }, 0.14f, 0.4f));
            Write("wrong", Notes(new[] { 220f, 185f }, 0.2f, 0.45f));
            Write("freezer_loop", Hum());

            Write("door_close", DoorClose());
            Write("bag_hide", Crinkle(49));
            Write("customer_waiting", Notes(new[] { 880f, 880f }, 0.22f, 0.3f));
            // One guide sound per shelf (loops while the player walks towards it).
            Write("guide_left", Ping(784f));
            Write("guide_front", Ping(988f));
            Write("guide_freezer", Ping(1175f));
            Write("guide_back", Ping(659f));
            // Separate pick-up and put-back sounds per shelf.
            Write("left_pick", Item(650f, 41));      // dull box
            Write("left_put", Item(560f, 45));
            Write("front_pick", Item(1700f, 42));    // tin can
            Write("front_put", Item(1500f, 46));
            Write("back_pick", Crinkle(43));         // crisp packet
            Write("back_put", Crinkle(47));
            Write("freezer_pick", Item(2600f, 44));  // bottle clink
            Write("freezer_put", Item(2300f, 48));
            Write("freezer_open", FreezerDoor(true));
            Write("freezer_close", FreezerDoor(false));

            AssetDatabase.Refresh();
            ForcePositionedClipsToMono();
        }

        // Sounds heard from the player's own head keep their stereo; everything that is
        // placed in the store must be mono for the HRTF to position it properly.
        static readonly string[] HeadLocked = { "player_step", "wall_bump", "arrive", "correct", "wrong" };

        static void ForcePositionedClipsToMono()
        {
            foreach (string path in Directory.GetFiles(Folder, "*.wav"))
            {
                string name = Path.GetFileNameWithoutExtension(path);
                bool headLocked = false;
                foreach (string prefix in HeadLocked)
                    if (name.StartsWith(prefix)) headLocked = true;
                if (headLocked) continue;

                var importer = AssetImporter.GetAtPath(path.Replace('\\', '/')) as AudioImporter;
                if (importer == null || importer.forceToMono) continue;
                importer.forceToMono = true;
                importer.SaveAndReimport();
            }
        }

        // ---------- sounds ----------

        static float[] DoorOpen()
        {
            // Sliding whoosh followed by a two-note chime.
            var buf = New(1.4f);
            var rng = new System.Random(1);
            float lp = 0f;
            for (int i = 0; i < buf.Length; i++)
            {
                float t = (float)i / Rate;
                float env = Mathf.Clamp01(t / 0.15f) * Mathf.Clamp01((0.8f - t) / 0.4f);
                lp += 0.12f * (Noise(rng) - lp);
                buf[i] = lp * env * 1.2f;
            }
            AddNote(buf, 0.55f, 880f, 0.5f, 0.35f);
            AddNote(buf, 0.75f, 659.25f, 0.6f, 0.35f);
            return buf;
        }

        static float[] DoorClose()
        {
            // Falling chime, whoosh, then a soft thump as the door meets the frame.
            var buf = New(1.3f);
            var rng = new System.Random(2);
            float lp = 0f;
            for (int i = 0; i < buf.Length; i++)
            {
                float t = (float)i / Rate;
                float env = Mathf.Clamp01(t / 0.3f) * Mathf.Clamp01((0.9f - t) / 0.1f);
                lp += 0.12f * (Noise(rng) - lp);
                buf[i] = lp * env * 1.2f;
                if (t > 0.9f)
                    buf[i] += 0.7f * Mathf.Sin(2f * Mathf.PI * 70f * (t - 0.9f)) * Mathf.Exp(-(t - 0.9f) * 25f);
            }
            AddNote(buf, 0.0f, 659.25f, 0.4f, 0.3f);
            AddNote(buf, 0.2f, 440f, 0.5f, 0.3f);
            return buf;
        }

        static float[] Ping(float freq)
        {
            // One soft blip per second; loops.
            var buf = New(1f);
            AddNote(buf, 0f, freq, 0.35f, 0.5f);
            return buf;
        }

        static float[] Crinkle(int seed)
        {
            var buf = New(0.4f);
            var rng = new System.Random(seed);
            float gate = 0f, prev = 0f;
            for (int i = 0; i < buf.Length; i++)
            {
                float t = (float)i / Rate;
                if (rng.NextDouble() < 0.004) gate = 1f;
                gate *= 0.995f;
                float n = Noise(rng);
                float hp = n - prev;
                prev = n;
                buf[i] = 0.45f * hp * gate * Mathf.Clamp01((0.4f - t) / 0.1f);
            }
            return buf;
        }

        static float[] FreezerDoor(bool open)
        {
            // Open: seal pops, then a breath of air. Close: air, then a heavy thump.
            var buf = New(0.7f);
            var rng = new System.Random(open ? 51 : 52);
            float lp = 0f;
            float hit = open ? 0.02f : 0.45f;
            for (int i = 0; i < buf.Length; i++)
            {
                float t = (float)i / Rate;
                lp += 0.2f * (Noise(rng) - lp);
                float air = open ? Mathf.Clamp01((t - 0.05f) / 0.1f) * Mathf.Exp(-(t - 0.05f) * 6f)
                                 : Mathf.Clamp01(t / 0.2f) * Mathf.Clamp01((0.45f - t) / 0.05f);
                buf[i] = 0.5f * lp * Mathf.Max(air, 0f);
                if (t > hit)
                {
                    float u = t - hit;
                    buf[i] += 0.8f * Mathf.Sin(2f * Mathf.PI * (open ? 180f : 85f) * u) * Mathf.Exp(-u * (open ? 40f : 22f));
                }
            }
            return buf;
        }

        static float[] Beacon()
        {
            // Two-second marimba-like figure; every note has died away by the loop point.
            var buf = New(2f);
            float[] freqs = { 392f, 523.25f, 659.25f, 523.25f };
            for (int n = 0; n < 4; n++) AddNote(buf, n * 0.5f, freqs[n], 0.45f, 0.6f);
            return buf;
        }

        static float[] Notes(float[] freqs, float spacing, float length)
        {
            var buf = New(spacing * (freqs.Length - 1) + length);
            for (int n = 0; n < freqs.Length; n++) AddNote(buf, n * spacing, freqs[n], length, 0.5f);
            return buf;
        }

        static float[] Step(float bodyFreq, float cutoff, int seed)
        {
            var buf = New(0.18f);
            var rng = new System.Random(seed);
            float a = 1f - Mathf.Exp(-2f * Mathf.PI * cutoff / Rate);
            float lp = 0f;
            for (int i = 0; i < buf.Length; i++)
            {
                float t = (float)i / Rate;
                lp += a * (Noise(rng) - lp);
                float click = lp * Mathf.Exp(-t * 60f);
                float body = Mathf.Sin(2f * Mathf.PI * bodyFreq * t) * Mathf.Exp(-t * 35f);
                buf[i] = 0.6f * click + 0.6f * body;
            }
            return buf;
        }

        static float[] Thud(float freq, float length, int seed)
        {
            var buf = New(length);
            var rng = new System.Random(seed);
            float lp = 0f;
            for (int i = 0; i < buf.Length; i++)
            {
                float t = (float)i / Rate;
                float f = freq * (1f - 0.5f * t / length);
                lp += 0.05f * (Noise(rng) - lp);
                buf[i] = 0.8f * Mathf.Sin(2f * Mathf.PI * f * t) * Mathf.Exp(-t * 18f)
                       + 1.5f * lp * Mathf.Exp(-t * 40f);
            }
            return buf;
        }

        static float[] Item(float freq, int seed)
        {
            // Short packaged-goods clack: noise burst plus a ringing partial.
            var buf = New(0.22f);
            var rng = new System.Random(seed);
            for (int i = 0; i < buf.Length; i++)
            {
                float t = (float)i / Rate;
                buf[i] = 0.5f * Noise(rng) * Mathf.Exp(-t * 90f)
                       + 0.4f * Mathf.Sin(2f * Mathf.PI * freq * t) * Mathf.Exp(-t * 45f)
                       + 0.25f * Mathf.Sin(2f * Mathf.PI * freq * 2.7f * t) * Mathf.Exp(-t * 70f);
            }
            return buf;
        }

        static float[] Beep(float freq, float length)
        {
            var buf = New(length);
            for (int i = 0; i < buf.Length; i++)
            {
                float t = (float)i / Rate;
                float env = Mathf.Clamp01(t / 0.004f) * Mathf.Clamp01((length - t) / 0.01f);
                buf[i] = 0.5f * Mathf.Sin(2f * Mathf.PI * freq * t) * env;
            }
            return buf;
        }

        static float[] Hum()
        {
            // Whole numbers of cycles in two seconds, so it loops without a click.
            var buf = New(2f);
            for (int i = 0; i < buf.Length; i++)
            {
                float t = (float)i / Rate;
                buf[i] = 0.30f * Mathf.Sin(2f * Mathf.PI * 60f * t)
                       + 0.20f * Mathf.Sin(2f * Mathf.PI * 120f * t)
                       + 0.08f * Mathf.Sin(2f * Mathf.PI * 180f * t)
                       + 0.04f * Mathf.Sin(2f * Mathf.PI * 367f * t);
            }
            return buf;
        }

        // ---------- helpers ----------

        static float[] New(float seconds)
        {
            return new float[Mathf.CeilToInt(seconds * Rate)];
        }

        static float Noise(System.Random rng)
        {
            return (float)(rng.NextDouble() * 2.0 - 1.0);
        }

        static void AddNote(float[] buf, float start, float freq, float length, float gain)
        {
            int s0 = Mathf.RoundToInt(start * Rate);
            int n = Mathf.RoundToInt(length * Rate);
            for (int i = 0; i < n && s0 + i < buf.Length; i++)
            {
                float t = (float)i / Rate;
                float env = Mathf.Clamp01(t / 0.003f) * Mathf.Exp(-t * 9f) * Mathf.Clamp01((length - t) / 0.02f);
                buf[s0 + i] += gain * env * (Mathf.Sin(2f * Mathf.PI * freq * t)
                                             + 0.3f * Mathf.Sin(2f * Mathf.PI * freq * 4f * t) * Mathf.Exp(-t * 20f));
            }
        }

        static void Write(string name, float[] samples)
        {
            string path = Folder + "/" + name + ".wav";
            if (File.Exists(path)) return;

            using (var w = new BinaryWriter(File.Create(path)))
            {
                int dataBytes = samples.Length * 2;
                w.Write(new[] { 'R', 'I', 'F', 'F' });
                w.Write(36 + dataBytes);
                w.Write(new[] { 'W', 'A', 'V', 'E' });
                w.Write(new[] { 'f', 'm', 't', ' ' });
                w.Write(16);
                w.Write((short)1);          // PCM
                w.Write((short)1);          // mono
                w.Write(Rate);
                w.Write(Rate * 2);          // bytes per second
                w.Write((short)2);          // block align
                w.Write((short)16);         // bits per sample
                w.Write(new[] { 'd', 'a', 't', 'a' });
                w.Write(dataBytes);
                for (int i = 0; i < samples.Length; i++)
                    w.Write((short)Mathf.RoundToInt(Mathf.Clamp(samples[i], -1f, 1f) * 32000f));
            }
        }
    }
}
