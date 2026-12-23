// Plays what the world sounds like: one-shot effects from a pool of voices, and
// loops (fire, water...) whose volume follows how much of it there is.
using System;
using PowderGame.Simulation;
using UnityEngine;

namespace PowderGame
{
    public sealed class PowderAudio : MonoBehaviour
    {
        const int VoiceCount = 14;
        const int FirstLoop = (int)Sound.Fire;

        sealed class Effect
        {
            public Func<float[]> Make;
            /// <summary>Loudness at which it plays at half volume.</summary>
            public float Half;
            /// <summary>Full volume.</summary>
            public float Level;
            /// <summary>One-shots: shortest time between two, in seconds; closer ones merge into one louder one.</summary>
            public float Gap;
            /// <summary>One-shots: how much louder ones are also deeper.</summary>
            public float Deepen;

            public AudioClip Clip;
            public AudioSource Loop;
            public float Heard, Side, Volume, LastPlayed = -10;
        }

        // In the order of Sound.
        readonly Effect[] effects =
        {
            new Effect { Make = Synth.Explosion, Half = 50, Level = 0.8f, Gap = 0.1f, Deepen = 0.9f },
            new Effect { Make = Synth.Thunder, Half = 0.4f, Level = 0.7f, Gap = 0.3f },
            new Effect { Make = Synth.Launch, Half = 1, Level = 0.3f, Gap = 0.1f },
            new Effect { Make = Synth.Burst, Half = 1, Level = 0.7f, Gap = 0.08f },
            new Effect { Make = Synth.Thud, Half = 6000, Level = 0.8f, Gap = 0.06f, Deepen = 0.6f },
            new Effect { Make = Synth.Bounce, Half = 8, Level = 0.3f, Gap = 0.08f },
            new Effect { Make = Synth.Punch, Half = 0.5f, Level = 0.6f, Gap = 0.06f },
            new Effect { Make = Synth.Death, Half = 0.3f, Level = 0.4f, Gap = 0.1f },
            new Effect { Make = Synth.Fire, Half = 50, Level = 0.5f },
            new Effect { Make = Synth.Water, Half = 40, Level = 0.4f },
            new Effect { Make = Synth.Hiss, Half = 6, Level = 0.25f },
            new Effect { Make = Synth.Laser, Half = 2, Level = 0.2f },
            new Effect { Make = Synth.Electric, Half = 60, Level = 0.3f },
        };

        readonly AudioSource[] voices = new AudioSource[VoiceCount];

        void Awake()
        {
            // Nothing is heard without a listener, and the scene's camera has none.
            if (FindAnyObjectByType<AudioListener>() == null) gameObject.AddComponent<AudioListener>();
            for (int k = 0; k < effects.Length; k++)
            {
                float[] samples = effects[k].Make();
                AudioClip clip = AudioClip.Create(((Sound)k).ToString(), samples.Length, 1, Synth.Rate, false);
                clip.SetData(samples, 0);
                effects[k].Clip = clip;
                if (k >= FirstLoop) effects[k].Loop = NewSource(clip);
            }
            for (int k = 0; k < voices.Length; k++) voices[k] = NewSource(null);
        }

        AudioSource NewSource(AudioClip loop)
        {
            var source = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0;
            source.volume = 0;
            source.clip = loop;
            source.loop = loop != null;
            return source;
        }

        void OnDestroy()
        {
            foreach (Effect e in effects) if (e.Clip != null) Destroy(e.Clip);
        }

        /// <summary>Call after every step of the world.</summary>
        public void Listen(World world)
        {
            for (int k = 0; k < effects.Length; k++)
            {
                float loud = world.Loudness[k];
                if (loud <= 0) continue;
                Effect e = effects[k];
                e.Side = (e.Side * e.Heard + world.SoundSide((Sound)k) * loud) / (e.Heard + loud);
                e.Heard += loud;
            }
        }

        /// <summary>Call once per frame, with how many steps the world took in it.</summary>
        public void Play(int steps)
        {
            for (int k = 0; k < effects.Length; k++)
            {
                if (k < FirstLoop) PlayHit(effects[k]);
                else PlayLoop(effects[k], steps);
            }
        }

        /// <summary>Volume from 0 to 1. Many small noises at once add up slowly, as they do to the ear.</summary>
        static float Amount(float loudness, float half)
        {
            float f = Mathf.Sqrt(loudness / half);
            return f / (f + 1);
        }

        void PlayHit(Effect e)
        {
            // Too soon after the last one: keep what was heard and add it to the next.
            if (e.Heard <= 0 || Time.unscaledTime - e.LastPlayed < e.Gap) return;
            float amount = Amount(e.Heard, e.Half);
            // Make way for others of the same kind still ringing, or a chain of blasts would distort.
            float ringing = 0;
            foreach (AudioSource v in voices) if (v.isPlaying && v.clip == e.Clip) ringing += v.volume * (1 - v.time / v.clip.length);
            AudioSource voice = FreeVoice();
            voice.clip = e.Clip;
            voice.volume = amount * e.Level / (1 + 2 * ringing);
            voice.pitch = UnityEngine.Random.Range(0.92f, 1.08f) * (1 + e.Deepen * (0.5f - amount));
            voice.panStereo = e.Side * 0.6f;
            voice.Play();
            e.LastPlayed = Time.unscaledTime;
            e.Heard = 0;
        }

        /// <summary>A voice that is silent, or else the one closest to finishing.</summary>
        AudioSource FreeVoice()
        {
            AudioSource best = null;
            float bestLeft = float.MaxValue;
            foreach (AudioSource v in voices)
            {
                if (!v.isPlaying) return v;
                float left = (v.clip.length - v.time) * v.volume;
                if (left < bestLeft) { best = v; bestLeft = left; }
            }
            return best;
        }

        void PlayLoop(Effect e, int steps)
        {
            float target = e.Volume;
            if (steps > 0)
            {
                float loud = e.Heard / steps;
                target = Amount(loud, e.Half) * e.Level;
                if (loud > 0) e.Loop.panStereo += (e.Side * 0.6f - e.Loop.panStereo) * 0.1f;
                e.Heard = 0;
            }
            // Swells quickly and dies away slowly, so flickering sources don't stutter.
            e.Volume += (target - e.Volume) * (target > e.Volume ? 0.25f : 0.06f);
            bool audible = e.Volume > 0.003f;
            if (audible && !e.Loop.isPlaying) e.Loop.Play();
            else if (!audible && e.Loop.isPlaying) e.Loop.Stop();
            e.Loop.volume = audible ? e.Volume : 0;
        }

        /// <summary>Lets every loop die away, for when the world is standing still.</summary>
        public void Hush()
        {
            for (int k = FirstLoop; k < effects.Length; k++)
            {
                effects[k].Heard = 0;
                PlayLoop(effects[k], 1);
            }
        }
    }
}
