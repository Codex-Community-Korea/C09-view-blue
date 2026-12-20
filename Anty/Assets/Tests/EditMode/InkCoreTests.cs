using NUnit.Framework;
using UnityEngine;

public class InkCoreTests
{
    [Test]
    public void T13_BoardTexturesAndShaderAreAvailable()
    {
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
