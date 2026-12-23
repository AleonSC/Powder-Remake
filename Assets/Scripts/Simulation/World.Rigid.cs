// Rigid solids: connected pieces of metal, glass, wood and ice move as one,
// keeping their shape, unless they are welded to a fixed anchor (BLOCK or
// another fixed thing such as a torch, fan or tree) or resting on something.
// They carry whatever sits in their hollows, and float or sink by weight against
// the liquid they displace, so wood bobs up, ice floats low, and a hollow metal
// hull is a boat until it fills up.
using System;

namespace PowderGame.Simulation
{
    public sealed partial class World
    {
        const float MaxRigidSpeed = 8;
        const float LiquidDrag = 0.06f, LiquidDragSquared = 0.04f; // slowing per frame when fully under
        const int SpillWidth = 24; // columns on either side of a hull that the liquid it pushes aside spreads over

        // Body cells carry the piece's speed (down is positive) in Vy and the fraction of a
        // dot it still has to move in Vx.
        int[] rigidBody, rigidCargo, rigidQueue;
        int rigidId, rigidCells;

        // The piece being moved: its own cells first (bodyN of them), then its cargo.
        int[] piece = new int[1024];
        Dot[] pieceDots = new Dot[1024];
        int bodyN, pieceN, pieceX0, pieceX1, pieceY0, pieceY1;
        int[] rowLeft, rowRight, rowCount;

        // Liquid and gas pushed aside by a move, and the surfaces next to the piece it can go to.
        Dot[] pushed = new Dot[256];
        int[] vacated = new int[256];
        readonly int[] spillX = new int[2 * SpillWidth], spillY = new int[2 * SpillWidth];

        struct Dot
        {
            public byte Type, Shade;
            public short Life;
            public float Vx, Vy;
        }

        static bool IsRigid(byte t) { return t == E.Metal || t == E.Glass || t == E.Wood || t == E.Ice; }

        /// <summary>Things a rigid piece can be welded to: blocks and any other fixed material.</summary>
        static bool IsAnchor(byte t) { return t == E.Wall || (State[t] == MoveState.Static && !IsRigid(t)); }

        void StepRigid()
        {
            if (rigidCells == 0) return;
            if (rigidBody == null)
            {
                rigidBody = new int[N];
                rigidCargo = new int[N];
                rigidQueue = new int[N];
                rowLeft = new int[H];
                rowRight = new int[H];
                rowCount = new int[H];
            }
            int firstId = rigidId; // bodies gathered this frame get ids above this
            for (int i = 0; i < N; i++)
            {
                if (IsRigid(Type[i]) && rigidBody[i] <= firstId) MoveBody(i);
            }
        }

        bool InPiece(int c) { return rigidBody[c] == rigidId || rigidCargo[c] == rigidId; }

