using System;
using System.Collections.Generic;

namespace Anty
{
    public sealed partial class Expansion
    {
        public const int Width = 360, Height = 216;
        public readonly struct Cell
        {
            public readonly int X, Y;
            public Cell(int x, int y) { X = x; Y = y; }
            public int Index => X + Width * Y;
            public static double Distance(Cell a, Cell b) =>
                Math.Sqrt((a.X-b.X)*(a.X-b.X) + (a.Y-b.Y)*(a.Y-b.Y));
        }

        public sealed class Trip
        {
            public readonly IReadOnlyList<Cell> Path;
            public int Player { get; }
            public int Target { get; }
            public int Destination { get; }
            public int Source { get; }
            public bool IsRaid => Target!=0;
            public double Departure => Times[0];
            public double Arrival => Times[^1];
            public double TimesForDisplay(int index) => Times[index];
            public double MaxLength { get; internal set; }
            public int Serial { get; internal set; }
            public double Progress { get; internal set; }
            public double Length { get; }
            public double Velocity { get; }
            public IReadOnlyList<Cell> Preview { get; internal set; }
            internal readonly double[] Times;
            internal Trip(int player, List<Cell> path, double start, double speed, double length, int target=0, int destination=0, int source=0)
            {
                Target = target;
                Destination = destination;
                Source = source;
                Player = player;
                Path = path;
                Length = length;
                Velocity = speed;
                Times = new double[path.Count];
                Times[0] = start;
                for (int i = 1; i < path.Count; i++)
                    Times[i] = Times[i-1] + Cell.Distance(path[i-1],path[i]) / speed;
            }
        }

        readonly int[] owners = new int[Width * Height];
        readonly List<Trip> trips = new();
        List<Cell> draft = new();
        readonly double speed, limit;
        public IReadOnlyList<Cell> Draft => draft;
        public IReadOnlyList<Trip> Trips => trips;
        int drawingPlayer = 1;
        public int Idle => Available(1);
        public int Available(int id)
        {
            int count = ants[id];
            foreach (var trip in trips) if (trip.Player == id) count--;
            return count;
        }
        public double Remaining => Limit(drawingPlayer) - length;
        public int Area => areas[1];
        public int Revision { get; private set; }
        double length;

        public int Owner(Cell c) => (uint)c.X < Width && (uint)c.Y < Height ? owners[c.Index] : -1;

        public Expansion(int seed, double speed = 25, double limit = 76, Difficulty difficulty = Difficulty.Hard)
        {
            Level = difficulty;
            this.speed = speed;
            lottery = new Random(seed ^ 0x1a72);
            strategy = new Random(seed ^ 0x3241);
            this.limit = limit;
            Generate(new Random(seed));
            for (int id=2;id<=6;id++)
            {
                int j=strategy.Next(2,id+1);
                (profiles[id],profiles[j])=(profiles[j],profiles[id]);
            }
        }

        public void Begin(Cell c, int player = 1)
        {
            Cancel();
            ExceededLimit=false;
            BlockedAt=Owner(c)<0 ? c : null;
            if (Finished || player < 1 || player > 6 || Available(player) == 0 || Owner(c) != player) return;
            drawingPlayer = player;
            draft.Add(c);
        }

        public void Cancel()
        {
            draft.Clear();
            length = 0;
        }

        public bool ExceededLimit { get; private set; }
        public Cell? BlockedAt { get; private set; }
        public void Drag(Cell target)
        {
            ExceededLimit=false;
            BlockedAt=null;
            if (draft.Count == 0) return;
            Cell a = draft[^1];
            int dx = target.X-a.X, dy = target.Y-a.Y;
            int steps = Math.Max(Math.Abs(dx),Math.Abs(dy));
            for (int i = 1; i <= steps && draft.Count > 0; i++)
                Sample(new Cell(a.X+(int)Math.Round(dx*(double)i/steps), a.Y+(int)Math.Round(dy*(double)i/steps)));
        }

        void Sample(Cell c)
        {
            int owner = Owner(c);
            if (draft.Count == 1 && owner == drawingPlayer) { draft[0] = c; return; }
            Cell last = draft[^1];
            length += Cell.Distance(last,c);
            Cell? obstacle=owner<0 ? c : null;
            if (!obstacle.HasValue && c.X!=last.X && c.Y!=last.Y)
            {
                var horizontal=new Cell(c.X,last.Y);
                var vertical=new Cell(last.X,c.Y);
                if (Owner(horizontal)<0) obstacle=horizontal;
                else if (Owner(vertical)<0) obstacle=vertical;
            }
            bool tooLong=length > Limit(drawingPlayer) || (owner != drawingPlayer && length >= Limit(drawingPlayer));
            if (drawingPlayer==1)
            {
                ExceededLimit=tooLong;
                BlockedAt=obstacle;
            }
            if (obstacle.HasValue || tooLong ||
                (draft.Contains(c) && c.Index != draft[0].Index))
            {
                Cancel();
                return;
            }

            // Opposite diagonals across the same unit square also intersect.
            for (int i = 1; i < draft.Count; i++)
                if (draft[i-1].X + draft[i].X == last.X + c.X &&
                    draft[i-1].Y + draft[i].Y == last.Y + c.Y)
                {
                    Cancel();
                    return;
                }

            draft.Add(c);
            if (owner != drawingPlayer) return;
            var polygon = CloseLoop(draft, drawingPlayer);
            long twiceArea = 0;
            for (int i = 1; i < polygon.Count; i++)
                twiceArea += polygon[i-1].X * polygon[i].Y - polygon[i].X * polygon[i-1].Y;
            if (twiceArea != 0) Launch(new Trip(drawingPlayer, new List<Cell>(draft), now, LaunchSpeed(drawingPlayer,length), length) { Preview = polygon });
            Cancel();
        }

