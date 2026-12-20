using System;
using System.Collections.Generic;

namespace Anty
{
    public sealed partial class Expansion
    {
        // Two authored candidates per sector, followed by allowed obstacle centres.
        static readonly Cell[][] Templates = {
            new Cell[]{new(51,47),new(63,72),new(173,52),new(191,41),new(299,52),new(310,71),
                new(54,159),new(68,145),new(182,162),new(167,171),new(299,162),new(315,146)},
            new Cell[]{new(41,105),new(33,117),new(105,66),new(132,47),new(239,38),new(255,65),
                new(317,108),new(327,98),new(245,176),new(233,168),new(119,177),new(131,168)},
            new Cell[]{new(35,36),new(45,48),new(158,81),new(143,71),new(264,36),new(284,51),
                new(78,155),new(68,165),new(207,177),new(194,164),new(305,140),new(320,155)}
        };
        static readonly Cell[][] Zones = {
            new Cell[]{new(117,74),new(240,137),new(183,108),new(91,111)},
            new Cell[]{new(110,108),new(257,104),new(180,66),new(182,144)},
            new Cell[]{new(75,92),new(227,92),new(134,141),new(266,156)}
        };
        public int Template { get; private set; }
        readonly Cell[] starts = new Cell[7];
        public Cell StartCell(int id) => starts[id];
        readonly List<(Cell center,int radius)> obstacles=new(4);
        public IReadOnlyList<(Cell center,int radius)> Obstacles => obstacles;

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
                int[] cuts={random.Next(6,28),random.Next(6,28),random.Next(6,28),random.Next(6,28)};
                for (int y=0;y<Height;y++)
                for (int x=0;x<Width;x++)
                    if (Math.Min(x,Width-1-x)+Math.Min(y,Height-1-y)<cuts[(x<Width/2?0:1)+(y<Height/2?0:2)])
                        owners[x+y*Width]=-1;
                int count=fallback ? 2 : random.Next(2,5);
                obstacles.Clear();
                for (int k=0;k<count;k++)
                {
                    var zone=Zones[Template-1][k];
                    int cx=zone.X+(fallback ? 0 : random.Next(-5,6));
                    int cy=zone.Y+(fallback ? 0 : random.Next(-5,6));
                    int radius=count==2 ? 17 : 15;
                    obstacles.Add((new Cell(cx,cy),radius));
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
                for (int j=1;j<id;j++) if (Cell.Distance(starts[id],starts[j])<72) return false;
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
