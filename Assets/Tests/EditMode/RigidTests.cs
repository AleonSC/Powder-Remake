using NUnit.Framework;
using PowderGame.Simulation;

namespace PowderGame.Tests
{
    public class RigidTests
    {
        const int W = World.DefaultWidth, H = World.DefaultHeight;

        static int Count(World w, byte t)
        {
            int n = 0;
            for (int i = 0; i < w.N; i++) if (w.Type[i] == t) n++;
            return n;
        }

        static void Run(World w, int steps)
        {
            for (int k = 0; k < steps; k++) w.Step();
        }

        static void Fill(World w, int x0, int x1, int y0, int y1, byte t)
        {
            for (int y = y0; y < y1; y++) for (int x = x0; x < x1; x++) w.Set(y * W + x, t);
        }

        static int Bottom(World w, byte t)
        {
            int b = -1;
            for (int i = 0; i < w.N; i++) if (w.Type[i] == t && i / W > b) b = i / W;
            return b;
        }

        [Test]
        public void FallsWithGravityAndLands()
        {
            var w = new World(1);
            Fill(w, 190, 210, 50, 55, E.Metal);
            Run(w, 20);
            Assert.Greater(Bottom(w, E.Metal), 54 + 25, "accelerating, faster than a dot a frame");
            Run(w, 100);
            Assert.AreEqual(H - 1, Bottom(w, E.Metal));
            Assert.AreEqual(100, Count(w, E.Metal));
        }

        [Test]
        public void WeldedToABlockItHangs()
        {
            var w = new World(2);
            w.Set(49 * W + 200, E.Wall);
            Fill(w, 190, 210, 50, 55, E.Metal);
            Run(w, 100);
            Assert.AreEqual(54, Bottom(w, E.Metal));
        }

        [Test]
        public void RestsOnAPile()
        {
            var w = new World(3);
            Fill(w, 150, 250, 280, H, E.Dirt);
            Fill(w, 190, 210, 100, 105, E.Metal);
            Run(w, 200);
            Assert.Less(Bottom(w, E.Metal), 280, "sitting on the dirt");
        }

        [Test]
        public void MetalSinksThroughWater()
        {
            var w = new World(4);
            Fill(w, 98, 100, 200, H, E.Wall);
            Fill(w, 300, 302, 200, H, E.Wall);
            Fill(w, 100, 300, 250, H, E.Water);
            Fill(w, 190, 210, 150, 155, E.Metal);
            int water = Count(w, E.Water);
            Run(w, 300);
            Assert.AreEqual(H - 1, Bottom(w, E.Metal), "sank to the bottom");
            Assert.AreEqual(water, Count(w, E.Water), "the water it pushed aside is all still there");
        }

        [Test]
        public void WoodAndIceFloat()
        {
            var w = new World(5);
            Fill(w, 98, 100, 200, H, E.Wall);
            Fill(w, 300, 302, 200, H, E.Wall);
            Fill(w, 100, 300, 250, H, E.Water);
            Fill(w, 120, 140, 150, 155, E.Wood);
            Fill(w, 220, 240, 150, 155, E.Ice);
            Run(w, 300);
            Assert.Greater(Bottom(w, E.Wood), 249, "wood floats partly under...");
            Assert.Less(Bottom(w, E.Wood), 254, "...and partly out of the water");
            Assert.Less(Bottom(w, E.Ice), 260, "so does ice (which also freezes some of the water under it)");
        }

        [Test]
        public void FallsOutOfAnOpenWorld()
        {
            var w = new World(6) { SidesOpen = true };
            Fill(w, 190, 210, 50, 55, E.Metal);
            Run(w, 200);
            Assert.AreEqual(0, Count(w, E.Metal));
        }

        [Test]
        public void GlassBoxCarriesItsWaterDown()
        {
            var w = new World(7);
            Fill(w, 150, 152, 100, 140, E.Glass);
            Fill(w, 180, 182, 100, 140, E.Glass);
            Fill(w, 150, 182, 140, 142, E.Glass);
            Fill(w, 152, 180, 120, 140, E.Water);
            int water = Count(w, E.Water);
            Run(w, 300);
            Assert.AreEqual(H - 1, Bottom(w, E.Glass), "the box landed");
            int inside = 0;
            for (int y = 0; y < H; y++)
                for (int x = 152; x < 180; x++)
                    if (w.Type[y * W + x] == E.Water) inside++;
            Assert.Greater(inside, water * 8 / 10, "with most of its water still in it (some sloshes out on landing)");
        }