        /// <summary>Gathers the piece containing start and lets it fall, sink or float.</summary>
        void MoveBody(int start)
        {
            int id = ++rigidId;
            int head = 0, tail = 0;
            rigidQueue[tail++] = start;
            rigidBody[start] = id;
            pieceX0 = W; pieceX1 = -1; pieceY0 = H; pieceY1 = -1;
            bool anchored = false, wet = false, stands = false;
            float weight = 0, momentum = 0, fraction = 0;
            while (head < tail)
            {
                int c = rigidQueue[head++], x = c % W, y = c / W;
                float d = Dens[Type[c]];
                weight += d;
                momentum += d * Vy[c];
                fraction += Vx[c];
                if (x < pieceX0) pieceX0 = x;
                if (x > pieceX1) pieceX1 = x;
                if (y < pieceY0) pieceY0 = y;
                if (y > pieceY1) pieceY1 = y;
                if (y == H - 1 && !SidesOpen) stands = true;
                for (int k = 0; k < 8; k++)
                {
                    int nx = x + DX8[k], ny = y + DY8[k];
                    if (nx < 0 || nx >= W || ny < 0 || ny >= H) continue;
                    int n = ny * W + nx;
                    byte nt = Type[n];
                    if (IsRigid(nt))
                    {
                        if (rigidBody[n] != id) { rigidBody[n] = id; rigidQueue[tail++] = n; }
                    }
                    else if (IsAnchor(nt)) anchored = true;
                    else if (State[nt] == MoveState.Liquid) wet = true;
                }
            }
            float speed = momentum / weight; // pieces that touch share their momentum
            fraction /= tail;
            if (anchored || (stands && !wet))
            {
                if (speed != 0 || fraction != 0) SetMotion(rigidQueue, tail, 0, 0);
                return;
            }

            bodyN = pieceN = tail;
            if (piece.Length < tail) { piece = new int[tail * 2]; pieceDots = new Dot[tail * 2]; }
            Array.Copy(rigidQueue, piece, tail);
            weight += LoadCargo(wet);
            if (speed == 0 && !wet && !CanShift(1)) return; // resting on something

            float lift = 0, wetness = 0, rowWeight = 0;
            if (wet) lift = Buoyancy(weight, out wetness, out rowWeight);
            float net = weight - lift;
            if (wetness < 1 && Math.Abs(net) <= rowWeight * 0.5f && Math.Abs(speed) < 0.5f)
            {
                if (speed != 0 || fraction != 0) SetMotion(piece, bodyN, 0, 0); // afloat
                return;
            }
            speed += net / (weight + lift) * FallGravity; // the liquid around it has to be moved too
            speed -= wetness * (LiquidDrag * speed + LiquidDragSquared * speed * Math.Abs(speed));
            speed = Clamp(speed, -MaxRigidSpeed, MaxRigidSpeed);
            fraction += speed;
            int steps = (int)fraction, dir = steps < 0 ? -1 : 1;
            fraction -= steps;
            for (int k = Math.Abs(steps); k > 0; k--)
            {
                if (!CanShift(dir))
                {
                    // Landed, or caught up with something falling more slowly.
                    bool caughtUp = dir > 0 && blocker >= 0 && Falling(blocker);
                    if (!caughtUp && speed >= ThudSpeed) Noise(Sound.Thud, (pieceX0 + pieceX1) / 2, weight * speed);
                    speed = caughtUp ? Math.Min(speed, Vy[blocker]) : 0;
                    fraction = 0;
                    break;
                }
                Shift(dir, speed);
            }
            SetMotion(piece, bodyN, speed, fraction);
        }

        void SetMotion(int[] cells, int count, float speed, float fraction)
        {
            for (int k = 0; k < count; k++) { Vy[cells[k]] = speed; Vx[cells[k]] = fraction; }
        }

        /// <summary>
        /// Adds what the piece carries: everything loose (air included) in its hollows, down
        /// to its floor, and in liquid also any powder piled on it. Returns the cargo's weight.
        /// </summary>
        float LoadCargo(bool piles)
        {
            for (int y = pieceY0; y <= pieceY1; y++) { rowLeft[y] = W; rowRight[y] = -1; }
            for (int k = 0; k < bodyN; k++)
            {
                int x = piece[k] % W, y = piece[k] / W;
                if (x < rowLeft[y]) rowLeft[y] = x;
                if (x > rowRight[y]) rowRight[y] = x;
            }
            float weight = 0;
            for (int y = pieceY1 - 1; y >= 0; y--)
            {
                bool above = y < pieceY0, any = false;
                if (above && !piles) break;
                int x0 = piles ? pieceX0 : rowLeft[y] + 1, x1 = piles ? pieceX1 : rowRight[y] - 1;
                for (int x = x0; x <= x1; x++)
                {
                    int c = y * W + x;
                    if (rigidBody[c] == rigidId || !InPiece(c + W)) continue;
                    byte t = Type[c];
                    if (State[t] == MoveState.Static) continue;
                    bool hollow = !above && x > rowLeft[y] && x < rowRight[y];
                    if (!hollow && !(piles && State[t] == MoveState.Powder && Vy[c] == 0)) continue;
                    rigidCargo[c] = rigidId;
                    if (pieceN == piece.Length)
                    {
                        Array.Resize(ref piece, pieceN * 2);
                        Array.Resize(ref pieceDots, pieceN * 2);
                    }
                    piece[pieceN++] = c;
                    weight += Dens[t];
                    any = true;
                }
                if (above)
                {
                    if (!any) break;
                    pieceY0 = y;
                }
            }
            return weight;
        }

