using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;

[assembly: InternalsVisibleTo("Anty.Tests")]

namespace Anty
{
    public sealed partial class Expansion
    {
        readonly int[] areas = {0,100,100,100,100,100,100};
        readonly int[] ants = {0,1,1,1,1,1,1};
        readonly int[] ranks = new int[7];
        readonly bool[] visited = new bool[Width*Height];
        readonly List<int> component = new(), largest = new();
        public int Alive { get; private set; } = 6;
        public bool Finished => Alive <= 1;
        public int Winner { get; private set; }
        public int Rank(int id) => ranks[id];
        public int Territory(int id) => areas[id];
        public int Ants(int id) => ants[id];

        internal Expansion(int[] map, int[] counts, double speed, Cell[] bases=null, double maxLength=200) : this(1,speed,maxLength)
        {
            obstacles.Clear();
            hasBases=bases!=null;
            if (hasBases) Array.Copy(bases,starts,bases.Length);
            Array.Copy(map,owners,owners.Length);
            Array.Copy(counts,ants,ants.Length);
            for (int site=1;site<=6;site++)
                if (!hasBases || ants[site]==0) siteOwners[site]=0;
            Array.Clear(areas,0,areas.Length);
            foreach (int id in owners) if (id > 0) areas[id]++;
            CheckSurvival();
        }

        void KeepLargest(int id)
        {
            Array.Clear(visited,0,visited.Length);
            largest.Clear();
            double closest=double.PositiveInfinity;
            for (int index = 0; index < owners.Length; index++)
            {
                if (owners[index] != id || visited[index]) continue;
                component.Clear();
                Visit(index);
                for (int i = 0; i < component.Count; i++)
                {
                    int n = component[i];
                    if (n%Width > 0) Visit(n-1);
                    if (n%Width < Width-1) Visit(n+1);
                    if (n >= Width) Visit(n-Width);
                    if (n < owners.Length-Width) Visit(n+Width);
                }
                double x=0,y=0;
                foreach (int n in component) { x+=n%Width; y+=n/Width; }
                x=x/component.Count-centerX[id];
                y=y/component.Count-centerY[id];
                double distance=x*x+y*y;
                // Row-major order resolves the remaining exact centroid tie.
                if (component.Count > largest.Count ||
                    (component.Count==largest.Count && distance<closest-Epsilon))
                {
                    foreach (int n in largest) owners[n] = 0;
                    largest.Clear();
                    largest.AddRange(component);
                    closest=distance;
                }
                else foreach (int n in component) owners[n] = 0;
            }
            areas[id] = largest.Count;

            void Visit(int n)
            {
                if (visited[n] || owners[n] != id) return;
                visited[n] = true;
                component.Add(n);
            }
        }

        void RemoveDetached()
        {
            for (int i = trips.Count-1; i >= 0; i--)
            {
                Trip t = trips[i];
                if (t.IsRaid)
                {
                    if (SiteOwner(t.Destination)!=t.Target) trips.RemoveAt(i);
                    continue;
                }
                if (Owner(t.Path[0]) != t.Player || Owner(t.Path[^1]) != t.Player) Kill(t);
            }
            if (draft.Count > 0 && Owner(draft[0]) != drawingPlayer) Cancel();
        }

        public const int MinimumArea=24;

        void CheckSurvival()
        {
            int eliminated = 0;
            for (int id = 1; id <= 6; id++)
            {
                if (ranks[id]!=0 || (defeated[id]==Defeat.None && ants[id]>0 && areas[id]>=MinimumArea)) continue;
                if (defeated[id]==Defeat.None) defeated[id]=ants[id]==0 ? Defeat.NoAnts : Defeat.Area;
                plans[id].points.Clear();
                plans[id].samples.Clear();
                eliminated |= 1 << id;
                Alive--;
                areas[id] = 0;
                for (int site=1;site<=6;site++)
                    if (siteOwners[site]==id) siteOwners[site]=0;
                for (int i = 0; i < owners.Length; i++)
                    if (owners[i] == id) owners[i] = 0;
                Revision++;
            }
            if (eliminated == 0) return;
            for (int i=trips.Count-1;i>=0;i--)
            {
                var t=trips[i];
                if ((eliminated & (1<<t.Player))!=0) Kill(t);
                else if (t.IsRaid && (eliminated & (1<<t.Target))!=0) trips.RemoveAt(i);
            }
            RemoveDetached();
            for (int id = 1; id <= 6; id++)
            {
                if ((eliminated & (1 << id)) != 0)
                {
                    ants[id] = 0;
                    ranks[id] = Alive+1;
                    Eliminated?.Invoke(id,defeated[id]);
                }
                else if (Alive == 1 && ranks[id] == 0)
                {
                    Winner = id;
                    ranks[id] = 1;
                }
            }
            if (Finished) Cancel();
        }
    }
}