        /// <summary>A 200-wide walled pool with its surface at row 200.</summary>
        static World Pool(uint seed)
        {
            var w = new World(seed);
            Fill(w, 98, 100, 100, H, E.Wall);
            Fill(w, 300, 302, 100, H, E.Wall);
            Fill(w, 100, 300, 200, H, E.Water);
            return w;
        }

        /// <summary>An open-topped (or closed) box with walls 2 thick, inside columns x0..x1 and rows y0..y1.</summary>
        static void Hull(World w, int x0, int x1, int y0, int y1, byte t, bool lid)
        {
            Fill(w, x0, x1, y1 - 2, y1, t);
            Fill(w, x0, x0 + 2, y0, y1, t);
            Fill(w, x1 - 2, x1, y0, y1, t);
            if (lid) Fill(w, x0, x1, y0, y0 + 2, t);
        }

        static int WaterInside(World w, int x0, int x1, byte shell)
        {
            int top = H, n = 0;
            for (int i = w.N - 1; i >= 0; i--) if (w.Type[i] == shell) top = i / W;
            for (int y = top; y < Bottom(w, shell); y++)
                for (int x = x0 + 2; x < x1 - 2; x++) if (w.Type[y * W + x] == E.Water) n++;
            return n;
        }

        [Test]
        public void SubmergedWoodAndIceRise()
        {
            foreach (byte t in new[] { E.Wood, E.Ice })
            {
                var w = Pool(8);
                Fill(w, 190, 210, 230, 235, t);
                int start = Bottom(w, t);
                Run(w, 200);
                Assert.Less(Bottom(w, t), start - 5, Elements.Defs[t].Key + " bobs up");
            }
        }

        [Test]
        public void WaterSlowsSinkingMetal()
        {
            var w = Pool(9);
            Fill(w, 185, 215, 130, 140, E.Metal);
            while (Bottom(w, E.Metal) < 230) w.Step();
            int row = Bottom(w, E.Metal);
            Run(w, 10);
            Assert.Greater(Bottom(w, E.Metal), row, "still sinking");
            Assert.Less(Bottom(w, E.Metal), row + 25, "but nowhere near as fast as it fell");
        }

        [Test]
        public void SealedBoxFloatsAndStaysDry()
        {
            var w = Pool(10);
            Hull(w, 180, 220, 120, 150, E.Glass, true);
            int water = Count(w, E.Water);
            Run(w, 300);
            Assert.AreEqual(0, WaterInside(w, 180, 220, E.Glass), "nothing leaks through the glass");
            Assert.Greater(Bottom(w, E.Glass), 200, "sitting in the water");
            Assert.Less(Bottom(w, E.Glass), 230, "but afloat");
            Assert.AreEqual(water, Count(w, E.Water));
        }

        [Test]
        public void MetalBoatFloatsUntilOverloaded()
        {
            var w = Pool(11);
            Hull(w, 170, 230, 170, 198, E.Metal, false);
            int water = Count(w, E.Water);
            Run(w, 300);
            Assert.Less(Bottom(w, E.Metal), 220, "afloat");
            Assert.AreEqual(0, WaterInside(w, 170, 230, E.Metal), "and dry");
            for (int k = 0; k < 600; k++)
            {
                if (k < 300) w.Brush(200, 140, 4, E.Sand, 0, 1);
                w.Step();
            }
            Assert.AreEqual(H - 1, Bottom(w, E.Metal), "sunk by its load");
            Assert.AreEqual(water, Count(w, E.Water), "every drop it pushed aside is still there");
        }

        [Test]
        public void BoxFullOfSandFalls()
        {
            var w = new World(12);
            Hull(w, 150, 250, 100, 150, E.Metal, true);
            Fill(w, 152, 248, 102, 148, E.Sand);
            Run(w, 150);
            Assert.AreEqual(H - 1, Bottom(w, E.Metal));
        }
    }
}
