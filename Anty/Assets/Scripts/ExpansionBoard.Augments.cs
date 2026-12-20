using Anty;
using UnityEngine;

public sealed partial class ExpansionBoard
{
    readonly Texture2D[] cardFrames=new Texture2D[3];
    readonly Texture2D[] cardIcons=new Texture2D[18];
    static readonly string[] Descriptions={
        "이동 속도 +2","최대 길이 +6","개미 +1","설탕 생산 +10%","개미 가격 5% 할인","흔적 처치마다\n설탕 +25",
        "이동 속도 +5","최대 길이 +15","설탕 생산 +25%","빼앗은 땅 1칸당\n설탕 +0.25","개미 손실마다\n설탕 +50","길이 45% 이하\n이동 속도 +25%",
        "개미 +2","라운드마다 흔적\n공격 1회 방어","길이 75% 이상\n이동 속도 +35%","잘라낸 땅 1칸당\n설탕 +0.3","손실 후 다음 출격\n이동 속도 +50%","처치 시 개미 +1\n재사용 15초"
    };
    static readonly string[] Tiers={"일반","희귀","전설"};
    // Resolve shared palette values after all partial class fields are initialized.
    static Color Accent(int tier) => tier switch { 0=>Paper, 1=>new Color32(145,218,242,255), _=>Gold };
    static Color Lettering(int tier) => tier switch { 0=>Navy, 1=>Blue, _=>new Color32(142,75,10,255) };
    float dealtAt, acquiredAt;
    int acquiredCard=-1;

    void LoadAugments()
    {
        LoadAugmentEffects();
        string[] frames={"Common","Rare","Legendary"};
        for (int tier=0;tier<frames.Length;tier++)
        {
            cardFrames[tier]=Resources.Load<Texture2D>("InkAugments/Cards/"+frames[tier]);
            for (int n=1;n<=6;n++)
                cardIcons[tier*6+n-1]=Resources.Load<Texture2D>($"InkAugments/Icons/{frames[tier][0]}{n:00}");
        }
    }

    // Keep the frame at its authored 2:3 ratio. Stars, illustration and label
    // share the same positions in the offer, inventory and final hand.
    void CardArt(int card,Rect r,string caption)
    {
        int tier=card/6;
        GUI.DrawTexture(r,cardFrames[tier]);
        Icon(cardIcons[card],new Vector2(r.center.x,r.y+r.height*.45f),r.width*.81f);
        Text(new Rect(r.x+r.width*.1f,r.y+r.height*.72f,r.width*.8f,r.height*.16f),
            caption,Mathf.Min(18,Mathf.RoundToInt(r.width*.2f)),Lettering(tier),true);
    }

    bool waitForRelease;

    void DrawOffers()
    {
        int ticks=Me.Deadline-game.Ticks;
        float age=Time.unscaledTime-dealtAt;
        Color timer=ticks<=90 ? new Color32(255,141,112,255) : Gold;
        Fill(new Rect(0,0,1280,720),new Color(.035f,.065f,.11f,.74f));
        Rect panel=new(204,103,872,535);
        Fill(panel,Navy);
        Fill(new Rect(panel.x,panel.y,panel.width,4),Gold);
        Text(new Rect(285,115,710,56),"증강을 선택하세요",40,Paper,true);
        Text(new Rect(937,115,108,56),$"{(ticks+29)/30}초",29,timer,true);
        Fill(new Rect(230,174,820,4),Color.Lerp(Navy,Paper,.2f));
        Fill(new Rect(230,174,820*Mathf.Clamp01(ticks/450f),4),timer);
        bool enabled=GUI.enabled;
        GUI.enabled=enabled && !waitForRelease;
        int picked=-1;
        for (int slot=0;slot<3;slot++)
        {
            Card option=Me.Option(slot);
            int card=(int)option,tier=card/6;
            float cardAge=Mathf.Max(0,age-.055f*slot);
            float enter=Mathf.SmoothStep(0,1,cardAge/.26f);
            Rect r=new(230+slot*278,197,264,351);
            bool hover=GUI.enabled && r.Contains(Event.current.mousePosition);
            Rect face=r;
            face.y+=26*(1-enter)-(hover ? 6 : 0);
            Color accent=Accent(tier);
            float glow=Mathf.Clamp01(1-cardAge/.8f);
            float edge=tier==0 ? .32f : .78f;
            Fill(face,hover ? (tier==0 ? Gold : Color.Lerp(accent,Color.white,.55f)) : Color.Lerp(Navy,accent,Mathf.Lerp(edge,1,glow)));
            Fill(new Rect(face.x+3,face.y+3,face.width-6,face.height-6),Color.Lerp(Navy,accent,hover ? .20f : .09f));
            if (tier>0) DrawAugmentAura(face,tier,cardAge,hover);
            Fill(new Rect(face.x+12,face.y+12,30,30),accent);
            Text(new Rect(face.x+12,face.y+12,30,30),(slot+1).ToString(),21,Navy,true);
            float w=144+12*enter;
            CardArt(card,new Rect(face.center.x-w/2,face.y+4,w,w*1.5f),Tiers[tier]);
            if (tier>0) DrawAugmentStars(face,tier,cardAge,hover);
            int copies=Me.Count(option);
            if (copies>0) Text(new Rect(face.xMax-64,face.y+10,58,30),$"×{copies}",20,accent,true);
            Text(new Rect(face.x,face.y+227,face.width,48),Names[card],29,accent,true);
            Text(new Rect(face.x,face.y+273,face.width,64),Descriptions[card],22,Paper,true);
            HoverSound(r);
            if (GUI.Button(r,GUIContent.none,GUIStyle.none)) picked=slot;
        }
        Text(new Rect(235,568,252,52),waitForRelease ? "마우스를 놓고 선택하세요" : "클릭 또는 숫자 1 · 2 · 3",20,Paper);
        if (Button(new Rect(500,562,280,65),"",Me.Ink>=Me.RollCost ? Face.Highlight : Face.Disabled)) Roll();
        Icon(reroll,new Vector2(530,592),46);
        Text(new Rect(558,563,125,57),"R 다시 뽑기",22,Navy);
        SugarIcon(new Vector2(699,592),31);
        Text(new Rect(720,563,52,57),$"{Me.RollCost:0}",20,Navy);
        Text(new Rect(793,559,265,35),$"보유 설탕  {(int)Me.Ink}",20,Gold,true);
        Text(new Rect(793,591,265,30),"시간이 끝나면 자동 선택",18,Paper,true);
        GUI.enabled=enabled;
        if (picked>=0) Pick(picked);
    }

