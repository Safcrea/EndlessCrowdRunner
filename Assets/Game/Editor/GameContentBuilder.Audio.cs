using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace EndlessCrowd.EditorTools
{
    public static partial class GameContentBuilder
    {
        const string AudioDir = "Assets/Game/Audio";
        const int SampleRate = 22050;

        /// <summary>
        /// Synthesises the game's short sound effects into WAV assets (tiny, mono, ADPCM, decompressed on load),
        /// so the game has a full set of sounds before any are recorded. Rewritten on every build; replace a file's
        /// contents with a recorded sound and remove its line here to keep it.
        /// </summary>
        static void BuildAudio(Content c, StringBuilder log)
        {
            CreateFolder(AudioDir);
            var rng = new System.Random(7);
            var clips = new (string Name, float[] Samples)[]
            {
                ("Coin", Coin()),
                ("Powerup", Powerup()),
                ("Trip", Trip(rng)),
                ("DiveWarning", Sweep(rng, 0.16f, 500f, 2600f, rising: true)),
                ("Dodge", Sweep(rng, 0.3f, 2200f, 450f, rising: false)),
                ("Milestone", Milestone()),
                ("Caught", Caught()),
                ("Revive", Revive()),
                ("Button", Button(rng)),
                ("Heartbeat", Heartbeat()),
                ("Tick", Tick()),
                ("Tally", Tally()),
            };
            foreach (var (name, samples) in clips)
            {
                string path = $"{AudioDir}/{name}.wav";
                WriteWav(Path.Combine(Directory.GetCurrentDirectory(), path), Normalize(samples));
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
                var importer = (AudioImporter)AssetImporter.GetAtPath(path);
                importer.forceToMono = true;
                importer.loadInBackground = false;
                var settings = importer.defaultSampleSettings;
                settings.loadType = AudioClipLoadType.DecompressOnLoad;
                settings.compressionFormat = AudioCompressionFormat.ADPCM;
                settings.preloadAudioData = true;
                importer.defaultSampleSettings = settings;
                importer.SaveAndReimport();
                c.Sfx[name] = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
            }
            log.AppendLine($"Audio: {clips.Length} synthesised sound effects in {AudioDir}");
        }

        // ------------------------------------------------------------------ voices

        static float[] Coin()
        {
            var s = Buffer(0.17f);
            for (int i = 0; i < s.Length; i++)
            {
                float t = i / (float)SampleRate;
                float f = t < 0.05f ? 1318.5f : 1760f;
                float local = t < 0.05f ? t : t - 0.05f;
                float env = Mathf.Exp(-local * (t < 0.05f ? 30f : 22f));
                s[i] = (Mathf.Sin(Tau * f * t) + 0.25f * Mathf.Sin(Tau * 3f * f * t)) * env;
            }
            return s;
        }

        static float[] Powerup()
        {
            float[] notes = { 523.3f, 659.3f, 784f, 1046.5f };
            var s = Buffer(0.55f);
            for (int i = 0; i < s.Length; i++)
            {
                float t = i / (float)SampleRate;
                int n = Mathf.Min((int)(t / 0.07f), notes.Length - 1);
                float local = t - n * 0.07f;
                float f = notes[n] * (1f + 0.01f * Mathf.Sin(Tau * 6f * t));
                float env = n < notes.Length - 1 ? Mathf.Exp(-local * 10f) : Mathf.Exp(-local * 5f);
                s[i] = (Triangle(f * t) + 0.3f * Mathf.Sin(Tau * 2f * f * t)) * env * Mathf.Clamp01(local * 400f);
            }
            return s;
        }

        static float[] Trip(System.Random rng)
        {
            var s = Buffer(0.32f);
            float phase = 0f, low = 0f;
            for (int i = 0; i < s.Length; i++)
            {
                float t = i / (float)SampleRate;
                float f = Mathf.Lerp(150f, 45f, Mathf.Clamp01(t / 0.22f));
                phase += f / SampleRate;
                float thud = Mathf.Sin(Tau * phase) * Mathf.Exp(-t * 14f);
                low += (Noise(rng) - low) * 0.18f;
                float scuff = low * Mathf.Exp(-t * 35f) * 1.6f;
                s[i] = thud + scuff;
            }
            return s;
        }

        /// <summary>Filtered noise sweeping in frequency: a "fwip" (rising) or a whoosh (falling).</summary>
        static float[] Sweep(System.Random rng, float length, float from, float to, bool rising)
        {
            var s = Buffer(length);
            float low = 0f, band = 0f;
            for (int i = 0; i < s.Length; i++)
            {
                float k = i / (float)s.Length;
                float fc = Mathf.Lerp(from, to, k * k);
                float f = 2f * Mathf.Sin(Mathf.PI * fc / SampleRate);
                float high = Noise(rng) - low - 0.25f * band;
                band += f * high;
                low += f * band;
                float env = rising ? Mathf.Clamp01(k * 1.4f) * Mathf.Clamp01((1f - k) * 12f) : Mathf.Sin(Mathf.PI * k);
                s[i] = band * env;
            }
            return s;
        }

        static float[] Milestone()
        {
            var s = Buffer(0.9f);
            for (int i = 0; i < s.Length; i++)
            {
                float t = i / (float)SampleRate;
                s[i] = Bell(1046.5f, t) + (t > 0.11f ? Bell(1568f, t - 0.11f) : 0f);
            }
            return s;
        }

        static float[] Caught()
        {
            float[] notes = { 523.3f, 392f, 261.6f };
            var s = Buffer(0.75f);
            for (int i = 0; i < s.Length; i++)
            {
                float t = i / (float)SampleRate;
                int n = Mathf.Min((int)(t / 0.14f), notes.Length - 1);
                float local = t - n * 0.14f;
                float f = notes[n] * (n == notes.Length - 1 ? 1f - 0.04f * Mathf.Clamp01(local * 2f) : 1f);
                float env = Mathf.Clamp01(local * 300f) * (n < notes.Length - 1 ? Mathf.Exp(-local * 6f) : Mathf.Exp(-local * 3.5f));
                s[i] = (Triangle(f * t) * 0.8f + 0.2f * Mathf.Sin(Tau * 0.5f * f * t)) * env;
            }
            return s;
        }

        static float[] Revive()
        {
            var s = Buffer(0.85f);
            float phase = 0f;
            for (int i = 0; i < s.Length; i++)
            {
                float t = i / (float)SampleRate;
                float k = t / 0.85f;
                float f = Mathf.Lerp(330f, 1320f, k * k);
                phase += f / SampleRate;
                float shimmer = 0.6f + 0.4f * Mathf.Sin(Tau * 18f * t);
                float env = Mathf.Clamp01(t * 30f) * Mathf.Clamp01((1f - k) * 4f);
                s[i] = (Mathf.Sin(Tau * phase) + 0.4f * Mathf.Sin(Tau * phase * 1.5f) + 0.25f * Mathf.Sin(Tau * phase * 2f))
                       * shimmer * env;
            }
            return s;
        }

        static float[] Button(System.Random rng)
        {
            var s = Buffer(0.05f);
            for (int i = 0; i < s.Length; i++)
            {
                float t = i / (float)SampleRate;
                s[i] = (Mathf.Sin(Tau * 1900f * t) * 0.8f + Noise(rng) * 0.2f) * Mathf.Exp(-t * 110f);
            }
            return s;
        }

        static float[] Heartbeat()
        {
            var s = Buffer(0.42f);
            for (int i = 0; i < s.Length; i++)
            {
                float t = i / (float)SampleRate;
                s[i] = Thump(t, 1f) + (t > 0.17f ? Thump(t - 0.17f, 0.7f) : 0f);
            }
            return s;
        }

        /// <summary>A tiny soft clink for each step of the result-card coin count.</summary>
        static float[] Tick()
        {
            var s = Buffer(0.07f);
            for (int i = 0; i < s.Length; i++)
            {
                float t = i / (float)SampleRate;
                s[i] = (Mathf.Sin(Tau * 2093f * t) + 0.3f * Mathf.Sin(Tau * 4186f * t)) * Mathf.Exp(-t * 60f) * Mathf.Clamp01(t * 800f);
            }
            return s;
        }

        /// <summary>The count has landed: a bright rising three-note chime.</summary>
        static float[] Tally()
        {
            float[] notes = { 1318.5f, 1568f, 2093f };
            var s = Buffer(0.8f);
            for (int i = 0; i < s.Length; i++)
            {
                float t = i / (float)SampleRate, v = 0f;
                for (int n = 0; n < notes.Length; n++)
                    if (t > n * 0.06f) v += Bell(notes[n], t - n * 0.06f) * (n == notes.Length - 1 ? 1f : 0.6f);
                s[i] = v;
            }
            return s;
        }

        // ------------------------------------------------------------------ helpers

        const float Tau = Mathf.PI * 2f;

        static float[] Buffer(float seconds) => new float[Mathf.CeilToInt(seconds * SampleRate)];
        static float Noise(System.Random rng) => (float)(rng.NextDouble() * 2.0 - 1.0);
        static float Triangle(float cycles) => 4f * Mathf.Abs(cycles - Mathf.Floor(cycles + 0.5f)) - 1f;

        static float Bell(float f, float t) =>
            (Mathf.Sin(Tau * f * t) + 0.35f * Mathf.Sin(Tau * f * 2.76f * t) * Mathf.Exp(-t * 6f)) * Mathf.Exp(-t * 4.5f)
            * Mathf.Clamp01(t * 500f);

        static float Thump(float t, float gain)
        {
            float f = Mathf.Lerp(75f, 42f, Mathf.Clamp01(t / 0.12f));
            return Mathf.Sin(Tau * f * t) * Mathf.Exp(-t * 22f) * Mathf.Clamp01(t * 400f) * gain;
        }

        static float[] Normalize(float[] s)
        {
            float peak = 1e-4f;
            foreach (float v in s) peak = Mathf.Max(peak, Mathf.Abs(v));
            float gain = 0.9f / peak;
            for (int i = 0; i < s.Length; i++) s[i] *= gain;
            // 3 ms fade-out so nothing clicks.
            int fade = Mathf.Min(s.Length, SampleRate * 3 / 1000);
            for (int i = 0; i < fade; i++) s[s.Length - 1 - i] *= i / (float)fade;
            return s;
        }

        static void WriteWav(string path, float[] samples)
        {
            using var stream = new FileStream(path, FileMode.Create);
            using var w = new BinaryWriter(stream);
            int bytes = samples.Length * 2;
            w.Write(Encoding.ASCII.GetBytes("RIFF"));
            w.Write(36 + bytes);
            w.Write(Encoding.ASCII.GetBytes("WAVEfmt "));
            w.Write(16);
            w.Write((short)1);
            w.Write((short)1);
            w.Write(SampleRate);
            w.Write(SampleRate * 2);
            w.Write((short)2);
            w.Write((short)16);
            w.Write(Encoding.ASCII.GetBytes("data"));
            w.Write(bytes);
            foreach (float v in samples) w.Write((short)Mathf.Clamp(Mathf.RoundToInt(v * 32767f), -32768, 32767));
        }
    }
}
