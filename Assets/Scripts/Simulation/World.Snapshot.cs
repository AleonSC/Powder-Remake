// Copies of the whole world: for undo, saving to a file and changing size.
using System;
using System.Collections.Generic;
using System.IO;

namespace PowderGame.Simulation
{
    /// <summary>
    /// The state of a world at one moment. Those read from a save file leave out what a
    /// file doesn't hold (null or zero), and loading them leaves that as it is or resets it.
    /// </summary>
    public sealed class Snapshot
    {
        internal int W, H, Frame, PlantWater;
        internal uint Rng;
        internal byte[] Type, Shade;
        internal short[] Life;
        internal float[] Vx, Vy, AirVx, AirVy, Pressure;
        internal World.SunLevel? Sun;
        internal bool? SidesOpen;
        internal readonly Player[] Players = new Player[World.MaxPlayers];
        internal readonly List<Player> Fighters = new List<Player>();

        /// <summary>Roughly how much memory a snapshot of a world this size takes.</summary>
        internal static long Bytes(World w) { return w.N * 12L + w.AN * 12L; }
    }

    public sealed partial class World
    {
        /// <summary>Copies everything about the world, reusing an old snapshot's memory if one is given.</summary>
        public Snapshot Capture(Snapshot reuse = null)
        {
            Snapshot s = reuse;
            if (s == null || s.W != W || s.H != H || s.AirVx == null || s.Shade == null)
            {
                s = new Snapshot
                {
                    W = W, H = H, Type = new byte[N], Shade = new byte[N], Life = new short[N], Vx = new float[N], Vy = new float[N],
                    AirVx = new float[AN], AirVy = new float[AN], Pressure = new float[AN],
                };
            }
            Array.Copy(Type, s.Type, N);
            Array.Copy(Shade, s.Shade, N);
            Array.Copy(Life, s.Life, N);
            Array.Copy(Vx, s.Vx, N);
            Array.Copy(Vy, s.Vy, N);
            Array.Copy(AirVx, s.AirVx, AN);
            Array.Copy(AirVy, s.AirVy, AN);
            Array.Copy(Pressure, s.Pressure, AN);
            for (int k = 0; k < MaxPlayers; k++) s.Players[k] = Players[k] != null ? Players[k].Clone() : null;
            s.Fighters.Clear();
            foreach (Player f in Fighters) s.Fighters.Add(f.Clone());
            s.Frame = Frame;
            s.Rng = rng;
            s.PlantWater = PlantWater;
            s.Sun = Sun;
            s.SidesOpen = SidesOpen;
            return s;
        }

        /// <summary>
        /// Puts the world back as it was. Snapshots of a different size are anchored to the
        /// floor and centred horizontally; anything that doesn't fit is cropped.
        /// </summary>
        public void Restore(Snapshot s)
        {
            Clear();
            ClearAir();
            Array.Clear(stamp, 0, N); // the frame number may be going back
            int ox = (W - s.W) / 2, oy = H - s.H;
            int from = Math.Max(0, -ox), n = Math.Min(s.W, W - ox) - from;
            if (s.Shade == null) for (int i = 0; i < N; i++) Shade[i] = (byte)Rnd(256);
            for (int y = Math.Max(0, oy); y < H; y++)
            {
                int src = (y - oy) * s.W + from, dst = y * W + from + ox;
                Array.Copy(s.Type, src, Type, dst, n);
                Array.Copy(s.Life, src, Life, dst, n);
                Array.Copy(s.Vx, src, Vx, dst, n);
                Array.Copy(s.Vy, src, Vy, dst, n);
                if (s.Shade != null) Array.Copy(s.Shade, src, Shade, dst, n);
            }
            for (int i = 0; i < N; i++) if (Type[i] != 0) Count++;
            if (s.AirVx != null && s.W == W && s.H == H)
            {
                Array.Copy(s.AirVx, AirVx, AN);
                Array.Copy(s.AirVy, AirVy, AN);
                Array.Copy(s.Pressure, Pressure, AN);
            }
            for (int k = 0; k < MaxPlayers; k++)
            {
                Player p = s.Players[k] != null ? s.Players[k].Clone() : null;
                if (p != null && Place(p, ox, oy)) Players[k] = p;
            }
            foreach (Player f in s.Fighters)
            {
                Player p = f.Clone();
                if (Place(p, ox, oy)) Fighters.Add(p);
            }
            PlantWater = s.PlantWater;
            if (s.Frame != 0) { Frame = s.Frame; rng = s.Rng; }
            if (s.Sun.HasValue) Sun = s.Sun.Value;
            if (s.SidesOpen.HasValue) SidesOpen = s.SidesOpen.Value;
            ComputeSunlight(); // so shadows are right even while paused
        }

