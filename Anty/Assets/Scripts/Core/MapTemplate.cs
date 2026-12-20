using System;
using System.Collections.Generic;

namespace Anty
{
    public sealed partial class Expansion
    {
        // Two authored candidates per sector, followed by allowed obstacle centres.
        static readonly Cell[][] Templates = {
            new Cell[]{new(34,31),new(42,40),new(115,35),new(127,27),new(199,35),new(207,42),
                new(36,106),new(46,114),new(121,108),new(111,114),new(199,108),new(211,101)},
            new Cell[]{new(27,70),new(22,78),new(79,24),new(88,31),new(159,25),new(167,30),
                new(211,72),new(218,65),new(163,117),new(155,112),new(79,118),new(87,112)},
            new Cell[]{new(23,24),new(30,32),new(105,54),new(95,47),new(176,24),new(189,34),
                new(52,103),new(45,110),new(138,118),new(129,109),new(203,93),new(213,103)}
        };
        static readonly Cell[][] Zones = {
            new Cell[]{new(78,49),new(160,91),new(122,72),new(55,74)},
            new Cell[]{new(73,72),new(171,69),new(120,44),new(121,96)},
            new Cell[]{new(50,61),new(151,61),new(89,94),new(177,104)}
        };
        public int Template { get; private set; }
        readonly Cell[] starts = new Cell[7];
        public Cell StartCell(int id) => starts[id];

        void Generate(Random random)
        {
            Template = random.Next(3)+1;
            var markers = Templates[Template-1];
            for (int attempt=0;attempt<=20;attempt++)
            {
                bool fallback = attempt==20;
                Array.Clear(owners,0,owners.Length);
                Playable=0;
                for (int i=1;i<=6;i++)
                {
                    starts[i]=markers[(i-1)*2+(fallback ? 0 : random.Next(2))];
                    int j=random.Next(1,i+1);
                    (starts[i],starts[j])=(starts[j],starts[i]);
                }
                int[] cuts={random.Next(4,19),random.Next(4,19),random.Next(4,19),random.Next(4,19)};
                for (int y=0;y<Height;y++)
                for (int x=0;x<Width;x++)
                    if (Math.Min(x,Width-1-x)+Math.Min(y,Height-1-y)<cuts[(x<Width/2?0:1)+(y<Height/2?0:2)])
                        owners[x+y*Width]=-1;
                int count=fallback ? 2 : random.Next(2,5);
                for (int k=0;k<count;k++)
                {
                    var zone=Zones[Template-1][k];
                    int cx=zone.X+(fallback ? 0 : random.Next(-5,6));
                    int cy=zone.Y+(fallback ? 0 : random.Next(-5,6));
                    int radius=count==2 ? 11 : 10;
                    for (int y=-radius;y<=radius;y++)
                    for (int x=-radius;x<=radius;x++)
                        if (x*x+y*y<=radius*radius+(fallback ? 0 : random.Next(-8,9)))
                            owners[cx+x+(cy+y)*Width]=-1;
                }
                if (!ValidStarts()) continue;
                for (int i=0;i<owners.Length;i++) if (owners[i]>=0) Playable++;
                if (!Connected()) continue;
                for (int id=1;id<=6;id++)
                    for (int y=-5;y<5;y++)
                    for (int x=-5;x<5;x++) owners[starts[id].Index+x+y*Width]=id;
                return;
            }
            throw new InvalidOperationException("Invalid map fallback");
        }

        bool ValidStarts()
        {
            for (int id=1;id<=6;id++)
            {
                for (int j=1;j<id;j++) if (Cell.Distance(starts[id],starts[j])<48) return false;
                for (int y=-13;y<13;y++)
                for (int x=-13;x<13;x++)
                    if (Owner(new Cell(starts[id].X+x,starts[id].Y+y))<0) return false;
            }
            return true;
        }

        bool Connected()
        {
            Array.Clear(visited,0,visited.Length);
            var queue=new Queue<int>();
            Visit(starts[1].Index);
            int count=0;
            while (queue.Count>0)
            {
                int n=queue.Dequeue();
                count++;
                if (n%Width>0) Visit(n-1);
                if (n%Width<Width-1) Visit(n+1);
                if (n>=Width) Visit(n-Width);
                if (n<owners.Length-Width) Visit(n+Width);
            }
            return count==Playable;
            void Visit(int n)
            {
                if (owners[n]<0 || visited[n]) return;
                visited[n]=true;
                queue.Enqueue(n);
            }
        }
    }
}