        /// <summary>
        /// Weight of the liquid the piece displaces, judged row by row from what is on either
        /// side of it. Also gives the share of the piece that is under, and the displacement
        /// of its widest row (floating is only accurate to half a row).
        /// </summary>
        float Buoyancy(float weight, out float wetness, out float rowWeight)
        {
            for (int y = pieceY0; y <= pieceY1; y++) { rowLeft[y] = W; rowRight[y] = -1; rowCount[y] = 0; }
            bool liquidAbove = false, liquidBelow = false;
            float dens = 0;
            for (int k = 0; k < pieceN; k++)
            {
                int c = piece[k], x = c % W, y = c / W;
                rowCount[y]++;
                if (x < rowLeft[y]) rowLeft[y] = x;
                if (x > rowRight[y]) rowRight[y] = x;
                if (y > 0 && State[Type[c - W]] == MoveState.Liquid && !InPiece(c - W)) { liquidAbove = true; dens = Dens[Type[c - W]]; }
                if (y < H - 1 && State[Type[c + W]] == MoveState.Liquid && !InPiece(c + W)) { liquidBelow = true; dens = Dens[Type[c + W]]; }
            }
            float lift = 0, under = 0, last = -1;
            int unknown = 0, widest = 0;
            for (int y = pieceY0; y <= pieceY1; y++)
            {
                if (rowCount[y] > widest) widest = rowCount[y];
                int wet = 0, dry = 0;
                for (int s = 0; s < 2; s++)
                {
                    byte t = s == 0 ? At(rowLeft[y] - 1, y) : At(rowRight[y] + 1, y);
                    if (State[t] == MoveState.Liquid) { wet++; dens = Dens[t]; }
                    else if (t != E.Out && Open(t)) dry++;
                }
                if (wet + dry > 0) last = (float)wet / (wet + dry);
                if (last < 0) { unknown += rowCount[y]; continue; } // hemmed in: goes by the first row that isn't
                if (unknown > 0) { lift += unknown * last * dens; under += unknown * last; unknown = 0; }
                lift += rowCount[y] * last * dens;
                under += rowCount[y] * last;
            }
            rowWeight = widest * dens;
            if (last < 0) // hemmed in all the way down, like a cork in a pipe
            {
                if (liquidAbove) { lift = pieceN * dens; under = pieceN; }
                else if (liquidBelow) { lift = Math.Min(weight, pieceN * dens); under = pieceN; }
            }
            wetness = under / pieceN;
            return lift;
        }

        int blocker; // what stopped the last CanShift, or -1 for the edge of the world

        /// <summary>Whether the piece can move one dot down (dir 1) or up (-1): only gas or liquid in the way.</summary>
        bool CanShift(int dir)
        {
            for (int k = 0; k < pieceN; k++)
            {
                int c = piece[k] + dir * W;
                if (c < 0 || c >= N)
                {
                    if (dir > 0 && SidesOpen) continue;
                    blocker = -1;
                    return false;
                }
                if (Open(Type[c]) || State[Type[c]] == MoveState.Liquid || InPiece(c)) continue;
                blocker = c;
                return false;
            }
            return true;
        }

