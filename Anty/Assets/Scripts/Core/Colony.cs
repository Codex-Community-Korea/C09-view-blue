using System;

namespace Anty
{
    public enum Upgrade { Ant, Speed, Length }
    public enum Card
    {
        Step, InkLine, Recruit, Paper, Discount, Hunter,
        March, Stroke, Harvest, Invasion, Relief, Sprint,
        Swarm, Shield, Marathon, Cut, Counter, Bounty
    }

    public sealed class Colony
    {
        internal readonly int[] stacks = new int[18];
        internal readonly Card[] choices = new Card[3];
        public int Count(Card card) => stacks[(int)card];
        public Card Option(int slot) => choices[slot];
        public double Ink { get; internal set; } = 60;
        public int AntPurchases { get; internal set; }
        public int SpeedLevel { get; internal set; }
        public int LengthLevel { get; internal set; }
        public int Kills { get; internal set; }
        public int Losses { get; internal set; }
        public int Peak { get; internal set; } = 100;
        public bool Protected { get; internal set; }
        public bool Charged { get; internal set; }
        internal double nextBounty, bonus;
        internal int deaths, kills;
        public int Deadline { get; internal set; }
        public int Rolls { get; internal set; }
        public double Gap { get; internal set; }
        public double RollCost => 55*Math.Pow(2,Rolls);
        public double Probability(int tier) => tier == 0 ? .70-.40*Gap : tier == 1 ? .25+.25*Gap : .05+.15*Gap;
    }

    public sealed partial class Expansion
    {
        readonly Colony[] colonies = { null,new(),new(),new(),new(),new(),new() };
        Random lottery;
        public Colony Stats(int id) => colonies[id];
        public int Ticks { get; private set; }
        public int Playable { get; private set; }
        public double Rate(int id) => areas[id]*.015*(1+.10*Stacks(id,Card.Paper)+.25*Stacks(id,Card.Harvest));
        public double Speed(int id) => speed+1.5*Stats(id).SpeedLevel+2*Stacks(id,Card.Step)+5*Stacks(id,Card.March);
        public double Limit(int id) => limit+4*Stats(id).LengthLevel+6*Stacks(id,Card.InkLine)+15*Stacks(id,Card.Stroke);
        int Stacks(int id,Card card) => colonies[id].Count(card);

        public double Price(int id,Upgrade kind) => kind switch
        {
            Upgrade.Ant => Math.Max(1,Math.Ceiling((280+60*(ants[id]-1))*Math.Pow(.95,Stacks(id,Card.Discount)))),
            Upgrade.Speed => Math.Ceiling(70*Math.Pow(1.32,Stats(id).SpeedLevel)),
            Upgrade.Length => Math.Ceiling(85*Math.Pow(1.35,Stats(id).LengthLevel)),
            _ => double.PositiveInfinity
        };

        public bool Buy(int id,Upgrade kind)
        {
            var c = colonies[id];
            double cost = Price(id,kind);
            if (Finished || ants[id] == 0 || c.Ink+Epsilon < cost) return false;
            c.Ink = Math.Max(0,c.Ink-cost);
            if (kind == Upgrade.Ant) { ants[id]++; c.AntPurchases++; }
            else if (kind == Upgrade.Speed) c.SpeedLevel++;
            else c.LengthLevel++;
            return true;
        }

        double LaunchSpeed(int id,double distance)
        {
            double value=ProjectedSpeed(id,distance);
            colonies[id].Charged=false;
            return value;
        }

        public double ProjectedSpeed(int id,double distance)
        {
            var c = colonies[id];
            double multiplier = c.Charged ? 1.5 : 1;

            if (distance <= Limit(id)*.45 && Stacks(id,Card.Sprint)>0) multiplier += .25;
            if (distance >= Limit(id)*.75 && Stacks(id,Card.Marathon)>0) multiplier += .35;
            return Speed(id)*multiplier;
        }

        void Settle(double time)
        {
            for (int id=1;id<=6;id++)
            {
                var c = colonies[id];
                c.Losses += c.deaths;
                c.Kills += c.kills;
                if (ants[id] == 0) c.Deadline = 0;
                else
                {
                    c.Peak = Math.Max(c.Peak,areas[id]);
                    c.Ink += c.bonus + c.deaths*50*Stacks(id,Card.Relief) + c.kills*25*(1+Stacks(id,Card.Hunter));
                    if (c.deaths > 0 && Stacks(id,Card.Counter)>0) c.Charged = true;
                    if (c.kills > 0 && Stacks(id,Card.Bounty)>0 && time >= c.nextBounty)
                    {
                        ants[id]++;
                        c.nextBounty = time+15;
                    }
                }
                c.kills = c.deaths = 0;
                c.bonus = 0;
            }
        }

        void EconomyTick()
        {
            for (int id=1;id<=6;id++)
            {
                if (ants[id]==0) continue;
                var c = colonies[id];
                c.Ink += Rate(id)/30;
                if (Ticks%900 == 0)
                {
                    int top = areas[id];
                    for (int j=1;j<=6;j++) top = Math.Max(top,areas[j]);
                    c.Gap = 1-areas[id]/(double)top;
                    c.Deadline = Ticks+450;
                    c.Rolls = 0;
                    c.Protected = Stacks(id,Card.Shield)>0;
                    Draw(c);
                }
                if (Ticks == c.Deadline) Choose(id,lottery.Next(3));
            }
        }

        public bool Reroll(int id)
        {
            var c = colonies[id];
            if (Finished || c.Deadline <= Ticks || c.Ink < c.RollCost) return false;
            c.Ink -= c.RollCost;
            c.Rolls++;
            Draw(c);
            return true;
        }

        public event Action<int,Card,bool> AugmentChosen;

        public bool Choose(int id,int slot)
        {
            var c = colonies[id];
            if (Finished || c.Deadline == 0 || (uint)slot >= 3 || ants[id]==0) return false;
            bool automatic=Ticks>=c.Deadline;
            var card=c.Option(slot);
            c.Deadline = 0;
            Grant(id,card);
            AugmentChosen?.Invoke(id,card,automatic);
            return true;
        }

        internal void Grant(int id,Card card)
        {
            var c = colonies[id];
            c.stacks[(int)card]++;
            if (card == Card.Recruit) ants[id]++;
            if (card == Card.Swarm) ants[id]+=2;
            if (card == Card.Shield) c.Protected = true;
        }

        internal void Draw(Colony c)
        {
            var pool = new int[18];
            var counts = new int[3];
            for (int i=0;i<18;i++)
            {
                bool repeat = i<5 || (i>=6 && i<=8) || i==12;
                if (repeat || c.stacks[i]==0) pool[i/6*6+counts[i/6]++] = i;
            }
            for (int slot=0;slot<3;slot++)
            {
                double total = 0;
                for (int t=0;t<3;t++) if (counts[t]>0) total += c.Probability(t);
                double sample = lottery.NextDouble()*total;
                for (int t=0;t<3;t++)
                {
                    if (counts[t]==0) continue;
                    sample -= c.Probability(t);
                    if (sample >= 0) continue;
                    int index = t*6+lottery.Next(counts[t]);
                    c.choices[slot] = (Card)pool[index];
                    pool[index] = pool[t*6+ --counts[t]];
                    break;
                }
            }
        }
    }
}