        List<Cell> CloseLoop(IReadOnlyList<Cell> path, int player)
        {
            var queue = new Queue<Cell>();
            var parent = new Dictionary<int,Cell>();
            Cell start = path[0], end = path[^1];
            parent[start.Index] = start;
            queue.Enqueue(start);
            while (queue.Count > 0 && !parent.ContainsKey(end.Index))
            {
                Cell p = queue.Dequeue();
                Visit(new Cell(p.X+1,p.Y));
                Visit(new Cell(p.X-1,p.Y));
                Visit(new Cell(p.X,p.Y+1));
                Visit(new Cell(p.X,p.Y-1));
                void Visit(Cell n)
                {
                    if (Owner(n) == player && parent.TryAdd(n.Index,p)) queue.Enqueue(n);
                }
            }
            var result = new List<Cell>(path);
            if (!parent.ContainsKey(end.Index)) return new List<Cell>();
            while (end.Index != start.Index)
            {
                end = parent[end.Index];
                result.Add(end);
            }
            return result;
        }

        public static void Rasterize(IReadOnlyList<Cell> polygon, Action<Cell> Claim)
        {
            int minY = Height, maxY = 0;
            for (int i = 1; i < polygon.Count; i++)
            {
                Cell a = polygon[i-1], b = polygon[i];
                Claim(b);
                if (a.X != b.X && a.Y != b.Y) Claim(new Cell(a.X,b.Y));
                minY = Math.Min(minY,b.Y);
                maxY = Math.Max(maxY,b.Y);
            }
            // All edges are unit steps. Half-open scanlines count each crossing once.
            var crossings = new List<int>();
            for (int y = minY; y < maxY; y++)
            {
                crossings.Clear();
                for (int i = 1; i < polygon.Count; i++)
                {
                    Cell a = polygon[i-1], b = polygon[i];
                    if ((a.Y > y) != (b.Y > y)) crossings.Add(a.Y == y ? a.X : b.X);
                }
                crossings.Sort();
                for (int i = 1; i < crossings.Count; i += 2)
                    for (int x = crossings[i-1]+1; x < crossings[i]; x++) Claim(new Cell(x,y));
            }
        }

        readonly int[] prior = new int[Width*Height];
        readonly int[] stolenBy = new int[7];
        readonly double[] centerX = new double[7], centerY = new double[7];
        void CaptureBatch(List<Trip> arrivals)
        {
            if (arrivals.Count==0) return;
            Array.Copy(owners,prior,owners.Length);
            // All previews refer to the same pre-event grid. Later submissions overwrite earlier cells.
            foreach (var trip in arrivals)
            {
                trips.Remove(trip);
                Rasterize(trip.Preview,c => { if (prior[c.Index]>=0) owners[c.Index]=trip.Player; });
            }
            FinishCapture(false);
        }

        void FinishCapture(bool raid)
        {
            int transferred=TransferSites(raid);
            Array.Clear(centerX,0,7);
            Array.Clear(centerY,0,7);
            Array.Clear(stolenBy,0,7);
            int affected=transferred;
            for (int n=0;n<owners.Length;n++)
            {
                int old=prior[n], next=owners[n];
                if (old>0)
                {
                    centerX[old]+=n%Width;
                    centerY[old]+=n/Width;
                }
                if (old==next || old<=0) continue;
                affected |= 1<<old;
                stolenBy[old]=next;
            }
            for (int id=1;id<=6;id++)
                if ((affected & (1<<id))!=0)
                {
                    if (hasBases) KeepAnchored(id);
                    else
                    {
                        centerX[id]/=areas[id];
                        centerY[id]/=areas[id];
                        KeepLargest(id);
                    }
                }
            Array.Clear(areas,0,7);
            for (int n=0;n<owners.Length;n++)
            {
                int old=prior[n], next=owners[n];
                if (next>0) areas[next]++;
                if (raid || old<=0 || old==next) continue;
                if (next>0) colonies[next].bonus+=.25*Stacks(next,Card.Invasion);
                else if (stolenBy[old]>0)
                {
                    int attacker=stolenBy[old];
                    colonies[attacker].bonus+=.30*Stacks(attacker,Card.Cut);
                }
            }
            RemoveDetached();
            for (int i=trips.Count-1;i>=0;i--)
            {
                var active=trips[i];
                if (active.IsRaid) continue;
                active.Preview=CloseLoop(active.Path,active.Player);
                if (active.Preview.Count==0) Kill(active);
            }
            Revision++;
        }
    }
}
