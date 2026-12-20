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
        }

        // Bases and walls are fixed throughout a match. Territory changes do not
        // invalidate the sampled routes or their distances.
        readonly RaidLine[,] routes=new RaidLine[7,7];
        int[] parents;
        public double RaidSpeed(int id,double distance) => .8*ProjectedSpeed(id,distance);

        public int BaseAt(Cell cell)
        {
            if (hasBases)
                for (int id=1;id<=6;id++)
                    if (SiteOwner(id)>0 && Cell.Distance(cell,starts[id])<=4) return id;
            return 0;
        }

        RaidLine Route(int id,int target,out int source)
        {
            source=0;
            int defender=SiteOwner(target);
            if (id<1 || id>6 || defender==0 || defender==id || ants[id]==0 || Finished) return null;
            RaidLine shortest=null;
            for (int site=1;site<=6;site++)
            {
                if (siteOwners[site]!=id) continue;
                var line=routes[site,target] ??= FindRoute(starts[site],starts[target]);
                if (line.Length<=0 || (shortest!=null && line.Length>=shortest.Length)) continue;
                shortest=line;
                source=site;
            }
            return shortest;
        }

        public int RaidSource(int target,int id=1)
        {
            Route(id,target,out int source);
            return source;
        }

        public double RaidDuration(int target,int id=1)
        {
            var line=Route(id,target,out _);
            return line==null ? double.PositiveInfinity : line.Length/RaidSpeed(id,line.Length);
        }

        public IReadOnlyList<Cell> RaidPath(int target,int id=1) =>
            Route(id,target,out _)?.cells;

        public bool Invade(int target,int id=1)
        {
            var line=Route(id,target,out int source);
            if (line==null || Available(id)==0 || (drawingPlayer==id && draft.Count>0)) return false;
            double velocity=.8*LaunchSpeed(id,line.Length);
            var trip=new Trip(id,line.cells,now,velocity,line.Length,SiteOwner(target),target,source);
            for (int i=1;i<trip.Times.Length;i++) trip.Times[i]=now+line.lengths[i]/velocity;
            Launch(trip);
            return true;
        }

        bool ClearStep(Cell a,Cell b) => Owner(b)>=0 &&
            (a.X==b.X || a.Y==b.Y || (Owner(new Cell(a.X,b.Y))>=0 && Owner(new Cell(b.X,a.Y))>=0));

        // Test and emit with the same rasterization so smoothing cannot cut corners.
        bool Segment(Cell a,Cell b,RaidLine output=null)
        {
            double initial=output?.Length ?? 0, distance=Cell.Distance(a,b);
            int dx=b.X-a.X,dy=b.Y-a.Y;
            int count=Math.Max(Math.Abs(dx),Math.Abs(dy));
            Cell previous=a;
            for (int i=1;i<=count;i++)
            {
                Cell next=new(a.X+(int)Math.Round(dx*i/(double)count),
                    a.Y+(int)Math.Round(dy*i/(double)count));
                if (!ClearStep(previous,next)) return false;
                output?.cells.Add(next);
                output?.lengths.Add(initial+distance*i/count);
                previous=next;
            }
            return true;
        }

        RaidLine FindRoute(Cell start,Cell end)
        {
            var line=new RaidLine();
            line.cells.Add(start);
            line.lengths.Add(0);
            if (Segment(start,end))
            {
                Segment(start,end,line);
                return line;
            }

            // Find a connected walk, then join the furthest visible waypoints.
            parents ??= new int[Width*Height];
            Array.Fill(parents,-1);
            var queue=new Queue<Cell>();
            parents[start.Index]=start.Index;
            queue.Enqueue(start);
            while (queue.Count>0 && parents[end.Index]<0)
            {
                var p=queue.Dequeue();
                for (int y=-1;y<=1;y++)
                for (int x=-1;x<=1;x++)
                {
                    Cell next=new(p.X+x,p.Y+y);
                    if ((uint)next.X>=Width || (uint)next.Y>=Height ||
                        parents[next.Index]>=0 || !ClearStep(p,next)) continue;
                    parents[next.Index]=p.Index;
                    queue.Enqueue(next);
                }
            }
            if (parents[end.Index]<0) return line;
            var reverse=new List<Cell>();
            for (int n=end.Index;n!=start.Index;n=parents[n])
                reverse.Add(new Cell(n%Width,n/Width));
            Cell origin=start;
            int remaining=reverse.Count;
            while (remaining>0)
            {
                int i=0;
                while (i<remaining-1 && !Segment(origin,reverse[i])) i++;
                Segment(origin,reverse[i],line);
                origin=reverse[i];
                remaining=i;
            }
            return line;
        }

        // Count the live trips, not drafted paths or attacks on captured outposts.
        public int HomeAttackers(int id)
        {
            int count=0;
            foreach (var t in trips)
                if (t.IsRaid && t.Target==id && t.Destination==id) count++;
            return count;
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
            bool captured=false;
            // Spend each shared defender once, prioritizing the original home in a tie.
            for (int pass=0;pass<2;pass++)
            foreach (var raid in raids)
            {
                int id=raid.Target, site=raid.Destination;
                if (SiteOwner(site)!=id || (site==id)!=(pass==0)) continue;
                if (++incoming[id]<=garrison[id])
                {
                    Kill(raid);
                    ants[id]--;
                    colonies[id].deaths++;
                }
                else if (Owner(starts[site])==id)
                {
                    if (!captured) Array.Copy(owners,prior,owners.Length);
                    captured=true;
                    owners[starts[site].Index]=raid.Player;
                }
            }
            foreach (var raid in raids) trips.Remove(raid);
            if (captured) FinishCapture(true);
            for (int id=1;id<=6;id++)
                if (incoming[id]>0)
                    BaseResolved?.Invoke(time,id,garrison[id],incoming[id],Math.Min(garrison[id],incoming[id]));
        }
    }
}