        /// <summary>
        /// Moves the piece and its cargo one dot. Liquid under a sinking piece is pushed out
        /// to the surface on either side of it; anything else fills the space it leaves behind.
        /// </summary>
        void Shift(int dir, float speed)
        {
            int pushedN = 0, vacatedN = 0;
            for (int k = 0; k < pieceN; k++)
            {
                int c = piece[k];
                pieceDots[k] = Take(c);
                int to = c + dir * W, from = c - dir * W;
                if (to < N && Type[to] != 0 && !InPiece(to))
                {
                    if (pushedN == pushed.Length) Array.Resize(ref pushed, pushedN * 2);
                    pushed[pushedN++] = Take(to);
                }
                if (from >= 0 && from < N && InPiece(from)) continue;
                if (vacatedN == vacated.Length) Array.Resize(ref vacated, vacatedN * 2);
                vacated[vacatedN++] = c;
            }
            for (int k = 0; k < pieceN; k++) { Type[piece[k]] = 0; }
            for (int k = 0; k < pieceN; k++) { if (piece[k] + dir * W < N) Type[piece[k] + dir * W] = 0; }

            int bodyLeft = 0, left = 0;
            for (int k = 0; k < pieceN; k++)
            {
                int c = piece[k] + dir * W;
                if (c >= N) continue; // out of an open world
                Put(c, pieceDots[k]);
                if (k < bodyN) { rigidBody[c] = rigidId; rigidCargo[c] = 0; bodyLeft++; }
                else { rigidCargo[c] = rigidId; rigidBody[c] = 0; }
                piece[left++] = c;
            }
            for (int k = 0; k < vacatedN; k++)
            {
                rigidBody[vacated[k]] = rigidCargo[vacated[k]] = 0;
                Del(vacated[k]);
            }
            bodyN = bodyLeft;
            pieceN = left;
            pieceY0 += dir;
            pieceY1 = Math.Min(H - 1, pieceY1 + dir);

            int spills = pushedN > 0 && dir > 0 && pieceN > 0 ? FindSpills() : 0;
            for (int k = 0; k < pushedN; k++)
            {
                Dot d = pushed[k];
                d.Vx = d.Vy = 0;
                if (State[d.Type] == MoveState.Liquid && Spill(d, spills, speed)) continue;
                while (vacatedN > 0 && Type[vacated[vacatedN - 1]] != 0) vacatedN--;
                if (vacatedN > 0) Put(vacated[--vacatedN], d);
            }
        }

        /// <summary>Lists the open cells on top of the liquid within reach on either side of the piece's bottom row.</summary>
        int FindSpills()
        {
            int y = pieceY1, l = W, r = -1, n = 0;
            for (int k = 0; k < pieceN; k++)
            {
                if (piece[k] / W != y) continue;
                l = Math.Min(l, piece[k] % W);
                r = Math.Max(r, piece[k] % W);
            }
            for (int s = -1; s <= 1; s += 2)
            {
                int found = 0;
                for (int k = 1; found < SpillWidth; k++)
                {
                    int x = s < 0 ? l - k : r + k;
                    byte t = At(x, y);
                    if (t == E.Out || !(Open(t) || State[t] == MoveState.Liquid)) break;
                    int top = y;
                    while (top >= 0 && State[Type[top * W + x]] == MoveState.Liquid) top--;
                    if (top < 0 || Type[top * W + x] != 0 || InPiece(top * W + x)) continue;
                    spillX[n] = x;
                    spillY[n++] = top;
                    found++;
                }
            }
            return n;
        }

        /// <summary>Puts a pushed-aside drop on the lowest nearby surface; a fast piece throws some of it up.</summary>
        bool Spill(Dot d, int spills, float speed)
        {
            int best = -1;
            for (int k = 0; k < spills; k++) if (spillY[k] >= 0 && (best < 0 || spillY[k] > spillY[best])) best = k;
            if (best < 0) return false;
            int x = spillX[best], y = spillY[best];
            if (speed >= SplashSpeed && Rand() < 0.3f)
            {
                d.Vy = -speed * (0.2f + 0.4f * Rand());
                d.Vx = (x < pieceX0 ? -1 : 1) * speed * 0.3f * Rand();
            }
            Put(y * W + x, d);
            spillY[best] = y > 0 && Type[(y - 1) * W + x] == 0 && !InPiece((y - 1) * W + x) ? y - 1 : -1;
            return true;
        }

        Dot Take(int c)
        {
            return new Dot { Type = Type[c], Shade = Shade[c], Life = Life[c], Vx = Vx[c], Vy = Vy[c] };
        }

        void Put(int c, Dot d)
        {
            Type[c] = d.Type;
            Shade[c] = d.Shade;
            Life[c] = d.Life;
            Vx[c] = d.Vx;
            Vy[c] = d.Vy;
            stamp[c] = Frame;
        }
    }
}
