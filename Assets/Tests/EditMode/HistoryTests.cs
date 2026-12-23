using System;
using System.IO;
using NUnit.Framework;
using PowderGame.Simulation;

namespace PowderGame.Tests
{
    /// <summary>Snapshots, undo and redo, and what a save file keeps.</summary>
    public class HistoryTests
    {
        static int Count(World w, byte t)
        {
            int n = 0;
            for (int i = 0; i < w.N; i++) if (w.Type[i] == t) n++;
            return n;
        }

        static void AssertSame(World a, World b, string when)
        {
            CollectionAssert.AreEqual(a.Type, b.Type);
            CollectionAssert.AreEqual(a.Life, b.Life);
            CollectionAssert.AreEqual(a.Vx, b.Vx);
            CollectionAssert.AreEqual(a.Vy, b.Vy);
            CollectionAssert.AreEqual(a.Shade, b.Shade);
            CollectionAssert.AreEqual(a.Pressure, b.Pressure);
            CollectionAssert.AreEqual(a.AirVx, b.AirVx);
            Assert.AreEqual(a.Fighters.Count, b.Fighters.Count, when);
            for (int k = 0; k < a.Fighters.Count; k++) Assert.AreEqual(a.Fighters[k].X, b.Fighters[k].X, when);
            Assert.AreEqual(a.PlantWater, b.PlantWater, when);
        }

        [Test]
        public void ARestoredWorldRunsExactlyAsItDidTheFirstTime()
        {
            // Every preset, so anything a snapshot forgets shows up as a difference.
            for (int k = 0; k < Presets.Names.Length; k++)
            {
                var w = new World(400, 300, 7);
                Presets.Load(w, k);
                for (int n = 0; n < 90; n++) w.Step();
                Snapshot start = w.Capture();
                for (int n = 0; n < 60; n++) w.Step();
                var first = new World(400, 300);
                first.Restore(w.Capture());
                w.Restore(start);
                for (int n = 0; n < 60; n++) w.Step();
                AssertSame(first, w, Presets.Names[k]);
            }
        }

        [Test]
        public void UndoBringsBackAClearedWorld()
        {
            var w = new World(400, 300, 1);
            Presets.Load(w, 0);
            int glass = Count(w, E.Glass);
            var h = new History();
            Assert.IsFalse(h.Undo(w), "nothing to undo yet");
            h.Push(w);
            w.Clear();
            w.Sun = World.SunLevel.Off;
            Assert.IsTrue(h.Undo(w));
            Assert.AreEqual(glass, Count(w, E.Glass));
            Assert.AreEqual(World.SunLevel.High, w.Sun);
            Assert.IsFalse(h.CanUndo);
        }

        [Test]
        public void UndoReversesAnExplosion()
        {
            var w = new World(400, 300, 1);
            for (int y = 280; y < 300; y++)
            {
                for (int x = 190; x < 210; x++) w.Set(y * 400 + x, E.C4);
                for (int x = 210; x < 260; x++) w.Set(y * 400 + x, E.Wood);
            }
            var h = new History();
            h.Push(w);
            w.Set(279 * 400 + 200, E.Fire);
            for (int n = 0; n < 200; n++) w.Step();
            Assert.AreEqual(0, Count(w, E.C4), "it went off");
            h.Undo(w);
            Assert.AreEqual(400, Count(w, E.C4));
            Assert.AreEqual(1000, Count(w, E.Wood));
            Assert.AreEqual(0, Count(w, E.Fire));
        }

        [Test]
        public void UndoAndRedoStepThroughChanges()
        {
            var w = new World(400, 300, 1);
            var h = new History();
            for (int k = 0; k < 4; k++) { h.Push(w); w.Set(k, E.Wall); }
            for (int k = 3; k >= 1; k--) { h.Undo(w); Assert.AreEqual(k, Count(w, E.Wall)); }
            h.Redo(w);
            Assert.AreEqual(2, Count(w, E.Wall));
            h.Redo(w);
            Assert.AreEqual(3, Count(w, E.Wall));
            h.Undo(w);
            Assert.AreEqual(2, Count(w, E.Wall), "undo after redo");

            h.Push(w);
            w.Set(1000, E.Dirt);
            Assert.IsFalse(h.CanRedo, "a new change drops what was undone");
            h.Undo(w);
            Assert.AreEqual(0, Count(w, E.Dirt));
            Assert.AreEqual(2, Count(w, E.Wall));
        }

