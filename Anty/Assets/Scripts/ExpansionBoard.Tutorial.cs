using Anty;
using UnityEngine;
using UnityEngine.InputSystem;
using static Anty.Expansion;
using Cue = AntyAudio.Cue;

public sealed partial class ExpansionBoard
{
    FirstMatchTutorial tutorial;
    Texture2D narration;
    Cell[] example;
    int lessonTarget;
    float dialogueAt, savedScale;
    Vector2 savedFocus;
    bool previewing;
    bool Guiding => tutorial!=null && tutorial.Step!=Lesson.Play;
    static Rect UpgradeRect(int index) => new(1000,173+index*99,260,88);

    void StartTutorial(Cell home)
    {
        narration ??= Resources.Load<Texture2D>("Narration");
        example=FirstMatchTutorial.Example(home);
        lessonTarget=0;
        previewing=false;
        magnification=2.35f;
        focus=new Vector2(home.X+(home.X<Width/2 ? 7 : -7),home.Y-7);
        ClampFocus();
        OpenDialogue();
    }

    // Pause only the solo simulation. Input, IMGUI and the narrator keep updating.
    bool UpdateTutorial(Keyboard keys)
    {
        if (!Guiding) return false;
        if (!Application.isFocused) return true;
        if (keys?.escapeKey.wasPressedThisFrame==true)
        {
            if (Drawing) StopDrawing();
            else SkipTutorial();
            return true;
        }
        if (tutorial.Talking)
        {
            if (keys?.enterKey.wasPressedThisFrame==true || keys?.spaceKey.wasPressedThisFrame==true)
                NextLesson();
            return true;
        }
        var mouse=Mouse.current;
        if (mouse==null) return true;
        Vector2 raw=mouse.position.ReadValue();
        previousPointer=pointer;
        pointer=(new Vector2(raw.x,Screen.height-raw.y)-Margin)/Zoom;
        RouteInput(mouse);
        if (Drawing)
            sound.Battlefield((pointer-previousPointer).magnitude/Mathf.Max(.001f,Time.unscaledDeltaTime),false,false);
        return true;
    }

    bool CheckTutorialOffers()
    {
        // Do not interrupt a stroke, a purchase gesture or the timed card choice.
        if (tutorial==null || Drawing || radial || panning || Me.Deadline>0 ||
            Mouse.current?.leftButton.isPressed==true) return false;
        tutorial.Observe(MyArea,affordable[0] || affordable[1] || affordable[2]);
        if (!tutorial.Talking) return false;
        OpenDialogue();
        sound.Play(Cue.PageTurn);
        return true;
    }

    void OpenDialogue()
    {
        dialogueAt=Time.unscaledTime;
        hoverBase=0;
        flash=0;
        var step=tutorial.Step;
        if (step is not (Lesson.Capture or Lesson.Shrink or Lesson.Raid or Lesson.Exchange or Lesson.Blocked))
            return;
        if (!previewing)
        {
            savedFocus=focus;
            savedScale=magnification;
            previewing=true;
        }
        Cell home=game.StartCell(1);
        if (step==Lesson.Capture)
        {
            double nearest=double.MaxValue;
            lessonTarget=0;
            for (int id=2;id<=6;id++)
            {
                if (game.SiteOwner(id)!=id) continue;
                double distance=Cell.Distance(home,game.StartCell(id));
                if (distance>=nearest) continue;
                nearest=distance;
                lessonTarget=id;
            }
        }
        if (step!=Lesson.Blocked && lessonTarget==0) return;
        Cell targetCell=step==Lesson.Blocked ? tutorial.Obstacle : game.StartCell(lessonTarget);
        var targetPoint=new Vector2(targetCell.X+.5f,targetCell.Y+.5f);
        magnification=2.35f;
        focus=targetPoint-Vector2.up*7;
        if (step==Lesson.Raid || step==Lesson.Exchange)
        {
            var origin=new Vector2(home.X+.5f,home.Y+.5f);
            var span=targetPoint-origin;
            magnification=Mathf.Clamp(Mathf.Min(740/(Mathf.Abs(span.x)+1),300/(Mathf.Abs(span.y)+1))/4,
                Board.width/(Width*4f),1.65f);
            focus=(origin+targetPoint)*.5f-Vector2.up*(68/Scale);
        }
        ClampFocus();
    }

    void ClosePreview()
    {
        if (!previewing) return;
        previewing=false;
        focus=savedFocus;
        magnification=savedScale;
    }

    void NextLesson()
    {
        bool finishedIntro=tutorial.Step==Lesson.Exchange;
        tutorial.Next();
        sound.Play(Cue.PageTurn);
        if (tutorial.Talking) OpenDialogue();
        else
        {
            ClosePreview();
            if (finishedIntro) ResetTutorialView();
            dialogueAt=Time.unscaledTime;
        }
    }

