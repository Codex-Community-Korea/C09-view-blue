using System;
using System.Collections.Generic;

namespace Anty
{
    public sealed partial class Expansion
    {
        public enum Defeat { None, NoAnts, Area, Occupied, Invaded }
        readonly Defeat[] defeated = new Defeat[7];
        public Defeat Cause(int id) => defeated[id];
        public event Action<Trip> Launched;
        public event Action<int,Defeat> Eliminated;
        public event Action<double,int,int,int,int> BaseResolved;
        bool hasBases=true;
        int sequence;
        readonly List<Trip> raids = new();
        readonly int[] garrison=new int[7], incoming=new int[7];

        sealed class RaidLine
        {
            public readonly List<Cell> cells=new();
            public readonly List<double> lengths=new();
            public double Length => lengths.Count==0 ? 0 : lengths[^1];
            public void Clear() { cells.Clear(); lengths.Clear(); }
        }

        readonly RaidLine[] lines={null,new(),new(),new(),new(),new(),new()};
        public IReadOnlyList<Cell> RaidDraft(int id) => lines[id].cells;
        public double RaidLength(int id) => lines[id].Length;
        public double RaidSpeed(int id,double distance) => .8*ProjectedSpeed(id,distance);

        public int BaseAt(Cell cell)
        {
            if (hasBases)
                for (int id=1;id<=6;id++)
                    if (ants[id]>0 && Cell.Distance(cell,starts[id])<=4) return id;
            return 0;
        }

        public bool BeginRaid(Cell cell,int id=1)
        {
            if (id<1 || id>6) return false;
            CancelRaid(id);
            if (Finished || BaseAt(cell)!=id || Available(id)==0) return false;
            if (drawingPlayer==id) Cancel();
            lines[id].cells.Add(starts[id]);
            lines[id].lengths.Add(0);
            return true;
        }

        public void CancelRaid(int id=1) => lines[id].Clear();

        public bool DragRaid(Cell cell,int id=1)
        {
            var line=lines[id];
            if (line.cells.Count==0) return false;
            if (Finished || Available(id)==0 || !Append(line,cell,Limit(id)))
            {
                line.Clear();
                return false;
            }
            return true;
        }

        // Split each input segment for collision checks, preserving its unsnapped arc length.
        bool Append(RaidLine line,Cell end,double max)
        {
            Cell origin=line.cells[^1];
            double initial=line.Length, distance=Cell.Distance(origin,end);
            if (initial+distance>max+Epsilon || Owner(end)<0) return false;
            int dx=end.X-origin.X,dy=end.Y-origin.Y;
            int count=Math.Max(Math.Abs(dx),Math.Abs(dy));
            for (int i=1;i<=count;i++)
            {
                Cell next=new(origin.X+(int)Math.Round(dx*i/(double)count),
                    origin.Y+(int)Math.Round(dy*i/(double)count));
                Cell last=line.cells[^1];
                if (Owner(next)<0 || Owner(new Cell(last.X,next.Y))<0 ||
                    Owner(new Cell(next.X,last.Y))<0 || line.cells.Contains(next)) return false;
                for (int j=1;j<line.cells.Count;j++)
                    if (line.cells[j-1].X+line.cells[j].X==last.X+next.X &&
                        line.cells[j-1].Y+line.cells[j].Y==last.Y+next.Y) return false;
                line.cells.Add(next);
                line.lengths.Add(initial+distance*i/count);
            }
            return true;
        }

        public bool FinishRaid(Cell release,int id=1)
        {
            int target=BaseAt(release);
            var line=lines[id];
            if (target==0 || target==id || !DragRaid(starts[target],id))
            {
                line.Clear();
                return false;
            }
            double velocity=.8*LaunchSpeed(id,line.Length);
            var trip=new Trip(id,new List<Cell>(line.cells),now,velocity,line.Length,target);
            for (int i=1;i<trip.Times.Length;i++) trip.Times[i]=now+line.lengths[i]/velocity;
            line.Clear();
            Launch(trip);
            return true;
        }

        public Trip Threat(int id)
        {
            Trip first=null;
            foreach (var t in trips)
                if (t.Target==id && (first==null || t.Arrival<first.Arrival)) first=t;
            return first;
        }

        void ResolveRaids(double time)
        {
            if (raids.Count==0) return;
            // Dead attackers still have a valid simultaneous arrival. Successful returns
            // cannot defend another base until this entire time group has resolved.
            Array.Clear(incoming,0,incoming.Length);
            for (int id=1;id<=6;id++) garrison[id]=Available(id);
            foreach (var raid in raids)
            {
                int id=raid.Target;
                if (++incoming[id]<=garrison[id])
                {
                    Kill(raid);
                    ants[id]--;
                    colonies[id].deaths++;
                }
                else if (defeated[id]==Defeat.None) defeated[id]=Defeat.Invaded;
            }
            foreach (var raid in raids) trips.Remove(raid);
            for (int id=1;id<=6;id++)
                if (incoming[id]>0)
                    BaseResolved?.Invoke(time,id,garrison[id],incoming[id],Math.Min(garrison[id],incoming[id]));
        }
    }
}
