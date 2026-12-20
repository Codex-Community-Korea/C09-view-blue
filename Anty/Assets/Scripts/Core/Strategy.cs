using System;
using System.Collections.Generic;

namespace Anty
{
    public sealed partial class Expansion
    {
        Random strategy;
        // Zero also represents matches saved before difficulty selection existed.
        public enum Difficulty { Hard, Normal, Easy }
        public Difficulty Level { get; }
        double PenSpeed => Level switch { Difficulty.Easy=>1.4, Difficulty.Normal=>2, _=>2.5 };
        double Aggression => Level switch { Difficulty.Easy=>.4, Difficulty.Normal=>.7, _=>1 };
        int CandidateLimit => Level switch { Difficulty.Easy=>5, Difficulty.Normal=>10, _=>18 };

        int DecisionDelay()
        {
            bool late=Ticks>=5400;
            return Level switch {
                Difficulty.Easy => late ? strategy.Next(32,61) : strategy.Next(80,121),
                Difficulty.Normal => late ? strategy.Next(20,36) : strategy.Next(50,81),
                _ => late ? strategy.Next(11,20) : strategy.Next(32,61)
            };
        }
        readonly int[] decisions = new int[7];
        public enum Style { Balanced, Expansionist, Aggressive, Defensive, Economic }
        readonly Style[] profiles={Style.Balanced,Style.Balanced,Style.Expansionist,Style.Aggressive,
            Style.Defensive,Style.Economic,Style.Balanced};
        public Style Profile(int id) => profiles[id];
        sealed class Sketch
        {
            public readonly List<Cell> points=new();
            public readonly Queue<Cell> samples=new();
            public double distance, credit;
        }
        readonly Sketch[] plans={null,new(),new(),new(),new(),new(),new()};
        public IReadOnlyList<Cell> Drawing(int id) => plans[id].points;
        bool PlanAttack(int id)
        {
            if (!hasBases || Threat(id)!=null) return false;
            int best=0;
            double priority=0;
            for (int site=1;site<=6;site++)
            {
                int enemy=SiteOwner(site);
                if (enemy==0 || enemy==id) continue;
                double duration=RaidDuration(site,id);
                if (double.IsInfinity(duration)) continue;
                double eta=now+duration;
                int defense=Available(enemy);
                double danger=0;
                int committed=0;
                foreach (var t in trips)
                {
                    if (t.Player==id && t.Target==enemy && t.Arrival<=eta) committed++;
                    if (!t.IsRaid && t.Player==enemy && t.Arrival<=eta) defense++;
                    if (t.Player!=id && !t.IsRaid)
                        danger+=.1;
                }
                if (committed>defense || defense>=ants[id]) continue;
                defense-=committed;
                // Longer routes leave the attacker exposed to cuts for longer.
                danger+=duration*.08;
                double score=(defense==0 ? .92 : .35)/(1+danger);
                if (Available(id)==1) score*=.55;
                if (profiles[id]==Style.Aggressive) score*=1.4;
                if (profiles[id]==Style.Defensive) score*=.65;
                if (Ticks>5400) score*=1.5;
                if (IsOutpost(site)) score*=.8;
                if (score>priority) { best=site; priority=score; }
            }
            return best!=0 && strategy.NextDouble()<priority*Aggression && Invade(best,id);
        }
        void AdvanceSketch(int id)
        {
            var plan=plans[id];
            if (plan.points.Count==0) return;
            if (ants[id]==0 || Owner(plan.points[0])!=id || Available(id)==0)
            {
                plan.points.Clear();
                plan.samples.Clear();
                return;
            }
            var saved=draft;
            int player=drawingPlayer;
            double distance=length;
            draft=plan.points;
            drawingPlayer=id;
            length=plan.distance;
            plan.credit+=Ticks<9000 ? PenSpeed : PenSpeed*1.6;
            while (draft.Count>0 && plan.samples.Count>0)
            {
                double step=Cell.Distance(draft[^1],plan.samples.Peek());
                if (step>plan.credit) break;
                plan.credit-=step;
                Sample(plan.samples.Dequeue());
            }
            if (plan.samples.Count==0) Cancel();
            plan.distance=length;
            draft=saved;
            drawingPlayer=player;
            length=distance;
        }
        readonly List<Cell> edge = new();
        readonly int[] risk = new int[Width*Height];

