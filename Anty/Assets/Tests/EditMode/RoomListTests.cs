using System;
using Anty;
using NUnit.Framework;
using Unity.Services.Lobbies.Models;

public class RoomListTests
{
    static Lobby Example(int slots=4,bool locked=false,bool hidden=false,bool password=false)
    {
        var options=AntLobby.Options(Expansion.Difficulty.Normal,"ABCDEF",Guid.NewGuid().ToString());
        return new Lobby(id:"example",name:"사탕 정원",maxPlayers:6,availableSlots:slots,
            isPrivate:hidden,isLocked:locked,hasPassword:password,data:options.Data);
    }

    [Test]
    public void MP06_ListingRequiresOnlyPublicData()
    {
        var room=Example();
        Assert.AreEqual(DataObject.VisibilityOptions.Member,room.Data["relay"].Visibility);
        Assert.AreEqual("ABCDEF",AntLobby.GetRelayCode(room));
        room.Data.Remove("relay");
        Assert.True(AntLobby.TryRead(room,out var item));
        Assert.AreEqual("example",item.Id);
        Assert.AreEqual(2,item.Count);
        Assert.AreEqual(Expansion.Difficulty.Normal,item.Level);
        Assert.Throws<InvalidOperationException>(()=>AntLobby.GetRelayCode(room));
    }

    [Test]
    public void MP07_FilterClosedRoomsButAllowLastGuestToConnect()
    {
        foreach (var room in new[]{Example(0),Example(6),Example(locked:true),Example(hidden:true),Example(password:true)})
            Assert.False(AntLobby.TryRead(room,out _));
        Assert.AreEqual("ABCDEF",AntLobby.GetRelayCode(Example(0)));
        var old=Example();
        old.Data.Remove("game");
        Assert.False(AntLobby.TryRead(old,out _));
        Assert.Throws<InvalidOperationException>(()=>AntLobby.GetRelayCode(old));
    }

    [Test]
    public void MP08_QueryTargetsCurrentProtocolAndNewestOpenRooms()
    {
        var options=AntLobby.Query();
        var example=Example();
        Assert.True(options.Filters.Exists(x=>x.Field==QueryFilter.FieldOptions.S1 && x.Value==example.Data["game"].Value));
        Assert.True(options.Filters.Exists(x=>x.Field==QueryFilter.FieldOptions.AvailableSlots && x.Op==QueryFilter.OpOptions.GT && x.Value=="0"));
        Assert.True(options.Filters.Exists(x=>x.Field==QueryFilter.FieldOptions.IsLocked && x.Value=="false"));
        Assert.AreEqual(QueryOrder.FieldOptions.Created,options.Order[0].Field);
        Assert.False(options.Order[0].Asc);
    }
}
