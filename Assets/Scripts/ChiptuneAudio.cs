using System;
using System.Collections.Generic;
using UnityEngine;

namespace PixelSurvival
{
    public sealed class ChiptuneAudio
    {
        const int SampleRate = 22050;
        readonly AudioSource source;
        readonly Dictionary<SoundCue, AudioClip> clips = new Dictionary<SoundCue, AudioClip>();
        public bool Enabled { get; private set; }

        public ChiptuneAudio(AudioSource source)
        {
            this.source = source;
            source.playOnAwake = false;
            source.spatialBlend = 0;
            Enabled = PlayerPrefs.GetInt("pixel-survival.sound", 1) != 0;
            Add(SoundCue.Jump, .13f, 285, 625, .3f, 0);
            Add(SoundCue.Land, .065f, 119, 72, .5f, .42f);
            Add(SoundCue.Damage, .21f, 310, 88, .28f, .3f);
            Add(SoundCue.Collapse, .19f, 105, 49, .5f, .7f);
            Add(SoundCue.Pickup, .22f, 445, 890, .25f, 0);
            Add(SoundCue.Throw, .11f, 490, 130, .36f, .26f);
            Add(SoundCue.Impact, .12f, 201, 77, .39f, .6f);
            Add(SoundCue.Charge, .45f, 155, 404, .21f, .09f);
            Add(SoundCue.Beam, .38f, 470, 79, .44f, .25f);
            Add(SoundCue.End, .55f, 295, 66, .43f, .07f);
            Add(SoundCue.BossEnter, .34f, 106, 210, .42f, .16f);
            Add(SoundCue.BossCast, .45f, 175, 701, .20f, .12f);
            Add(SoundCue.BossSeal, .29f, 788, 265, .30f, .23f);
            Add(SoundCue.BossSnap, .095f, 2030, 630, .24f, .68f);
            Add(SoundCue.BossPound, .17f, 137, 57, .47f, .56f);
            Register(SoundCue.BossLaugh, CreateBossLaughSamples());
            Register(SoundCue.PlayerLaugh, CreatePlayerLaughSamples());
            Add(SoundCue.CowWarning, .30f, 192, 312, .25f, .10f);
            Add(SoundCue.CowLeap, .13f, 122, 264, .44f, .35f);
            Add(SoundCue.CowFall, .42f, 297, 52, .40f, .48f);
            Add(SoundCue.Select, .10f, 450, 720, .25f, 0);
        }

        void Add(SoundCue cue, float duration, float begin, float end, float duty, float noise)
        {
            var data = new float[Mathf.RoundToInt(duration * SampleRate)];
            var random = new System.Random((int)cue + 1);
            float phase = 0;
            for (int i = 0; i < data.Length; i++)
            {
                float progress = i / (float)data.Length;
                phase += Mathf.Lerp(begin, end, progress) / SampleRate;
                float wave = phase % 1 < duty ? .72f : -.72f;
                float volume = Mathf.Min(1, progress * 42) * (1 - progress) * (1 - progress);
                data[i] = Mathf.Lerp(wave, (float)random.NextDouble() * 2 - 1, noise) * volume * .21f;
            }
            Register(cue, data);
        }

        void Register(SoundCue cue, float[] data)
        {
            var clip = AudioClip.Create(cue.ToString(), data.Length, 1, SampleRate, false);
            clip.SetData(data, 0);
            clips.Add(cue, clip);
        }

        public static float[] CreateBossLaughSamples()
        {
            var dry = new float[Mathf.RoundToInt(.85f * SampleRate)];
            var breaths = new System.Random(12303);
            float[] starts = { 0, .203f, .425f };
            float[] lengths = { .165f, .185f, .292f };
            float[] pitches = { 121, 112, 101 };
            for (int syllable = 0; syllable < starts.Length; syllable++)
            {
                int offset = Mathf.RoundToInt(starts[syllable] * SampleRate);
                int frames = Mathf.RoundToInt(lengths[syllable] * SampleRate);
                float phase = 0, breath = 0;
                for (int i = 0; i < frames; i++)
                {
                    float t = i / (float)frames;
                    float pitch = pitches[syllable] + 9 * Mathf.Sin(t * 4.6f) - 18 * t;
                    phase += 2 * Mathf.PI * pitch / SampleRate;
                    float vowel = 0;
                    for (int h = 1; h <= 22; h++)
                    {
                        float frequency = pitch * h;
                        float resonance = .28f + .85f * Resonance(frequency, 665, 175) + .70f * Resonance(frequency, 1120, 245)
                            + .22f * Resonance(frequency, 2250, 355);
                        vowel += Mathf.Sin(phase * h) * resonance / Mathf.Pow(h, .79f);
                    }
                    breath += ((float)breaths.NextDouble() * 2 - 1 - breath) * .31f;
                    float voiced = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.065f, .18f, t));
                    float envelope = Mathf.Sin(Mathf.PI * Mathf.Pow(t, .79f));
                    float roughness = .89f + .11f * Mathf.Sin(phase * .5f);
                    dry[offset + i] = envelope * (.32f * voiced * vowel * roughness + (.20f - .13f * voiced) * breath);
                }
            }
            var finished = new float[dry.Length];
            int shortEcho = Mathf.RoundToInt(.034f * SampleRate);
            int longEcho = Mathf.RoundToInt(.081f * SampleRate);
            for (int i = 0; i < finished.Length; i++)
            {
                float near = i >= shortEcho ? dry[i - shortEcho] * .20f : 0;
                float far = i >= longEcho ? dry[i - longEcho] * .10f : 0;
                finished[i] = Mathf.Clamp(dry[i] + near + far, -.72f, .72f);
            }
            return finished;
        }

        static float[] CreatePlayerLaughSamples()
        {
            var samples = new float[Mathf.RoundToInt(.39f * SampleRate)];
            int beat = Mathf.RoundToInt(.12f * SampleRate);
            int note = Mathf.RoundToInt(.103f * SampleRate);
            for (int pulse = 0; pulse < 3; pulse++)
            {
                float phase = 0;
                for (int i = 0; i < note; i++)
                {
                    float t = i / (float)note;
                    phase += 2 * Mathf.PI * (510 + 44 * pulse + 112 * Mathf.Sin(t * Mathf.PI) - 143 * t) / SampleRate;
                    float voice = Mathf.Sin(phase) + .35f * Mathf.Sin(2 * phase) + .17f * Mathf.Sin(3 * phase);
                    samples[pulse * beat + i] = .14f * voice * Mathf.Sin(Mathf.PI * t);
                }
            }
            return samples;
        }

        static float Resonance(float frequency, float center, float width)
        {
            float difference = (frequency - center) / width;
            return Mathf.Exp(-difference * difference);
        }

        public void Toggle()
        {
            Enabled = !Enabled;
            PlayerPrefs.SetInt("pixel-survival.sound", Enabled ? 1 : 0);
            PlayerPrefs.Save();
            if (Enabled) Play(SoundCue.Select);
            else source.Stop();
        }

        public void Play(SoundCue cue)
        {
            if (Enabled) source.PlayOneShot(clips[cue]);
        }

        public void Dispose()
        {
            foreach (var clip in clips.Values) UnityEngine.Object.Destroy(clip);
        }
    }
}