    void SkipTutorial()
    {
        ClosePreview();
        if (game.Ticks==0 || tutorial.Step is Lesson.Gained or Lesson.Ways or Lesson.Capture or Lesson.Shrink or Lesson.Raid or Lesson.Exchange)
            ResetTutorialView();
        StopDrawing();
        tutorial=null;
        Feedback("안내를 마쳤어요. 조작 방법에서 다시 볼 수 있어요.",Cue.Back);
    }

    void ResetTutorialView()
    {
        var home=game.StartCell(1);
        magnification=1.45f;
        focus=new Vector2(home.X,home.Y);
        ClampFocus();
    }

    string LessonText() => tutorial.Step switch
    {
        Lesson.Goal=>"상대 개미를 모두 없애야 이겨요!\n파란 깃발이 보이죠? 여기가 우리 본진이에요.",
        Lesson.Pen=>"우선 볼펜으로 선을 그어 영토를 넓혀 볼까요?",
        Lesson.Loop=>"선은 우리 땅에서 시작해서 우리 땅에서 끝나야 해요.\n파란 땅에서 클릭한 채 바깥으로 끌고, 다시 돌아오세요!",
        Lesson.Gained=>"해냈어요! 개미가 돌아오니 파란 땅이 넓어졌죠?\n영토가 넓어질수록 설탕이 더 빨리 쌓여요.",
        Lesson.Ways=>"이제 상대 개미를 없애는 세 가지 방법을 알려 줄게요!",
        Lesson.Capture=>"첫째, 상대 본진을 우리 영토로 둘러싸세요.\n본진을 차지하면 그 진영의 개미가 모두 사라져요!",
        Lesson.Shrink=>$"둘째, 상대 땅을 빼앗아서 작게 만드세요.\n처음엔 100칸이에요. {MinimumArea}칸 미만으로 줄면 탈락해요!",
        Lesson.Raid=>"셋째, 상대 본진을 마우스 왼쪽 버튼으로 클릭하세요.\n우리 본진에서 대기하던 개미가 그곳으로 진격해요!",
        Lesson.Exchange=>"도착한 개미는 자신을 희생해 수비 개미 한 마리를 없애요.\n수비할 개미가 없으면 본진을 차지할 수 있어요!",
        Lesson.TooLong=>$"잠깐! 지금은 {game.Limit(1):0}칸까지만 그릴 수 있어요.\n오른쪽의 ‘길이’를 강화하면 더 길게 그릴 수 있어요.",
        Lesson.Income=>"영토를 넓혀 설탕을 모아 보세요.\n설탕으로 개미를 늘리고 속도와 길이도 강화할 수 있어요!",
        Lesson.Blocked=>"앗, 장애물에 닿았어요! 맵 곳곳에 장애물이 있어요.\n여기에는 선을 그을 수 없으니 옆으로 돌아가세요.",
        Lesson.Upgrade=>"설탕이 모였어요!\n오른쪽에서 빛나는 능력치를 클릭하면 강화할 수 있어요.",
        _=>""
    };

    void DrawTutorial()
    {
        var step=tutorial.Step;
        float age=Time.unscaledTime-dialogueAt;
        float pulse=.5f+.5f*Mathf.Sin(Time.unscaledTime*5);
        if (Event.current.type==EventType.Repaint)
        {
            if (tutorial.Talking) Fill(Board,new Color(.05f,.08f,.17f,.16f));
            DrawLessonFocus(step,pulse);
        }
        if (step==Lesson.Practice)
        {
            Text(new Rect(20,662,960,48),flash>Time.time ? notice : Drawing ?
                "이제 파란 땅으로 돌아오세요!   ·   버튼을 놓으면 취소돼요" :
                "볼펜을 따라 파란 땅에서 드래그해 보세요.   ·   시작한 땅으로 돌아오면 출발해요!",22,Paper,true);
        }
        else
        {
            float rise=1-Mathf.SmoothStep(0,1,age/.20f);
            Rect panel=new(18,384+rise*18,955,315);
            if (narration) GUI.DrawTexture(panel,narration);
            else Fill(new Rect(40,panel.y+164,910,140),Paper);
            Text(new Rect(80,panel.y+184,838,86),LessonText(),27,Navy);
            string action=step==Lesson.Loop ? "직접 해 보기" : step==Lesson.Upgrade ? "나중에 강화" :
                step==Lesson.Exchange ? "경기 계속" : "다음";
            Text(new Rect(620,panel.y+267,260,31),"클릭 또는 Enter   ·   "+action,18,Blue,true);
            if (GUI.Button(new Rect(40,panel.y+165,908,145),GUIContent.none,GUIStyle.none))
            { NextLesson(); return; }
            if (step==Lesson.Upgrade)
                for (int i=0;i<3;i++)
                {
                    if (!affordable[i]) continue;
                    Rect r=UpgradeRect(i);
                    HoverSound(r);
                    if (!GUI.Button(r,GUIContent.none,GUIStyle.none)) continue;
                    Purchase((Upgrade)i);
                    NextLesson();
                    return;
                }
        }
        if (!Drawing && Button(new Rect(1000,557,260,61),"안내 건너뛰기",Face.Normal,21))
            SkipTutorial();
    }

