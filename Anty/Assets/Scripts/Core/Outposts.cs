using System;

namespace Anty
{
    public sealed partial class Expansion
    {
        public const int ConquestRadius=12;
        // A site keeps its original map index even after its colony is eliminated.
        readonly int[] siteOwners={0,1,2,3,4,5,6};
        public int SiteOwner(int site) => hasBases && site>=1 && site<=6 ? siteOwners[site] : 0;
        public bool IsOutpost(int site) => SiteOwner(site)>0 && SiteOwner(site)!=site;
        public event Action<int,int,int> SiteCaptured;

        int TransferSites(bool raid)
        {
            if (!hasBases) return 0;
            int changed=0;
            for (int site=1;site<=6;site++)
            {
                int old=siteOwners[site];
                if (old==0) continue;
                Cell center=starts[site];
                int next=Owner(center);
                if (next==old || next<=0) continue;
                if (site==old) defeated[old]=raid ? Defeat.Invaded : Defeat.Occupied;
                siteOwners[site]=next;
                changed|=(1<<old)|(1<<next);
                // Never transfer neutral cells, third parties or a simultaneous claim.
                for (int dy=-ConquestRadius;dy<=ConquestRadius;dy++)
                for (int dx=-ConquestRadius;dx<=ConquestRadius;dx++)
                {
                    if (dx*dx+dy*dy>ConquestRadius*ConquestRadius) continue;
                    var cell=new Cell(center.X+dx,center.Y+dy);
                    if (Owner(cell)==old && prior[cell.Index]==old) owners[cell.Index]=next;
                }
                SiteCaptured?.Invoke(site,old,next);
            }
            return changed;
        }

        // Flood from every owned site. Detached outposts survive cuts between them.
        void KeepAnchored(int id)
        {
            Array.Clear(visited,0,visited.Length);
            component.Clear();
            for (int site=1;site<=6;site++)
                if (siteOwners[site]==id) Visit(starts[site].Index);
            for (int i=0;i<component.Count;i++)
            {
                int n=component[i];
                if (n%Width>0) Visit(n-1);
                if (n%Width<Width-1) Visit(n+1);
                if (n>=Width) Visit(n-Width);
                if (n<owners.Length-Width) Visit(n+Width);
            }
            for (int n=0;n<owners.Length;n++)
                if (owners[n]==id && !visited[n]) owners[n]=0;

            void Visit(int n)
            {
                if (visited[n] || owners[n]!=id) return;
                visited[n]=true;
                component.Add(n);
            }
        }
    }
}
