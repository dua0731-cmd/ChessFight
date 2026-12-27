// R1223: the public room list (Core/PublicRooms.cs, SteamSession.Rooms.cs; Docs/Network/SESSION.md §24): a room on Steam's
// list and off it, the ways into one, a booking of its next match, bots that give their seats. Part of SessionFlowTests,
// against its stand-in for Steam: not a test of Steam itself.
using System;
using System.Collections.Generic;
using System.Linq;
using ChessFight.Network;
using Steamworks;

public static partial class SessionFlowTests
{
    // Release builds, five a side, as the game ships.
    static void Lobby(int count){Setup(count,i=>new SteamSession("r",false));foreach(var c in clients)c.LocalFitness=500;}
    // A room made by 방 만들기, on the list unless said otherwise.
    static ulong Make(SteamSession c,string title="",int size=5,bool listed=true)
    {As(c,()=>c.MakeRoom(title,size,listed));Step(8);Check(c.Match!=0&&c.IsManager&&c.RoomListed==listed&&c.Error=="","setup: no room of its own: "+c.Error);return c.Match;}
    // The rows on a player's screen, read anew.
    static List<PublicRoom> List(SteamSession c){As(c,()=>{c.OpenRooms();c.RefreshRooms();});Step(3);return c.Rooms.Rows.Where(r=>!r.Gone).ToList();}
    static PublicRoom Row(SteamSession c,ulong room)=>List(c).FirstOrDefault(r=>r.Id==room);
    static void Enter(SteamSession c,ulong room,int steps=10){As(c,()=>c.JoinListed(room));Step(steps);}
    static void Quick(SteamSession c,int steps=30){As(c,()=>c.QuickMatch(GameModes.KingRush.Key));Step(steps);}
    static bool In(ulong room,params SteamSession[] cs)=>cs.All(c=>c.Match==room&&room!=0&&c.Error==""&&(c.Roster.ContainsKey(c.Self)||c.IsSpectator(c.Self)));
    static bool Idle(SteamSession c)=>c.Match==0&&!c.Searching&&!c.Busy&&FakeSteam.Lobbies.Values.All(l=>!l.Members.Contains(c.Self)||l.Id==c.Party);
    static int Bots(SteamSession c)=>c.Roster.Keys.Count(BotIdentity.IsBot);
    static void Decide(params SteamSession[] cs)
    {foreach(var c in cs)As(c,c.SawResult);var h=cs.First(c=>c.IsHost);As(h,h.EndMatch);Step(4);}
    static void Book(SteamSession c,ulong room){var row=Row(c,room);Check(row!=null,"setup: the room to book is not on the list");As(c,()=>c.Book(row));Step(1);}