    void DrawLessonFocus(Lesson step,float pulse)
    {
        Vector2 home=Board.position+Center(game.StartCell(1));
        if (step==Lesson.Goal || step==Lesson.Gained)
            Highlight(home,62+6*pulse,Gold);
        if (step==Lesson.Gained || step==Lesson.Income || step==Lesson.Upgrade)
            Emphasize(new Rect(994,7,273,49),pulse);
        if (step==Lesson.TooLong) Emphasize(UpgradeRect(2),pulse);
        if (step==Lesson.Upgrade)
            for (int i=0;i<3;i++)
                if (affordable[i]) Emphasize(UpgradeRect(i),pulse);
        if (step==Lesson.Blocked)
        {
            var hit=Board.position+Center(tutorial.Obstacle);
            Highlight(hit,20+10*pulse,Ink[2]);
            Icon(alert,hit-Vector2.up*56,54);
        }
        if (step is Lesson.Pen or Lesson.Loop or Lesson.Practice)
        {
            var end=Board.position+Center(example[^1]);
            Highlight(end,12+3*pulse,Paper);
            if (Drawing) return;
            float t=Mathf.Repeat((Time.unscaledTime-dialogueAt)*.34f,1);
            int side=example[1].X>example[0].X ? 1 : -1;
            for (int i=1;i<example.Length;i++)
            {
                Vector2 a=Center(example[i-1]),b=Center(example[i]);
                int count=Mathf.CeilToInt((b-a).magnitude/15);
                for (int j=0;j<count;j++)
                    Stroke(Vector2.Lerp(a,b,j/(float)count),Vector2.Lerp(a,b,(j+.55f)/count),Blue,5,j+1);
            }
            Vector2 start=Board.position+Center(example[0]);
            Highlight(start,13+5*pulse,Gold);
            float labelX=Board.position.x+Center(example[1]).x+side*68-34;
            Text(new Rect(labelX,start.y+32,68,31),"시작",23,Navy,true);
            Text(new Rect(labelX,end.y-64,68,31),"도착",23,Navy,true);
            Vector2 arrow=Board.position+(Center(example[1])+Center(example[2]))*.5f;
            for (int sign=-1;sign<=1;sign+=2)
                Stroke(arrow-Board.position+new Vector2(9*sign,6),arrow-Board.position-Vector2.up*6,Blue,5,1);
            float progress=Mathf.Clamp01((t-.1f)/.8f)*3;
            int leg=Mathf.Min(2,(int)progress);
            var tip=Vector2.Lerp(Center(example[leg]),Center(example[leg+1]),progress-leg);
            Icon(pen,Board.position+tip+new Vector2(22,-29),73);
        }
        if (lessonTarget==0 || step is not (Lesson.Capture or Lesson.Shrink or Lesson.Raid or Lesson.Exchange)) return;
        var targetPoint=Board.position+Center(game.StartCell(lessonTarget));
        if (step==Lesson.Capture || step==Lesson.Shrink)
        {
            float radius=step==Lesson.Capture ? 95+4*pulse : 38+22*pulse;
            Highlight(targetPoint,radius,step==Lesson.Capture ? Blue : Ink[2]);
            return;
        }
        var path=game.RaidPath(lessonTarget);
        if (path!=null && path.Count>1)
        {
            for (int j=1;j<path.Count;j+=2)
                Stroke(Center(path[j-1]),Center(path[j]),Blue,5,j);
            float time=Time.unscaledTime-dialogueAt;
            int index=(int)(Mathf.Repeat(time*.42f,1)*path.Count);
            Icon(walk[(int)(time*9)%4],Board.position+Center(path[index]),43);
        }
        Highlight(home,NestSize*.67f,Blue);
        Highlight(targetPoint,NestSize*.72f+6*pulse,Gold);
        Icon(target,targetPoint,NestSize*1.4f);
    }

    static void Highlight(Vector2 point,float radius,Color tint)
    {
        GUI.DrawTexture(Square(point,radius*2+4),Texture2D.whiteTexture,ScaleMode.StretchToFill,true,0,Navy,6,radius+2);
        GUI.DrawTexture(Square(point,radius*2),Texture2D.whiteTexture,ScaleMode.StretchToFill,true,0,tint,3,radius);
    }

    static void Emphasize(Rect rect,float pulse)
    {
        float pad=3+3*pulse;
        rect.xMin-=pad; rect.xMax+=pad;
        rect.yMin-=pad; rect.yMax+=pad;
        GUI.DrawTexture(rect,Texture2D.whiteTexture,ScaleMode.StretchToFill,true,0,Gold,3,16);
        float x=rect.x-18-pulse*7;
        for (int i=0;i<14;i++)
            Fill(new Rect(x+i,rect.center.y-14+i,2,28-2*i),Gold);
    }
}
