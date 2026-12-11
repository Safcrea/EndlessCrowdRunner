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
                ("Flutter", Flutter(rng)),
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
            BuildMusic(c, rng);
            log.AppendLine($"Audio: {clips.Length} synthesised sound effects and 3 music stems in {AudioDir}");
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

        /// <summary>Wing flaps: a few quick filtered-noise beats, slowing as the birds get away.</summary>
        static float[] Flutter(System.Random rng)
        {
            var s = Buffer(0.55f);
            float low = 0f, band = 0f;
            float f = 2f * Mathf.Sin(Mathf.PI * 1400f / SampleRate);
            for (int i = 0; i < s.Length; i++)
            {
                float t = i / (float)SampleRate;
                float rate = Mathf.Lerp(17f, 11f, t / 0.55f);
                float flap = Mathf.Pow(Mathf.Max(0f, Mathf.Sin(Tau * rate * t)), 6f);
                float high = Noise(rng) - low - 0.6f * band;
                band += f * high;
                low += f * band;
                s[i] = band * flap * Mathf.Exp(-t * 3.5f);
            }
            return s;
        }

        // ------------------------------------------------------------------ music

        const float Bpm = 116f;
        static readonly int[][] ChordTones = { new[] { 60, 64, 67 }, new[] { 57, 60, 64 }, new[] { 57, 60, 65 }, new[] { 55, 59, 62 } };
        static readonly int[] ChordRoots = { 48, 45, 41, 43 }; // C, Am, F, G
        // Lead melody for the boost layer: one note per eighth (-1 = rest, -2 = hold), two bars per chord.
        static readonly int[][] Lead =
        {
            new[] { 76, -2, 79, -2, 81, 79, -2, 76, 74, -2, 72, -2, 74, -2, 76, -2 },
            new[] { 72, -2, 76, -2, 79, 76, -2, 72, 71, -2, 69, -2, 71, -2, 72, -2 },
            new[] { 69, -2, 72, -2, 77, 76, -2, 72, 74, -2, 72, -2, 69, -2, 72, -2 },
            new[] { 71, -2, 74, -2, 79, 77, -2, 74, 76, -2, 74, -1, 79, -2, -2, -1 },
        };

        static float Hz(float midi) => 440f * Mathf.Pow(2f, (midi - 69f) / 12f);

        /// <summary>
        /// A bright, bouncy 8-bar loop (C - Am - F - G) in three stems that play together: base (pad, bass, marimba
        /// arpeggio, shaker), danger (kick, snare, hats, driving bass) and boost (lead melody, sparkle arpeggio).
        /// Notes that ring past the end wrap round to the start, so the loop is seamless. Placeholder music.
        /// </summary>
        static void BuildMusic(Content c, System.Random rng)
        {
            float beat = 60f / Bpm, bar = beat * 4f, eighth = beat * 0.5f;
            int length = Mathf.RoundToInt(bar * 8f * SampleRate);
            var main = new float[length];
            var danger = new float[length];
            var boost = new float[length];

            for (int chord = 0; chord < 4; chord++)
            {
                float start = chord * 2f * bar;
                int[] tones = ChordTones[chord];
                float root = ChordRoots[chord];
                foreach (int tone in tones) Pad(main, start, 2f * bar, Hz(tone), 0.05f);
                for (int b = 0; b < 8; b++)
                {
                    float at = start + b * beat;
                    if (b % 2 == 0) Pluck(main, at, Hz(root), 0.32f, 5f);
                    if (b == 7) Pluck(main, at + eighth, Hz(root + 7), 0.18f, 8f);
                    // Danger: four-on-the-floor kick, backbeat snare, driving eighth bass.
                    Kick(danger, at, 0.55f);
                    if (b % 2 == 1) Snare(danger, at, 0.32f, rng);
                    Pluck(danger, at, Hz(root + 12), 0.14f, 14f);
                    Pluck(danger, at + eighth, Hz(root + 12), 0.1f, 14f);
                }
                int[] arp = { 0, 1, 2, 3, 2, 1, 0, 1 };
                for (int e = 0; e < 16; e++)
                {
                    float at = start + e * eighth;
                    int step = arp[e % arp.Length];
                    float note = step < 3 ? tones[step] + 12 : tones[0] + 24;
                    Mallet(main, at, Hz(note), e % 4 == 0 ? 0.13f : 0.09f);
                    if (e % 2 == 1) Hat(main, at, 0.035f, 0.05f, rng);
                    Hat(danger, at, 0.04f, 0.07f, rng);
                    Hat(danger, at + eighth * 0.5f, 0.025f, 0.045f, rng);
                    // Boost: the arpeggio an octave up, brighter.
                    Mallet(boost, at, Hz(note + 12), 0.05f);
                }
                int[] lead = Lead[chord];
                for (int e = 0; e < lead.Length; e++)
                {
                    if (lead[e] < 0) continue;
                    int hold = 1;
                    while (e + hold < lead.Length && lead[e + hold] == -2) hold++;
                    LeadNote(boost, start + e * eighth, hold * eighth, Hz(lead[e]), 0.12f);
                }
            }

            // One gain for all stems, so their balance is kept and all three together don't clip.
            float peak = 1e-4f;
            for (int i = 0; i < length; i++) peak = Mathf.Max(peak, Mathf.Abs(main[i] + danger[i] + boost[i]));
            float gain = 0.92f / peak;
            WriteStem(c, "MusicBase", main, gain);
            WriteStem(c, "MusicDanger", danger, gain);
            WriteStem(c, "MusicBoost", boost, gain);
        }

        static void WriteStem(Content c, string name, float[] samples, float gain)
        {
            for (int i = 0; i < samples.Length; i++) samples[i] *= gain;
            string path = $"{AudioDir}/{name}.wav";
            WriteWav(Path.Combine(Directory.GetCurrentDirectory(), path), samples);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            var importer = (AudioImporter)AssetImporter.GetAtPath(path);
            importer.forceToMono = true;
            importer.loadInBackground = true;
            var settings = importer.defaultSampleSettings;
            settings.loadType = AudioClipLoadType.DecompressOnLoad; // sample-exact looping, tiny decode cost at load
            settings.compressionFormat = AudioCompressionFormat.Vorbis;
            settings.quality = 0.55f;
            settings.preloadAudioData = true;
            importer.defaultSampleSettings = settings;
            importer.SaveAndReimport();
            c.Sfx[name] = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
        }

        static void AddAt(float[] buffer, float start, float seconds, Func<float, float> voice)
        {
            int from = Mathf.RoundToInt(start * SampleRate);
            int count = Mathf.CeilToInt(seconds * SampleRate);
            for (int i = 0; i < count; i++) buffer[(from + i) % buffer.Length] += voice(i / (float)SampleRate);
        }

        static void Pad(float[] b, float start, float seconds, float f, float gain) => AddAt(b, start, seconds + 0.6f, t =>
        {
            float env = Mathf.Clamp01(t / 0.35f) * Mathf.Clamp01((seconds + 0.6f - t) / 0.9f);
            return (Triangle(f * t) + Triangle(f * 1.004f * t) * 0.8f) * env * gain;
        });

        static void Pluck(float[] b, float start, float f, float gain, float decay) => AddAt(b, start, 0.7f, t =>
            (Mathf.Sin(Tau * f * t) + 0.5f * Mathf.Sin(Tau * 2f * f * t) + 0.25f * Mathf.Sin(Tau * 3f * f * t))
            * Mathf.Exp(-t * decay) * Mathf.Clamp01(t * 300f) * gain);

        static void Mallet(float[] b, float start, float f, float gain) => AddAt(b, start, 0.6f, t =>
            (Mathf.Sin(Tau * f * t) + 0.3f * Mathf.Sin(Tau * 4f * f * t) * Mathf.Exp(-t * 30f))
            * Mathf.Exp(-t * 9f) * Mathf.Clamp01(t * 600f) * gain);

        static void LeadNote(float[] b, float start, float seconds, float f, float gain) => AddAt(b, start, seconds + 0.15f, t =>
        {
            float vib = 1f + 0.004f * Mathf.Sin(Tau * 5.5f * t) * Mathf.Clamp01((t - 0.15f) * 4f);
            float x = f * vib * t;
            float tone = Mathf.Sin(Tau * x) + Mathf.Sin(Tau * 3f * x) / 3f * 0.6f + Mathf.Sin(Tau * 5f * x) / 5f * 0.3f;
            float env = Mathf.Clamp01(t * 120f) * (0.65f + 0.35f * Mathf.Exp(-t * 6f)) * Mathf.Clamp01((seconds + 0.15f - t) / 0.15f);
            return tone * env * gain;
        });

        static void Kick(float[] b, float start, float gain)
        {
            float phase = 0f;
            AddAt(b, start, 0.3f, t =>
            {
                phase += Mathf.Lerp(130f, 48f, Mathf.Clamp01(t / 0.1f)) / SampleRate;
                return (Mathf.Sin(Tau * phase) * Mathf.Exp(-t * 14f) + (t < 0.004f ? 0.4f : 0f)) * gain;
            });
        }

        static void Snare(float[] b, float start, float gain, System.Random rng) => AddAt(b, start, 0.22f, t =>
            (Noise(rng) * Mathf.Exp(-t * 20f) * 0.8f + Mathf.Sin(Tau * 190f * t) * Mathf.Exp(-t * 30f) * 0.5f) * gain);

        static void Hat(float[] b, float start, float seconds, float gain, System.Random rng)
        {
            float previous = 0f;
            AddAt(b, start, seconds, t =>
            {
                float n = Noise(rng);
                float high = n - previous;
                previous = n;
                return high * Mathf.Exp(-t * 90f) * gain;
            });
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
