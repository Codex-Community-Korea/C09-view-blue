using UnityEngine;
using static Anty.Expansion;

public sealed partial class ExpansionBoard
{
    enum Glyph { None, Play, Replay, Home, Spectate, Help, Stats, Medal, Settings, SoundOn, Mute, Back, Close }
    readonly Texture2D[] symbols=new Texture2D[(int)Glyph.Close+1];
    Texture2D scoreSheet, victory, defeat, draw, trophy;

    void LoadResults()
    {
        for (int i=1;i<symbols.Length;i++)
            symbols[i]=Resources.Load<Texture2D>("InkResults/Menu/"+(Glyph)i);
        scoreSheet=Resources.Load<Texture2D>("InkResults/Panel/Results");
        victory=Resources.Load<Texture2D>("InkResults/Results/Victory");
        defeat=Resources.Load<Texture2D>("InkResults/Results/Defeat");
        draw=Resources.Load<Texture2D>("InkResults/Results/Draw");
        trophy=Resources.Load<Texture2D>("InkResults/Results/Trophy");
    }

    void MuteButton(Rect rect)
    {
        if (Button(rect,sound.Muted?"소리 켜기":"음소거",Face.Normal,22,sound.Muted?Glyph.Mute:Glyph.SoundOn))
            sound.Muted=!sound.Muted;
    }

    void Settings()
    {
        GUI.DrawTexture(new Rect(258,105,764,510),feature);
        Icon(symbols[(int)Glyph.Settings],new Vector2(428,207),80);
        Text(new Rect(480,164,445,86),"소리 설정",49,Navy);
        Text(new Rect(380,269,240,60),$"배경 음악   {sound.Music*100:0}%",28,Navy);
        sound.Music=GUI.HorizontalSlider(new Rect(621,294,260,28),sound.Music,0,1);
        Text(new Rect(380,343,240,60),$"효과음      {sound.Effects*100:0}%",28,Navy);
        sound.Effects=GUI.HorizontalSlider(new Rect(621,368,260,28),sound.Effects,0,1);
        MuteButton(new Rect(380,450,250,65));
        if (Button(new Rect(648,450,230,65),"닫기",Face.Confirm,24,Glyph.Close)) page=Page.Menu;
    }

    bool IsDraw => game.Alive==0 && game.Rank(localSeat)==1;

    void Results()
    {
        bool won=game.Winner==localSeat;
        string title=won?"최후의 군체":IsDraw?"무승부":game.Cause(localSeat) switch
        {
            Defeat.Occupied=>"본진 점령당함", Defeat.Invaded=>"본진 함락",
            Defeat.NoAnts=>"개미 전멸", _=>"영토 부족"
        };
        Text(new Rect(20,42,552,90),title,62,won?Gold:Paper,true);
        GUI.DrawTexture(new Rect(20,141,552,368),won?victory:IsDraw?draw:defeat,ScaleMode.ScaleToFit);
        string outcome=game.Finished ? game.Winner==0 ? "공동 탈락" : $"승자  {TeamColors[game.Winner]}" : "경기 진행 중";
        Text(new Rect(20,506,552,50),outcome,28,Gold,true);
        if (Online)
        {
            if (Button(new Rect(144,569,304,70),"방 나가기",Face.Confirm,27,Glyph.Home)) { LeaveRoom(); return; }
        }
        else
        {
            if (Button(new Rect(63,569,232,70),"다시 시작",Face.Confirm,27,Glyph.Replay)) { StartMatch(); return; }
            if (Button(new Rect(307,569,222,70),"메뉴",Face.Normal,27,Glyph.Home)) { page=Page.Menu; return; }
        }
        if (!game.Finished && Button(new Rect(156,644,280,56),"계속 관전",Face.Highlight,24,Glyph.Spectate))
        {
            watching=true;
            page=Page.Match;
            return;
        }

        // Leave the top of the sheet free for the painted clip.
        GUI.DrawTexture(new Rect(570,4,690,690),scoreSheet,ScaleMode.ScaleToFit);
        Icon(symbols[(int)Glyph.Medal],new Vector2(684,138),85);
        Text(new Rect(735,96,220,84),$"{game.Rank(localSeat)}위",58,Blue);
        Text(new Rect(955,108,238,60),$"생존  {Clock(endTick)}",32,Navy,true);
        Fill(new Rect(645,188,540,2),Blue);
        Text(new Rect(648,204,268,50),$"최대 영토    {Me.Peak}",27,Navy);
        Text(new Rect(944,204,253,50),$"최종 영토    {finalArea}",27,Navy);
        Text(new Rect(648,258,268,50),$"처치    {Me.Kills}",27,Navy);
        Text(new Rect(944,258,253,50),$"손실    {Me.Losses}",27,Navy);
        Fill(new Rect(645,320,540,2),Blue);
        Text(new Rect(648,330,534,48),"획득 증강",27,Blue);
        DrawFinalHand();
        Text(new Rect(625,608,580,42),$"{LevelName(game.Level)}    /    MAP0{game.Template}    /    시드 {matchSeed}",22,Blue,true);
    }
}