        [Test]
        public void HistoryIsLimited()
        {
            foreach (var size in new[] { new[] { 400, 300 }, new[] { 1024, 640 } })
            {
                var w = new World(size[0], size[1], 1);
                var h = new History();
                for (int k = 0; k < History.MaxSteps + 20; k++) { h.Push(w); w.Set(k, E.Wall); }
                int steps = 0;
                while (h.Undo(w)) steps++;
                Assert.GreaterOrEqual(steps, 10);
                Assert.LessOrEqual(steps, History.MaxSteps);
                Assert.AreEqual(History.MaxSteps + 20 - steps, Count(w, E.Wall), "the latest changes are the ones kept");
            }
        }

        [Test]
        public void UndoWorksAfterTheWindowChangedSize()
        {
            var w = new World(400, 300, 1);
            w.Set(299 * 400 + 200, E.Stone);
            var h = new History();
            h.Push(w);
            w.Clear();
            World wide = w.Resized(800, 400);
            h.Undo(wide);
            Assert.AreEqual(E.Stone, wide.At(400, 399), "still on the floor and centred");
            h.Redo(wide);
            Assert.AreEqual(0, wide.Count);
        }

        [Test]
        public void FiguresAreCopiedNotShared()
        {
            var w = new World(400, 300, 1);
            Player p = w.AddPlayer(100, 299);
            w.AddFighter(300, 299);
            p.Hp = 4;
            var h = new History();
            h.Push(w);
            for (int n = 0; n < 30; n++) { w.Players[0].Right = true; w.Step(); }
            w.Players[0].Hp = 1;
            float moved = w.Players[0].X;
            h.Undo(w);
            Assert.AreEqual(100.5f, w.Players[0].X);
            Assert.AreEqual(4, w.Players[0].Hp);
            Assert.AreEqual(300.5f, w.Fighters[0].X);
            h.Redo(w);
            Assert.AreEqual(moved, w.Players[0].X);
        }

        [Test]
        public void SavesKeepTheSunAndOpenSides()
        {
            var w = new World(400, 300, 1);
            w.Sun = World.SunLevel.High;
            w.SidesOpen = true;
            var ms = new MemoryStream();
            w.Save(ms);
            ms.Position = 0;
            var other = new World(400, 300, 2);
            other.Load(ms);
            Assert.AreEqual(World.SunLevel.High, other.Sun);
            Assert.IsTrue(other.SidesOpen);
        }

        /// <summary>A version 4 save, as written before saves held the sun and open sides.</summary>
        static byte[] OldSave()
        {
            var w = new World(400, 300, 1);
            w.Set(299 * 400 + 5, E.Metal);
            var ms = new MemoryStream();
            w.Save(ms);
            byte[] data = ms.ToArray();
            Array.Resize(ref data, data.Length - 2);
            data[4] = 4;
            return data;
        }

        [Test]
        public void OldSavesStillLoad()
        {
            var w = new World(400, 300, 2);
            w.Sun = World.SunLevel.Low;
            w.Load(new MemoryStream(OldSave()));
            Assert.AreEqual(E.Metal, w.At(5, 299));
            Assert.AreEqual(World.SunLevel.Low, w.Sun, "left as it was");
        }

        [Test]
        public void ABrokenSaveChangesNothing()
        {
            byte[] data = OldSave();
            data[4] = 5; // claims to hold a sun and sides that aren't there
            var w = new World(400, 300, 2);
            w.Set(0, E.Dirt);
            bool threw = false;
            try { w.Load(new MemoryStream(data)); } catch (EndOfStreamException) { threw = true; }
            Assert.IsTrue(threw);
            Assert.AreEqual(E.Dirt, w.At(0, 0));
            Assert.AreEqual(E.Empty, w.At(5, 299));
        }

        [Test]
        public void PreviewShowsWhatWasSaved()
        {
            var w = new World(404, 300, 1);
            Presets.Load(w, 3);
            var ms = new MemoryStream();
            w.Save(ms);
            ms.Position = 0;
            int width, height;
            byte[] types = World.ReadPreview(ms, out width, out height);
            Assert.AreEqual(404, width);
            Assert.AreEqual(300, height);
            CollectionAssert.AreEqual(w.Type, types);
        }
    }
}
