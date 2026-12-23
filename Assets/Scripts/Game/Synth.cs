// Makes every sound effect in code, so the game needs no audio files.
using System;

namespace PowderGame
{
    public static class Synth
    {
        public const int Rate = 44100;
        const double Tau = Math.PI * 2;

        /// <summary>One-pole filter: Low() keeps what is below the cutoff, High() what is above.</summary>
        struct Filter
        {
            float state;
            public float Low(float v, float hz) { return state += (v - state) * (1 - (float)Math.Exp(-Tau * hz / Rate)); }
            public float High(float v, float hz) { return v - Low(v, hz); }
        }

        static float Noise(Random r) { return (float)(r.NextDouble() * 2 - 1); }

        static float Fade(float t, float perSecond) { return (float)Math.Exp(-t * perSecond); }

        static float[] Make(float seconds, Func<float, float> at)
        {
            var d = new float[(int)(seconds * Rate)];
            for (int i = 0; i < d.Length; i++) d[i] = at((float)i / Rate);
            return d;
        }

        /// <summary>Adds a short burst of filtered noise (a click, crack or crackle).</summary>
        static void Click(float[] d, int start, float seconds, float volume, float hz, Random r)
        {
            var f = new Filter();
            int n = (int)(seconds * 5 * Rate);
            for (int k = 0; k < n; k++)
                d[(start + k) % d.Length] += f.Low(Noise(r), hz) * volume * Fade((float)k / Rate, 1 / seconds);
        }

        /// <summary>Adds a short tone sliding from one pitch to another.</summary>
        static void Chirp(float[] d, int start, float seconds, float volume, float hz0, float hz1)
        {
            int n = (int)(seconds * Rate);
            double phase = 0;
            for (int k = 0; k < n; k++)
            {
                float f = (float)k / n;
                phase += Tau * (hz0 + (hz1 - hz0) * f) / Rate;
                d[(start + k) % d.Length] += (float)Math.Sin(phase) * volume * (float)Math.Sin(Math.PI * Math.Sqrt(f));
            }
        }

        /// <summary>Rounds off peaks, scales to the given peak and fades the very end so it can't click.</summary>
        static float[] Finish(float[] d, float peak, float drive = 1, bool loop = false)
        {
            float max = 1e-6f;
            for (int i = 0; i < d.Length; i++) max = Math.Max(max, Math.Abs(d[i]));
            float top = (float)Math.Tanh(drive);
            for (int i = 0; i < d.Length; i++) d[i] = (float)Math.Tanh(d[i] / max * drive) / top * peak;
            int fade = Rate / 50;
            if (!loop) for (int k = 0; k < fade; k++) d[d.Length - 1 - k] *= (float)k / fade;
            return d;
        }

        /// <summary>Turns noise into a seamless loop by blending the extra tail into the beginning.</summary>
        static float[] Seamless(float[] d, float tail)
        {
            int n = (int)(tail * Rate);
            var loop = new float[d.Length - n];
            Array.Copy(d, loop, loop.Length);
            for (int k = 0; k < n; k++)
            {
                double f = (double)k / n * Math.PI / 2; // equal power, so the noise doesn't dip
                loop[k] = d[k] * (float)Math.Sin(f) + d[loop.Length + k] * (float)Math.Cos(f);
            }
            return loop;
        }

        // ----------------------------------------------------------- one-shots

        public static float[] Explosion()
        {
            var r = new Random(1);
            Filter a = new Filter(), b = new Filter();
            double phase = 0;
            return Finish(Make(1.5f, t =>
            {
                float hz = 140 + 3500 * Fade(t, 7);
                phase += Tau * (32 + 70 * Fade(t, 9)) / Rate;
                float body = b.Low(a.Low(Noise(r), hz), hz) * 4 * Fade(t, 3.5f);
                return (body + (float)Math.Sin(phase) * 0.8f * Fade(t, 4)) * Math.Min(1, t * 700);
            }), 0.95f, 2.2f);
        }

        public static float[] Thunder()
        {
            var r = new Random(2);
            Filter a = new Filter(), b = new Filter(), slow = new Filter();
            float[] d = Make(2.6f, t =>
            {
                float swell = Math.Min(1.6f, Math.Abs(slow.Low(Noise(r), 5)) * 90);
                return b.Low(a.Low(Noise(r), 260), 260) * 13 * (0.35f + swell) * Fade(t, 1.4f) * Math.Min(1, t * 12);
            });
            for (int k = 0; k < 9; k++) Click(d, (int)(r.NextDouble() * r.NextDouble() * 0.22 * Rate), 0.012f, 1.6f, 7000, r);
            return Finish(d, 0.95f, 2.5f);
        }

        public static float[] Launch()
        {
            var r = new Random(3);
            Filter lo = new Filter(), hi = new Filter();
            double phase = 0;
            return Finish(Make(0.6f, t =>
            {
                float f = t / 0.6f;
                phase += Tau * (650 + 1500 * f + 25 * Math.Sin(t * 170)) / Rate;
                float air = hi.High(lo.Low(Noise(r), 5000), 1200);
                return ((float)Math.Sin(phase) * 0.35f + air * 0.8f) * Math.Min(1, t * 60) * (1 - f) * (1 - f);
            }), 0.8f);
        }