    int OwnedTypes()
    {
        int count=0;
        for (int i=0;i<cardIcons.Length;i++)
            if (Me.Count((Card)i)>0) count++;
        return count;
    }

    void DrawInventory()
    {
        int count=OwnedTypes(),n=0,hover=-1;
        int columns=count<=3 ? 1 : count<=8 ? 2 : 6;
        float width=264f/columns,height=columns==2 ? 36 : 47;
        for (int i=0;i<cardIcons.Length;i++)
        {
            int copies=Me.Count((Card)i);
            if (copies==0) continue;
            Rect r=new(999+n%columns*width,508+n/columns*height,width-4,height-3);
            n++;
            bool active=GUI.enabled && r.Contains(Event.current.mousePosition);
            if (active) hover=i;
            Color accent=Accent(i/6);
            Fill(r,Color.Lerp(Navy,accent,active ? .26f : .09f));
            Fill(new Rect(r.x,r.y,3,r.height),accent);
            float size=r.height;
            var iconCenter=new Vector2(r.x+size/2+1,r.center.y);
            Icon(cardIcons[i],iconCenter,size);
            string stack=copies>1 && columns==1 ? $" ×{copies}" : "";
            if (columns<6)
                Text(new Rect(r.x+size+3,r.y,r.width-size-3,r.height),Names[i]+stack,columns==1?21:15,accent);
            if (columns>1 && copies>1)
            {
                Rect badge=new(r.x+3,r.yMax-14,24,14);
                Fill(badge,Navy);
                Text(badge,$"×{copies}",13,Gold,true);
            }
            if (i==acquiredCard && i>=6) DrawAcquiredGlow(r,iconCenter,i/6,Time.unscaledTime-acquiredAt);
        }
        string title=Me.Protected ? "방어막 충전됨" : Me.Charged ? "반격 준비됨" : "보유 증강";
        Text(new Rect(1000,467,260,40),hover>=0 ? Names[hover] : title,23,Gold);
        if (hover>=0)
            Text(new Rect(1000,647,265,26),Descriptions[hover].Replace('\n',' '),16,Paper);
        if (count==0) Text(new Rect(1000,508,260,33),"30초마다 한 장을 고릅니다",17,Paper);
    }

    void DrawFinalHand()
    {
        int count=OwnedTypes(),n=0;
        if (count==0)
        {
            Text(new Rect(635,450,560,80),"획득한 증강이 없습니다",24,Navy,true);
            return;
        }
        int columns=count<=4 ? count : 3;
        int rows=(count+columns-1)/columns;
        float width=rows==1 ? 140 : 184;
        for (int i=0;i<cardIcons.Length;i++)
        {
            int copies=Me.Count((Card)i);
            if (copies==0) continue;
            float x=915-columns*width/2+n%columns*width;
            float y=380+n/columns*(220f/rows);
            n++;
            if (rows==1)
            {
                CardArt(i,new Rect(x+3,y+7,134,201),Names[i]);
                if (copies>1)
                {
                    Rect badge=new(x+99,y+30,38,24);
                    Fill(badge,Navy);
                    Text(badge,$"×{copies}",18,Gold,true);
                }
            }
            else
            {
                float h=220f/rows-6;
                Fill(new Rect(x,y,width-6,h),Color.Lerp(Paper,Lettering(i/6),.08f));
                Icon(cardIcons[i],new Vector2(x+25,y+h/2),Mathf.Min(50,h+6));
                Text(new Rect(x+52,y,width-57,h),rows>4 ? $"{Names[i]} ×{copies}" : $"{Names[i]}\n{Tiers[i/6]} ×{copies}",17,Lettering(i/6));
            }
        }
    }
}
