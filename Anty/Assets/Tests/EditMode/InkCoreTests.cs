using NUnit.Framework;
using UnityEngine;

public class InkCoreTests
{
    [Test]
    public void T13_InkFinalContainsAllMatchCuesAndTimedTracks()
    {
        foreach (string path in new[]{
            "01_Orders/Deploy","01_Orders/Return","01_Orders/RaidLaunch","01_Orders/NoAnt","01_Orders/InvalidPath",
            "02_Battle/RaidStopped","02_Battle/Capture","02_Battle/RivalOut","02_Battle/LastTwo",
            "03_Augments/NoGold","03_Augments/Reroll","03_Augments/Rare","03_Augments/Legendary",
            "04_Flow/MatchStart","04_Flow/Pause","04_Flow/Resume","04_Flow/PageTurn","04_Flow/Countdown10",
            "05_Music/MarchToRush","05_Music/RushToStand","05_Music/FinalDuel",
            "06_Ambience/Heartbeat_Loop","06_Ambience/PaperRoom_Loop"})
        {
            var clip=Resources.Load<AudioClip>("InkFinal/"+path);
            Assert.IsNotNull(clip,path);
            Assert.Greater(clip.length,0,path);
            if (path.EndsWith("Countdown10")) Assert.AreEqual(10,clip.length,.01,path);
            if (path.EndsWith("FinalDuel")) Assert.AreEqual(6,clip.length,.01,path);
        }
    }

    [Test]
    public void T13_InkAudioCuesLoopsAndJinglesAreAvailable()
    {
        foreach (string path in new[]{
            "InkAudio/01_Draw/PenDown","InkAudio/01_Draw/PenSlow_Loop","InkAudio/01_Draw/PenFast_Loop",
            "InkAudio/01_Draw/CloseLoop","InkAudio/01_Draw/Cancel","InkAudio/01_Draw/Limit","InkAudio/01_Draw/Danger",
            "InkAudio/02_Battle/Feet_Loop","InkAudio/02_Battle/AntLost","InkAudio/02_Battle/Invasion",
            "InkAudio/02_Battle/BaseHit","InkAudio/02_Battle/BaseFall","InkAudio/02_Battle/ShieldBlock",
            "InkAudio/03_Reward/Coin1","InkAudio/03_Reward/Coin2","InkAudio/03_Reward/Coin3","InkAudio/03_Reward/AugmentOffer",
            "InkAudio/04_UI/Hover","InkAudio/04_UI/Click","InkAudio/04_UI/Back",
            "InkAudio/06_Results/Victory","InkAudio/06_Results/Defeat","InkAudio/06_Results/Draw",
            "Claim","Cut","Upgrade","Augment"})
        {
            var clip=Resources.Load<AudioClip>("Music/"+path);
            Assert.IsNotNull(clip,path);
            Assert.Greater(clip.length,0,path);
        }
    }

    [Test]
    public void T13_EffectsHaveTwelveCenteredFrames()
    {
        foreach (string effect in new[]{"InkBurst","TrailCut","ShieldBreak","CoinPop","NestFall"})
            for (int i=0;i<12;i++) CheckArt($"InkFX/Frames/{effect}/{i:00}",256,256);
    }

    [Test]
    public void T13_ResultsAndMenuArtHaveExpectedProportions()
    {
        foreach (string name in new[]{"Victory","Defeat","Draw","Trophy"})
            CheckArt("InkResults/Results/"+name,768,512);
        CheckArt("InkResults/Panel/Results",1024,1024);
        foreach (string name in new[]{"Play","Replay","Home","Spectate","Help","Stats","Medal",
            "Settings","SoundOn","Mute","Back","Close"})
            CheckArt("InkResults/Menu/"+name,256,256);
    }

    static void CheckArt(string path,int width,int height)
    {
        var sprite=Resources.Load<Sprite>(path);
        Assert.IsNotNull(sprite,path);
        Assert.AreEqual(new Rect(0,0,width,height),sprite.rect,path);
        Assert.AreEqual(new Vector2(width/2,height/2),sprite.pivot,path);
    }

    [Test]
    public void T13_InkUIHasCompleteButtonsPanelsAndAlignedWheelLayers()
    {
        string[] paths={"Buttons/Normal","Buttons/Pressed","Buttons/Highlight","Buttons/Confirm",
            "Buttons/Cancel","Buttons/Disabled","Panels/Paper","Panels/Blue","Panels/Alert","Panels/Tip",
            "Radial/Base","Radial/Q","Radial/W","Radial/E"};
        foreach (string path in paths)
        {
            var sprite=Resources.Load<Sprite>("InkUI/"+path);
            Assert.IsNotNull(sprite,path);
            if (!path.StartsWith("Radial/")) continue;
            Assert.AreEqual(new Rect(0,0,768,768),sprite.rect);
            Assert.AreEqual(new Vector2(384,384),sprite.pivot);
        }
    }

    [Test]
    public void T09_T13_EveryAugmentHasArtInItsTier()
    {
        string[] tiers={"Common","Rare","Legendary"};
        var cards=System.Enum.GetValues(typeof(Anty.Card));
        Assert.AreEqual(18,cards.Length);
        foreach (string tier in tiers)
        {
            var frame=Resources.Load<Sprite>("InkAugments/Cards/"+tier);
            Assert.IsNotNull(frame,tier);
            Assert.AreEqual(2*frame.rect.height,3*frame.rect.width,tier);
        }
        foreach (Anty.Card card in cards)
        {
            int index=(int)card;
            var icon=Resources.Load<Sprite>($"InkAugments/Icons/{tiers[index/6][0]}{index%6+1:00}");
            Assert.IsNotNull(icon,card.ToString());
            Assert.AreEqual(icon.rect.width,icon.rect.height,card.ToString());
        }
    }

    [Test]
    public void T13_BoardTexturesAndShaderAreAvailable()
    {
        var map=Resources.Load<Texture2D>("Playmap");
        Assert.IsNotNull(map);
        Assert.Greater(map.width,map.height);
        Assert.AreEqual(TextureWrapMode.Clamp,map.wrapMode);
        string[] paths={
            "Units/Walk_00","Units/Walk_01","Units/Walk_02","Units/Walk_03",
            "World/GraphPaper","World/Nest","World/Flag","World/Eraser","World/Pin","World/InkSpot","World/Tear",
            "UI/Recruit","UI/Speed","UI/Range","UI/Coin","UI/Reroll","UI/Target","UI/Alert",
            "UI/Exposed","UI/Shield","UI/Pen","Masks/Gauge","Masks/Hatch","Masks/PenStroke"
        };
        foreach (string path in paths)
        {
            var texture=Resources.Load<Texture2D>("InkCore/"+path);
            Assert.IsNotNull(texture,path);
            if (path.StartsWith("Units/")) Assert.AreEqual(texture.width,texture.height,path);
        }
        var shader=Resources.Load<Shader>("InkBoard");
        Assert.IsNotNull(shader);
        Assert.AreEqual(3,shader.passCount);
    }
}