        // Called once per tick before simulation. AI-only tests also control seat 1.
        public void Think(int first = 2, int humans = 0)
        {
            if (Finished) return;
            for (int id=first;id<=6;id++)
            {
                if ((humans & (1<<id))!=0) continue;
                if (Threat(id)!=null && Available(id)<=1) plans[id].points.Clear();
                AdvanceSketch(id);
                if (ants[id]==0 || Ticks < decisions[id]) continue;
                decisions[id] = Ticks+DecisionDelay();
                Invest(id);
                if (plans[id].points.Count>0 || Available(id)==0 ||
                    ants[id]-Available(id) >= (Ticks<1800 ? 2 : 3)) continue;
                if (Threat(id)!=null && Available(id)<=1) continue;
                if (PlanAttack(id)) continue;
                Plan(id);
            }
        }

        void Invest(int id)
        {
            var c = colonies[id];
            if (c.Deadline>0)
            {
                int best = 0;
                double utility = -1;
                for (int i=0;i<3;i++)
                {
                    Card card = c.Option(i);
                    double score = (int)card/6 + strategy.NextDouble();
                    if (ants[id]<=2 && (card==Card.Recruit || card==Card.Swarm || card==Card.Shield)) score+=3;
                    if (profiles[id]==Style.Economic && (card==Card.Harvest || card==Card.Paper)) score+=2;
                    if (card==Card.March || card==Card.Stroke || card==Card.Bounty) score+=1;
                    if (score>utility) { best=i; utility=score; }
                }
                if (utility>=1 || c.Ink < c.RollCost+Price(id,Upgrade.Ant) || !Reroll(id)) Choose(id,best);
            }
            if (Threat(id)!=null || ants[id]<2 || (Ticks<9000 && ants[id]<3 && c.Ink>=Price(id,Upgrade.Ant)))
                Buy(id,Upgrade.Ant);
            else
                Buy(id,Price(id,Upgrade.Speed)*(profiles[id]==Style.Aggressive?.7:profiles[id]==Style.Expansionist?1.4:1)<Price(id,Upgrade.Length) ? Upgrade.Speed : Upgrade.Length);
        }