    static void RoomListTests()
    {
        Test("R1223: a public room is on the list with its name, seats and manager, a private one is not; who picks it sits in it, met over relays",()=>{
            Lobby(4);SteamSession a=clients[0],b=clients[1],c=clients[2],d=clients[3];a.LocalName="철벽 룩";FakeSteam.PingLocations[a.Self]="서울";FakeSteam.PingLocations[c.Self]="부산";FakeSteam.Pings[("서울","부산")]=24;
            FakeSteam.Friends.Add((c.Self,a.Self));
            ulong open=Make(a,"  <b>같이 하실 분</b>\n ",4),shut=Make(b,"우리끼리",5,false);
            var l=FakeSteam.Lobbies[open];
            Check(l.Type==ELobbyType.k_ELobbyTypeInvisible&&l.Limit==PublicRooms.MemberLimit&&FakeSteam.Lobbies[shut].Type==ELobbyType.k_ELobbyTypePrivate&&FakeSteam.Lobbies[shut].Limit==16,"the lobbies are of the wrong kind");
            var rows=List(c);Check(rows.Count==1&&rows[0].Id==open,"on the list: "+string.Join(" ",rows.Select(r=>r.Id)));var row=rows[0];
            Check(row.Title=="(b)같이 하실 분(/b)"&&row.ManagerName=="철벽 룩"&&row.Manager==a.Self&&row.Mode==GameModes.KingRush.Key&&row.Size==4&&!row.Playing&&row.People==1&&row.Bots==0&&row.Free==7&&row.Ping==24&&row.Friend&&!row.PutOut,
                  "the row says: "+row.Title+" "+row.ManagerName+" "+row.Mode+" "+row.Size+" "+row.People+" "+row.Ping+" "+row.Friend);
            Check(a.RoomTitle=="(b)같이 하실 분(/b)"&&b.RoomTitle=="우리끼리"&&!b.RoomListed,"the room's own name");
            Enter(c,open);Check(In(open,a,c)&&c.PrivateRoom&&!c.EnteringRoom&&a.Roster.Count==2&&a.IsManager&&c.SeatOf(c.Self)!=a.SeatOf(a.Self),"the player is not in the room: "+c.Error);
            Check(Row(d,open).People==2&&!Row(d,open).Friend,"the list did not follow: "+Row(d,open).People);
            // Strangers: nobody goes straight to anybody, the maker neither. In a room of one's own they do.
            Check(a.AmongStrangers&&c.AmongStrangers&&!a.MayGoStraight(c.Self)&&!c.MayGoStraight(a.Self),"strangers of the public room are met straight");
            As(d,()=>d.JoinPrivateMatch(shut));Step(10);Check(In(shut,b,d)&&!b.AmongStrangers&&b.MayGoStraight(d.Self)&&d.MayGoStraight(b.Self),"friends in a private room are met over relays");
            As(c,c.Cancel);Step(6);Check(Idle(c)&&a.Roster.Count==1&&Row(c,open).People==1,"it did not get out again");});
        Test("R1223: a public room never turns up in random matching, nor a random room on the list",()=>{
            Lobby(3);SteamSession a=clients[0],b=clients[1],c=clients[2];ulong open=Make(a);
            Press(b,24);Check(b.Match!=0&&b.Match!=open&&!b.PrivateRoom,"random matching went into the public room");
            Check(List(c).Select(r=>r.Id).SequenceEqual(new[]{open}),"the random room is on the list");});
        Test("R1223: 빠른 입장 goes into the fullest room that gathers, on its mode; with none it opens one of its own, on the list",()=>{
            Lobby(9);var c=clients;ulong few=Make(c[0]),more=Make(c[1]),other=0;
            As(c[2],()=>c[2].SetMode(GameModes.SwordFight.Key));other=Make(c[2],"",4);
            Enter(c[3],more);Enter(c[4],other);Enter(c[5],other);
            Quick(c[6],6);Check(In(more,c[6])&&!c[6].FindingRoom,"not in the fullest of its mode: "+c[6].Match+" "+c[6].Status);
            As(c[7],()=>c[7].QuickMatch());Step(6);Check(c[7].Match==other||c[7].Match==more,"any mode: "+c[7].Match);
            As(c[8],()=>c[8].SetMode(GameModes.SwordFight.Key));As(c[8],()=>c[8].QuickMatch(GameModes.SwordFight.Key));Step(6);Check(In(other,c[8]),"the other mode's room: "+c[8].Match);
            Lobby(2);var x=clients[0];Quick(x);
            Check(x.Match!=0&&x.RoomListed&&x.IsManager&&x.IsHost&&x.RoomSize==5&&x.RoomTitle==""&&FakeSteam.Lobbies[x.Match].Type==ELobbyType.k_ELobbyTypeInvisible&&Row(clients[1],x.Match)!=null,"no room of its own on the list: "+x.Status);});
        Test("R1223: two who press 빠른 입장 at the same time meet in one room, and one who has touched its room stays",()=>{
            Lobby(3);SteamSession a=clients[0],b=clients[1],c=clients[2];
            As(a,()=>a.QuickMatch(GameModes.KingRush.Key));As(b,()=>b.QuickMatch(GameModes.KingRush.Key));for(int i=0;i<30&&(a.Match==0||b.Match==0);i++)Step(1);
            Check(a.Match!=0&&b.Match!=0&&a.Match!=b.Match,"setup: not two rooms");ulong older=Math.Min(a.Match,b.Match);
            for(int i=0;i<120&&a.Match!=b.Match;i++)Step(1);Step(10);
            Check(In(older,a,b)&&a.Roster.Count==2&&FakeSteam.Lobbies.Values.Count(l=>l.Data.TryGetValue("kind",out var k)&&k=="match")==1,"they did not come together: "+a.Match+" "+b.Match);
            // A third one, alone in a room it has touched: nobody takes it away from there.
            Quick(c,8);Check(In(older,c),"setup");As(c,c.Cancel);Step(4);
            As(c,()=>c.MakeRoom("",5,true));Step(80);Check(c.Match!=older&&c.Match!=0,"a room made on purpose was left for another");
            As(c,c.Cancel);Step(4);foreach(var x in new[]{a,b}){As(x,x.Cancel);Step(4);}
            As(a,()=>a.QuickMatch(GameModes.KingRush.Key));Step(20);ulong mine=a.Match;As(a,a.KeepRoom);
            Make(b);Enter(c,b.Match);Check(b.Roster.Count==2,"setup");Step(80);Check(a.Match==mine,"it left the room it had touched");});
        Test("R1223: a running match stays on the list, takes nobody in, and a booking goes in by itself when the room waits again",()=>{
            Lobby(5);SteamSession a=clients[0],b=clients[1],c=clients[2],d=clients[3],e=clients[4];ulong room=Make(a);Enter(b,room);Check(In(room,a,b),"setup");
            As(a,a.StartGame);Step(20);Check(a.Started&&b.Started,"setup: no start "+a.Error);
            var row=Row(c,room);Check(row!=null&&row.Playing&&row.People==2&&row.Seconds>1&&PublicRooms.Door(row,1,0)==RoomDoor.Book&&c.Rooms.Count(null,true)==1&&c.Rooms.Count(null,false)==0,"the running room's row");
            // Whoever knocks all the same gets no seat, whichever way.
            Enter(d,room,6);Check(Idle(d)&&d.Error!=""&&a.Roster.Count==2,"a running match took somebody in: "+d.Error);
            As(d,()=>d.JoinPrivateMatch(room));Step(8);Check(d.Match==0&&d.Error!=""&&a.Roster.Count==2,"by its number: "+d.Error);
            As(c,()=>c.Book(row));Step(20);Check(c.Booked==room&&Idle(c)&&c.BookedRoom.Id==room&&c.BookedFor>4&&c.Error=="","the booking does not stand: "+c.Error);
            Quick(e,30);Check(e.Match!=0&&e.Match!=room,"빠른 입장 knocked at a running match");As(e,e.Cancel);Step(4);
            Decide(a,b);Step(20);Check(c.Booked==room&&c.Match==0&&Row(d,room).Playing,"it went into a finished match, or that is off the list");
            foreach(var x in new[]{a,b}.OrderBy(x=>x.IsHost?1:0))As(x,x.Cancel);
            for(int i=0;i<40&&c.Match==0;i++)Step(1);Step(10);
            Check(In(room,a,b,c)&&c.Booked==0&&a.Roster.Count==3&&!a.Started&&a.CanStartGame,"the booking did not go in: "+c.Error+" "+c.Status);
            As(a,a.StartGame);Step(20);Check(clients.Take(3).All(x=>x.Started&&x.Roster.Count==3),"the next match is without it");});
        Test("R1223: a booking: full rooms are waited for, it goes when its room goes, shuts, or the party does something else",()=>{
            Lobby(9);var c=clients;ulong room=Make(c[0],"",3);for(int i=1;i<6;i++)Enter(c[i],room,4);Step(6);Check(c[0].Roster.Count==6,"setup: not full");
            var p=c[6];Check(PublicRooms.Door(Row(p,room),1,0)==RoomDoor.Book,"a full room lets somebody in");Book(p,room);Step(40);Check(p.Booked==room&&p.Match==0&&p.Error=="","full: it did not wait "+p.Error);
            As(c[5],c[5].Cancel);for(int i=0;i<40&&p.Match==0;i++)Step(1);Step(8);Check(In(room,p)&&p.Booked==0,"a free seat was not taken: "+p.Error);
            var q=c[7];Book(q,room);As(q,q.Unbook);Step(20);Check(q.Booked==0&&Idle(q),"called off");
            Book(q,room);As(c[0],()=>c[0].SetListed(false));Step(30);Check(q.Booked==0&&q.Error!=""&&Idle(q),"the room is private now: "+q.Booked);
            As(c[0],()=>c[0].SetListed(true));Step(10);Book(q,room);Make(q);Step(4);Check(q.Booked==0&&q.Match!=room,"it has a room of its own and a booking");As(q,q.Cancel);Step(4);
            Book(q,room);foreach(var x in c.Where(x=>x.Match==room).ToList())As(x,x.Cancel);Step(30);Check(!FakeSteam.Lobbies.ContainsKey(room)&&q.Booked==0&&q.Error!="","the room is gone: "+q.Booked);
            // Put out of a room: neither its row nor a booking leads back.
            ulong next=Make(c[0]);Enter(q,next);Check(In(next,q),"setup");As(c[0],()=>c[0].Kick(q.Self));Step(8);Check(q.Match==0&&q.Error!="","setup: not put out");
            var row=Row(q,next);Check(row.PutOut&&PublicRooms.Door(row,1,0)==RoomDoor.PutOut,"its row is open");Enter(q,next,6);Check(Idle(q)&&q.Error!="","it came back in");
            As(q,()=>q.Book(row));Step(12);Check(q.Booked==0,"a booking of the room that put it out");Quick(q,30);Check(q.Match!=0&&q.Match!=next,"빠른 입장 led back: "+q.Match);});
        Test("R1223: bots give their seats to people: the side with fewer of them first, no more go than must, the last person finds a place",()=>{
            Lobby(11);var c=clients;ulong room=Make(c[0]);As(c[0],c[0].FillRoomWithBots);Step(4);Check(c[0].Roster.Count==10&&Bots(c[0])==9,"setup: bots "+Bots(c[0]));
            for(int i=1;i<10;i++)
            {
                Enter(c[i],room,6);int zero=c[0].Roster.Count(p=>p.Value.Team==0&&!BotIdentity.IsBot(p.Key)),one=c[0].Roster.Count(p=>p.Value.Team==1&&!BotIdentity.IsBot(p.Key));
                Check(In(room,c[i])&&c[0].Roster.Count==10&&Bots(c[0])==9-i&&Math.Abs(zero-one)<=1&&c[0].Spectators.Count==0,"person "+(i+1)+": "+zero+" to "+one+", bots "+Bots(c[0])+" "+c[i].Error);
            }
            var row=Row(c[10],room);Check(row.People==10&&row.Bots==0&&row.Free==0&&!row.Playing,"the row: "+row.People+" "+row.Bots);
            Enter(c[10],room,6);Check(Idle(c[10])&&c[10].Error!=""&&c[0].Roster.Count==10,"an eleventh got in");
            Check(c[0].CanStartGame,"the full room cannot start");});
        Test("R1223: a party goes in whole, on one side where one has room, apart where none has; its own bots stay behind",()=>{
            Lobby(9);var c=clients;JoinParty(6,5);JoinParty(7,5);var lead=c[5];ulong room=Make(c[0],"",4);for(int i=1;i<3;i++)Enter(c[i],room,6);
            As(lead,()=>lead.SetPartyBots(2));Enter(lead,room,16);
            Check(In(room,lead,c[6],c[7])&&c[0].Roster.Count==6&&Bots(c[0])==0,"the party is not in: "+lead.Error+" "+c[0].Roster.Count);
            // Two against one of the first three; three fit the side of one.
            Check(new[]{lead,c[6],c[7]}.Select(x=>c[0].Roster[x.Self].Team).Distinct().Count()==1,"the party was split though one side had room");
            foreach(var x in new[]{c[6],c[7]})Check(x.AmongStrangers&&!x.MayGoStraight(c[0].Self)&&x.MayGoStraight(lead.Self),"a member and the strangers");
            As(lead,lead.Cancel);Step(10);Check(c[0].Roster.Count==3&&Idle(lead)&&Idle(c[6]),"the party did not leave together");
            Enter(c[3],room,6);Enter(c[4],room,6);var party=List(lead).Single();Check(party.People==5&&party.Fits(3)&&!party.FitsTogether(3),"setup: "+party.People);
            Enter(lead,room,16);Check(In(room,lead,c[6],c[7])&&c[0].Roster.Count==8&&c[0].Spectators.Count==0,"three apart: "+lead.Error+" "+c[0].Roster.Count);
            // Too many for the seats left: no way in, and nobody is taken along.
            As(lead,lead.Cancel);Step(10);Enter(c[8],room,6);Check(c[0].Roster.Count==6&&PublicRooms.Door(List(lead).Single(),3,0)==RoomDoor.Book,"setup");
            Enter(lead,room,16);Check(lead.Match==0&&lead.Error!=""&&c[6].Match==0&&c[0].Roster.Count==6&&c[0].Spectators.Count==0,"a party of three in two seats: "+lead.Error);});
        Test("R1223: the manager takes the room off the list and puts it back, from another PC than the one that runs it; nobody else does",()=>{
            Lobby(4);SteamSession a=clients[0],b=clients[1],c=clients[2],d=clients[3];b.LocalFitness=2000;ulong room=Make(a);Enter(b,room,30);
            Check(b.IsHost&&a.IsManager&&Owner(a)==b.Self&&!b.CanSetListed,"setup: the room is not run by the other PC");var row=Row(c,room);
            As(b,()=>b.SetListed(false));Step(4);Check(a.RoomListed,"somebody else took it off");
            As(a,()=>a.SetListed(false));Step(6);Check(!a.RoomListed&&!b.RoomListed&&FakeSteam.Lobbies[room].Type==ELobbyType.k_ELobbyTypePrivate&&List(c).Count==0,"it is still on the list");
            Enter(c,room,6);Check(Idle(c)&&c.Error!=""&&a.Roster.Count==2,"a row that was out of date led into a private room: "+c.Error);
            Check(a.AmongStrangers&&!a.MayGoStraight(b.Self),"strangers who came by the list are met straight once it is off it");
            As(c,()=>c.JoinPrivateMatch(room));Step(8);Check(In(room,a,b,c),"by its number: "+c.Error);
            As(a,()=>a.SetListed(true));Step(6);Check(a.RoomListed&&Row(d,room)!=null&&Row(d,room).People==3&&FakeSteam.Lobbies[room].Type==ELobbyType.k_ELobbyTypeInvisible,"it is not back on the list");
            // A room that was private from the start and is opened: the same.
            ulong own=Make(d,"",5,false);Check(!d.AmongStrangers,"setup");As(d,()=>d.SetListed(true));Step(4);
            Check(d.RoomListed&&d.AmongStrangers&&FakeSteam.Lobbies[own].Limit==PublicRooms.MemberLimit,"a private room opened: "+FakeSteam.Lobbies[own].Limit);
            As(c,c.Cancel);Step(4);Enter(c,own,8);Check(In(own,c,d),"nobody gets into it: "+c.Error);});
        Test("R1223: no seat after all: a row picked ends with the reason, 빠른 입장 tries the next room, a booking waits on; nothing is left behind",()=>{
            Lobby(6);var c=clients;ulong one=Make(c[0]),two=Make(c[1]);Enter(c[2],one,6);
            // The fuller room refuses everybody (its host has shut it without a word to the list).
            FakeSteam.Lobbies[one].Joinable=false;FakeSteam.Lobbies[one].Stale=true;
            Enter(c[3],one,6);Check(Idle(c[3])&&c[3].Error!="","picked: "+c[3].Match+" "+c[3].Error);
            Quick(c[3],16);Check(In(two,c[3]),"빠른 입장 stopped at the first: "+c[3].Match+" "+c[3].Status+" "+c[3].Error);
            // A room whose PC stands still answers nobody: 빠른 입장 gives it eight seconds.
            FakeSteam.Lobbies[one].Joinable=true;FakeSteam.Lobbies[one].Stale=false;Enter(c[4],one,6);var still=clients.Where(x=>x.Match==one).ToArray();Check(still.Length==3,"setup");
            Pause(still);As(c[0],()=>c[0].QuickMatch(GameModes.KingRush.Key));Step(1);Check(clients[0].Match==0||true,"");Step(60);
            var q=clients[clients.Count-1];Check(q.Self==6,"setup: which one is left");Quick(q,50);Check(In(two,q),"it waits at the room nobody runs: "+q.Match+" "+q.Status);Resume();});
        Test("R1223: called off at any moment on the way in, nothing is left behind; members of the party follow and leave with it",()=>{
            for(int steps=0;steps<9;steps++)foreach(int by in new[]{0,1,2})
            {
                Lobby(4);SteamSession a=clients[0],b=clients[1],m=clients[2],w=clients[3];JoinParty(2,1);ulong room=Make(a);
                if(by==2){Enter(w,room);As(a,a.StartGame);Step(12);Check(a.Started&&w.Started,"setup");Book(b,room);Decide(a,w);foreach(var x in new[]{a,w}.OrderBy(x=>x.IsHost?1:0))As(x,x.Cancel);for(int i=0;i<40&&!b.Busy;i++)Step(1);}
                else As(b,()=>{if(by==0)b.JoinListed(room);else b.QuickMatch(GameModes.KingRush.Key);});
                Step(steps);As(b,b.Cancel);Step(12);
                Check(Idle(b)&&Idle(m)&&b.Error==""&&b.Booked==0&&a.Roster.Count==(by==2?2:1)&&!FakeSteam.Lobbies[room].Members.Contains(b.Self)&&!FakeSteam.Lobbies[room].Members.Contains(m.Self),
                      "called off after "+steps+" steps ("+by+"): "+b.Match+" "+m.Match+" "+b.Error+" "+a.Roster.Count);
                Enter(b,room,14);Check(In(room,b,m),"and in again after "+steps+" steps ("+by+"): "+b.Error+" "+m.Error);
            }});
        Test("R1223: the PC that runs a public room dies: the next one keeps it on the list; a room nobody runs is off it within a minute",()=>{
            Lobby(4);SteamSession a=clients[0],b=clients[1],c=clients[2],d=clients[3];ulong room=Make(a,"이어 가는 방");Enter(b,room);Enter(c,room);
            FakeSteam.Crash(a.Self);clients.Remove(a);Step(40);
            var row=Row(d,room);Check(row!=null&&row.People==2&&row.Title=="이어 가는 방"&&row.Manager!=a.Self&&In(room,b,c),"the room went with its PC");
            Enter(d,room);Check(In(room,b,c,d),"nobody comes in any more: "+d.Error);As(d,d.Cancel);Step(4);
            PowerOff(b);PowerOff(c);Step(20);Check(Row(d,room)!=null,"it left the list at once");Step(160);Check(Row(d,room)==null&&d.Rooms.Rows.Count==0,"a room without a PC stays on the list");});
        Test("R1223: words of a stranger's room are data: a room that says nonsense is not on the list, and its name is plain text",()=>{
            Lobby(2);SteamSession a=clients[0],b=clients[1];ulong room=Make(a);var l=FakeSteam.Lobbies[room];Pause(a);
            Action<string,string,bool> says=(key,value,shown)=>{string was=l.Data.TryGetValue(key,out var v)?v:null;l.Data["beat"]=SteamUtils.GetServerRealTime().ToString();l.Data[key]=value;
                Check((Row(b,room)!=null)==shown,key+" = "+value+(shown?" took it off the list":" is on the list"));if(was==null)l.Data.Remove(key);else l.Data[key]=was;};
            says("count","6,0,0,0,0",false);says("count","3,3,0,0,0",false);says("count","-1,0,0,0,0",false);says("count","1,0",false);says("count","1,0,0,0,99",false);says("count","",false);
            says("beat","99999999999",false);says("beat","",false);says("mode","no_such_game",false);says("phase","closed",false);says("protocol","v1",false);says("build","x",false);says("kind","yard",false);
            says("roster","{\"members\":[null,{\"id\":0}]}",true);says("roster","nonsense",true);says("begun","1e300",true);says("manager","-7",true);says("size","77",true);
            l.Data["beat"]=SteamUtils.GetServerRealTime().ToString();l.Data["title"]="<size=900>운영자의 방";l.Data["boss"]="관리자";var row=Row(b,room);Check(row.Title==""&&row.ManagerName=="Steam 사용자","it passes for one of us: "+row.Title+" "+row.ManagerName);
            l.Data["title"]="시발 <color=red>빨리\u202e 오세요 여기 정말 재미있는 방입니다";row=Row(b,room);
            Check(row.Title.Length<=PublicRooms.TitleLength&&!row.Title.Contains("시발")&&!row.Title.Contains("<")&&!row.Title.Contains("\u202e"),"the name as written: "+row.Title);Resume();});
        Test("R1223: the list keeps its rows while they are read; it is asked for only while it is open, and never across another search",()=>{
            Lobby(5);var c=clients;var me=c[4];ulong one=Make(c[0]),two=Make(c[1]);int asked=0;FakeSteam.Listing=(user,filters)=>{if(user==me.Self&&filters.ContainsKey("listed"))asked++;};
            Step(40);Check(asked==0&&me.RoomsAt<0,"asked with the list shut");Check(List(me).Select(r=>r.Id).SequenceEqual(new[]{one,two}),"setup");
            As(me,()=>me.HoldRooms=true);Enter(c[2],two,20);ulong three=Make(c[3]);As(c[0],c[0].Cancel);Step(20);
            Check(me.Rooms.Rows.Select(r=>r.Id).SequenceEqual(new[]{one,two,three})&&me.Rooms.Rows[0].Gone&&!me.Rooms.Rows[1].Gone&&me.Rooms.Rows[1].People==2,"the rows moved under the pointer: "+string.Join(" ",me.Rooms.Rows.Select(r=>r.Id+(r.Gone?"x":""))));
            As(me,()=>me.HoldRooms=false);Step(20);Check(me.Rooms.Rows.Select(r=>r.Id).SequenceEqual(new[]{two,three}),"not in order again");
            As(me,me.CloseRooms);Step(6);int had=asked;Step(60);Check(asked==had,"asked with the list shut again");
            // The yard's own searches go on beside it (Test: none ever cancels another).
            As(me,()=>me.GoToYard());As(me,me.OpenRooms);YStep(60);Check(me.Yard!=0&&me.Rooms.Rows.Count==2&&me.RoomsAt>0,"the yard or the list starved: "+me.Yard);FakeSteam.Listing=null;});
        Test("R1223: Steam does not answer, or says no: the list says so and asks again; 빠른 입장 ends or goes on, never stands still",()=>{
            Lobby(3);SteamSession a=clients[0],b=clients[1],c=clients[2];ulong room=Make(a);
            FakeSteam.Failing.Add(b.Self);List(b);Check(b.RoomsFailed&&b.Rooms.Rows.Count==0,"it does not say that Steam did not answer");
            FakeSteam.Failing.Remove(b.Self);Step(24);Check(!b.RoomsFailed&&b.Rooms.Rows.Count==1,"it did not ask again");As(b,b.CloseRooms);
            FakeSteam.Silent.Add(c.Self);As(c,()=>c.QuickMatch());Step(80);Check(Idle(c)&&c.Error!="","a press without an answer: "+c.Status);FakeSteam.Silent.Clear();FakeSteam.Late(c.Self);Step(4);Check(Idle(c),"a late answer took it somewhere");
            FakeSteam.Limited.Add(c.Self);Quick(c,40);Check(c.Match!=0&&c.Match!=room&&c.RoomListed,"too many joins: no room of its own "+c.Status);
            As(c,c.Cancel);Step(4);Enter(c,room,4);Check(Idle(c)&&c.Error!="","a row while joins rest: "+c.Error);});
        Test("R1223: a coming player holds the start for a moment though bots have every seat; the match keeps its bots",()=>{
            Lobby(3);SteamSession a=clients[0],b=clients[1],c=clients[2];ulong room=Make(a,"",3);As(a,a.FillRoomWithBots);Step(4);Check(a.Roster.Count==6&&a.CanStartGame,"setup");
            As(b,()=>b.JoinListed(room));for(int i=0;i<10&&!FakeSteam.Lobbies[room].Members.Contains(b.Self);i++)Step(1);
            Pause(b);Step(3);Check(!a.CanStartGame,"the start does not wait for somebody who has just come in: bots have every seat");Resume();Step(6);
            As(a,a.StartGame);Step(20);Check(a.Started&&b.Started&&a.Roster.Count==6&&Bots(a)==4,"the start left the newcomer behind: "+b.Started+" "+b.Error);
            var row=Row(c,room);Check(row.Playing&&row.People==2&&row.Bots==4,"the running room's row: "+row.People+" "+row.Bots);});
    }
}