        /// <summary>
        /// A copy of this world at a new size. Contents stay anchored to the floor and
        /// centred horizontally; anything that no longer fits is cropped.
        /// </summary>
        public World Resized(int width, int height)
        {
            var copy = new World(width, height);
            copy.Restore(Capture());
            return copy;
        }

        /// <summary>Shifts a figure by (ox, oy); false if its body no longer fits in the world.</summary>
        bool Place(Player p, int ox, int oy)
        {
            p.X += ox;
            p.Y += oy;
            int px = (int)Math.Floor(p.X), py = (int)Math.Floor(p.Y);
            return px - Player.HalfWidth >= 0 && px + Player.HalfWidth < W && py - Player.Height + 1 >= 0 && py < H;
        }

        // -------------------------------------------------------------- files

        const int SaveMagic = 0x52445750; // "PWDR"
        const int SaveVersion = 5; // 2 added players, 3 fighters, 4 plant water, 5 sun and open sides

        public void Save(Stream stream)
        {
            using (var w = new BinaryWriter(stream, System.Text.Encoding.UTF8, true))
            {
                w.Write(SaveMagic);
                w.Write(SaveVersion);
                w.Write(W);
                w.Write(H);
                w.Write(Type);
                for (int i = 0; i < N; i++) w.Write(Life[i]);
                for (int i = 0; i < N; i++) w.Write(Vx[i]);
                for (int i = 0; i < N; i++) w.Write(Vy[i]);
                for (int s = 0; s < MaxPlayers; s++)
                {
                    Player p = Players[s];
                    w.Write(p != null);
                    if (p == null) continue;
                    w.Write(p.X);
                    w.Write(p.Y);
                    w.Write(p.Held);
                }
                w.Write(Fighters.Count);
                foreach (Player f in Fighters)
                {
                    w.Write(f.X);
                    w.Write(f.Y);
                    w.Write(f.Hp);
                }
                w.Write(PlantWater);
                w.Write((byte)Sun);
                w.Write(SidesOpen);
            }
        }

        /// <summary>Loads a save made at any size (see Restore). A bad file throws and changes nothing.</summary>
        public void Load(Stream stream) { Restore(ReadSave(stream)); }

        /// <summary>Reads a save file, to be put into a world with Restore.</summary>
        public static Snapshot ReadSave(Stream stream)
        {
            using (var r = new BinaryReader(stream, System.Text.Encoding.UTF8, true))
            {
                var s = new Snapshot();
                int version = ReadStart(r, out s.W, out s.H, out s.Type);
                int n = s.Type.Length;
                s.Life = new short[n];
                s.Vx = new float[n];
                s.Vy = new float[n];
                for (int i = 0; i < n; i++) s.Life[i] = r.ReadInt16();
                for (int i = 0; i < n; i++) s.Vx[i] = r.ReadSingle();
                for (int i = 0; i < n; i++) s.Vy[i] = r.ReadSingle();
                if (version >= 2)
                {
                    for (int k = 0; k < MaxPlayers; k++)
                    {
                        if (!r.ReadBoolean()) continue;
                        s.Players[k] = new Player { X = r.ReadSingle(), Y = r.ReadSingle(), Held = r.ReadByte() };
                    }
                }
                if (version >= 3)
                {
                    int count = r.ReadInt32();
                    if (count < 0 || count > MaxFighters) throw new InvalidDataException("Bad fighter count");
                    for (int k = 0; k < count; k++)
                    {
                        s.Fighters.Add(new Player
                        {
                            X = r.ReadSingle(), Y = r.ReadSingle(), Hp = r.ReadInt32(),
                            Fighter = true, Speed = FighterSpeed,
                        });
                    }
                }
                if (version >= 4) s.PlantWater = r.ReadInt32();
                if (version >= 5)
                {
                    byte sun = r.ReadByte();
                    if (sun > (byte)SunLevel.High) throw new InvalidDataException("Bad sun level");
                    s.Sun = (SunLevel)sun;
                    s.SidesOpen = r.ReadBoolean();
                }
                return s;
            }
        }

        /// <summary>Reads just enough of a save file to draw a picture of it: its size and the material of every dot.</summary>
        public static byte[] ReadPreview(Stream stream, out int width, out int height)
        {
            using (var r = new BinaryReader(stream, System.Text.Encoding.UTF8, true))
            {
                byte[] types;
                ReadStart(r, out width, out height, out types);
                return types;
            }
        }

        static int ReadStart(BinaryReader r, out int w, out int h, out byte[] types)
        {
            if (r.ReadInt32() != SaveMagic) throw new InvalidDataException("Not a save file");
            int version = r.ReadInt32();
            w = r.ReadInt32();
            h = r.ReadInt32();
            if (version < 1 || version > SaveVersion || w <= 0 || h <= 0 || w > 8192 || h > 8192)
                throw new InvalidDataException("Incompatible save file");
            types = r.ReadBytes(w * h);
            if (types.Length != w * h) throw new EndOfStreamException();
            return version;
        }
    }
}