        void Plan(int id)
        {
            edge.Clear();
            for (int n=0;n<owners.Length;n++)
            {
                if (owners[n]!=id) continue;
                int x=n%Width,y=n/Width;
                if (x==0 || x==Width-1 || y==0 || y==Height-1 ||
                    owners[n-1]!=id || owners[n+1]!=id || owners[n-Width]!=id || owners[n+Width]!=id)
                    edge.Add(new Cell(x,y));
            }
            if (edge.Count==0) return;
            // Break long duels by advancing from the front nearest the enemy home.
            int rival=0;
            if (hasBases && Alive==2 && Ticks>=9000)
                for (int other=1;other<=6;other++)
                    if (other!=id && ants[other]>0) rival=other;
            Array.Clear(risk,0,risk.Length);
            foreach (var trip in trips)
                for (int i=0;i<trip.Path.Count;i++)
                    risk[trip.Path[i].Index] = trip.Player==id ? -4 : trip.Target==id ? 50 : trip.Times[i]<=now ? 8 : -2;

            for (int other=1;other<=6;other++)
                if (other!=id)
                {
                    foreach (var cell in lastHumans==0 && other==1 && drawingPlayer==1 ? draft : plans[other].points)
                        risk[cell.Index]=-2;
                }
            Style style=profiles[id];
            double neutral=style==Style.Expansionist?1.3:style==Style.Economic?1.2:1;
            double attack=style==Style.Aggressive?1.5:style==Style.Defensive?.9:1;
            attack*=Aggression*(1+Math.Max(0,Math.Min(.5,(Ticks-5400)/7200.0)));
            double caution=style==Style.Defensive?1.45:style==Style.Economic?1.2:1;
            Cell start=default, a=default, b=default, end=default;
            double best = double.NegativeInfinity;
            int budget = (int)Limit(id);
            bool fragile = ants[id]==1 || areas[id]<60;
            int candidates=0;
            for (int attempt=0;attempt<96 && candidates<CandidateLimit;attempt++)
            {
                var p = edge[strategy.Next(edge.Count)];
                if (rival!=0)
                    for (int k=0;k<10;k++)
                    {
                        var front=edge[strategy.Next(edge.Count)];
                        if (Cell.Distance(front,starts[rival])<Cell.Distance(p,starts[rival])) p=front;
                    }
                int axis = strategy.Next(4);
                int dx = axis==0 ? 1 : axis==1 ? -1 : 0;
                int dy = axis==2 ? 1 : axis==3 ? -1 : 0;
                if (Owner(new Cell(p.X+dx,p.Y+dy)) is -1 || Owner(new Cell(p.X+dx,p.Y+dy))==id) continue;
                int side = strategy.Next(2)==0 ? 1 : -1;
                int span = strategy.Next(3,Math.Max(4,budget/3));
                int depth = strategy.Next(4,Math.Max(5,(budget-span)/2));
                if (fragile || style==Style.Defensive) depth = Math.Max(4,depth*2/3);
                Cell At(int d,int w) => new Cell(p.X+dx*d-dy*w*side,p.Y+dy*d+dx*w*side);
                while (depth>3 && (Owner(At(depth,0))<0 || Owner(At(depth,span))<0)) depth--;
                if (depth<=3 || Owner(At(depth,0))==id) continue;
                int landing=span;
                while (landing>0 && Owner(At(0,landing))!=id) landing--;
                if (2*depth+2*span-landing>budget) continue;
                candidates++;
                double score=0;
                for (int d=1;d<=depth;d+=2)
                for (int w=0;w<=span;w+=2)
                {
                    Cell cell=At(d,w);
                    int owner=Owner(cell);
                    if (owner<0) continue;
                    score += owner==id ? -1 : owner==0 ? neutral : (fragile ? .5 : 3+Math.Min(6,Ticks/1800.0))*attack;
                    score += risk[cell.Index]*(risk[cell.Index]>0 ? attack : caution)*(fragile ? 2 : 1);
                }
                score *= (.85+.3*strategy.NextDouble()) / (depth*2+span);
                if (rival!=0)
                {
                    var goal=starts[rival];
                    int along=(goal.X-p.X)*dx+(goal.Y-p.Y)*dy;
                    int across=((goal.Y-p.Y)*dx-(goal.X-p.X)*dy)*side;
                    if (along>0 && along<=depth && across>=0 && across<=span) score+=10000;
                    else score+=Cell.Distance(p,goal)-Cell.Distance(At(depth,span/2),goal);
                }
                if (score<=best) continue;
                best=score;
                start=p; a=At(depth,0); b=At(depth,span); end=At(0,landing);
            }
            if (double.IsNegativeInfinity(best)) return;
            var plan=plans[id];
            plan.samples.Clear();
            plan.points.Add(start);
            plan.distance=plan.credit=0;
            Add(start,a);
            Add(a,b);
            Add(b,end);
            void Add(Cell from,Cell to)
            {
                int count=Math.Max(Math.Abs(to.X-from.X),Math.Abs(to.Y-from.Y));
                for (int i=1;i<=count;i++)
                    plan.samples.Enqueue(new Cell(from.X+(int)Math.Round((to.X-from.X)*i/(double)count),
                        from.Y+(int)Math.Round((to.Y-from.Y)*i/(double)count)));
            }
        }
    }
}
