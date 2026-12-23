using System;
using NUnit.Framework;
using PowderGame.Simulation;

namespace PowderGame.Tests
{
    public class SoundTests
    {
        /// <summary>Steps the world and returns how loud each sound got, added up.</summary>
        static float[] Listen(World w, int steps)
        {
            var total = new float[World.SoundCount];
            for (int n = 0; n < steps; n++)
            {
                w.Step();
                for (int k = 0; k < total.Length; k++) total[k] += w.Loudness[k];
            }
            return total;
        }

        static void Fill(World w, int x0, int x1, int y0, int y1, byte t)
        {
            for (int y = y0; y < y1; y++) for (int x = x0; x < x1; x++) w.Set(y * w.W + x, t);
        }

        static float Of(float[] total, Sound s) { return total[(int)s]; }

        [Test]
        public void AStillWorldIsSilent()
        {
            var w = new World(400, 300, 1);
            Fill(w, 0, 400, 290, 300, E.Water);
            Fill(w, 100, 120, 280, 300, E.Metal);
            Listen(w, 300); // settle
            float[] total = Listen(w, 120);
            for (int k = 0; k < total.Length; k++) Assert.AreEqual(0f, total[k], ((Sound)k).ToString());
        }

        [Test]
        public void BiggerExplosionsAreLouder()
        {
            var loud = new float[2];
            byte[] charges = { E.Gunpowder, E.C4 };
            for (int k = 0; k < 2; k++)
            {
                var w = new World(400, 300, 1);
                w.Set(299 * 400 + 300, charges[k]);
                w.Life[299 * 400 + 300] = 1; // lit
                w.Step();
                loud[k] = w.Loudness[(int)Sound.Explosion];
                Assert.IsTrue(Math.Abs(w.SoundSide(Sound.Explosion) - 0.5f) < 0.01f, "heard from where it happened");
                w.Step();
                Assert.AreEqual(0f, w.Loudness[(int)Sound.Explosion], "heard once");
            }
            Assert.Greater(loud[0], 0);
            Assert.Greater(loud[1], loud[0] * 5);
        }

        [Test]
        public void FallingWaterIsHeard()
        {
            var w = new World(400, 300, 1);
            Fill(w, 180, 220, 100, 120, E.Water);
            Assert.Greater(Of(Listen(w, 60), Sound.Water), 100);
        }

        [Test]
        public void FireCracklesAndHissesInWater()
        {
            var w = new World(400, 300, 1);
            Fill(w, 180, 220, 280, 300, E.Wood);
            Fill(w, 180, 220, 270, 280, E.Fire);
            float[] burning = Listen(w, 60);
            Assert.Greater(Of(burning, Sound.Fire), 100);
            Assert.AreEqual(0f, Of(burning, Sound.Hiss));
            Fill(w, 150, 250, 200, 230, E.Water);
            Assert.Greater(Of(Listen(w, 90), Sound.Hiss), 5);
        }

        [Test]
        public void SolidPiecesThudOnceWhenTheyLand()
        {
            var w = new World(400, 300, 1);
            Fill(w, 100, 130, 200, 210, E.Metal);
            int thuds = 0;
            for (int n = 0; n < 200; n++)
            {
                w.Step();
                if (w.Loudness[(int)Sound.Thud] > 0) thuds++;
            }
            Assert.AreEqual(1, thuds);
        }

        [Test]
        public void LightningLasersFireworksAndFightsAreHeard()
        {
            var w = new World(400, 300, 1);
            Fill(w, 100, 280, 290, 300, E.Metal);
            w.Set(100 * 400 + 200, E.Thunder);
            w.Set(299 * 400 + 50, E.Fireworks);
            Fill(w, 45, 56, 290, 299, E.Fire);
            w.Set(100 * 400 + 300, E.Laser);
            w.InitParticle(100 * 400 + 300, E.Laser, 1, 0);
            float[] total = Listen(w, 120);
            foreach (Sound s in new[] { Sound.Thunder, Sound.Electric, Sound.Launch, Sound.Burst, Sound.Laser })
                Assert.Greater(Of(total, s), 0, s.ToString());

            var arena = new World(400, 300, 1);
            arena.AddPlayer(200, 299);
            for (int k = 0; k < 4; k++) arena.AddFighter(180 + k * 12, 299);
            total = Listen(arena, 900);
            Assert.Greater(Of(total, Sound.Punch), 0);
            Assert.Greater(Of(total, Sound.Death), 0);
        }
    }
}
