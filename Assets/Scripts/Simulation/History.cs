// Undo and redo: snapshots of the world from just before each thing the user did.
using System;
using System.Collections.Generic;

namespace PowderGame.Simulation
{
    public sealed class History
    {
        /// <summary>Most steps kept; fewer for very large worlds, to stay within MaxBytes.</summary>
        public const int MaxSteps = 50;
        const int MinSteps = 10;
        const long MaxBytes = 128L << 20;

        readonly List<Snapshot> undo = new List<Snapshot>(), redo = new List<Snapshot>();
        Snapshot spare; // memory of a snapshot no longer needed, for the next one

        public bool CanUndo { get { return undo.Count > 0; } }
        public bool CanRedo { get { return redo.Count > 0; } }

        /// <summary>Call just before the user changes the world.</summary>
        public void Push(World w)
        {
            Push(w, w.Capture(TakeSpare()));
        }

        /// <summary>Like Push(w), for a snapshot taken earlier.</summary>
        public void Push(World w, Snapshot before)
        {
            if (redo.Count > 0) spare = redo[0];
            redo.Clear();
            undo.Add(before);
            long limit = Math.Min(MaxSteps, Math.Max(MinSteps, MaxBytes / Snapshot.Bytes(w)));
            while (undo.Count > limit)
            {
                spare = undo[0];
                undo.RemoveAt(0);
            }
        }

        /// <summary>Goes back to before the last change. Returns false if there is nothing to undo.</summary>
        public bool Undo(World w) { return Move(w, undo, redo); }

        /// <summary>Goes forward again after an undo. Returns false if there is nothing to redo.</summary>
        public bool Redo(World w) { return Move(w, redo, undo); }

        bool Move(World w, List<Snapshot> from, List<Snapshot> to)
        {
            if (from.Count == 0) return false;
            Snapshot s = from[from.Count - 1];
            from.RemoveAt(from.Count - 1);
            to.Add(w.Capture(TakeSpare()));
            w.Restore(s);
            spare = s;
            return true;
        }

        Snapshot TakeSpare()
        {
            Snapshot s = spare;
            spare = null;
            return s;
        }
    }
}
