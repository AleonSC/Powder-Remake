// What the world sounds like: each step adds up how loud each kind of noise was and
// where it came from. The game turns that into actual sound (see PowderAudio).
using System;

namespace PowderGame.Simulation
{
    /// <summary>Kinds of noise. The first ones happen at a moment; from Fire on, they last as long as their cause.</summary>
    public enum Sound { Explosion, Thunder, Launch, Burst, Thud, Bounce, Punch, Death, Fire, Water, Hiss, Laser, Electric }

    public sealed partial class World
    {
        public const int SoundCount = (int)Sound.Electric + 1;
        const float ThudSpeed = 1.5f; // solid pieces landing slower than this are silent

        /// <summary>How loud each Sound was during the last step; the scale differs from one to another.</summary>
        public readonly float[] Loudness = new float[SoundCount];
        readonly float[] loudnessX = new float[SoundCount];

        void Noise(Sound s, int x, float amount)
        {
            Loudness[(int)s] += amount;
            loudnessX[(int)s] += amount * x;
        }

        /// <summary>Where a sound came from during the last step, on average: -1 (left edge) to 1 (right edge).</summary>
        public float SoundSide(Sound s)
        {
            float sum = Loudness[(int)s];
            return sum > 0 ? Clamp(loudnessX[(int)s] / sum / W * 2 - 1, -1, 1) : 0;
        }

        void ClearSounds()
        {
            Array.Clear(Loudness, 0, SoundCount);
            Array.Clear(loudnessX, 0, SoundCount);
        }
    }
}