        public static float[] Burst()
        {
            var r = new Random(4);
            Filter a = new Filter();
            float[] d = Make(1.1f, t => a.Low(Noise(r), 300 + 2500 * Fade(t, 25)) * 1.6f * Fade(t, 16) * Math.Min(1, t * 900));
            for (int k = 0; k < 70; k++)
            {
                float t = 0.08f + (float)(r.NextDouble() * r.NextDouble()) * 0.85f;
                Click(d, (int)(t * Rate), 0.0015f + 0.002f * (float)r.NextDouble(), 0.5f * (1 - t) * (float)r.NextDouble(), 9000, r);
            }
            return Finish(d, 0.9f, 1.3f);
        }

        public static float[] Thud()
        {
            var r = new Random(5);
            var a = new Filter();
            double phase = 0;
            return Finish(Make(0.4f, t =>
            {
                phase += Tau * (60 + 90 * Fade(t, 30)) / Rate;
                return ((float)Math.Sin(phase) * Fade(t, 13) + a.Low(Noise(r), 1100) * 3 * Fade(t, 40)) * Math.Min(1, t * 900);
            }), 0.95f, 1.6f);
        }

        public static float[] Bounce()
        {
            var d = new float[(int)(0.16f * Rate)];
            Chirp(d, 0, 0.15f, 1, 260, 620);
            return Finish(d, 0.6f);
        }

        public static float[] Punch()
        {
            var r = new Random(6);
            var a = new Filter();
            double phase = 0;
            return Finish(Make(0.16f, t =>
            {
                phase += Tau * (90 + 160 * Fade(t, 40)) / Rate;
                return ((float)Math.Sin(phase) * Fade(t, 28) + a.Low(Noise(r), 2600) * 1.3f * Fade(t, 60)) * Math.Min(1, t * 1500);
            }), 0.85f, 1.5f);
        }

        public static float[] Death()
        {
            var a = new Filter();
            double phase = 0;
            return Finish(Make(0.5f, t =>
            {
                phase += Tau * (130 + 620 * Fade(t, 6) + 30 * Math.Sin(t * 60)) / Rate;
                return a.Low(Math.Sin(phase) > 0 ? 1 : -1, 1800) * Fade(t, 5) * Math.Min(1, t * 200);
            }), 0.55f);
        }

        // --------------------------------------------------------------- loops

        public static float[] Fire()
        {
            var r = new Random(7);
            Filter a = new Filter(), b = new Filter(), slow = new Filter();
            float[] d = Seamless(Make(3.4f, t => b.Low(a.Low(Noise(r), 420), 420) * (0.7f + slow.Low(Noise(r), 3) * 30)), 0.4f);
            for (int k = 0; k < 85; k++)
            {
                float size = (float)Math.Pow(r.NextDouble(), 4); // mostly small crackles, a few pops
                Click(d, r.Next(d.Length), 0.0012f + 0.004f * size, 0.12f + 0.9f * size, 3500 + 4000 * (float)r.NextDouble(), r);
            }
            return Finish(d, 0.8f, 4, true);
        }

        public static float[] Water()
        {
            var r = new Random(8);
            Filter a = new Filter(), b = new Filter(), c = new Filter(), slow = new Filter();
            float[] d = Seamless(Make(3.4f, t =>
                c.High(b.Low(a.Low(Noise(r), 1500), 1500), 250) * (0.9f + slow.Low(Noise(r), 4) * 25)), 0.4f);
            for (int k = 0; k < 150; k++) // bubbles and drips
            {
                float hz = 350 + 1100 * (float)r.NextDouble();
                Chirp(d, r.Next(d.Length), 0.012f + 0.035f * (float)r.NextDouble(), 0.05f + 0.16f * (float)r.NextDouble(), hz, hz * 1.5f);
            }
            return Finish(d, 0.8f, 1.5f, true);
        }

        public static float[] Hiss()
        {
            var r = new Random(9);
            Filter a = new Filter(), b = new Filter(), slow = new Filter();
            return Finish(Seamless(Make(2.4f, t => a.High(b.Low(Noise(r), 9000), 3000) * (0.8f + slow.Low(Noise(r), 9) * 15)), 0.4f), 0.7f, 1, true);
        }

        /// <summary>
        /// Two seconds of a sound whose pitches are all multiples of 0.5 Hz, so it repeats
        /// exactly. It starts a little early to give the filters time to settle.
        /// </summary>
        static float[] Hum(Func<float, float> at)
        {
            float[] d = Make(2.5f, at);
            var loop = new float[2 * Rate];
            Array.Copy(d, d.Length - loop.Length, loop, 0, loop.Length);
            return loop;
        }

        public static float[] Laser()
        {
            var a = new Filter();
            Func<double, float> saw = p => (float)((p - Math.Floor(p)) * 2 - 1);
            return Finish(Hum(t =>
                a.Low(saw(t * 220.0) + saw(t * 221.5) + saw(t * 110.5), 1100) * (1 + 0.25f * (float)Math.Sin(Tau * 13 * t)) +
                0.25f * (float)Math.Sin(Tau * 880 * t)), 0.6f, 1.2f, true);
        }

        public static float[] Electric()
        {
            var r = new Random(10);
            var a = new Filter();
            float[] d = Hum(t =>
            {
                double p = t * 100.0;
                p -= Math.Floor(p);
                return a.High(p < 0.12 ? 1 : 0, 200) * (0.7f + 0.3f * (float)Math.Sin(Tau * 7 * t));
            });
            for (int k = 0; k < 45; k++) Click(d, r.Next(d.Length), 0.0015f, 0.4f + 0.8f * (float)r.NextDouble(), 9000, r);
            return Finish(d, 0.7f, 1.3f, true);
        }
    }
}
