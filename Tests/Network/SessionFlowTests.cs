using System;
using System.Collections.Generic;
using System.Linq;
using ChessFight.Network;
using Steamworks;

public static partial class SessionFlowTests
{
    static List<SteamSession> clients;
    static int passed;
    static void Check(bool value,string error) {if(!value)throw new Exception(error+"\n"+string.Join("\n",clients.Select(c=>$"{c.Self}: match={c.Match} {c.Status} {c.Error}")));}
    static void As(SteamSession client,Action action){FakeSteam.User=client.Self;action();}
    static void Step(int ticks=8)
    {
        for(int t=0;t<ticks;t++){UnityEngine.Time.realtimeSinceStartup+=.3f;foreach(var c in clients.ToArray())As(c,c.Tick);}
        // R1226 (44): the submission never tells a player which PC runs the physics, whatever happened before this step.
        // R1235: nor does a room, in any build.
        foreach(var c in clients)if(!c.TellsHost)Check(!(c.Note+c.Status+c.Error).Contains("물리"),"a room, or the submission, speaks of the physics host: "+c.Note+" / "+c.Status+" / "+c.Error);
    }
    static void Setup(int count,Func<int,SteamSession> make=null)
    {FakeSteam.Reset();clients=new List<SteamSession>();for(int i=1;i<=count;i++){FakeSteam.User=(ulong)i;var c=make!=null?make(i):new SteamSession();c.DefaultMatchSize=TeamReservations.TeamSize;c.Initialize();clients.Add(c);}Step();}
    // R962: every client's party queues for six a side unless a test picks another size (SetSize): the tests written
    // before the sizes sit in public waiting rooms of up to twelve and start them through the manager.
    static string Presence(SteamSession c,string key)=>FakeSteam.Presence.TryGetValue((c.Self,key),out var v)?v:"";
    static void JoinParty(int follower,int leader){As(clients[follower],()=>clients[follower].JoinParty(clients[leader].Party));Step();}
    // R1260: "-part=2/4" plays every fourth test, from the second on, and "-only=<words>" those with the words in their name: the suite
    // in pieces, side by side (Tools/Test-NetworkCore.ps1).
    static readonly string only=Given("-only=");static readonly string[] part=Given("-part=").Split('/');static int asked;
    static string Given(string key)=>(Environment.GetCommandLineArgs().FirstOrDefault(a=>a.StartsWith(key))??key).Substring(key.Length);
    static bool LeftOut(string name){int n=asked++;return only!=""&&!name.Contains(only)||part.Length==2&&n%int.Parse(part[1])!=int.Parse(part[0])-1;}
    // R918: every test - Steam runs one lobby search at a time, and the match's and the yard's searches must never cancel
    // each other (a cancelled search never answers: FakeSteam.RequestLobbyList).
    static void Test(string name,Action test)
    {if(LeftOut(name))return;test();Check(FakeSteam.SupersededSearches==0,"a lobby search was started while another was on its way ("+FakeSteam.SupersededSearches+")");
     passed++;Console.WriteLine("PASS "+name);foreach(var c in clients.ToArray())As(c,c.Dispose);Lagging.Clear();Paused.Clear();}
    // Host election and migration (Docs/Network/HOST.md): a private room of solo players
    // with the given fitness, the first one its creator. `configure` runs before the room.
    static void Room(int[] fitness,Action configure=null)
    {
        Setup(fitness.Length);configure?.Invoke();
        for(int i=0;i<fitness.Length;i++)clients[i].LocalFitness=fitness[i];
        As(clients[0],()=>clients[0].FindMatch(true));Step();
        for(int i=1;i<clients.Count;i++){var c=clients[i];As(c,()=>c.JoinPrivateMatch(clients[0].Match));}
        Step(20);Check(clients.All(c=>c.Match==clients[0].Match&&c.Roster.Count==fitness.Length),"room did not fill");
    }
    // R644: a public waiting room of solo players found by matchmaking, one after another, with the given machine
    // scores; the first one makes it (and manages it). `configure` runs before anyone searches.
    static void PublicRoom(int[] fitness,Action configure=null)
    {
        Setup(fitness.Length);configure?.Invoke();
        for(int i=0;i<fitness.Length;i++)clients[i].LocalFitness=fitness[i];
        foreach(var c in clients.ToArray()){var x=c;As(x,()=>x.FindMatch());Step(20);}
        Step(20);Check(clients.All(c=>c.Match==clients[0].Match&&c.Match!=0&&c.Roster.Count==fitness.Length&&c.Error==""),"the public room did not fill");
    }
    // R644: a PC that loses power: nothing of it runs again, but Steam keeps it in its rooms (and their owner, if it
    // was) until FakeSteam.Crash takes it out.
    static void PowerOff(SteamSession c){clients.Remove(c);}
    static ulong Owner(SteamSession c)=>FakeSteam.Lobbies[c.Match].Owner;
    static string RoomData(SteamSession c,string key)=>FakeSteam.Lobbies[c.Match].Data.TryGetValue(key,out var v)?v:"";
    // A modified client in the host's room asks for seats with whatever members it likes; the host's answer.
    static string Ask(SteamSession host,ulong sender,string ticket,params ulong[] members)
    {
        byte[] bytes=System.Text.Encoding.UTF8.GetBytes("{\"kind\":\"reserve\",\"ticket\":\""+ticket+"\",\"party\":"+sender+",\"members\":["+string.Join(",",members)+"]}");
        FakeSteam.User=sender;SteamMatchmaking.SendLobbyChatMsg(new CSteamID(host.Match),bytes,bytes.Length);
        Step(2);return RoomData(host,"grant_"+sender);
    }
    // R533, the user's matching rules 1 ~ 2 (11-10) in a release build's public matchmaking, for a room that starts
    // `perTeam` a side: the manager may start from three a side with the sides even (rule 1), the room then has that
    // many seats (1-1, 1-4), a searcher finds no place in it and gets a room of its own (1-3, 2), and nobody beyond
    // its seats gets in (1-3). Rule 1-2 as the user changed it the same day (R538: "새로운 인원이 중도 난입되면 안 돼 ...
    // 나간 사람만 돌아올 수 있어야"): a leaver's seat stays the leaver's - no searching player gets it, the leaver may
    // come back to it.
    static void PublicRoomRule(int perTeam)
    {
        int seats=perTeam*2;
        Setup(seats+2,i=>new SteamSession("r",false));
        var maker=clients[0];
        As(maker,()=>maker.FindMatch());Step(20);
        Check(maker.Match!=0&&maker.IsHost&&maker.IsManager&&!maker.PrivateRoom,"setup: the first searcher makes the room and manages it");
        ulong room=maker.Match;
        for(int i=1;i<seats;i++)
        {
            int n=i;bool may=n%2==0&&n/2>=3;
            Check(maker.CanStartGame==may&&clients.Take(n).All(c=>!c.Started)&&clients.Take(n).Count(c=>c.CanStartGame)==(may?1:0),
                  "with "+n+" in the room: the manager may start "+maker.CanStartGame+", "+clients.Take(n).Count(c=>c.Started)+" started");
            var next=clients[i];As(next,()=>next.FindMatch());Step(20);
            Check(next.Match==room&&maker.Roster.Count==i+1,"searcher "+(i+1)+" did not come into the room");
        }
        var players=clients.Take(seats).ToList();
        Check(players.All(c=>c.TeamCount(0)==perTeam&&c.TeamCount(1)==perTeam)||seats==12,"everyone reads the same sides: "+players[1].TeamCount(0)+" v "+players[1].TeamCount(1));
        // Short of twelve the room waits for its manager; twelve start by themselves.
        if(seats<12){Check(maker.CanStartGame&&players.All(c=>!c.Started),"not startable at "+perTeam+" a side");As(maker,maker.StartGame);}
        Step(5);
        Check(players.All(c=>c.Started)&&RoomData(maker,"seats")==perTeam+","+perTeam&&RoomData(maker,"open")=="0"&&!FakeSteam.Lobbies[room].Joinable,
              "the started room's seats: "+RoomData(maker,"seats")+" open "+RoomData(maker,"open"));
        // R543: every PC of the match reads the size the teams started with (the Pawn Rush mini-games are scaled to it).
        Check(players.All(c=>c.StartTeamSize==perTeam),"every PC reads the start size "+perTeam+": "+string.Join(" ",players.Select(c=>c.StartTeamSize)));
        var extra=clients[seats];As(extra,()=>extra.FindMatch());Step(40);
        Check(extra.Match!=0&&extra.Match!=room&&extra.IsHost&&extra.IsManager&&!extra.Started&&maker.Roster.Count==seats,"a searcher with the room full should get a room of its own");
        foreach(var c in players){var x=c;As(x,()=>x.ReportLoading(100));}
        Step(10);Check(maker.StartAt>0,"setup: the shared start");
        var leaver=players[3];var seat=maker.Roster[leaver.Self];
        As(leaver,leaver.Cancel);Step(5);
        Check(maker.Roster.Count==seats-1&&RoomData(maker,"open")=="0"&&RoomData(maker,"free"+seat.Team)=="1"&&RoomData(maker,"free"+(1-seat.Team))=="0"&&maker.Away==1,
              "the leaver's seat: open "+RoomData(maker,"open")+" away "+maker.Away);
        Check(players.Where(c=>c!=leaver).All(c=>c.StartTeamSize==perTeam),"the start size changed when a player left (the mini-games stay the size they were built for)");
        Step(60);
        Check(extra.Match!=room&&!extra.Started&&maker.Roster.Count==seats-1,"a searching player was let into the started match");
        var last=clients[seats+1];As(last,()=>last.FindMatch());Step(40);
        Check(last.Match!=0&&last.Match!=room&&maker.Roster.Count==seats-1,"a new searcher was let into the started match");
        Check(leaver.CanRejoin&&leaver.RejoinMatch==room,"the leaver cannot go back: "+leaver.Error);
        As(leaver,leaver.Rejoin);for(int t=0;t<60&&!leaver.Started;t++)Step(1);
        Check(leaver.Match==room&&leaver.Started&&maker.Roster.Count==seats&&maker.Roster[leaver.Self].Team==seat.Team&&maker.Roster[leaver.Self].Slot==seat.Slot,
              "the leaver did not get its own seat back: "+leaver.Error);
        Check(leaver.StartTeamSize==perTeam,"the player who came back reads another start size: "+leaver.StartTeamSize);
        Step(3);
        Check(RoomData(maker,"open")=="0"&&RoomData(maker,"free0")=="0"&&RoomData(maker,"free1")=="0"&&!FakeSteam.Lobbies[room].Joinable&&maker.Away==0,"the room is still open with everyone back");
    }
    // R533, rule 3: a session that counts its desertions (a build; the Editor's does not), kept in `store`.
    static void Penalised(SteamSession c,Dictionary<ulong,string> store)
    {c.LeavePenaltyOn=true;c.LoadLeaves=()=>store.TryGetValue(c.Self,out var v)?v:"";c.SaveLeaves=v=>store[c.Self]=v;}
    // A public match of two under way (a development build starts from one a side), `a` its maker.
    static void Duel(SteamSession a,SteamSession b)
    {
        As(a,()=>a.FindMatch());Step(20);As(b,()=>b.FindMatch());Step(20);
        Check(a.Match!=0&&b.Match==a.Match&&a.IsManager&&a.CanStartGame,"setup: a public room of two: "+a.Error+" / "+b.Error);
        As(a,a.StartGame);Step(6);Check(a.Started&&b.Started,"setup: the match under way");
    }
    // ---- R918: the waiting room is the practice yard, a room of its own (SteamSession.Yard.cs, YardRoom) ----
    // The scenes as the game moves them (LobbyBootstrap, PracticeYardBootstrap): a PC its session wants in the yard has the
    // yard's scene up by the next step (not one in `Lagging`: a slow load); one it no longer wants keeps the scene until it
    // is out of the yard's room (the way to the lobby, or to its match, takes that long).
    static readonly HashSet<ulong> Lagging=new HashSet<ulong>();
    static void Scenes(){foreach(var c in clients)c.YardScene=(c.YardWanted&&!Lagging.Contains(c.Self))||(c.YardScene&&!c.YardWanted&&c.Yard!=0);}
    static void YStep(int ticks=8){for(int t=0;t<ticks;t++){Step(1);Scenes();}}
    // PCs that do not run for a while (a PC frozen or slow: Steam keeps them in their rooms), and back.
    static readonly List<SteamSession> Paused=new List<SteamSession>();
    static void Pause(params SteamSession[] cs){foreach(var c in cs)if(clients.Remove(c))Paused.Add(c);}
    static void Resume(){clients.AddRange(Paused);Paused.Clear();}
    // A player (a party's leader) matching for a mode.
    static void Queue(SteamSession c,GameModeInfo mode){As(c,()=>c.SetMode(mode.Key));As(c,()=>c.FindMatch());}
    // R1150: 매칭 취소 as its button does it, until it has gone through (the room's host is asked first: Leaving) - or `atOnce`,
    // out of the room in the same moment, as every way out that is no choice still goes.
    static void CallOff(SteamSession c,bool atOnce=false)
    {if(atOnce){As(c,()=>c.Cancel("out at once"));return;}As(c,c.Cancel);for(int t=0;t<15&&c.Leaving;t++)Step(1);}
    static bool Go(SteamSession c){bool ok=false;As(c,()=>ok=c.GoToYard());return ok;}
    static void Out(SteamSession c,bool withParty=false)=>As(c,()=>c.LeaveYard(withParty));
    static List<ulong> InYard(SteamSession c){List<ulong> m=null;As(c,()=>m=c.YardMembers());return m;}
    static ulong OwnerSeenBy(SteamSession c){ulong o=0;As(c,()=>o=c.YardOwner());return o;}
    // Every one of `people` names the same PC as the yard's simulating PC (0 when they do not agree).
    static ulong Agreed(IEnumerable<SteamSession> people){var o=people.Select(OwnerSeenBy).Distinct().ToList();return o.Count==1?o[0]:0;}
    static string YardData(ulong room,string key)=>FakeSteam.Lobbies.TryGetValue(room,out var l)&&l.Data.TryGetValue(key,out var v)?v:"";
    static string Member(ulong room,SteamSession c,string key)=>FakeSteam.Lobbies.TryGetValue(room,out var l)&&l.MemberData.TryGetValue((c.Self,key),out var v)?v:"";
    static List<ulong> SteamList(ulong room)=>FakeSteam.Lobbies.TryGetValue(room,out var l)?l.Members.OrderBy(x=>x).ToList():new List<ulong>();
    static string PartyCall(SteamSession c)=>YardData(c.Party,"yard");
    // Who is where: id:yard room, w = the session wants it in the yard, s = its yard scene is up.
    static string State(IEnumerable<SteamSession> cs)=>string.Join(" ",cs.Select(c=>c.Self+":"+c.Yard+(c.YardWanted?"w":"")+(c.YardScene?"s":"")));
    // A party of `size` (clients from `first`, the first its leader) matching for `mode`, seated in a match room.
    static List<SteamSession> MakeParty(int first,int size,GameModeInfo mode)
    {
        for(int i=1;i<size;i++)JoinParty(first+i,first);
        var party=clients.Skip(first).Take(size).ToList();
        Queue(party[0],mode);Step(25);
        Check(party.All(c=>c.Match!=0&&c.Match==party[0].Match&&c.Roster.ContainsKey(c.Self)),"setup: the party seated in its match room");
        return party;
    }

    // ---- R1166 (user 12-24: "실제 채팅할 때 번역표 대로 채팅하는 모의 세션을 진행해주고 이 중에서 채팅을 칠 때 끊기거나 버그가 있으면 고쳐"): a
    // chat held with the game's own string table - every line of it, in all four languages, as what people type. ----
    // What someone reads in one channel, kept as it arrives (the log itself keeps the last 50 lines of a channel).
    sealed class Reader
    {
        public SteamSession Who;public ChatChannel Channel;public int Last;public readonly List<string> Got=new List<string>();public string Broken="";
        public void Read()
        {
            foreach(var e in Who.Chat.In(Channel))
            {
                if(e.Number<=Last)continue;
                if(e.Number!=Last+1)Broken=Who.Self+" "+Channel+": line "+(Last+1)+" went by unread (now "+e.Number+")";
                Last=e.Number;
                if(e.Notice)continue;
                Got.Add(e.Sender+"|"+e.Text);
                if(e.Mine!=(e.Sender==Who.Self))Broken=Who.Self+" "+Channel+": whose line is it: "+e.Text;
                if(e.Name!="Player "+e.Sender)Broken=Who.Self+" "+Channel+": the name on the line: "+e.Name;
            }
        }
    }
    static List<string> TableLines()
    {
        var dir=new System.IO.DirectoryInfo(System.IO.Directory.GetCurrentDirectory());string path=null;
        for(;dir!=null;dir=dir.Parent){path=System.IO.Path.Combine(dir.FullName,"Assets","Resources","Localization","Strings.txt");if(System.IO.File.Exists(path))break;}
        if(dir==null)throw new Exception("Strings.txt not found");
        var said=new List<string>();bool header=true;
        foreach(var raw in System.IO.File.ReadAllText(path).Replace("\r\n","\n").Split('\n'))
        {
            var line=raw.TrimStart('\uFEFF');
            if(line.Trim().Length==0||line[0]=='#')continue;
            if(header){header=false;continue;}
            var cells=line.Split('\t');if(cells[0]=="@ready")continue;
            foreach(var cell in cells)if(cell.Trim().Length>0)said.Add(StringTable.Unescape(cell));
        }
        return said;
    }
    // Twelve people, four parties of three, in one room; its seats the same for everyone.
    static void Crowd()
    {
        Setup(12);
        for(int i=0;i<12;i+=3){JoinParty(i+1,i);JoinParty(i+2,i);}
        As(clients[0],()=>clients[0].FindMatch(true));Step(10);
        for(int i=3;i<12;i+=3){var c=clients[i];As(c,()=>c.JoinPrivateMatch(clients[0].Match));Step(10);}
        Step(20);
        Check(clients.All(c=>c.Match==clients[0].Match&&c.Match!=0&&c.Roster.Count==12)&&clients.Select(c=>c.Party).Distinct().Count()==4,"setup: four parties of three in one room");
    }
    static List<Reader> Readers()
    {
        var all=clients.SelectMany(c=>new[]{ChatChannel.Party,ChatChannel.Team,ChatChannel.All}.Select(h=>new Reader{Who=c,Channel=h})).ToList();
        foreach(var r in all){r.Read();r.Got.Clear();}
        return all;
    }
    // Who should read a line of `who`'s in `channel`.
    static bool Hears(SteamSession c,SteamSession who,ChatChannel channel)=>
        channel==ChatChannel.All||(channel==ChatChannel.Party?c.Party==who.Party:c.Roster[c.Self].Team==c.Roster[who.Self].Team);
    static void Compare(List<Reader> readers,Dictionary<Reader,List<string>> want)
    {
        foreach(var r in readers)
        {
            Check(r.Broken=="",r.Broken);
            var right=want[r];
            for(int i=0;i<Math.Max(right.Count,r.Got.Count);i++)
            {
                string a=i<right.Count?right[i]:"(nothing)",b=i<r.Got.Count?r.Got[i]:"(nothing)";
                Check(a==b,r.Who.Self+" "+r.Channel+", line "+(i+1)+" of "+right.Count+": said ["+a+"], read ["+b+"]");
            }
        }
    }

    public static int Main()
    {
        // R1197: "-oldMatching" plays the whole suite without random matching's fixes, as a build without the test switch does.
        // Neither this nor 폰 러쉬 추가판 goes by this build's own switches (TestSwitch): the build to ship runs the same tests.
        MatchFixes.On=!Environment.GetCommandLineArgs().Contains(MatchFixes.OffArgument);GameModes.PlusOffered=true;
        // R1230: nor by how far a room is, which such a build leaves out too (MatchReach.Shipped).
        MatchReach.On=MatchFixes.On;
        try
        {
            Test("Private two-player party joins together and retains party after cancel",()=>{
                Setup(2);JoinParty(1,0);var leader=clients[0];As(leader,()=>leader.FindMatch(true));Step(20);
                Check(leader.Match!=0&&clients[1].Match==leader.Match&&leader.Roster.Count==2,"party follow failed");
                Check(leader.Roster[1].Team==leader.Roster[2].Team,"party split");
                As(leader,leader.StartGame);Step();Check(clients.All(c=>c.Started),"private start failed");
                // R60: leaving a started match takes only the leaver out.
                As(leader,leader.Cancel);Step();Check(leader.Match==0&&clients[1].Started&&clients[1].IsHost,"the match should go on without the leaver");
                As(clients[1],clients[1].Cancel);Step();Check(clients.All(c=>c.Match==0)&&clients[1].Party==leader.Party&&!clients[1].Busy,"party lost");});
            Test("Independent solo player joins private match on other team",()=>{
                Setup(2);As(clients[0],()=>clients[0].FindMatch(true));Step();
                As(clients[1],()=>clients[1].JoinPrivateMatch(clients[0].Match));Step(20);
                Check(clients.All(c=>c.Roster.Count==2),"admission failed");Check(clients[0].Roster[1].Team!=clients[0].Roster[2].Team,"team balance");});
            // R644 (user 11-14: "대기실에서 파티원 한 명이 나가면 … 그 사람만 나가고, 나머지 파티원과 방은 그대로"). Before,
            // a member's cancel called the whole party's search off.
            Test("A party member that leaves the waiting room goes alone; its party stays seated, and it is back with the party afterwards",()=>{
                Setup(3);JoinParty(1,0);JoinParty(2,0);var leader=clients[0];var member=clients[1];var mate=clients[2];
                As(leader,()=>leader.FindMatch(true));Step(20);
                Check(clients.All(c=>c.Match==leader.Match&&c.Roster.Count==3),"setup: the party of three seated");
                ulong room=leader.Match;
                As(member,member.Cancel);Step(20);
                Check(member.Match==0&&!member.Searching&&member.Party==leader.Party,"the member did not leave alone: "+member.Status);
                Check(leader.Match==room&&mate.Match==room&&leader.Searching&&leader.Roster.Count==2&&mate.Roster.Count==2&&!leader.Roster.ContainsKey(member.Self),
                      "the party lost its seats with the member: "+leader.Roster.Count+" "+leader.Error);
                Step(20);Check(member.Match==0,"the member walked back into the room it left");
                // The leader calls the search off: everyone is back in the party, and the next search takes the member along again.
                As(leader,leader.Cancel);Step(20);
                Check(clients.All(c=>c.Match==0&&!c.Searching&&!c.Busy&&c.Party==leader.Party),"the party did not gather again");
                As(leader,()=>leader.FindMatch(true));Step(20);
                Check(clients.All(c=>c.Match==leader.Match&&c.Match!=0&&c.Roster.Count==3),"the member was left out of the party's next room");});
            Test("A party member still on its way into the room calls the whole search off, as before",()=>{
                Setup(2);JoinParty(1,0);As(clients[0],()=>clients[0].FindMatch(true));Step(1);
                As(clients[1],clients[1].Cancel);Step(20);Check(clients.All(c=>c.Match==0&&!c.Searching),"cancel did not propagate");});
            Test("Cancelled asynchronous lobby join is not resurrected",()=>{
                Setup(2);As(clients[0],()=>clients[0].FindMatch(true));Step();
                As(clients[1],()=>{clients[1].JoinPrivateMatch(clients[0].Match);clients[1].Cancel();});Step(20);
                Check(clients[1].Match==0&&!clients[1].Searching,"late callback revived cancelled queue");
                Check(clients[0].Roster.Count==1,"cancelled player still admitted");});
            Test("Party member join failure cancels whole reservation",()=>{
                Setup(2);JoinParty(1,0);FakeSteam.Denied.Add(2);As(clients[0],()=>clients[0].FindMatch(true));Step(40);
                Check(clients.All(c=>c.Match==0&&!c.Searching),"partial party remained");});
            // Before R159 any waiting-room host's departure ended the room. Now a host that quits hands it on
            // with the reservations; only a crash (no word, nothing handed over) still ends it.
            Test("A waiting-room host that quits hands the room to the next player, who can start it",()=>{
                Setup(2);As(clients[0],()=>clients[0].FindMatch(true));Step();As(clients[1],()=>clients[1].JoinPrivateMatch(clients[0].Match));Step(20);
                var host=clients[0];var next=clients[1];ulong room=host.Match;As(host,host.Dispose);clients.Remove(host);Step(20);
                Check(next.Match==room&&next.IsHost&&Owner(next)==next.Self&&next.Roster.Count==1&&next.Roster.ContainsKey(next.Self),"the room did not go on under the next player");
                bool ok=false;As(next,()=>ok=next.AddTestBot(1));Check(ok&&next.CanStartGame,"the new host cannot run the room");});
            // R644 (user 11-14: the waiting room's host "강제 종료 됐을 때 혹은 나갔을 때 남은 사람에게 pc 성능이 가장 좋은
            // 사람에게 바로! 전이 … 기존 대기실에서 진행"). Before, a crashed host ended the waiting room.
            Test("A waiting-room host that crashes is followed by the next player in the same room, who can start it",()=>{
                Setup(2);As(clients[0],()=>clients[0].FindMatch(true));Step();As(clients[1],()=>clients[1].JoinPrivateMatch(clients[0].Match));Step(20);
                var host=clients[0];var next=clients[1];ulong room=host.Match;FakeSteam.Crash(host.Self);clients.Remove(host);Step(20);
                Check(next.Match==room&&next.IsHost&&Owner(next)==next.Self&&next.Error=="","the room ended with its host: "+next.Error);
                Check(next.Roster.Count==1&&next.Roster.ContainsKey(next.Self)&&next.IsManager&&RoomData(next,"host")==next.Self.ToString(),"the room's seats, manager or record after the crash");
                bool ok=false;As(next,()=>ok=next.AddTestBot(1));Check(ok&&next.CanStartGame,"the new host cannot run the room");
                As(next,next.StartGame);Step(6);Check(next.Started,"the room did not start under its new host");});
            Test("Twelve simultaneous solo searches converge and start six versus six",()=>{
                Setup(12);foreach(var c in clients)As(c,()=>c.FindMatch());Step(400);
                Check(clients.All(c=>c.Match!=0&&c.Started)&&clients.Select(c=>c.Match).Distinct().Count()==1,"queues fragmented");
                var roster=clients[0].Roster;Check(roster.Count==12&&roster.Values.Count(p=>p.Team==0)==6,"not 6v6");});
            Test("A party of another build is refused with a version message and a fresh party",()=>{
                Setup(2,i=>new SteamSession(i==1?"0.1.0-dev":"0.2.0-dev"));var host=clients[0];var guest=clients[1];ulong own=guest.Party;
                As(guest,()=>guest.JoinParty(host.Party));Step();
                Check(guest.Party!=0&&guest.Party!=host.Party&&guest.Party!=own,"guest should be alone in a new party");
                Check(guest.Error.Contains("버전")&&guest.Error.Contains("0.2.0-dev")&&guest.Error.Contains("0.1.0-dev"),"version message lost: "+guest.Error);
                Check(FakeSteam.Lobbies[host.Party].Members.Count==1,"guest left inside host party");});
            Test("Public search never matches a room of another build",()=>{
                Setup(2,i=>new SteamSession(i==1?"a":"b"));foreach(var c in clients)As(c,()=>c.FindMatch());Step(60);
                Check(clients.All(c=>c.Match!=0)&&clients[0].Match!=clients[1].Match,"different builds shared a room");});
            Test("Release rule keeps bots out of public matches but not test rooms",()=>{
                Setup(1,i=>new SteamSession("r",false));var c=clients[0];
                As(c,()=>c.SetPartyBots(2));As(c,()=>c.FindMatch());Step();
                Check(!c.Searching&&c.Match==0&&c.Error.Contains("봇"),"bots entered a public search");
                As(c,()=>c.FindMatch(true));Step(10);Check(c.Match!=0&&c.Roster.Count==3,"private room lost the party bots");
                As(c,c.FillRoomWithBots);Check(c.Roster.Count==12,"private filler refused");
                As(c,c.Cancel);As(c,()=>c.SetPartyBots(0));As(c,()=>c.FindMatch());Step(20);
                Check(c.IsHost&&!c.PrivateRoom&&!c.CanUseRoomBots,"public host should not offer room bots");
                As(c,c.FillRoomWithBots);Check(c.RoomBots==0&&c.Roster.Count==1,"public room took filler bots");});
            Test("Development builds may still take bots into public matches",()=>{
                Setup(1,i=>new SteamSession("d",true));var c=clients[0];
                As(c,()=>c.SetPartyBots(2));As(c,()=>c.FindMatch());Step(20);Check(c.Match!=0&&c.Roster.Count==3,"dev bots refused");});
            Test("Rich presence offers the idle party and a Steam join request follows it",()=>{
                Setup(2);var host=clients[0];var guest=clients[1];
                Check(Presence(host,"connect")=="+connect_lobby "+host.Party,"no join offer");
                As(guest,()=>FakeSteam.Raise(guest.Self,new GameRichPresenceJoinRequested_t{m_rgchConnect=Presence(host,"connect")}));Step();
                Check(guest.Party==host.Party,"rich presence join failed");
                As(host,()=>host.FindMatch(true));Step();Check(Presence(host,"connect")==""&&Presence(host,"status")!="","offer kept while busy");
                As(host,host.Cancel);Step();Check(Presence(host,"connect")=="+connect_lobby "+host.Party,"offer not restored");
                Check(SteamSession.ParseConnect("+connect_lobby 42")==42&&SteamSession.ParseConnect("x.exe -foo +connect_lobby 7 -bar")==7&&SteamSession.ParseConnect("+connect_lobby")==0,"parse");});
            Test("Followers see the leader's mode and only an idle leader can change it",()=>{
                Setup(2);JoinParty(1,0);var leader=clients[0];var follower=clients[1];
                Check(leader.PartyMode==GameModes.Default&&follower.PartyMode==GameModes.Default,"fresh party mode");
                bool changed=false;As(leader,()=>changed=leader.SetMode("swordfight"));Step();
                Check(changed&&follower.PartyMode==GameModes.SwordFight,"follower did not see the mode");
                As(follower,()=>changed=follower.SetMode("kingrush"));Check(!changed&&leader.PartyMode==GameModes.SwordFight,"follower changed the mode");
                As(leader,()=>changed=leader.SetMode("bogus"));Check(!changed,"unknown mode accepted");
                As(leader,()=>leader.FindMatch(true));Step(20);As(leader,()=>changed=leader.SetMode("kingrush"));
                Check(!changed&&leader.MatchMode==GameModes.SwordFight&&follower.MatchMode==GameModes.SwordFight,"room lost the mode");});
            Test("Public search only pairs parties that picked the same mode",()=>{
                Setup(3);As(clients[0],()=>clients[0].SetMode("swordfight"));Step();
                foreach(var c in clients)As(c,()=>c.FindMatch());Step(80);
                Check(clients.All(c=>c.Match!=0),"someone never got a room");
                Check(clients[1].Match==clients[2].Match&&clients[0].Match!=clients[1].Match,"different modes shared a room");
                Check(clients[0].MatchMode==GameModes.SwordFight&&clients[1].MatchMode==GameModes.KingRush,"room modes");});
            Test("A room joined by its number keeps the host's mode",()=>{
                Setup(2);As(clients[0],()=>clients[0].SetMode("swordfight"));As(clients[0],()=>clients[0].FindMatch(true));Step();
                As(clients[1],()=>clients[1].JoinPrivateMatch(clients[0].Match));Step(20);
                Check(clients[1].Match==clients[0].Match&&clients[1].MatchMode==GameModes.SwordFight&&clients[1].PartyMode==GameModes.KingRush,"joined room mode");});
            Test("Sword Fight private lobby starts alone with bots and returns to the party",()=>{
                Setup(1); var c=clients[0]; ulong party=c.Party;
                As(c,()=>c.SetMode("swordfight")); As(c,()=>c.FindMatch(true)); Step(20);
                As(c,c.FillRoomWithBots); Step(); As(c,c.StartGame); Step();
                Check(c.Started&&c.Roster.Count==12&&c.MatchMode.Playable&&c.MatchMode.Scene=="SwordFight","sword mode start");
                As(c,c.Cancel); Step(); Check(c.Match==0&&c.Party==party&&c.PartyMode==GameModes.SwordFight,"return party");});
            Test("R1025: the old Sword Fight versions' keys are refused; 소드 파이트's room says only its key and starts the pick",()=>{
                Setup(1); var c=clients[0]; ulong party=c.Party; bool changed=true;
                As(c,()=>changed=c.SetMode("swordfight_retouch")); Step();
                Check(!changed&&c.PartyMode.Key!="swordfight_retouch","an old version's key was taken");
                As(c,()=>changed=c.SetMode("swordfight_expansion")); Step();
                Check(!changed&&c.PartyMode.Key!="swordfight_expansion","an old version's key was taken");
                As(c,()=>changed=c.SetMode("swordfight")); Step();
                As(c,()=>c.FindMatch(true)); Step(20);
                Check(changed&&c.Match!=0&&c.MatchMode==GameModes.SwordFight&&RoomData(c,"mode")=="swordfight","the room's mode "+RoomData(c,"mode"));
                As(c,c.FillRoomWithBots); Step(); As(c,c.StartGame); Step();
                Check(c.Started&&c.MatchMode.Scene=="SwordFight"&&c.SwordPicking,"start / pick: started "+c.Started+" picking "+c.SwordPicking);
                As(c,c.Cancel); Step(); Check(c.Match==0&&c.Party==party&&c.PartyMode==GameModes.SwordFight,"return party");});
            Test("R1017: a 폰 러쉬 추가판 room carries its key and says so (plus 1); a 폰 러쉬 room says it is off",()=>{
                Setup(1); var c=clients[0]; ulong party=c.Party; bool changed=false;
                As(c,()=>changed=c.SetMode("pawnrush_plus")); Step();
                Check(changed&&c.PartyMode.Key=="pawnrush_plus","version mode refused");
                As(c,()=>c.FindMatch(true)); Step(20);
                Check(c.Match!=0&&c.MatchMode.Key=="pawnrush_plus"&&RoomData(c,"plus")=="1"&&c.RoomPlus==1,"the fun room: mode "+c.MatchMode?.Key+" plus "+RoomData(c,"plus"));
                Check(c.SpectatingAllowed&&c.MatchMode.Scene=="PawnRush_Round","the same round");
                As(c,c.Cancel); Step(); Check(c.Match==0&&c.Party==party&&c.PartyMode.Key=="pawnrush_plus","return party");
                As(c,()=>c.SetMode("kingrush")); Step(); As(c,()=>c.FindMatch(true)); Step(20);
                Check(c.Match!=0&&c.MatchMode==GameModes.KingRush&&RoomData(c,"plus")=="0"&&c.RoomPlus==0,"the plain room: plus "+RoomData(c,"plus"));});
            Test("R1017: public search pairs 폰 러쉬 추가판 only with 폰 러쉬 추가판",()=>{
                Setup(3);As(clients[0],()=>clients[0].SetMode("pawnrush_plus"));As(clients[1],()=>clients[1].SetMode("kingrush"));As(clients[2],()=>clients[2].SetMode("pawnrush_plus"));Step();
                foreach(var c in clients)As(c,()=>c.FindMatch());Step(80);
                Check(clients.All(c=>c.Match!=0),"someone never got a room");
                Check(clients[0].Match==clients[2].Match&&clients[1].Match!=clients[0].Match,"versions shared a room");
                Check(clients[0].MatchMode.Key=="pawnrush_plus"&&clients[1].MatchMode==GameModes.KingRush&&clients[0].EarlyStartMode,"room modes");});
            Test("Solo Sword Fight starts immediately with one chosen enemy dummy",()=>{
                Setup(1);var c=clients[0];ulong party=c.Party;
                As(c,()=>c.SetMode("swordfight"));As(c,()=>c.FindMatch(true));Step();
                Check(!c.CanStartGame,"empty test starts");int team=c.Roster[c.Self].Team;
                bool ok=false;As(c,()=>ok=c.AddTestBot(1-team));
                Check(ok&&c.Roster.Count==2&&c.Roster.Values.Count(p=>p.Team==1-team)==1&&c.CanStartGame,"1v1 dummy admission");
                As(c,c.StartGame);Check(c.Started,"immediate start requires another click");
                As(c,()=>ok=c.AddTestBot(team));Check(!ok&&c.Roster.Count==2,"edit after start");
                As(c,()=>ok=c.RemoveTestBot(1-team));Check(!ok,"remove during match");
                As(c,c.Cancel);Step();Check(c.Party==party&&c.Match==0&&c.RoomBots==0,"cancel leaked dummy");});
            Test("Solo private dummy counts can be changed independently up to six per team",()=>{
                Setup(1);var c=clients[0];As(c,()=>c.FindMatch(true));Step();int team=c.Roster[c.Self].Team;
                for(int i=0;i<8;i++)As(c,()=>c.AddTestBot(team));
                for(int i=0;i<8;i++)As(c,()=>c.AddTestBot(1-team));
                Check(c.Roster.Count==12&&c.TestBots(team)==5&&c.TestBots(1-team)==6&&!c.Started,"overfill or private auto-start");
                As(c,()=>c.RemoveTestBot(1-team));Check(c.TestBots(1-team)==5&&c.TestBots(team)==5,"wrong team removed");
                As(c,c.ClearRoomBots);Check(c.Roster.Count==1&&!c.CanStartGame,"clear removed self or retained start");
                As(c,()=>c.AddTestBot(team));Check(c.CanStartGame&&c.Roster.Values.All(p=>p.Team==team),"ally-only test refused");});
            Test("Dummy controls are host-only and preserve real players and party bots",()=>{
                Setup(2);var h=clients[0];var guest=clients[1];As(h,()=>h.SetPartyBots(1));As(h,()=>h.FindMatch(true));Step();
                As(guest,()=>guest.JoinPrivateMatch(h.Match));Step(20);int team=h.Roster[h.Self].Team;
                bool ok=true;As(guest,()=>ok=guest.AddTestBot(team));Check(!ok,"guest added dummy");
                As(h,()=>h.AddTestBot(1-team));Step();
                Check(guest.Roster.Count==4&&guest.Roster.Keys.Count(BotIdentity.IsBot)==2,"follower roster stale");
                As(guest,()=>ok=guest.RemoveTestBot(1-team));Check(!ok,"guest removed dummy");
                As(h,()=>h.RemoveTestBot(1-team));As(h,()=>ok=h.RemoveTestBot(team));Step();
                Check(!ok&&h.Roster.Count==3&&h.Roster.ContainsKey(guest.Self)&&h.RoomBots==1,"human or party bot removed");});
            Test("Selective dummy tools cannot bypass public matching or invalid team rules",()=>{
                Setup(1,i=>new SteamSession("r",false));var c=clients[0];bool ok=true;
                As(c,()=>ok=c.AddTestBot(0));Check(!ok,"bot outside room");
                As(c,()=>c.FindMatch());Step(20);As(c,()=>ok=c.AddTestBot(1));Check(!ok&&c.Roster.Count==1&&!c.CanStartGame,"release public bypass");
                As(c,c.Cancel);As(c,()=>c.FindMatch(true));Step();
                As(c,()=>ok=c.AddTestBot(2));Check(!ok,"invalid team");
                As(c,()=>ok=c.AddTestBot(1));Check(ok&&c.CanStartGame,"release private refused");});
            // R159 (승규: "입장씬부터 PC 성능 1등이 방장"): the waiting room already hands the role to the best PC,
            // reservations and all; the start keeps it there.
            // R533 (user 11-10, rule 4): the best PC simulates; whoever made the room still manages it - the start is theirs,
            // asked of the host.
            Test("The waiting room hands the host role to the best PC, the start stays with the room's maker, and the match keeps that host",()=>{
                int changes=0;Room(new[]{500,900,700},()=>{foreach(var c in clients)c.HostChanged+=(a,b)=>changes++;});
                var creator=clients[0];var fit=clients[1];
                Check(clients.All(c=>c.Host==fit.Self&&!c.Started)&&Owner(fit)==fit.Self,"the waiting room did not go to the best PC");
                Check(clients.All(c=>c.Manager==creator.Self)&&creator.IsManager&&creator.CanStartGame&&!fit.CanStartGame,"the start did not stay with the room's maker");
                As(fit,fit.StartGame);Step(4);Check(clients.All(c=>!c.Started),"the host started a room it does not manage");
                As(creator,creator.StartGame);Step(10);
                Check(clients.All(c=>c.Started&&c.Host==fit.Self),"host did not move to the fittest PC");
                Check(fit.IsHost&&!creator.IsHost&&Owner(fit)==fit.Self,"lobby ownership did not follow the host");
                Check(clients.All(c=>c.Epoch==1)&&RoomData(fit,"host")==fit.Self.ToString(),"host record");
                Check(RoomData(fit,"successors")==$"{clients[2].Self},{creator.Self}","successor order: "+RoomData(fit,"successors"));
                Check(clients.All(c=>c.Roster.Count==3)&&changes==3,"roster or HostChanged: "+changes);});
            // R159 (승규, 10-25): the room's creator kept the host role although a stronger PC came in later.
            Test("A stronger PC that came in later takes the host role though its frame rate dipped as it joined",()=>{
                Setup(2);var creator=clients[0];var strong=clients[1];creator.LocalFitness=1000;strong.LocalFitness=1400;
                // Coming into the room: the entrance screen and the gate walk cost frames (60 ms on average).
                for(int i=0;i<60;i++)strong.ReportFrame(60);
                As(creator,()=>creator.FindMatch(true));Step();As(strong,()=>strong.JoinPrivateMatch(creator.Match));Step(20);
                Check(strong.CurrentFitness<1000,"the dip should show in the live score: "+strong.CurrentFitness);
                Check(clients.All(c=>c.Host==strong.Self),"the waiting room stayed with the creator");
                As(creator,creator.StartGame);Step(10);
                Check(clients.All(c=>c.Started&&c.Host==strong.Self)&&Owner(strong)==strong.Self,"host stayed with the creator");});
            Test("The start waits for a newcomer's machine score, and goes on without it after a while",()=>{
                Room(new[]{1000,0});var creator=clients[0];var strong=clients[1];
                As(creator,creator.StartGame);Step(2);
                Check(!creator.Started&&creator.Status.Contains("경기 시작 준비 중"),"started before knowing the newcomer: "+creator.Status);
                strong.LocalFitness=1400;Step(10);
                Check(clients.All(c=>c.Started&&c.Host==strong.Self),"the score that came in late was not used");
                Room(new[]{1000,0});creator=clients[0];
                As(creator,creator.StartGame);Step(25);
                Check(clients.All(c=>c.Started&&c.Host==creator.Self),"a newcomer that never reports must not hold the start up");});
            Test("Nobody leaves: a better PC that comes in later becomes the waiting room's host, then a still better one",()=>{
                Setup(3);var creator=clients[0];var mid=clients[1];var best=clients[2];
                creator.LocalFitness=900;mid.LocalFitness=1000;best.LocalFitness=1400;
                As(creator,()=>creator.FindMatch(true));Step();
                Check(creator.IsHost,"setup: the creator hosts alone");
                As(mid,()=>mid.JoinPrivateMatch(creator.Match));Step(20);
                Check(new[]{creator,mid}.All(c=>c.Host==mid.Self&&c.Match==creator.Match)&&Owner(mid)==mid.Self&&creator.Match!=0,"the better newcomer did not take the room");
                As(best,()=>best.JoinPrivateMatch(creator.Match));Step(20);
                Check(clients.All(c=>c.Host==best.Self&&c.Roster.Count==3)&&Owner(best)==best.Self,"the best newcomer did not take the room");
                Check(clients.All(c=>c.Manager==creator.Self),"the room's manager moved with its host");
                As(creator,creator.StartGame);Step(10);
                Check(clients.All(c=>c.Started&&c.Host==best.Self),"the start moved the host away from first place");});
            // R294 (승규, 11-02: "매칭이 되면 먼저 들어온 사람이 방장"): the public matchmaking room, not only a private one.
            Test("Public matchmaking: a stronger PC the search brings in later hosts the room; its maker fills it with bots and starts it",()=>{
                Setup(2);var first=clients[0];var strong=clients[1];first.LocalFitness=900;strong.LocalFitness=1300;
                As(first,()=>first.FindMatch());Step(20);
                Check(first.IsHost&&first.Match!=0&&!first.PrivateRoom,"setup: the first searcher makes the room");
                int lines=UnityEngine.Debug.Lines.Count;
                As(strong,()=>strong.FindMatch());Step(30);
                Check(strong.Match==first.Match&&clients.All(c=>c.Host==strong.Self&&!c.Started&&c.Roster.Count==2)&&Owner(strong)==strong.Self,"the public room stayed with the first player");
                Check(UnityEngine.Debug.Lines.Skip(lines).Any(l=>l.Contains("물리 담당 정하기(대기실)")&&l.Contains("넘김")),"the election left no line in the log");
                // R533: the room's tools are its manager's (the one who made it), asked of the host.
                Check(first.CanAddRoomBot&&!strong.CanAddRoomBot,"the room's tools did not stay with its maker");
                bool ok=true;for(int i=0;i<4;i++)As(first,()=>ok&=first.AddRoomBot());Step(4);
                Check(ok&&first.CanStartGame&&!strong.CanStartGame&&first.Roster.Count==6,"the manager cannot start three against three: "+first.Roster.Count);
                As(first,first.StartGame);Step(10);
                Check(clients.All(c=>c.Started&&c.Host==strong.Self&&c.Roster.Count==6),"the start moved the host away from first place");});
            // Real Steam takes a moment to move a room's ownership. A waiting-room handover whose ownership comes
            // through late must not read as a host that left: the room used to end 2 seconds into it.
            Test("A waiting-room handover survives a slow change of the room's owner",()=>{
                Setup(3);var creator=clients[0];var strong=clients[1];var other=clients[2];
                creator.LocalFitness=900;strong.LocalFitness=1300;other.LocalFitness=800;FakeSteam.OwnerDelay=5;
                As(creator,()=>creator.FindMatch(true));Step();
                As(other,()=>other.JoinPrivateMatch(creator.Match));Step(20);
                As(strong,()=>strong.JoinPrivateMatch(creator.Match));Step(50);
                Check(clients.All(c=>c.Match==creator.Match&&c.Host==strong.Self&&c.Roster.Count==3)&&Owner(strong)==strong.Self,"the room ended or the host did not move");
                Check(creator.CanStartGame&&!strong.CanStartGame,"the room's maker cannot start it under the new host");
                As(creator,creator.StartGame);Step(30);
                Check(clients.All(c=>c.Started&&c.Host==strong.Self),"the start after a slow handover");});
            // R525 (user 11-09, the first public test with six PCs: "10초 안에 전부 들어와서 시작해도 방장PC만 시작되고 나머지는
            // 튕김"): their machines' scores and their order, Steam taking a second to move a room's owner. The room went to a
            // better PC twice while players came in; the host started as soon as it could with six in the room, and the
            // players whose seats had not been granted yet (asked during the handover) were thrown out, one of them later by
            // the new host's old copy of the roster. Now the start waits for them and the new host reads the room's roster.
            Test("Six public searchers: the start waits for everyone in the room to be seated, through slow handovers to the best PC",()=>{
                Setup(6);int[] fit={845,701,737,697,635,529};float[] at={2,0,3,4,5,6};
                for(int i=0;i<6;i++){clients[i].LocalFitness=fit[i];FakeSteam.PingLocations[clients[i].Self]="loc"+i;}
                for(int a=0;a<6;a++)for(int b=a+1;b<6;b++)FakeSteam.Pings[("loc"+a,"loc"+b)]=25;
                FakeSteam.OwnerDelay=1;var searching=new bool[6];bool pressed=false;
                for(int tick=0;tick<240;tick++)
                {
                    for(int i=0;i<6;i++)if(!searching[i]&&tick*.25f>=at[i]){searching[i]=true;var c=clients[i];As(c,()=>c.FindMatch());}
                    UnityEngine.Time.realtimeSinceStartup+=.25f;foreach(var c in clients.ToArray())As(c,c.Tick);
                    // R533: the room's manager presses (whoever made the room that everyone ended up in), not its host.
                    var host=clients.FirstOrDefault(c=>c.IsManager&&c.Match!=0&&!c.Started&&c.CanStartGame);
                    if(host!=null&&!pressed&&clients.Count(c=>c.Match==host.Match)==6){pressed=true;As(host,host.StartGame);}
                }
                Check(pressed,"the manager never could start with six in the room");
                Check(clients.All(c=>c.Started&&c.Match==clients[0].Match&&c.Error==""),"someone was thrown out at the start");
                Check(clients.All(c=>c.Host==clients[0].Self)&&clients[0].Roster.Count==6,"not everyone in one match under the best PC");
                Check(clients.All(c=>c.Away==0)&&RoomData(clients[0],"seats")=="3,3","the match started short: "+RoomData(clients[0],"seats"));});
            Test("A player in the waiting room who never asks for a seat holds the start only for a while",()=>{
                Room(new[]{900,800});var host=clients[0];
                FakeSteam.Lobbies[host.Match].Members.Add(99);Step(2);
                Check(!host.CanStartGame&&host.SeatingJoiners==1,"a player in the room without a seat should hold the start");
                Step(30);
                Check(host.CanStartGame&&host.SeatingJoiners==0,"one who never asks must not hold it for ever");
                As(host,host.StartGame);Step(10);Check(clients.All(c=>c.Started),"the start after the wait");});
            // R295: the PC a waiting room was handed to leaves (its party cancels) before Steam has moved the room to it.
            // The old host still owns the room and takes it back; the room used to end 2 seconds later.
            Test("A waiting-room handover whose new host leaves before the room is theirs goes back to the old host",()=>{
                Setup(3);var creator=clients[0];var strong=clients[1];var other=clients[2];
                creator.LocalFitness=900;strong.LocalFitness=1300;other.LocalFitness=800;FakeSteam.OwnerDelay=30;
                As(creator,()=>creator.FindMatch(true));Step();
                As(other,()=>other.JoinPrivateMatch(creator.Match));Step(20);
                ulong room=creator.Match;As(strong,()=>strong.JoinPrivateMatch(room));
                for(int i=0;i<60&&!clients.All(c=>c.Host==strong.Self);i++)Step(1);
                Check(clients.All(c=>c.Match==room&&c.Host==strong.Self)&&Owner(creator)==creator.Self,"setup: handed over, the room not moved yet");
                As(strong,strong.Cancel);clients.Remove(strong);Step(20);
                Check(clients.All(c=>c.Match==room&&c.Host==creator.Self&&c.Roster.Count==2)&&Owner(creator)==creator.Self,"the room ended or did not go back to its old host");
                Check(creator.CanStartGame,"the old host cannot run the room again");
                As(creator,creator.StartGame);Step(10);
                Check(clients.All(c=>c.Started&&c.Host==creator.Self),"the start after taking the room back");});
            Test("A PC that leaves a waiting room just after it became the room's owner still hands it on with everyone's seats",()=>{
                Setup(3);var creator=clients[0];var strong=clients[1];var other=clients[2];
                creator.LocalFitness=900;strong.LocalFitness=1300;other.LocalFitness=800;FakeSteam.OwnerDelay=3;
                As(creator,()=>creator.FindMatch(true));Step();
                As(other,()=>other.JoinPrivateMatch(creator.Match));Step(20);
                ulong room=creator.Match;As(strong,()=>strong.JoinPrivateMatch(room));
                for(int i=0;i<60&&strong.Host!=strong.Self;i++)Step(1);
                // Steam moves the room to the strong PC, which leaves before it has looked at the room again.
                UnityEngine.Time.realtimeSinceStartup+=FakeSteam.OwnerDelay+1;
                As(strong,strong.Cancel);clients.Remove(strong);Step(20);
                Check(clients.All(c=>c.Match==room&&c.Host==creator.Self&&c.Roster.Count==2)&&Owner(creator)==creator.Self,"the room ended or lost its seats");});
            // R294: each PC measures itself again while it waits in the lobby (HostFitnessProbe). A first
            // measurement taken while the PC was busy loading reads slow; the better one, when it comes, counts.
            Test("A PC whose machine score improves later takes the waiting room then",()=>{
                Room(new[]{1000,800});var creator=clients[0];var other=clients[1];
                Check(clients.All(c=>c.Host==creator.Self),"setup: the creator is first");
                other.LocalFitness=1300;Step(10);
                Check(clients.All(c=>c.Host==other.Self&&!c.Started)&&Owner(other)==other.Self,"the better measurement did not move the host");});
            Test("The best PC hosts even by a small lead (R159: no 15% rule before the match)",()=>{
                Room(new[]{800,850});var best=clients[1];As(clients[0],clients[0].StartGame);Step(10);
                Check(clients.All(c=>c.Started&&c.Host==best.Self)&&Owner(best)==best.Self,"the 6% better PC does not host");});
            Test("Ping weighs in: a fast PC far from everyone does not host",()=>{
                Room(new[]{500,900,600},()=>{
                    FakeSteam.PingLocations[1]="a";FakeSteam.PingLocations[2]="b";FakeSteam.PingLocations[3]="c";
                    FakeSteam.Pings[("a","b")]=200;FakeSteam.Pings[("b","c")]=190;FakeSteam.Pings[("a","c")]=20;});
                As(clients[0],clients[0].StartGame);Step(10);
                Check(clients.All(c=>c.Host==clients[2].Self),"expected the near PC to host, got "+clients[0].Host);});
            Test("A crashed host is replaced by its published successor and the match goes on",()=>{
                Room(new[]{900,700,500});var host=clients[0];var next=clients[1];var other=clients[2];
                As(host,host.StartGame);Step(20);
                Check(host.IsHost&&RoomData(host,"successors").StartsWith(next.Self+","),"no successor published: "+RoomData(host,"successors"));
                FakeSteam.Crash(host.Self);clients.Remove(host);Step(10);
                Check(next.IsHost&&other.Host==next.Self&&clients.All(c=>c.Started&&c.Match!=0),"match did not continue");
                Check(Owner(next)==next.Self&&RoomData(next,"host")==next.Self.ToString()&&RoomData(next,"epoch")=="2","record not taken over");
                Check(next.Roster.Count==2&&other.Roster.Count==2,"crashed host still on the roster");});
            Test("When Steam hands the room to someone else, ownership still reaches the successor",()=>{
                Room(new[]{900,500,700});var host=clients[0];var steamPick=clients[1];var next=clients[2];
                As(host,host.StartGame);Step(20);FakeSteam.Crash(host.Self);clients.Remove(host);
                Check(Owner(steamPick)==steamPick.Self,"setup: Steam should pick the first member");Step(10);
                Check(clients.All(c=>c.Host==next.Self)&&next.IsHost&&Owner(next)==next.Self,"ownership stuck with "+Owner(next));
                Check(RoomData(next,"host")==next.Self.ToString()&&RoomData(next,"epoch")=="2","record");});
            Test("A host that leaves a live match hands over instead of closing it",()=>{
                Room(new[]{900,700,500});var host=clients[0];As(host,host.StartGame);Step(20);
                As(host,host.Cancel);Step(10);
                Check(host.Match==0,"leaver still in the room");
                Check(clients[1].IsHost&&clients[2].Host==clients[1].Self&&clients[1].Started&&clients[2].Started&&clients[1].Match!=0,"match closed with its host");
                Check(RoomData(clients[1],"phase")=="playing","phase");});
            Test("A silent host is replaced only after the grace period, and steps down when it hears of it",()=>{
                Room(new[]{900,700,500});var a=clients[0];var b=clients[1];var c=clients[2];As(a,a.StartGame);
                As(b,()=>b.ReportHostSilence(5));Step(1);Check(a.IsHost&&b.Host==a.Self,"silence during the start moved the host");
                Step(40);As(b,()=>b.ReportHostSilence(5));Step(3);
                Check(b.IsHost&&c.Host==b.Self&&a.Host==b.Self&&!a.IsHost,"silent host not replaced everywhere");
                Check(Owner(b)==b.Self&&RoomData(b,"host")==b.Self.ToString()&&RoomData(b,"epoch")=="2","old host kept the room");});
            // R295: a slow PC still loading reports no silence (SteamMotion.Loading, HostSilence in the match scenes): a
            // host that has gone on to its own scene stops the lobby's stream, which used to read as a silent host.
            Test("A successor still loading reports no silence and does not take over, however long the load; a silent host is still replaced afterwards",()=>{
                Room(new[]{900,700,500});var a=clients[0];var b=clients[1];var c=clients[2];As(a,a.StartGame);Step(2);
                for(int t=0;t<200;t++){As(b,()=>{b.ReportLoading(30);b.ReportHostSilence(0);});Step(1);}
                Check(clients.All(x=>x.Host==a.Self&&x.Started&&x.Match!=0)&&a.IsHost,"a PC still loading moved the host or left");
                As(b,()=>{b.ReportLoading(100);b.ReportHostSilence(5);});Step(3);
                Check(b.IsHost&&c.Host==b.Self&&a.Host==b.Self,"a silent host is no longer replaced");});
            // R295: a member's claim used to be followed whoever made it and whatever its number.
            Test("A forged claim (outside the roster, out of turn, too large, int.MaxValue) is ignored, and the successor in line still takes over",()=>{
                Room(new[]{900,700,500});var a=clients[0];var b=clients[1];var c=clients[2];As(a,a.StartGame);Step(20);
                Check(a.IsHost&&RoomData(a,"successors")==$"{b.Self},{c.Self}","setup: "+RoomData(a,"successors"));
                var room=FakeSteam.Lobbies[a.Match];
                // Someone in the room without a seat.
                room.Members.Add(99);room.MemberData[(99,"claim")]="2";Step(4);
                Check(clients.All(x=>x.Host==a.Self&&x.Epoch==1),"a player outside the roster took the match");
                room.MemberData[(c.Self,"claim")]="2";Step(4);
                Check(clients.All(x=>x.Host==a.Self&&x.Epoch==1),"a claim out of turn took the match");
                room.MemberData[(b.Self,"claim")]="5";Step(4);
                Check(clients.All(x=>x.Host==a.Self&&x.Epoch==1),"too large a claim took the match");
                room.MemberData[(c.Self,"claim")]=room.MemberData[(99,"claim")]=int.MaxValue.ToString();Step(4);
                Check(clients.All(x=>x.Host==a.Self&&x.Epoch==1),"int.MaxValue took the match");
                room.Members.Remove(99);FakeSteam.Crash(a.Self);clients.Remove(a);Step(10);
                Check(b.IsHost&&c.Host==b.Self&&clients.All(x=>x.Started&&x.Epoch==2),"the successor in line did not take over: "+b.Epoch);
                Check(Owner(b)==b.Self&&RoomData(b,"epoch")=="2"&&room.MemberData[(b.Self,"claim")]=="2","the new epoch went past the forged ones");});
            Test("Successors missing one after another: the next in line takes over, also for a PC that never heard of the one before",()=>{
                Room(new[]{900,800,700,600});var a=clients[0];var b=clients[1];var c=clients[2];var d=clients[3];As(a,a.StartGame);Step(20);
                Check(RoomData(a,"successors")==$"{b.Self},{c.Self},{d.Self}","setup: "+RoomData(a,"successors"));
                // R1052: B keeps its place in line for PassOverAfter after a PC's Steam last listed it (one PC's list may
                // lag), so C steps in once that has run out.
                FakeSteam.Crash(a.Self);FakeSteam.Crash(b.Self);clients.Remove(a);clients.Remove(b);Step(14);
                Check(c.IsHost&&d.Host==c.Self&&c.Epoch==2&&d.Epoch==2&&clients.All(x=>x.Started),"the second successor did not take over");
                Check(Owner(c)==c.Self&&RoomData(c,"epoch")=="2","record");
                Room(new[]{900,800,700,600});a=clients[0];b=clients[1];c=clients[2];d=clients[3];As(a,a.StartGame);Step(20);
                FakeSteam.Crash(a.Self);clients.Remove(a);
                Action<SteamSession> alone=x=>{UnityEngine.Time.realtimeSinceStartup+=.3f;As(x,x.Tick);};
                // B steps in and C follows it, then B is gone before D has heard of it.
                alone(b);Check(b.IsHost&&b.Epoch==2,"setup: B steps in");
                alone(c);Check(c.Host==b.Self&&c.Epoch==2,"setup: C follows B");
                FakeSteam.Crash(b.Self);clients.Remove(b);
                alone(c);Check(c.IsHost&&c.Epoch==3,"C did not step in after B");
                alone(d);Check(d.Host==c.Self&&d.Epoch==3,"D, which never heard of B, did not follow C");
                Step(10);Check(c.IsHost&&d.Host==c.Self&&Owner(c)==c.Self&&RoomData(c,"epoch")=="3"&&clients.All(x=>x.Started),"the match did not go on under C");});
            Test("A host that stays slow hands the match to a much stronger machine, not to a slightly stronger one",()=>{
                foreach(int other in new[]{1000,500})
                {
                    // The stronger machine has no score yet at the start (its probe still running, past the
                    // start's wait), so the weaker creator keeps the host; then the creator bogs down.
                    // (Before R159 a stronger machine busy in the lobby did this; the start now compares machines alone.)
                    Room(new[]{400,0});var a=clients[0];var b=clients[1];
                    As(a,a.StartGame);Step(20);Check(a.IsHost&&a.Started,"setup: the creator keeps the host");
                    // (R1149: its scene is up; the creator's is not, so the start has not come and ElectLive does not weigh them.)
                    b.LocalFitness=other;As(b,()=>b.ReportLoading(100));
                    for(int t=0;t<180;t++){As(a,()=>a.ReportFrame(60));As(b,()=>b.ReportFrame(16));Step(1);}
                    bool moved=b.IsHost&&a.Host==b.Self;
                    Check(moved==(other==1000),$"slow host with a {other} peer: moved={moved}");
                    foreach(var c in clients.ToArray())As(c,c.Dispose);
                }});
            Test("Loading: everyone sees each other's progress, bots are ready, and only the host sets the one start time",()=>{
                Room(new[]{900,800,700});var host=clients[0];
                As(host,host.FillRoomWithBots);Step();As(host,host.StartGame);Step();
                Check(clients.All(c=>c.Started)&&host.IsHost,"setup: started with the creator as host");
                var bots=host.Roster.Keys.Where(BotIdentity.IsBot).ToList();
                Check(bots.Count>0&&clients.All(c=>bots.All(b=>c.LoadPercent(b)==MatchStart.Ready)),"bots are not ready");
                foreach(var c in clients)As(c,()=>c.ReportLoading(40));Step();
                Check(clients.All(c=>clients.All(o=>c.LoadPercent(o.Self)==40)),"progress not shared");
                As(clients[1],()=>clients[1].ReportLoading(100));Step();
                Check(clients.All(c=>c.LoadPercent(clients[1].Self)==100),"ready not shared");
                double go=SteamUtils.GetServerRealTime()+20.25;   // (R1183: a start is one near now, MatchStart.Sane)
                As(clients[1],()=>clients[1].AnnounceStart(go-5));Step();
                Check(clients.All(c=>c.StartAt==0),"a client set the start");
                As(host,()=>host.AnnounceStart(go));As(host,()=>host.AnnounceStart(go+9));Step();
                Check(clients.All(c=>Math.Abs(c.StartAt-go)<.001),"start not shared, or overwritten");
                As(host,host.Cancel);Step();
                Check(host.Match==0&&host.StartAt==0&&host.LoadPercent(host.Self)==0,"leaving the match kept its loading state");});
            // R502: the host's session picks the start (it was the loading screen's job, which stops waiting after
            // MatchStart.ClientGiveUp, so a host that took over later never picked one).
            Test("The host's session sets the one start itself: not before its own load, at once when everyone has loaded",()=>{
                Room(new[]{900,800,700});var host=clients[0];
                As(host,host.StartGame);Step(2);
                Check(clients.All(c=>c.Started)&&host.IsHost,"setup: started with the creator as host");
                As(clients[1],()=>clients[1].ReportLoading(100));As(clients[2],()=>clients[2].ReportLoading(100));As(host,()=>host.ReportLoading(80));
                Step(40);
                Check(clients.All(c=>c.StartAt==0),"a start before the host itself had loaded");
                As(host,()=>host.ReportLoading(100));Step(2);
                double now=SteamUtils.GetServerRealTime();
                Check(clients.All(c=>c.StartAt>0&&Math.Abs(c.StartAt-host.StartAt)<.001),"no shared start once everyone had loaded");
                Check(host.StartAt>now-1&&host.StartAt<=now+MatchStart.LeadFor(host.MatchMode?.Key),"the start is not just ahead of the shared clock: "+host.StartAt+" at "+now);
                double first=host.StartAt;Step(10);
                Check(clients.All(c=>c.StartAt==first),"the start was written again");});
            Test("A host that takes over after the loading screens stopped waiting still sets the start: at once, or MaxWait after its takeover for a slow player",()=>{
                Room(new[]{900,700,500,400});var a=clients[0];var b=clients[1];var c=clients[2];var d=clients[3];
                As(a,a.StartGame);Step(20);
                Check(a.IsHost&&clients.All(x=>x.Started)&&RoomData(a,"successors").StartsWith(b.Self+","),"setup: "+RoomData(a,"successors"));
                // The host never finishes its load; the others wait past the loading screen's give-up.
                As(a,()=>a.ReportLoading(30));foreach(var x in new[]{b,c,d})As(x,()=>x.ReportLoading(100));
                Step((int)(MatchStart.ClientGiveUp/.3)+10);
                Check(clients.All(x=>x.StartAt==0),"a start without the host");
                FakeSteam.Crash(a.Self);clients.Remove(a);Step(4);
                Check(b.IsHost&&c.Host==b.Self&&d.Host==b.Self&&Owner(b)==b.Self,"setup: the successor did not take over");
                Check(clients.All(x=>x.StartAt>0&&Math.Abs(x.StartAt-b.StartAt)<.001),"the new host never set the start");
                // Once more with a player still loading: the new host waits MaxWait from its takeover, not from its own load.
                Room(new[]{900,700,500,400});a=clients[0];b=clients[1];c=clients[2];d=clients[3];
                As(a,a.StartGame);Step(20);
                As(a,()=>a.ReportLoading(30));As(b,()=>b.ReportLoading(100));As(c,()=>c.ReportLoading(100));As(d,()=>d.ReportLoading(60));
                Step((int)(MatchStart.ClientGiveUp/.3)+10);
                FakeSteam.Crash(a.Self);clients.Remove(a);Step(4);
                Check(b.IsHost&&clients.All(x=>x.StartAt==0),"the new host started at once with a player still loading");
                // About 16 s after the takeover (the new host had loaded more than 30 s before it).
                Step(50);
                Check(clients.All(x=>x.StartAt==0),"the new host counted the wait from its own load");
                // About 22 s after it: past MaxWait (20 s).
                Step(20);
                Check(clients.All(x=>x.StartAt>0&&Math.Abs(x.StartAt-b.StartAt)<.001),"the slow player held the start past MaxWait");});
            // R503 [4]: a PC the waiting room had just been handed to could start it, or add bots, before Steam had moved
            // the room to it: the start was written nowhere and it went into the match alone.
            // R533: the new host does not manage the room at all; its maker does, and a start it asks for while the room is
            // still on its way to the host happens once the host owns it (it is asked again until then).
            Test("A waiting-room handover: the new host has no room tools, and the manager's start asked meanwhile happens once Steam has given the host the room",()=>{
                Setup(3);var creator=clients[0];var strong=clients[1];var other=clients[2];
                creator.LocalFitness=900;strong.LocalFitness=1300;other.LocalFitness=800;FakeSteam.OwnerDelay=5;
                As(creator,()=>creator.FindMatch(true));Step();
                As(other,()=>other.JoinPrivateMatch(creator.Match));Step(20);
                ulong room=creator.Match;As(strong,()=>strong.JoinPrivateMatch(room));
                for(int i=0;i<60&&strong.Host!=strong.Self;i++)Step(1);
                Check(clients.All(c=>c.Match==room&&c.Host==strong.Self&&c.Manager==creator.Self)&&Owner(strong)==creator.Self,"setup: handed over, the room not moved yet");
                Check(!strong.CanStartGame&&!strong.CanUseRoomBots&&!strong.CanEditTestBots,"the host has the tools of a room it does not manage");
                bool added=true;
                As(strong,strong.StartGame);As(strong,()=>added=strong.AddTestBot(0));As(strong,strong.FillRoomWithBots);As(strong,strong.ClearRoomBots);Step(1);
                Check(!added&&clients.All(c=>!c.Started&&c.Roster.Count==3),"the host started or filled a room it does not manage");
                Check(creator.CanStartGame,"the manager cannot start during the handover");
                As(creator,creator.StartGame);Step(2);
                Check(Owner(strong)==creator.Self&&clients.All(c=>!c.Started&&c.Roster.Count==3),"a start before the room was the new host's");
                Step(30);
                Check(Owner(strong)==strong.Self&&clients.All(c=>c.Started&&c.Host==strong.Self&&c.Roster.Count==3),"the manager's start was lost in the handover");});
            // R503 [5]: a successor whose own connection dropped took the match from a host everyone else still heard.
            Test("A successor that alone stops hearing the host does not take over; once another player does not hear it either, it does",()=>{
                Room(new[]{900,700,500});var a=clients[0];var b=clients[1];var c=clients[2];As(a,a.StartGame);
                foreach(var x in clients)As(x,()=>x.ReportLoading(100));Step(40);
                Check(a.IsHost&&clients.All(x=>x.Started)&&RoomData(a,"successors").StartsWith(b.Self+","),"setup: "+RoomData(a,"successors"));
                // Only B's own connection is down: the host and C go on, and C still hears the host.
                for(int t=0;t<30;t++){As(b,()=>b.ReportHostSilence(5));Step(1);}
                Check(clients.All(x=>x.Host==a.Self&&x.Epoch==1)&&!b.IsHost,"a successor's own outage took the host");
                // B hears the host again; then the host really goes quiet, for B and for C.
                As(b,()=>b.ReportHostSilence(0));Step(2);
                for(int t=0;t<4;t++){As(b,()=>b.ReportHostSilence(5));As(c,()=>c.ReportHostSilence(5));Step(1);}
                Check(b.IsHost&&c.Host==b.Self&&a.Host==b.Self&&!a.IsHost,"a host nobody hears was not replaced");});
            // R503 [7]: a room joined by its number that could not take the party sent it on to public matchmaking.
            Test("A party that joins a room by its number goes back with the reason when the room cannot take it, never to a public search",()=>{
                // A public waiting room where no team has two seats left.
                Setup(3);var host=clients[0];var leader=clients[1];var member=clients[2];JoinParty(2,1);
                As(host,()=>host.FindMatch());Step(20);
                for(int i=0;i<10;i++)As(host,()=>host.AddRoomBot());Step(2);
                Check(host.Roster.Count==11&&!host.PrivateRoom&&!host.Started,"setup: eleven in a public waiting room");
                As(leader,()=>leader.JoinPrivateMatch(host.Match));Step(30);
                Check(leader.Match==0&&member.Match==0&&!leader.Busy&&leader.Error.Contains("자리"),"the party went on to public matchmaking: "+leader.Status+" / "+leader.Error);
                Check(FakeSteam.Lobbies.Values.Count(l=>l.Data.TryGetValue("kind",out var k)&&k=="match")==1&&host.Roster.Count==11,"another room was made, or the host's changed");
                // Release builds: a party with bots, at a public room's number.
                foreach(var x in clients.ToArray())As(x,x.Dispose);
                Setup(2,i=>new SteamSession("r",false));host=clients[0];var guest=clients[1];
                As(host,()=>host.FindMatch());Step(20);
                As(guest,()=>guest.SetPartyBots(2));As(guest,()=>guest.JoinPrivateMatch(host.Match));Step(30);
                Check(guest.Match==0&&!guest.Busy&&guest.Error.Contains("봇")&&host.Roster.Count==1,"bots came to a public room by its number: "+guest.Status+" / "+guest.Error);
                Check(FakeSteam.Lobbies.Values.Count(l=>l.Data.TryGetValue("kind",out var k)&&k=="match")==1,"a public room was made for the bots");});
            // R503 [8]: a waiting room that closed took every other party in it out of the queue.
            Test("A waiting room that ends sends the other parties in it on to another room, not back to the lobby",()=>{
                Setup(3);var host=clients[0];var leader=clients[1];var member=clients[2];JoinParty(2,1);
                As(host,()=>host.FindMatch());Step(20);
                As(leader,()=>leader.FindMatch());Step(40);
                ulong room=host.Match;
                Check(room!=0&&leader.Match==room&&member.Match==room&&host.Roster.Count==3&&host.IsHost&&!host.Started,"setup: one public waiting room");
                // R644: a room whose host crashes no longer ends while someone seated is left: the party stays where it is.
                FakeSteam.Crash(host.Self);clients.Remove(host);Step(60);
                Check(leader.Searching&&leader.Error==""&&member.Error==""&&leader.Match==room&&member.Match==room&&clients.Count(c=>c.IsHost)==1&&leader.Roster.Count==2,
                      "the party did not stay in the room after its host crashed: "+leader.Status+" / "+leader.Error+" / "+member.Error);
                // A room that does end - its host gone before the party had its seats, by a crash or by leaving - still sends the party on.
                foreach(bool crash in new[]{true,false})
                {
                    Setup(3);host=clients[0];leader=clients[1];member=clients[2];JoinParty(2,1);
                    As(host,()=>host.FindMatch());Step(20);room=host.Match;
                    As(leader,()=>leader.FindMatch());
                    for(int i=0;i<60&&leader.Match!=room;i++)Step(1);
                    Check(leader.Match==room&&host.Roster.Count==1,"setup: the party in the room, not seated yet");
                    if(crash)FakeSteam.Crash(host.Self);else As(host,host.Cancel);
                    clients.Remove(host);Step(60);
                    Check(leader.Searching&&leader.Error==""&&member.Error==""&&leader.Match!=0&&leader.Match!=room&&member.Match==leader.Match,
                          "the party left the queue with the room ("+(crash?"crash":"leave")+"): "+leader.Status+" / "+leader.Error+" / "+member.Error);
                    if(crash)foreach(var c in clients.ToArray())As(c,c.Dispose);
                }});
            // R503 [9]: a short drop of Steam's connection threw the player out of a live match at once, and Cancel ran on every poll.
            Test("A short Steam logoff is waited out; a long one leaves the match, once",()=>{
                Room(new[]{900,700});var a=clients[0];var b=clients[1];As(a,a.StartGame);Step(20);
                Check(clients.All(x=>x.Started)&&a.IsHost,"setup");
                FakeSteam.LoggedOff.Add(b.Self);Step(10);
                Check(b.Started&&b.Match==a.Match&&b.Error==""&&b.Status.Contains("Steam"),"a short logoff threw the player out: "+b.Status+" / "+b.Error);
                FakeSteam.LoggedOff.Remove(b.Self);Step(4);
                Check(b.Started&&b.Match==a.Match&&a.Roster.Count==2&&!b.Status.Contains("끊겼"),"the match did not go on after the logoff: "+b.Status);
                int changes=0;b.SessionChanged+=()=>changes++;
                FakeSteam.LoggedOff.Add(b.Self);Step((int)(SteamSession.LogoffGrace/.3f)+4);
                Check(b.Match==0&&!b.Started&&b.Error.Contains("Steam")&&a.Started&&a.Roster.Count==1,"a long logoff kept the player in the match");
                int after=changes;Step(20);
                Check(after>0&&changes==after,"the match was left again and again while logged off: "+changes);});
            // R504: a next host in line that never stepped in (frozen, still loading) ended the match for everyone after it.
            Test("A next host in line that never steps in is passed over by the one after it, and follows it once it runs again",()=>{
                Room(new[]{900,700,500,400});var a=clients[0];var b=clients[1];var c=clients[2];var d=clients[3];As(a,a.StartGame);
                foreach(var x in clients)As(x,()=>x.ReportLoading(100));Step(40);
                Check(a.IsHost&&clients.All(x=>x.Started)&&RoomData(a,"successors").StartsWith(b.Self+","+c.Self),"setup: "+RoomData(a,"successors"));
                // The host's game dies while B, next in line, is frozen: it stays in the room and runs nothing.
                clients.Remove(b);FakeSteam.Crash(a.Self);clients.Remove(a);Step(4);
                Check(!c.IsHost&&c.Host==a.Self&&d.Host==a.Self&&c.Started&&d.Started,"the one after the next in line did not give it its time");
                Step(12);
                Check(c.IsHost&&d.Host==c.Self&&d.Started&&c.Error==""&&d.Error=="","the frozen next in line ended the match: "+d.Status+" / "+d.Error);
                clients.Add(b);Step(4);
                Check(b.Host==c.Self&&!b.IsHost&&c.IsHost&&d.Host==c.Self&&b.Started,"the one passed over took the match back");
                // Again with the host still in the room, silent for everyone, and B frozen behind it.
                Room(new[]{900,700,500,400});a=clients[0];b=clients[1];c=clients[2];d=clients[3];As(a,a.StartGame);
                foreach(var x in clients)As(x,()=>x.ReportLoading(100));Step(40);
                clients.Remove(b);
                // Only C's own connection is down: still nobody passes anyone over (R503 [5]).
                for(int t=0;t<30;t++){As(c,()=>c.ReportHostSilence(5));Step(1);}
                Check(clients.All(x=>x.Host==a.Self)&&a.IsHost,"a successor's own outage passed the next in line over");
                for(int t=0;t<4;t++){As(c,()=>c.ReportHostSilence(5));As(d,()=>d.ReportHostSilence(5));Step(1);}
                Check(a.IsHost&&!c.IsHost,"passed over before the next in line had its time");
                for(int t=0;t<12;t++){As(c,()=>c.ReportHostSilence(5));As(d,()=>d.ReportHostSilence(5));Step(1);}
                Check(c.IsHost&&d.Host==c.Self&&a.Host==c.Self&&!a.IsHost,"a silent host with a frozen next in line was not replaced");});
            // R504: a match decided while Steam was still moving the room to its new host was never marked over.
            Test("A match decided before Steam has given the new host the room is marked over once it has, and lets nobody back in",()=>{
                Room(new[]{900,500,700});var a=clients[0];var b=clients[1];var c=clients[2];As(a,a.StartGame);Step(20);
                Check(a.IsHost&&clients.All(x=>x.Started)&&RoomData(a,"successors").StartsWith(c.Self+","),"setup: "+RoomData(a,"successors"));
                FakeSteam.OwnerDelay=5;FakeSteam.Crash(a.Self);clients.Remove(a);Step(2);
                Check(c.IsHost&&Owner(c)==b.Self,"setup: the new host before the room is its own");
                As(c,c.EndMatch);Step(1);
                Check(RoomData(c,"ended")!="1","setup: the end was written before the room was the new host's");
                Step(30);
                Check(Owner(c)==c.Self&&RoomData(c,"ended")=="1"&&RoomData(c,"open")=="0"&&!FakeSteam.Lobbies[c.Match].Joinable,
                      "the end was lost with the room's move: ended="+RoomData(c,"ended")+" door "+FakeSteam.Lobbies[c.Match].Joinable);});
            // R683 (the 11-15 build test: Sword Fight rooms stayed "playing" after their result and took everyone back in):
            // only the host writes the room's end, once the room is its own (R504, above). A host that left before that
            // took the end along, and the next host - which had seen the result as a player - had nothing to write. A PC
            // that saw the result takes the end with the host role now.
            Action<float> endLeftBehind=delay=>{
                Room(new[]{900,500,700,600},()=>FakeSteam.DataDelay=delay);var a=clients[0];var b=clients[1];var c=clients[2];var d=clients[3];As(a,a.StartGame);Step(20);
                Check(a.IsHost&&clients.All(x=>x.Started)&&RoomData(a,"successors").StartsWith(c.Self+","+d.Self),"setup: "+RoomData(a,"successors"));
                FakeSteam.OwnerDelay=5;FakeSteam.Crash(a.Self);clients.Remove(a);Step(2);
                Check(c.IsHost&&Owner(c)==b.Self,"setup: the new host before the room is its own");
                // The match is decided: every PC sees the result and the host asks for the end - then leaves at once.
                foreach(var x in clients.ToArray())As(x,x.SawResult);
                As(c,c.EndMatch);Step(1);ulong room=c.Match;
                Check(RoomData(b,"ended")!="1","setup: the end was written before the room was the host's");
                // R1048: out of the room (a room a player made takes a Cancel after the result back to its screen).
                As(c,c.LeaveRoom);Step(40);
                Check(d.IsHost&&Owner(d)==d.Self&&RoomData(d,"ended")=="1"&&RoomData(d,"open")=="0"&&!FakeSteam.Lobbies[room].Joinable,
                      "the end went away with the host that left: host "+d.Host+" owner "+Owner(d)+" ended="+RoomData(d,"ended")+" door "+FakeSteam.Lobbies[room].Joinable);
                Check(b.MatchEnded&&d.MatchEnded&&!c.CanRejoin&&c.RejoinMatch==0,"the host that left is offered the way back into a decided match");};
            Test("R683: a host that leaves before the room's end is written leaves it to the next host, which saw the result as a player",()=>endLeftBehind(0));
            // R644's rule for session changes: the same with room data that reaches Steam a moment late (FakeSteam.DataDelay).
            Test("R683: the same while Steam sends the room's data a moment late",()=>endLeftBehind(.5f));
            // R683: the same from the lobby's side. A player who saw the result is not offered the way back, even while the
            // room still reads "playing" (its end unwritten, as on 11-15, or written a moment after the player left).
            Test("R683: a player who saw the match's result is not offered the way back into it, whatever the room still says",()=>{
                Setup(3);var host=clients[0];var seen=clients[1];var blind=clients[2];
                As(host,()=>host.FindMatch());Step(20);As(seen,()=>seen.FindMatch());Step(20);As(blind,()=>blind.FindMatch());Step(20);
                As(host,host.FillRoomWithBots);Step(10);
                Check(host.Started&&seen.Started&&blind.Started,"setup: a started match");
                ulong room=host.Match;
                As(seen,seen.SawResult);Step(1);As(seen,seen.Cancel);As(blind,blind.Cancel);Step(5);
                Check(RoomData(host,"ended")!="1"&&RoomData(host,"phase")=="playing"&&host.Started,"setup: the room still reads playing");
                Check(blind.CanRejoin&&blind.RejoinMatch==room,"setup: a player who left a match under way is offered the way back: "+blind.Error);
                Check(!seen.CanRejoin&&seen.RejoinMatch==0,"a player who saw the result is offered the way back into the match");
                As(seen,seen.Rejoin);Step(10);Check(seen.Match==0,"a player who saw the result went back into the match");});
            // R689 (the 11-15 build test, the third waiting room): the PC a waiting room had just been handed to read the
            // seats once the room was its own and gave up the maker's seat, its Steam not listing the maker right then; the
            // maker, finding itself off the roster, left ("예약이 해제되었거나 파티원 연결이 끊겼습니다"). The seats as the
            // last host left them stand for SteamSession.AdoptedSeatHold now - a hold, not a pass: a player the new host's
            // Steam still does not list after that gives up its seat as before.
            Action<float> handedOverBlind=blind=>{
                Setup(2);var maker=clients[0];var best=clients[1];maker.LocalFitness=852;best.LocalFitness=914;FakeSteam.OwnerDelay=2;
                As(maker,()=>maker.FindMatch());Step(20);ulong room=maker.Match;
                Check(maker.IsHost&&room!=0,"setup: the maker hosts its waiting room");
                As(best,()=>best.FindMatch());
                for(int t=0;t<120&&!(best.Match==room&&best.IsHost);t++)Step(1);
                Check(best.IsHost&&Owner(best)==maker.Self&&best.Roster.ContainsKey(maker.Self),"setup: the room handed to the better PC, its ownership on the way");
                // The new host's Steam stops listing the maker; then the room becomes the new host's.
                FakeSteam.Unseen.Add((best.Self,maker.Self));int lines=UnityEngine.Debug.Lines.Count;
                for(int t=0;t<40&&Owner(best)!=best.Self;t++)Step(1);
                // (The room became the new host's up to a step and a poll before this.)
                Step(1);float adopted=UnityEngine.Time.realtimeSinceStartup;
                Check(Owner(best)==best.Self&&UnityEngine.Debug.Lines.Skip(lines).Any(l=>l.Contains("넘겨받은 대기실")),"setup: the room is the new host's and says it holds the maker's seat");
                while(UnityEngine.Time.realtimeSinceStartup<adopted+Math.Min(blind,SteamSession.AdoptedSeatHold-1.2f))Step(1);
                Check(maker.Match==room&&maker.Error==""&&maker.Roster.ContainsKey(maker.Self)&&best.Roster.ContainsKey(maker.Self)&&clients.All(c=>c.Manager==maker.Self),
                      "the maker lost its seat or the room's management as the room was handed on: "+maker.Error+" | host sees the maker "+best.Roster.ContainsKey(maker.Self)+
                      ", managers "+string.Join(",",clients.Select(c=>c.Manager)));
                while(UnityEngine.Time.realtimeSinceStartup<adopted+blind)Step(1);
                FakeSteam.Unseen.Remove((best.Self,maker.Self));Step(10);
                bool kept=maker.Match==room&&maker.Error==""&&best.Roster.ContainsKey(maker.Self);
                Check(kept==(blind<SteamSession.AdoptedSeatHold),"after "+blind+" s unlisted the maker's seat was "+(kept?"still held":"given up")+": "+maker.Error);};
            Test("R689: a waiting room handed on keeps the seats its last host gave while the new host's Steam does not list a player for a moment",()=>handedOverBlind(1));
            Test("R689: the seat is held for a moment only: a player the new host's Steam still does not list after that gives it up",()=>handedOverBlind(5));
            // R689 (the 11-15 build test, the fourth match): a host that leaves a match leaves its last roster in the room,
            // itself on it. Coming back at once, the PC found itself there and stopped asking for its seat; once the room
            // was the next host's, that host's first roster - without it, as it had been away - threw it out. A player
            // coming back is seated by the host's answer to its own request now.
            Test("R689: a host that leaves a match and comes straight back is seated by the next host, not thrown out by the roster it left behind",()=>{
                Room(new[]{500,900,700,600});var a=clients[0];var b=clients[1];var c=clients[2];var d=clients[3];
                As(a,a.StartGame);Step(20);
                Check(b.IsHost&&Owner(b)==b.Self&&clients.All(x=>x.Started)&&RoomData(b,"successors").StartsWith(c.Self+","),"setup: the best PC hosts and owns the match: "+RoomData(b,"successors"));
                // Someone is away already (on 11-15 others had left that room before), so the room's door stands open.
                ulong room=b.Match;As(d,d.Cancel);Step(2);
                Check(FakeSteam.Lobbies[room].Joinable&&b.Away==1,"setup: one player away, the door open");
                FakeSteam.OwnerDelay=8;int lines=UnityEngine.Debug.Lines.Count;
                As(b,b.Cancel);Step(1);
                Check(c.IsHost&&Owner(c)!=c.Self&&b.CanRejoin&&b.RejoinMatch==room,"setup: the next PC hosts before the room is its own, the leaver may go back: owner "+Owner(c));
                As(b,b.Rejoin);
                for(int t=0;t<15&&!(b.Match==room&&b.Roster.ContainsKey(b.Self));t++)Step(1);
                Check(b.Match==room&&b.Roster.ContainsKey(b.Self)&&Owner(c)!=c.Self,"setup: back in the room, the leaver reads the roster it left behind before the room is the next host's: match "+b.Match+" on it "+b.Roster.ContainsKey(b.Self)+" owner "+Owner(c));
                Step(40);
                Check(b.Match==room&&b.Started&&b.Error==""&&new[]{a,b,c}.All(x=>x.Roster.ContainsKey(b.Self)),"the leaver did not get back into its match: "+b.Error);
                Check(!UnityEngine.Debug.Lines.Skip(lines).Any(l=>l.Contains("예약이 해제되었거나")),"the roster the leaver left behind threw it out");});
            // R504: accepting an old invite to one's own party left it and joined it again, and a leader lost the lead.
            Test("An invite to the party one is already in changes nothing, and the leader keeps the lead",()=>{
                Setup(2);JoinParty(1,0);var leader=clients[0];var member=clients[1];ulong party=leader.Party;
                Check(party!=0&&member.Party==party&&leader.IsLeader&&!member.IsLeader,"setup: a party of two");
                As(leader,()=>leader.JoinParty(party));Step(10);
                Check(leader.Party==party&&leader.IsLeader&&member.Party==party&&!member.IsLeader&&leader.Error==""&&member.Error=="",
                      "the leader lost the lead to its own party's invite: owner "+FakeSteam.Lobbies[party].Owner);});
            // R538 (user 11-10): a started match is made of the players it started with. (R59 ~ R536 filled a leaver's
            // seat from matchmaking for four minutes; these were that rule's tests.)
            Test("A player who leaves a started match keeps its seat: a searching player is not let in, the leaver comes back to the same seat",()=>{
                Setup(3);var host=clients[0];var leaver=clients[1];var joiner=clients[2];
                As(host,()=>host.FindMatch());Step(20);As(leaver,()=>leaver.FindMatch());Step(20);
                Check(leaver.Match==host.Match&&host.Roster.Count==2,"setup: one waiting room");
                As(host,host.FillRoomWithBots);Step(5);
                Check(host.Started&&leaver.Started&&RoomData(host,"seats")=="6,6"&&RoomData(host,"open")=="0"&&!FakeSteam.Lobbies[host.Match].Joinable,"a full match should start closed");
                Check(RoomData(host,"starters").Split(';').Length==2&&host.Away==0&&!host.CanRejoin&&!leaver.CanRejoin,"setup: the two players it started with: "+RoomData(host,"starters"));
                ulong room=host.Match;var seat=host.Roster[leaver.Self];
                As(leaver,leaver.Cancel);Step(5);
                Check(host.Roster.Count==11&&RoomData(host,"open")=="0"&&RoomData(host,"free"+seat.Team)=="1"&&RoomData(host,"free"+(1-seat.Team))=="0"&&FakeSteam.Lobbies[room].Joinable,
                      "the leaver's seat: open "+RoomData(host,"open")+" free "+RoomData(host,"free"+seat.Team));
                Check(host.Away==1&&host.Status.Contains("자리를 비운 1명"),"the match does not show who is away: "+host.Status);
                // Nobody else gets that seat: not by a search, not by the room's number.
                As(joiner,()=>joiner.FindMatch());Step(40);
                Check(joiner.Match!=room&&!joiner.Started&&host.Roster.Count==11,"a searching player was let into a started match");
                As(joiner,joiner.Cancel);Step(5);As(joiner,()=>joiner.JoinPrivateMatch(room));Step(40);
                Check(joiner.Match==0&&!joiner.Started&&joiner.Error!=""&&host.Roster.Count==11,"the room's number let a stranger into a started match: "+joiner.Error);
                Check(!joiner.CanRejoin,"a stranger may go back into a match it was never in");
                // The leaver itself: back to the very seat.
                Check(leaver.CanRejoin&&leaver.RejoinMatch==room&&leaver.RejoinMode!=null,"the leaver cannot go back");
                As(leaver,leaver.Rejoin);
                for(int t=0;t<40&&!leaver.Started;t++){Step(1);Check(!leaver.Started||leaver.Roster.ContainsKey(leaver.Self),"in the match before being seated");}
                Check(leaver.Match==room&&leaver.Started&&host.Roster.Count==12,"the leaver did not get back in: "+leaver.Error);
                var taken=host.Roster[leaver.Self];Check(taken.Team==seat.Team&&taken.Slot==seat.Slot,"the leaver's seat went elsewhere");
                Check(host.Note.Contains("돌아왔"),"no note for the player back: "+host.Note);
                Step(2);Check(RoomData(host,"open")=="0"&&!FakeSteam.Lobbies[room].Joinable&&leaver.Roster.Count==12&&host.Away==0,"the room is still open with everyone back");
                Check(!leaver.CanRejoin,"a player in its match is offered the way back");});
            Test("A decided race takes nobody back: a player who leaves for the lobby cannot return to it",()=>{
                Setup(3);var host=clients[0];var leaver=clients[1];var joiner=clients[2];
                As(host,()=>host.FindMatch());Step(20);As(leaver,()=>leaver.FindMatch());Step(20);
                As(host,host.FillRoomWithBots);Step(5);
                Check(host.Started&&leaver.Started,"setup: a started match");
                As(leaver,leaver.EndMatch);Step();
                Check(!leaver.MatchEnded&&RoomData(host,"ended")!="1","only the host ends a match");
                As(host,host.EndMatch);Step(2);
                Check(host.MatchEnded&&leaver.MatchEnded,"everyone in the room sees it ended");
                ulong room=host.Match;
                As(leaver,leaver.Cancel);Step(5);
                Check(host.Roster.Count==11&&RoomData(host,"open")=="0"&&!FakeSteam.Lobbies[room].Joinable,"an ended match kept its door open for the leaver");
                Check(!leaver.CanRejoin&&leaver.RejoinMatch==0,"a decided match is offered to go back to");
                As(leaver,leaver.Rejoin);Step(10);Check(leaver.Match==0,"a leaver got back into a decided match");
                As(joiner,()=>joiner.FindMatch());Step(40);
                Check(joiner.Match!=room,"a searching player was let into an ended match");});
            Test("A private match is its starters' as well: the leaver comes back, a friend with the room's number does not get in",()=>{
                Setup(4);var host=clients[0];var leaver=clients[1];var first=clients[2];
                As(host,()=>host.FindMatch(true));Step();As(leaver,()=>leaver.JoinPrivateMatch(host.Match));Step(20);
                for(int i=0;i<4;i++){As(host,()=>host.AddTestBot(0));As(host,()=>host.AddTestBot(1));}
                As(host,host.StartGame);Step(5);
                Check(host.Started&&leaver.Started&&RoomData(host,"seats")=="5,5"&&RoomData(host,"open")=="0","setup: a closed 5 v 5");
                ulong room=host.Match;var seat=host.Roster[leaver.Self];
                As(leaver,leaver.Cancel);Step(5);
                Check(RoomData(host,"open")=="0"&&RoomData(host,"free"+seat.Team)=="1"&&RoomData(host,"free"+(1-seat.Team))=="0","the leaver's seat: "+RoomData(host,"free0")+" "+RoomData(host,"free1"));
                As(first,()=>first.JoinPrivateMatch(room));Step(40);
                Check(first.Match==0&&!first.Started&&host.Roster.Count==9,"a friend with the room's number got into a started match");
                As(leaver,leaver.Rejoin);Step(40);
                Check(leaver.Started&&host.Roster.Count==10&&host.Roster[leaver.Self].Team==seat.Team&&host.Roster[leaver.Self].Slot==seat.Slot,"the leaver did not get its seat back: "+leaver.Error);
                Check(RoomData(host,"free0")=="0"&&RoomData(host,"free1")=="0"&&!FakeSteam.Lobbies[room].Joinable,"the room is still open");});
            Test("A leaver comes back after the host has changed, and so does a game started again: the new host reads who started the match from the room",()=>{
                Setup(4);var fit=new[]{900,500,800,400};for(int i=0;i<4;i++)clients[i].LocalFitness=fit[i];
                var host=clients[0];var next=clients[2];var leaver=clients[3];
                As(host,()=>host.FindMatch(true));Step();
                for(int i=1;i<=3;i++){var c=clients[i];As(c,()=>c.JoinPrivateMatch(host.Match));}
                Step(20);Check(host.Roster.Count==4,"setup: four solo players");
                As(host,host.StartGame);Step(10);Check(host.IsHost&&RoomData(host,"seats")=="2,2","setup: 2 v 2, the fittest hosts");
                ulong room=host.Match,crashed=host.Self;var seat=host.Roster[leaver.Self];
                As(leaver,leaver.Cancel);Step(5);Check(host.Away==1,"setup: the leaver away");
                FakeSteam.Crash(crashed);clients.Remove(host);Step(20);
                Check(next.IsHost&&next.Roster.Count==2&&next.Away==2,"setup: the next PC hosts, two players away: "+next.Away);
                As(leaver,leaver.Rejoin);Step(40);
                Check(leaver.Match==room&&leaver.Started&&next.Roster.Count==3&&next.Roster[leaver.Self].Team==seat.Team&&next.Roster[leaver.Self].Slot==seat.Slot,
                      "the new host did not give the leaver its seat: "+leaver.Error);
                // The PC that crashed is one of the match's own too: the game started again finds its match (kept by
                // the game between runs) and goes back into it.
                FakeSteam.User=crashed;var again=new SteamSession();again.LocalFitness=900;again.LoadRejoin=()=>room.ToString();again.Initialize();clients.Add(again);Step(20);
                Check(again.Self==crashed&&again.CanRejoin&&again.RejoinMatch==room,"a game started again is not offered its match");
                As(again,again.Rejoin);Step(40);
                Check(again.Match==room&&again.Started&&next.Roster.Count==4&&next.Away==0,"the game started again did not get back in: "+again.Error);});
            Test("A leaver may come back as long as the match is undecided: there is no four-minute window any more; a room that is gone is forgotten",()=>{
                Room(new[]{900,500,400});var host=clients[0];var leaver=clients[2];string kept="?";leaver.SaveRejoin=v=>kept=v;
                As(host,host.StartGame);Step(5);
                As(host,()=>host.AnnounceStart(SteamUtils.GetServerRealTime()));Step();
                ulong room=host.Match;Check(kept==room.ToString(),"setup: the game keeps the match to come back to: "+kept);
                As(leaver,leaver.Cancel);Step(5);Check(host.Away==1,"setup: the leaver away");
                UnityEngine.Time.realtimeSinceStartup+=600;Step(10);
                Check(FakeSteam.Lobbies[room].Joinable&&host.Away==1&&leaver.CanRejoin,"the way back closed with time");
                As(leaver,leaver.Rejoin);Step(40);
                Check(leaver.Match==room&&leaver.Started&&host.Roster.Count==3&&kept==room.ToString(),"the leaver did not get back in after ten minutes: "+leaver.Error+" kept "+kept);
                // Everyone leaves: the room closes, and the lobby stops offering it.
                foreach(var c in clients.ToArray())As(c,c.Cancel);
                Step(30);
                Check(clients.All(c=>c.Match==0&&!c.CanRejoin&&c.RejoinMatch==0)&&kept=="","a match that is gone is still offered: kept "+kept);});
            // Work order [4] (11-02): a modified client declares made-up party members. They hold their seats for 25 s (and keep a
            // waiting room from starting), and the client used to ask again with new ones each time they ran out.
            Test("Made-up party members hold waiting-room seats once: their sender waits out a cooldown while a real party and the bots go on",()=>{
                Setup(3);var host=clients[0];var leader=clients[1];var friend=clients[2];
                JoinParty(2,1);As(leader,()=>leader.SetPartyBots(1));As(host,()=>host.FindMatch(true));Step();
                ulong cheat=99;FakeSteam.Lobbies[host.Match].Members.Add(cheat);
                Check(Ask(host,cheat,"a1",cheat,501,502,503,504,505)=="a1|ok"&&host.Roster.ContainsKey(cheat)&&host.TeamCount(host.Roster[cheat].Team)==6&&!host.CanStartGame,
                      "setup: six seats held and the room cannot start");
                Check(Ask(host,cheat,"a2",cheat,601)=="a2|full","a second group from the same sender");
                Step((int)(26/.3));
                Check(RoomData(host,"grant_"+cheat)=="a1|expired"&&!host.Roster.ContainsKey(cheat)&&host.TeamCount(0)+host.TeamCount(1)==1,"setup: the made-up party ran out");
                Check(Ask(host,cheat,"a3",cheat,701,702,703,704,705)=="a3|full"&&Ask(host,cheat,"a4",cheat)=="a4|full","asked again during the cooldown");
                As(leader,()=>leader.JoinPrivateMatch(host.Match));Step(30);
                Check(host.Roster.ContainsKey(leader.Self)&&host.Roster.ContainsKey(friend.Self)&&host.Roster[friend.Self].Team==host.Roster[leader.Self].Team&&
                      host.Roster.Values.Count(p=>BotIdentity.IsBot(p.Id)&&p.Team==host.Roster[leader.Self].Team)==1,"a real party with its bot was refused or split");
                bool ok=false;As(host,()=>ok=host.AddTestBot(1-host.Roster[host.Self].Team));
                Check(ok&&host.CanStartGame,"the host's bots or the start were held up");
                Step((int)(TeamReservations.Cooldown/.3));
                Check(Ask(host,cheat,"a5",cheat)=="a5|ok"&&host.Roster.ContainsKey(cheat),"the cooldown never ended");});
            // A started match seats nobody it did not start with (R538), whatever a modified client asks for.
            Test("A started match refuses a stranger's seat request, a made-up party around a starter, and a starter that brings someone along",()=>{
                Setup(6);var host=clients[0];
                As(host,()=>host.FindMatch(true));Step();
                for(int i=1;i<=5;i++){var c=clients[i];As(c,()=>c.JoinPrivateMatch(host.Match));}
                Step(20);Check(host.Roster.Count==6,"setup: six solo players");
                As(host,host.StartGame);Step(5);Check(host.Started&&host.IsHost&&RoomData(host,"seats")=="3,3","setup: 3 v 3");
                var leaver=clients[1];ulong gone=leaver.Self;var seat=host.Roster[gone];
                As(leaver,leaver.Cancel);Step(5);Check(host.Roster.Count==5&&host.Away==1,"setup: one player away");
                var room=FakeSteam.Lobbies[host.Match];ulong cheat=99;room.Members.Add(cheat);
                Check(Ask(host,cheat,"b1",cheat)=="b1|full"&&!host.Roster.ContainsKey(cheat),"a stranger got a seat in a started match");
                Check(Ask(host,cheat,"b2",cheat,gone)=="b2|full"&&host.Roster.Count==5,"a stranger got in by naming a starter");
                room.Members.Remove(cheat);
                // The starter itself, but with company: refused whole. Alone: its own seat.
                room.Members.Add(gone);
                Check(Ask(host,gone,"b3",gone,501)=="b3|full"&&host.Roster.Count==5,"a starter brought someone along");
                Check(Ask(host,gone,"b4",gone)=="b4|ok"&&host.Roster.TryGetValue(gone,out var back)&&back.Team==seat.Team&&back.Slot==seat.Slot,"a starter did not get its own seat");
                Check(Ask(host,gone,"b5",gone)=="b5|ok"&&host.Roster.Count==6,"the same request again was not simply answered");});
            Test("In a started match a party member who leaves goes alone, and the party gathers again afterwards",()=>{
                Setup(3);var leader=clients[0];var member=clients[1];var solo=clients[2];
                JoinParty(1,0);As(leader,()=>leader.FindMatch(true));Step(20);
                As(solo,()=>solo.JoinPrivateMatch(leader.Match));Step(20);
                Check(leader.Roster.Count==3,"setup: a party of two and a solo player");
                As(leader,leader.StartGame);Step(5);Check(clients.All(c=>c.Started),"setup: started");ulong room=leader.Match;
                As(member,member.Cancel);Step(20);
                Check(member.Match==0&&member.Party==leader.Party&&member.WaitingForParty,"the member did not simply step out");
                Check(leader.Match==room&&leader.Started&&solo.Match==room&&solo.Started&&leader.Roster.Count==2,"the member's leaving took others with it");
                Check(RoomData(leader,"open")=="0"&&leader.Away==1&&member.CanRejoin,"the member's seat is not kept for it");
                // R538: the member goes back on its own, whoever leads its party, and may step out again.
                As(member,member.Rejoin);Step(40);
                Check(member.Match==room&&member.Started&&leader.Roster.Count==3&&leader.Away==0,"the party member did not get back in: "+member.Error);
                As(member,member.Cancel);Step(20);
                Check(member.Match==0&&member.WaitingForParty&&leader.Started&&leader.Roster.Count==2,"the member's second leaving took others with it");
                As(leader,leader.Cancel);Step(20);
                Check(leader.Match==0&&!member.WaitingForParty&&!member.Busy&&member.Party==leader.Party,"the party did not gather again");
                Check(solo.Match==room&&solo.Started&&solo.IsHost,"the match ended with the party leader");});
            Test("A host who leads a party leaves a started match alone: hosting moves on and the party waits for its member",()=>{
                Setup(3);var leader=clients[0];var member=clients[1];var solo=clients[2];
                JoinParty(1,0);As(leader,()=>leader.FindMatch(true));Step(20);
                As(solo,()=>solo.JoinPrivateMatch(leader.Match));Step(20);
                As(leader,leader.StartGame);Step(5);Check(leader.IsHost,"setup: the leader hosts");ulong room=leader.Match;
                As(leader,leader.Cancel);Step(20);
                Check(leader.Match==0&&member.Match==room&&member.Started&&solo.Started,"the party left with its leader");
                Check((member.IsHost||solo.IsHost)&&member.Host==solo.Host&&member.Host!=leader.Self,"the host role did not move on");
                Check(leader.PartyStillPlaying,"the leader does not see its member still playing");
                // 11-11: the leader left a match that still runs, so it is told to go back to it first (RejoinFirstMessage)
                // before the party-still-playing note; either way it must not queue.
                As(leader,()=>leader.FindMatch());Check(!leader.Searching&&(leader.Error.Contains("경기 중")||leader.Error==SteamSession.RejoinFirstMessage),"the leader queued a member who is still playing");
                As(member,member.Cancel);Step(20);
                Check(!leader.PartyStillPlaying&&!member.Busy,"the member is not back");
                // 11-11: while the match the leader left still runs it may only go back into it, so the last player
                // leaves first and the match is gone
                As(solo,solo.Cancel);Step(20);
                As(leader,()=>leader.FindMatch(true));Step(20);Check(leader.Match!=0&&member.Match==leader.Match,"the party did not queue together again: "+leader.Error);});
            Test("A party leader's crash does not pull its party out of a started match",()=>{
                Setup(3);var fit=new[]{900,700,500};for(int i=0;i<3;i++)clients[i].LocalFitness=fit[i];
                var leader=clients[0];var member=clients[1];var solo=clients[2];
                JoinParty(1,0);As(leader,()=>leader.FindMatch(true));Step(20);
                As(solo,()=>solo.JoinPrivateMatch(leader.Match));Step(20);
                As(leader,leader.StartGame);Step(10);ulong room=leader.Match;
                FakeSteam.Crash(leader.Self);clients.Remove(leader);Step(20);
                Check(member.Match==room&&member.Started&&solo.Match==room&&solo.Started,"the crash ended the match for the party");
                Check(member.IsLeader&&member.IsHost,"party lead or hosting did not pass on");});
            Test("A party member's crash does not pull the rest of its party out of a started match",()=>{
                Setup(3);var leader=clients[0];var member=clients[1];var solo=clients[2];
                JoinParty(1,0);As(leader,()=>leader.FindMatch(true));Step(20);
                As(solo,()=>solo.JoinPrivateMatch(leader.Match));Step(20);
                As(leader,leader.StartGame);Step(5);ulong room=leader.Match;
                FakeSteam.Crash(member.Self);clients.Remove(member);Step(20);
                Check(leader.Match==room&&leader.Started&&solo.Started&&leader.Roster.Count==2&&RoomData(leader,"open")=="0"&&leader.Away==1,"a member's crash ended the match for its party");});
            // R529: an invite used to reach the game only once accepted in Steam's overlay.
            Test("A party invite reaches the friend's game: listed with its sender, a party chat line, declined, accepted, expired",()=>{
                Setup(3);var a=clients[0];var b=clients[1];var c=clients[2];
                As(a,()=>a.InviteToParty(b.Self));Step();
                Check(b.Invites.Count==1&&b.Invites[0].From==a.Self&&b.Invites[0].Lobby==a.Party,"the invite did not arrive: "+b.Invites.Count);
                Check(b.Chat.Entries.Any(e=>e.Notice&&e.Text.Contains("파티에 초대했어요")),"no line in the party chat");
                As(b,()=>b.DeclineInvite(a.Party));Check(b.Invites.Count==0,"a declined invite is still listed");
                As(a,()=>a.InviteToParty(b.Self));As(a,()=>a.InviteToParty(b.Self));Step();
                Check(b.Invites.Count==1,"one invite per sender and party: "+b.Invites.Count);
                As(b,()=>b.AcceptInvite(b.Invites[0].Lobby));Step(10);
                Check(b.Party==a.Party&&b.Invites.Count==0&&b.Error=="","accepting did not take b into a's party: "+b.Error);
                As(a,()=>a.InviteToParty(c.Self));Step();
                Check(c.Invites.Count==1,"the second invite did not arrive");
                UnityEngine.Time.realtimeSinceStartup+=SteamSession.InviteLasts+1;Step(1);
                Check(c.Invites.Count==0,"an invite left alone never goes away");});
            Test("Party chat reaches every member under the sender's Steam name, notes joins and leaves, and allows one line a second",()=>{
                Setup(3);JoinParty(1,0);JoinParty(2,0);var leader=clients[0];var member=clients[1];
                Check(leader.Chat.In(ChatChannel.Party).Count(e=>e.Notice&&e.Text.Contains("파티에 들어왔어요"))==2,"joins not noted");
                string said="";As(member,()=>said=member.Say(ChatChannel.Party,"  2랭크까지 같이 가자\n"));Check(said=="","party line refused: "+said);
                As(member,()=>said=member.Say(ChatChannel.Party,"또"));Check(said.Contains("1초"),"a second line within a second went out");
                Step();
                foreach(var c in clients){var line=c.Chat.In(ChatChannel.Party).LastOrDefault(e=>!e.Notice);
                    Check(line!=null&&line.Text=="2랭크까지 같이 가자"&&line.Sender==member.Self&&line.Name=="Player "+member.Self&&line.Mine==(c==member),"party line not shown the same everywhere");}
                Check(leader.Chat.In(ChatChannel.All).Count()==0&&!leader.CanChat(ChatChannel.All)&&!leader.CanChat(ChatChannel.Team),"match channels open without a match");
                As(leader,()=>said=leader.Say(ChatChannel.All,"hi"));Check(said!="","all-chat line sent without a match");
                As(clients[2],clients[2].LeaveParty);Step();
                Check(leader.Chat.In(ChatChannel.Party).Last().Text=="Player 3 님이 파티를 나갔어요"&&!clients[2].Chat.In(ChatChannel.Party).Any(e=>!e.Notice),"leave not noted, or the old party's lines followed the leaver");});
            Test("Team chat shows only on the sender's team, all chat in the whole room, and forged team lines are dropped",()=>{
                Room(new[]{900,800,700,600});var host=clients[0];
                var mates=clients.Where(c=>host.Roster[c.Self].Team==host.Roster[host.Self].Team).ToList();var rivals=clients.Except(mates).ToList();
                Check(mates.Count==2&&rivals.Count==2,"setup: two against two");
                string said="";As(host,()=>said=host.Say(ChatChannel.Team,"왼쪽 길 막혔음"));Check(said=="","team line refused: "+said);Step();
                Check(mates.All(c=>c.Chat.In(ChatChannel.Team).Any(e=>e.Text=="왼쪽 길 막혔음"))&&rivals.All(c=>!c.Chat.In(ChatChannel.Team).Any()),"team line leaked or lost");
                var rival=rivals[0];As(rival,()=>said=rival.Say(ChatChannel.All,"gg"));Step();
                Check(clients.All(c=>c.Chat.In(ChatChannel.All).Any(e=>e.Text=="gg"&&e.Sender==rival.Self)),"all-chat line lost");
                Check(clients.All(c=>!c.Chat.In(ChatChannel.Party).Any(e=>!e.Notice)),"a match line landed in party chat");
                // A modified client on the other team claims to speak for ours.
                int ourTeam=host.Roster[host.Self].Team;byte[] forged=System.Text.Encoding.UTF8.GetBytes(ChatText.Encode(ChatChannel.Team,ourTeam,"가짜"));
                As(rival,()=>SteamMatchmaking.SendLobbyChatMsg(new CSteamID(host.Match),forged,forged.Length));Step();
                Check(clients.All(c=>!c.Chat.In(ChatChannel.Team).Any(e=>e.Text=="가짜")),"forged team line shown");
                // A party line sent into the match room is not party chat.
                byte[] stray=System.Text.Encoding.UTF8.GetBytes(ChatText.Encode(ChatChannel.Party,0,"길 잃은 줄"));
                As(rival,()=>SteamMatchmaking.SendLobbyChatMsg(new CSteamID(host.Match),stray,stray.Length));Step();
                Check(clients.All(c=>!c.Chat.Entries.Any(e=>e.Text=="길 잃은 줄")),"a party line through the match room was shown");
                As(host,host.StartGame);Step(5);Check(clients.All(c=>c.Started),"setup: started");
                var leaver=rivals[1];As(leaver,leaver.Cancel);Step(10);
                Check(clients.Where(c=>c!=leaver).All(c=>c.Chat.In(ChatChannel.All).Any(e=>e.Notice&&e.Text=="Player "+leaver.Self+" 님이 경기를 나갔어요")),"a player leaving the match was not noted");
                Check(!leaver.Chat.In(ChatChannel.All).Any()&&!leaver.Chat.In(ChatChannel.Team).Any(),"the old room's lines followed the leaver");});
            Test("R1166 mock chat: twelve people say every line of the string table in four languages; each arrives once, whole, in order, and only where it should",()=>{
                Crowd();
                var said=TableLines();
                Check(said.Count>6000,"setup: the table's lines: "+said.Count);
                // What a table cell does not hold: marks that look like this game's own messages, the cut in the middle of a
                // surrogate pair, invisible characters, only spaces.
                said.AddRange(new[]{"<color=#ff0000>빨강</color> <size=200>크게</size>","CFC1|a|가짜 줄","CFC1|","{\"kind\":\"reserve\",\"ticket\":\"x\"}","{0} {1} {{0}}","\\n \\t \\","100% :) ^^;; ㅋㅋㅋㅋ ㅠㅠ",
                    "\t앞뒤\r\n공백  여러   칸\n","\u200b보이지\u200e않는\ufeff글자",new string('가',79)+"\ud83d\ude00\ud83d\ude00",new string('漢',200),string.Concat(Enumerable.Repeat("ё́",60)),"  \n\t ","/파티 말고 그냥 빗금","|||","\u3000全角\u3000空格"});
                var readers=Readers();var want=readers.ToDictionary(r=>r,r=>new List<string>());
                bool started=false;int sent=0,blank=0;
                for(int i=0;i<said.Count;)
                {
                    // Half of it in the waiting room, half in the match.
                    if(!started&&i>=said.Count/2){started=true;As(clients[0],clients[0].StartGame);Step(5);Check(clients.All(c=>c.Started),"setup: started");}
                    for(int k=0;k<12&&i<said.Count;k++,i++)
                    {
                        // Another speaker and channel for each language and line.
                        var who=clients[(k*5+i/12)%12];var channel=(ChatChannel)((i/3+k)%3);string typed=said[i],line=ChatText.Clean(typed),error="?";
                        As(who,()=>error=who.Say(channel,typed));
                        Check(error=="","["+typed+"] refused: "+error);
                        Check(line.Length<=ChatText.MaxLength&&!char.IsHighSurrogate(line.Length>0?line[line.Length-1]:' '),"the cut: "+line);
                        if(line==""){blank++;continue;}
                        sent++;
                        foreach(var r in readers)if(r.Channel==channel&&Hears(r.Who,who,channel))want[r].Add(who.Self+"|"+line);
                    }
                    // A second on, in one step.
                    UnityEngine.Time.realtimeSinceStartup+=.8f;Step(1);foreach(var r in readers)r.Read();
                }
                Check(blank==1&&sent==said.Count-1,"lines that did not go: "+blank);
                Compare(readers,want);
                Console.WriteLine("  "+sent+" lines said, "+want.Values.Sum(w=>w.Count)+" read");});
            Test("R1166 mock chat: lines typed in a rush - the refused ones say why, the ones that went arrive once each and in order",()=>{
                Crowd();var readers=Readers();var want=readers.ToDictionary(r=>r,r=>new List<string>());
                var said=TableLines().Where((x,i)=>i%97==0).ToList();var next=clients.ToDictionary(c=>c,c=>0);int went=0,refused=0;
                // Everyone presses Enter every .3 s, the same line again until it goes.
                for(int t=0;t<80;t++)
                {
                    foreach(var c in clients.ToArray())
                    {
                        var who=c;string typed=said[(next[c]*12+(int)c.Self)%said.Count],error="?";var channel=(ChatChannel)(next[c]%3);
                        As(who,()=>error=who.Say(channel,typed));
                        if(error!=""){Check(error.Contains("1초"),"refused for another reason: "+error);refused++;continue;}
                        next[c]++;went++;
                        foreach(var r in readers)if(r.Channel==channel&&Hears(r.Who,who,channel))want[r].Add(who.Self+"|"+ChatText.Clean(typed));
                    }
                    Step(1);foreach(var r in readers)r.Read();
                }
                Step(4);foreach(var r in readers)r.Read();
                Check(went==12*20&&refused==12*60,"one line a second each: "+went+" went, "+refused+" refused");
                Compare(readers,want);});
            Test("R1166 mock chat: a last word said on the way out still reaches the others, before the note that the player left",()=>{
                Crowd();var match=clients[0];
                As(match,match.StartGame);Step(5);Check(clients.All(c=>c.Started),"setup: started");
                // "수고하셨습니다" and out of the match in the same moment.
                var leaver=clients[4];string error="?";
                As(leaver,()=>{error=leaver.Say(ChatChannel.All,"수고하셨습니다");leaver.Cancel();});
                Check(error=="","refused: "+error);Step(10);
                foreach(var c in clients.Where(c=>c!=leaver&&c.Match!=0))
                {
                    var read=c.Chat.In(ChatChannel.All).Select(e=>e.Notice?"* "+e.Text:e.Sender+"|"+e.Text).ToList();
                    int line=read.IndexOf(leaver.Self+"|수고하셨습니다"),note=read.FindIndex(x=>x.StartsWith("* Player "+leaver.Self+" "));
                    Check(line>=0,c.Self+" never read the last line of the player who left: "+string.Join(" / ",read));
                    Check(note>line,c.Self+" read that the player had left before the line: "+string.Join(" / ",read));
                }
                // The same in the party: a line, then out of it.
                var mate=clients[8];
                As(mate,()=>{error=mate.Say(ChatChannel.Party,"먼저 갈게");mate.LeaveParty();});
                Check(error=="","refused: "+error);Step(10);
                foreach(var c in new[]{clients[6],clients[7]})
                {
                    var read=c.Chat.In(ChatChannel.Party).Select(e=>e.Notice?"* "+e.Text:e.Sender+"|"+e.Text).ToList();
                    int line=read.IndexOf(mate.Self+"|먼저 갈게"),note=read.IndexOf("* Player "+mate.Self+" 님이 파티를 나갔어요");
                    Check(line>=0&&note>line,c.Self+" did not read the party member's last line before the note: "+string.Join(" / ",read));
                }
                // Someone who was never in the room is still not heard.
                byte[] stray=System.Text.Encoding.UTF8.GetBytes(ChatText.Encode(ChatChannel.All,0,"밖에서"));
                FakeSteam.User=99;SteamMatchmaking.SendLobbyChatMsg(new CSteamID(clients[0].Match),stray,stray.Length);Step(3);
                Check(clients.All(c=>!c.Chat.Entries.Any(e=>e.Text=="밖에서")),"a line from outside the room was shown");});
            Test("R1166 mock chat: the first line of someone who has just come in stands after the note, a last line and the leaving carry the chosen name, and a member Steam does not list yet is heard",()=>{
                Setup(3);var a=clients[0];var b=clients[1];var c=clients[2];string error="?";
                a.LocalName="철벽 룩";b.LocalName="번개 폰";c.LocalName="검은 여왕";Step();
                As(b,()=>b.JoinParty(a.Party));
                // The very moment it is in, it says hello.
                for(int t=0;t<20&&b.Party!=a.Party;t++)
                {
                    UnityEngine.Time.realtimeSinceStartup+=.3f;
                    foreach(var x in clients)As(x,()=>{x.Tick();if(x==b&&b.Party==a.Party)error=b.Say(ChatChannel.Party,"안녕하세요");});
                }
                Check(b.Party==a.Party&&error=="","setup: b joined and said hello: "+error);Step(4);
                var read=a.Chat.In(ChatChannel.Party).Select(e=>e.Notice?"* "+e.Text:e.Name+"|"+e.Text).ToList();
                Check(read.Count==2&&read[0].EndsWith("님이 파티에 들어왔어요")&&read[1].EndsWith("|안녕하세요"),"the hello and the note: "+string.Join(" / ",read));
                As(b,()=>{error=b.Say(ChatChannel.Party,"먼저 갈게");b.LeaveParty();});Check(error=="","refused: "+error);Step(4);
                read=a.Chat.In(ChatChannel.Party).Select(e=>e.Notice?"* "+e.Text:e.Name+"|"+e.Text).ToList();
                Check(read.Count==4&&read[2]=="번개 폰|먼저 갈게"&&read[3]=="* 번개 폰 님이 파티를 나갔어요","the last line and the note: "+string.Join(" / ",read));
                // A match: the leaver's name there too.
                As(a,()=>a.FindMatch(true));Step(6);foreach(var x in new[]{b,c})As(x,()=>x.JoinPrivateMatch(a.Match));Step(12);
                Check(clients.All(x=>x.Match==a.Match&&x.Roster.Count==3),"setup: three in the room");
                As(a,a.StartGame);Step(5);Check(clients.All(x=>x.Started),"setup: started");
                FakeSteam.Unseen.Add((b.Self,c.Self));Step(2);
                As(c,()=>error=c.Say(ChatChannel.All,"저 보여요?"));Check(error=="","refused: "+error);Step(2);
                Check(!b.IsHost&&b.Chat.In(ChatChannel.All).Any(e=>e.Text=="저 보여요?"&&e.Sender==c.Self),"a member Steam does not list yet was not heard");
                FakeSteam.Unseen.Clear();Step(2);
                As(b,()=>{error=b.Say(ChatChannel.All,"gg");b.Cancel();});Check(error=="","refused: "+error);Step(6);
                read=a.Chat.In(ChatChannel.All).Select(e=>e.Notice?"* "+e.Text:e.Name+"|"+e.Text).ToList();
                Check(read.Contains("번개 폰|gg")&&read.IndexOf("* 번개 폰 님이 경기를 나갔어요")>read.IndexOf("번개 폰|gg"),"the leaver's name in the match: "+string.Join(" / ",read));});
            Test("R1166 mock chat: the talk goes on while the host leaves and another PC takes the match over",()=>{
                Crowd();As(clients[0],clients[0].StartGame);Step(5);Check(clients.All(c=>c.Started),"setup: started");
                var host=clients.First(c=>c.IsHost);var stay=clients.Where(c=>c!=host).ToList();
                var said=TableLines().Where((x,i)=>i%211==0).ToList();
                var readers=Readers().Where(r=>r.Who!=host).ToList();var want=readers.ToDictionary(r=>r,r=>new List<string>());
                for(int round=0;round<12;round++)
                {
                    if(round==4)As(host,host.Cancel);
                    for(int k=0;k<stay.Count;k++)
                    {
                        var who=stay[k];var channel=(ChatChannel)((round+k)%3);string typed=said[(round*stay.Count+k)%said.Count],error="?";
                        As(who,()=>error=who.Say(channel,typed));Check(error=="","refused while the host changes: "+error);
                        foreach(var r in readers)if(r.Channel==channel&&Hears(r.Who,who,channel))want[r].Add(who.Self+"|"+ChatText.Clean(typed));
                    }
                    Step(4);foreach(var r in readers)r.Read();
                }
                Check(stay.Count(c=>c.IsHost)==1&&stay.All(c=>c.Started),"setup: another PC hosts");
                Compare(readers,want);});
            Test("R1166 mock chat: a player who has just changed sides is read by the new side and no longer by the old one",()=>{
                Room(new[]{900,800,700,600});var mover=clients[3];
                int from=mover.Roster[mover.Self].Team;string error="?";
                As(mover,()=>mover.TakeSeat(1-from));
                for(int t=0;t<20&&mover.Roster[mover.Self].Team==from;t++)Step(1);
                Check(mover.Roster[mover.Self].Team==1-from,"setup: the player changed sides");
                // The moment its own PC knows, the line it had ready goes.
                As(mover,()=>error=mover.Say(ChatChannel.Team,"옮겼어요"));Check(error=="","refused: "+error);Step(4);
                foreach(var c in clients)
                    Check(c.Chat.In(ChatChannel.Team).Any(e=>e.Text=="옮겼어요")==(c.Roster[c.Self].Team==1-from),c.Self+" (team "+c.Roster[c.Self].Team+") and the line of the player who came to team "+(1-from));});
            VoiceTests();   // R1168: VoiceFlowTests.cs
            MatchFixTests();   // R1197: MatchFixTests.cs
            RoomListTests();   // R1223: RoomListTests.cs
            MatchReachTests();   // R1230: MatchReachTests.cs
            Test("Chosen names travel with the party and the match room, Steam names otherwise",()=>{
                Setup(2);JoinParty(1,0);var a=clients[0];var b=clients[1];
                Check(b.Name(a.Self)=="Player "+a.Self,"no chosen name yet: the Steam name");
                a.LocalName="철벽 룩";b.LocalName="관리자";Step();
                Check(a.Name(a.Self)=="철벽 룩"&&b.Name(a.Self)=="철벽 룩","the chosen name did not reach the party");
                Check(b.LocalName==""&&a.Name(b.Self)=="Player "+b.Self,"an invalid name was taken");
                As(a,()=>a.FindMatch(true));Step(20);Check(a.Match!=0&&b.Match==a.Match,"setup: room");
                Check(FakeSteam.Lobbies[a.Match].MemberData.TryGetValue((a.Self,"nick"),out var nick)&&nick=="철벽 룩","not published in the match room");
                a.LocalName="번개 폰";Step();
                Check(b.Name(a.Self)=="번개 폰","a changed name did not follow");
                a.LocalName="";Step();
                Check(b.Name(a.Self)=="Player "+a.Self,"clearing the name kept the old one");});
            // R533 (user 11-10, the matching rules list). Rules 1 ~ 2 were already how matchmaking worked (R148, R59, R60);
            // these pin them as the user wrote them, in a release build's public matchmaking.
            Test("Matching rules 1 ~ 2: three a side start a six-seat room by the manager's word; a seventh gets its own room; a leaver's seat is kept for the leaver alone",()=>PublicRoomRule(3));
            Test("Matching rule 1-4: four a side make an eight-seat room",()=>PublicRoomRule(4));
            Test("Matching rule 1-4: five a side make a ten-seat room",()=>PublicRoomRule(5));
            Test("Matching rule 1-4: twelve start by themselves, and the room has twelve seats",()=>PublicRoomRule(6));
            Test("The room's manager (rule 4): its maker; handed on by choice; passed on when the manager leaves the waiting room or the match",()=>{
                Room(new[]{900,800,700});var a=clients[0];var b=clients[1];var c=clients[2];
                Check(clients.All(x=>x.Manager==a.Self&&x.Host==a.Self)&&a.IsManager&&!b.IsManager,"setup: the maker manages and hosts");
                Check(a.CanGiveManager(b.Self)&&!b.CanGiveManager(a.Self)&&!a.CanGiveManager(a.Self)&&!a.CanGiveManager(99),"who may hand the role on, and to whom");
                As(b,()=>b.GiveManager(b.Self));As(b,()=>b.GiveManager(c.Self));Step(3);
                Check(clients.All(x=>x.Manager==a.Self),"a player who does not manage handed the role on");
                As(a,()=>a.GiveManager(b.Self));Step(3);
                Check(clients.All(x=>x.Manager==b.Self&&x.Host==a.Self)&&b.IsManager&&!a.IsManager,"the role was not handed on");
                Check(b.Note.Contains("방장")&&c.Note.Contains("방장"),"no word of the new manager: "+b.Note+" / "+c.Note);
                Check(b.CanStartGame&&!a.CanStartGame,"the start did not go with the role");
                As(a,a.StartGame);Step(3);Check(clients.All(x=>!x.Started),"the old manager still starts the room");
                // The manager (not the host) leaves the waiting room: the host names the player seated longest.
                ulong room=a.Match;As(b,b.Cancel);clients.Remove(b);Step(5);
                Check(clients.All(x=>x.Match==room&&x.Manager==a.Self&&x.Roster.Count==2),"the manager's leaving left the room without one: "+a.Manager);
                As(b,b.Dispose);
                As(a,()=>a.GiveManager(c.Self));Step(3);Check(c.IsManager&&c.CanStartGame,"setup: the other player manages");
                As(c,c.StartGame);Step(10);
                Check(clients.All(x=>x.Started&&x.Manager==c.Self&&x.Host==a.Self),"the manager's start, asked of the host");
                // In the match the role stays, can be handed on, and a manager who leaves passes it on.
                As(c,()=>c.GiveManager(a.Self));Step(3);Check(clients.All(x=>x.Manager==a.Self),"handing the role on in the match");
                As(a,a.Cancel);clients.Remove(a);Step(10);
                Check(c.Started&&c.IsHost&&c.IsManager,"a manager who hosts left: the one left should host and manage");
                As(a,a.Dispose);});
            Test("A manager on another PC sees the players still being seated, and its start waits for them (R525 through the manager)",()=>{
                Room(new[]{500,900});var m=clients[0];var h=clients[1];
                Check(m.IsManager&&h.IsHost&&!h.IsManager&&m.CanStartGame,"setup: the maker manages, the better PC hosts");
                FakeSteam.Lobbies[m.Match].Members.Add(99);Step(2);
                Check(h.SeatingJoiners==1&&m.SeatingJoiners==1&&!m.CanStartGame,"the manager does not see the unseated player: "+m.SeatingJoiners);
                Step(30);Check(m.SeatingJoiners==0&&m.CanStartGame,"one who never asks must not hold it for ever");
                As(m,m.StartGame);Step(10);Check(clients.All(c=>c.Started),"the start after the wait");});
            Test("The manager puts a player out of the waiting room: through the host, a party as one, never back into that room; not the host's right, not after the start",()=>{
                Setup(5);var a=clients[0];var h=clients[1];var solo=clients[2];var lead=clients[3];var mate=clients[4];
                a.LocalFitness=500;h.LocalFitness=900;solo.LocalFitness=600;lead.LocalFitness=400;mate.LocalFitness=300;
                JoinParty(4,3);
                As(a,()=>a.FindMatch());Step(20);ulong room=a.Match;
                foreach(var c in new[]{h,solo,lead}){var x=c;As(x,()=>x.FindMatch());Step(20);}
                Check(clients.All(c=>c.Match==room&&c.Roster.Count==5&&c.Host==h.Self&&c.Manager==a.Self),"setup: five in the room, the best PC hosting, its maker managing");
                Check(clients.All(c=>c.TeamCount(0)+c.TeamCount(1)==5),"every PC should count the room's seats alike: "+solo.TeamCount(0)+" + "+solo.TeamCount(1));
                Check(a.CanKick(solo.Self)&&a.CanKick(mate.Self)&&a.CanKick(h.Self)&&!a.CanKick(a.Self)&&!h.CanKick(solo.Self)&&!solo.CanKick(a.Self)&&!lead.CanKick(mate.Self),"who may put whom out");
                As(h,()=>h.Kick(solo.Self));As(solo,()=>solo.Kick(a.Self));Step(3);
                Check(clients.All(c=>c.Match==room&&c.Roster.Count==5),"a player who does not manage put someone out");
                // One of a party of two: the party goes as one, and both are told why.
                As(a,()=>a.Kick(mate.Self));Step(6);
                Check(lead.Match==0&&mate.Match==0&&!lead.Searching&&lead.Error==SteamSession.KickedMessage&&mate.Error==SteamSession.KickedMessage,"the party was not put out: "+lead.Error+" / "+mate.Error);
                Check(new[]{a,h,solo}.All(c=>c.Match==room&&c.Roster.Count==3),"the room after it");
                // Back by matchmaking: this room is skipped, they get a room of their own.
                As(lead,()=>lead.FindMatch());Step(40);
                Check(lead.Match!=0&&lead.Match!=room&&mate.Match==lead.Match&&a.Roster.Count==3,"the party came back into the room it was put out of");
                As(lead,lead.Cancel);Step(5);
                // The room's number does not get them in either.
                As(lead,()=>lead.JoinPrivateMatch(room));Step(20);
                Check(lead.Match==0&&mate.Match==0&&a.Roster.Count==3,"the room's number let them back in");
                // The host itself can be put out: it hands the room on to the next best PC.
                As(a,()=>a.Kick(h.Self));Step(20);
                Check(h.Match==0&&h.Error==SteamSession.KickedMessage,"the host was not put out: "+h.Error);
                Check(new[]{a,solo}.All(c=>c.Match==room&&c.Roster.Count==2&&c.Host==solo.Self&&c.Manager==a.Self),"the room did not go on under the next best PC");
                // Not once the match has started.
                As(a,()=>a.AddRoomBot());As(a,()=>a.AddRoomBot());Step(6);
                Check(a.Roster.Count==4&&a.CanStartGame,"setup: two a side with bots: "+a.Roster.Count);
                As(a,a.StartGame);Step(10);Check(a.Started&&solo.Started,"setup: started");
                Check(!a.CanKick(solo.Self),"a player can be put out of a running match");
                As(a,()=>a.Kick(solo.Self));Step(4);Check(solo.Started&&a.Roster.ContainsKey(solo.Self),"a player was put out of a running match");});
            Test("A manager that crashes: the host names the next one, in the waiting room and in the match",()=>{
                Room(new[]{500,900,700});var a=clients[0];var h=clients[1];var c=clients[2];
                Check(clients.All(x=>x.Manager==a.Self&&x.Host==h.Self),"setup: the maker manages, the best PC hosts");
                FakeSteam.Crash(a.Self);clients.Remove(a);Step(10);
                Check(clients.All(x=>x.Match!=0&&x.Manager!=0&&x.Manager!=a.Self&&x.Manager==h.Manager)&&clients.Count(x=>x.IsManager)==1,"no manager after the manager crashed: "+h.Manager);
                var m=clients.First(x=>x.IsManager);As(m,m.StartGame);Step(10);
                Check(clients.All(x=>x.Started),"the new manager cannot start the room");
                var left=clients.First(x=>x!=m);FakeSteam.Crash(m.Self);clients.Remove(m);Step(20);
                Check(left.Started&&left.IsManager&&left.IsHost,"the last player should manage and host: manager "+left.Manager+" host "+left.Host);});
            Test("Deserters (rule 3): leaving a public match under way is counted; the third stops matchmaking 10 minutes, then 30, then an hour; a day clears it",()=>{
                Setup(2);var a=clients[0];var b=clients[1];var store=new Dictionary<ulong,string>();
                Penalised(a,store);Penalised(b,store);
                // Leaving a room that has not started costs nothing.
                As(a,()=>a.FindMatch());Step(20);As(a,a.LeaveByChoice);Step(5);
                Check(a.Match==0&&a.Desertions==0&&a.Error=="","cancelling a waiting room was counted: "+a.Error);
                // The first and the second: written down, nothing stopped.
                Duel(a,b);
                Check(a.WouldDesert&&a.LeaveWarning.Contains("1회"),"the menu's warning: "+a.LeaveWarning);
                As(a,a.LeaveByChoice);Step(5);
                Check(a.Match==0&&a.Desertions==1&&a.PenaltySeconds==0&&a.Error.Contains("탈주 1회")&&store[a.Self]!="","the first desertion: "+a.Error);
                // The one left alone leaves: there is nobody to desert.
                Check(b.Started&&!b.WouldDesert&&b.LeaveWarning=="","alone in the match");
                As(b,b.LeaveByChoice);Step(5);Check(b.Desertions==0&&b.Error=="","leaving an empty match was counted");
                Duel(a,b);As(a,a.LeaveByChoice);Step(5);As(b,b.Cancel);Step(5);
                Check(a.Desertions==2&&a.PenaltySeconds==0&&a.PenaltyNotice=="","the second desertion");
                // The third: ten minutes.
                Duel(a,b);Check(a.LeaveWarning.Contains("10분"),"the warning before the third: "+a.LeaveWarning);
                As(a,a.LeaveByChoice);Step(5);As(b,b.Cancel);Step(5);
                Check(a.Desertions==3&&a.PenaltySeconds>590&&a.PenaltySeconds<=600&&a.Error.Contains("10분"),"the third desertion: "+a.PenaltySeconds+" "+a.Error);
                As(a,()=>a.FindMatch());Step(5);
                Check(!a.Searching&&a.Match==0&&a.Error.Contains("정지")&&a.PenaltyNotice.Contains("정지"),"matchmaking was not stopped: "+a.Error);
                // A private room is not matchmaking.
                As(a,()=>a.FindMatch(true));Step(5);Check(a.Match!=0&&a.PrivateRoom,"a private room was stopped too");As(a,a.Cancel);Step(5);
                // A public room's number is no way round it.
                As(b,()=>b.FindMatch());Step(20);ulong room=b.Match;As(a,()=>a.JoinPrivateMatch(room));Step(20);
                Check(room!=0&&a.Match==0&&a.Error.Contains("정지")&&b.Roster.Count==1,"a room's number got round the stop: "+a.Error);
                As(b,b.Cancel);Step(5);
                UnityEngine.Time.realtimeSinceStartup+=600;Step(2);
                Check(a.PenaltySeconds==0&&a.PenaltyNotice=="","the stop did not end");
                // The fourth: thirty minutes. The fifth and the sixth: an hour.
                foreach(int minutes in new[]{30,60,60})
                {
                    Duel(a,b);As(a,a.LeaveByChoice);Step(5);As(b,b.Cancel);Step(5);
                    Check(Math.Abs(a.PenaltySeconds-minutes*60)<15,"expected "+minutes+" minutes, got "+a.PenaltySeconds);
                    UnityEngine.Time.realtimeSinceStartup+=minutes*60;Step(2);
                }
                Check(a.Desertions==6&&a.PenaltySeconds==0,"six in the day: "+a.Desertions);
                // A day on, nothing counts any more.
                UnityEngine.Time.realtimeSinceStartup+=(float)LeavePenalty.Window;Step(2);
                Check(a.Desertions==0&&a.PenaltySeconds==0,"a day did not clear it");
                Duel(a,b);As(a,a.LeaveByChoice);Step(5);As(b,b.Cancel);Step(5);
                Check(a.Desertions==1&&a.PenaltySeconds==0,"after a day the count starts over: "+a.Desertions);
                // Development builds: the count can be wiped (to test the rule itself).
                As(a,a.ClearLeavePenalty);Check(a.Desertions==0&&store[a.Self]=="","the wipe");});
            Test("A party does not search while one of its members' matchmaking is stopped; a private room still takes it",()=>{
                Setup(2);var lead=clients[0];var mate=clients[1];var store=new Dictionary<ulong,string>();
                double now=SteamUtils.GetServerRealTime();
                store[mate.Self]=LeavePenalty.Encode(new double[]{now-30,now-20,now-10});Penalised(mate,store);
                Check(mate.Desertions==3&&mate.PenaltySeconds>580,"setup: a member with a stop running: "+mate.PenaltySeconds);
                JoinParty(1,0);Step(4);
                As(lead,()=>lead.FindMatch());Step(5);
                Check(!lead.Searching&&lead.Match==0&&lead.Error.Contains("파티원")&&lead.Error.Contains("정지")&&lead.PenaltyNotice.Contains("파티원"),"the party searched with a stopped member: "+lead.Error);
                As(lead,()=>lead.FindMatch(true));Step(10);Check(lead.Match!=0&&mate.Match==lead.Match,"a private room should still take the party");
                As(lead,lead.Cancel);Step(5);
                UnityEngine.Time.realtimeSinceStartup+=600;Step(4);
                Check(lead.PenaltyNotice=="","the party's stop did not end with its member's");
                As(lead,()=>lead.FindMatch());Step(5);Check(lead.Searching||lead.Match!=0,"the party still cannot search after the stop: "+lead.Error);});
            Test("What is not a desertion: a match that is over, a private room, an error, a plain leave, the Editor; closing the game in a match is one",()=>{
                Setup(2);var a=clients[0];var b=clients[1];var store=new Dictionary<ulong,string>();Penalised(a,store);Penalised(b,store);
                Duel(a,b);As(a,a.EndMatch);Step(3);Check(a.MatchEnded&&b.MatchEnded&&!b.WouldDesert,"setup: a decided match");
                As(b,b.LeaveByChoice);Step(5);As(a,a.LeaveByChoice);Step(5);Check(a.Desertions==0&&b.Desertions==0,"leaving a decided match was counted");
                As(a,()=>a.FindMatch(true));Step();As(b,()=>b.JoinPrivateMatch(a.Match));Step(20);As(a,a.StartGame);Step(5);
                Check(a.Started&&b.Started&&!b.WouldDesert,"setup: a private match");
                As(b,b.LeaveByChoice);Step(5);As(a,a.Cancel);Step(5);Check(b.Desertions==0,"a private room was counted");
                Duel(a,b);As(b,()=>b.Abort("연결이 끊어졌습니다."));Step(5);As(a,a.Cancel);Step(5);
                Check(a.Desertions==0&&b.Desertions==0,"an error or a plain leave was counted");
                // A player who saw the result may go before the room's own mark arrives (only its owner writes it).
                Duel(a,b);Check(b.WouldDesert,"setup: a match under way");
                As(b,b.SawResult);Check(!b.MatchEnded&&!b.WouldDesert&&b.LeaveWarning=="","a player who saw the result still deserts");
                As(b,b.LeaveByChoice);Step(5);As(a,a.Cancel);Step(5);Check(b.Desertions==0,"leaving after the result was counted");
                b.LeavePenaltyOn=false;Duel(a,b);Check(!b.WouldDesert&&b.LeaveWarning=="","the Editor counts");
                As(b,b.LeaveByChoice);Step(5);As(a,a.Cancel);Step(5);
                b.LeavePenaltyOn=true;Check(b.Desertions==0,"the Editor wrote a desertion down");
                Duel(a,b);As(b,b.Dispose);clients.Remove(b);Step(5);
                Check(store.TryGetValue(b.Self,out var kept)&&LeavePenalty.Decode(kept).Count==1,"closing the game in a match was not counted");});
            // R536 (user 11-10, rule 4 as written, "바로 넘기기"): in a running match too the best PC hosts whenever the
            // players in it change.
            Test("Rule 4 in a running match: a stronger PC that comes back into it takes the host role once its scene has been up a moment, the manager stays; a PC of the same class does not",()=>{
                foreach(int late in new[]{1300,950})
                {
                    Setup(3);var a=clients[0];var b=clients[1];var n=clients[2];
                    a.LocalFitness=900;b.LocalFitness=700;n.LocalFitness=late;
                    As(a,()=>a.FindMatch(true));Step();As(b,()=>b.JoinPrivateMatch(a.Match));As(n,()=>n.JoinPrivateMatch(a.Match));Step(30);
                    Check(a.Roster.Count==3&&a.IsManager&&n.IsHost,"setup: a room of three, its maker manages, the best PC hosts");
                    As(a,a.StartGame);Step(8);foreach(var x in clients){var y=x;As(y,()=>y.ReportLoading(100));}
                    Step(60);
                    Check(a.Started&&a.StartAt>0&&clients.All(x=>x.Host==n.Self&&x.Epoch==1),"setup: the match under way under the best PC");
                    // The host leaves: the next best carries the match on.
                    As(n,n.Cancel);Step(20);
                    Check(a.IsHost&&b.Host==a.Self&&a.Epoch==2&&a.Roster.Count==2,"setup: the next best PC hosts: "+a.Host);
                    // It comes back (R538: to its own seat). Its scene still loading: however long, it is not weighed.
                    As(n,n.Rejoin);for(int t=0;t<40&&!n.Started;t++)Step(1);
                    Check(n.Started&&a.Roster.ContainsKey(n.Self)&&a.IsHost,"setup: the player is back in its seat: "+n.Error);
                    var all=new[]{a,b,n};
                    As(n,()=>n.ReportLoading(40));Step(60);
                    Check(all.All(x=>x.Host==a.Self&&x.Epoch==2),"a PC still loading was given the match");
                    As(n,()=>n.ReportLoading(100));Step(6);
                    Check(all.All(x=>x.Host==a.Self),"the role moved before the returning PC's scene had been up a moment");
                    Step(30);
                    bool moved=n.IsHost&&a.Host==n.Self&&b.Host==n.Self;
                    Check(moved==(late==1300),$"a {late} PC back into a 900 host's match: moved={moved}");
                    if(moved)Check(Owner(n)==n.Self&&RoomData(n,"host")==n.Self.ToString()&&RoomData(n,"epoch")=="3"&&all.All(x=>x.Started&&x.Epoch==3),"the room did not follow the new host");
                    Check(all.All(x=>x.Manager==a.Self)&&a.IsManager,"the manager moved with the host");
                    // And it rests there.
                    Step(80);Check(all.All(x=>x.Started&&x.Host==(moved?n.Self:a.Self)&&x.Epoch==(moved?3:2)),"the role moved again");
                    foreach(var x in clients.ToArray())As(x,x.Dispose);
                }});
            Test("A running match weighs a machine score that reaches it late, but not before the shared start has passed; a leaver moves nothing",()=>{
                // B's probe is still running at the start (past the start's wait), so the weaker maker keeps the host.
                Room(new[]{900,0,500});var a=clients[0];var b=clients[1];var c=clients[2];
                As(a,a.StartGame);Step(20);Check(a.IsHost&&a.Started&&b.Started&&a.StartAt==0,"setup: started under its maker, still loading");
                b.LocalFitness=1400;As(a,()=>a.ReportLoading(100));As(b,()=>b.ReportLoading(100));As(c,()=>c.ReportLoading(40));
                // C is slow to load: the start waits for it, and so does the role (the loading screens wait on this host).
                Step(40);
                Check(a.StartAt==0&&clients.All(x=>x.Host==a.Self&&x.Epoch==1),"the role moved before the shared start was set");
                As(c,()=>c.ReportLoading(100));Step(4);
                double go=a.StartAt;Check(go>0&&a.IsHost,"setup: the shared start is set, by the same host");
                for(int t=0;t<80&&!b.IsHost;t++)Step(1);
                Check(b.IsHost&&a.Host==b.Self&&c.Host==b.Self&&clients.All(x=>x.Started&&x.Epoch==2)&&b.StartAt==go,"the stronger PC did not take the running match: host "+a.Host);
                Check(SteamUtils.GetServerRealTime()>=go+SteamSession.LiveElectSettle-1,"the role moved at the start line, not a moment into the match");
                Check(clients.All(x=>x.Manager==a.Self),"the manager moved with the host");
                // A player gone is a change as well: weighed, and the best PC already hosts.
                As(c,c.Cancel);Step(40);
                Check(b.IsHost&&a.Host==b.Self&&a.Epoch==2&&b.Roster.Count==2,"a leaver moved the host");});
            // ---- R644 (user 11-14, the team's test of the R640 build) ----
            // "물리담당PC가 (방장아님) 나갔을 경우 방이 터져서 각각의 참가자들이 새로운 방으로 전이됨": a leaving host was
            // weighed against itself as an unknown machine (300 points); in a room of laptops that all measured less,
            // nobody was "better" and the room was closed instead of handed on.
            Test("R644: a waiting-room host that leaves hands the room on although every machine measures below an unknown one's 300; the manager stays",()=>{
                PublicRoom(new[]{250,280,200,260});var maker=clients[0];var host=clients[1];var heir=clients[3];ulong room=maker.Match;
                Check(clients.All(c=>c.Host==host.Self&&c.Manager==maker.Self)&&Owner(host)==host.Self,"setup: the best PC hosts, the maker manages");
                As(host,host.Cancel);clients.Remove(host);Step(20);
                Check(clients.All(c=>c.Match==room&&c.Error==""&&c.Searching),"the room ended with its host: "+maker.Error);
                Check(clients.All(c=>c.Host==heir.Self&&c.Manager==maker.Self&&c.Roster.Count==3)&&Owner(heir)==heir.Self&&RoomData(heir,"host")==heir.Self.ToString(),
                      "the best PC left did not take the room, or the manager moved: host "+maker.Host+" manager "+maker.Manager);
                Check(maker.CanStartGame==false&&maker.TeamCount(0)+maker.TeamCount(1)==3,"three in the room: "+maker.TeamCount(0)+" v "+maker.TeamCount(1));});
            // "물리 담당 PC 이전 안됨 버그 (깜빡이면서 물리 담당이 완전히 이전되지 않음)" · "양도, 강퇴 버튼이 깜빡이면서": Steam
            // sends room data a moment after it is written and a change of owner at once (FakeSteam.DataDelay). The
            // record of a handover written in the same breath as SetLobbyOwner was lost: the room stood under its new
            // owner with the old host on record, went back, and was handed over again every few seconds; in the end
            // the old host threw itself out and everyone was sent off to find another room.
            Test("R644: with room data that lags a change of owner, a waiting-room handover happens once and stays; leaving, a manager handed on and the start all hold",()=>{
                var changes=new Dictionary<ulong,int>();
                PublicRoom(new[]{500,560,480,520},()=>{FakeSteam.DataDelay=.5f;foreach(var c in clients){var x=c;changes[x.Self]=0;x.HostChanged+=(a,b)=>changes[x.Self]++;}});
                var maker=clients[0];var best=clients[1];ulong room=maker.Match;
                Check(clients.All(c=>c.Host==best.Self&&c.Manager==maker.Self&&c.WaitingEpoch==2)&&Owner(best)==best.Self&&RoomData(maker,"host")==best.Self.ToString(),
                      "setup: the room went to the best PC once: host "+maker.Host+" number "+maker.WaitingEpoch);
                // A minute in the room: nothing moves, and the manager's buttons stand still.
                int before=changes.Values.Sum();bool steady=true;
                for(int t=0;t<200;t++){Step(1);steady&=clients.Skip(1).All(c=>maker.CanKick(c.Self)&&maker.CanGiveManager(c.Self))&&!maker.CanKick(maker.Self);}
                Check(steady&&changes.Values.Sum()==before&&changes[maker.Self]==1&&clients.All(c=>c.Host==best.Self&&c.Match==room&&c.Error==""),
                      "the host role or the manager's buttons flickered: "+string.Join(" ",changes.Select(k=>k.Key+":"+k.Value)));
                // The host leaves: its record of the handover never reaches Steam (it has left by then), so the next in line steps in by itself.
                As(best,best.Cancel);clients.Remove(best);Step(20);
                var heir=clients[2];   // 520 of 500 / 480 / 520
                Check(clients.All(c=>c.Match==room&&c.Error==""&&c.Host==heir.Self&&c.Manager==maker.Self&&c.Roster.Count==3)&&Owner(heir)==heir.Self,
                      "the room did not go on under the best PC left: host "+maker.Host+" "+maker.Error);
                // The manager hands the role to another player, who then leaves: the next one in the seats' order manages.
                var third=clients[1];As(maker,()=>maker.GiveManager(third.Self));Step(10);
                Check(clients.All(c=>c.Manager==third.Self),"setup: the manager's role handed on");
                CallOff(third);clients.Remove(third);Step(20);
                Check(clients.All(c=>c.Match==room&&c.Manager==maker.Self&&c.Roster.Count==2&&c.Error=="")&&maker.CanStartGame,"the manager's role did not pass on when the manager left: "+maker.Manager);
                As(maker,maker.StartGame);Step(20);
                Check(clients.All(c=>c.Started&&c.Match==room&&c.Error==""&&c.Host==heir.Self)&&Owner(heir)==heir.Self&&RoomData(heir,"phase")=="playing","the start: "+maker.Error+" / "+heir.Error);});
            Test("R644: the start and a running match's handovers hold as well when room data lags a change of owner",()=>{
                // The stronger PC's score arrives while the start waits for it, so the start itself moves the host.
                Room(new[]{1000,0,600},()=>FakeSteam.DataDelay=.5f);var maker=clients[0];var strong=clients[1];var third=clients[2];
                As(maker,maker.StartGame);Step(2);strong.LocalFitness=1400;Step(20);
                Check(clients.All(c=>c.Started&&c.Host==strong.Self&&c.Epoch==1&&c.Error=="")&&Owner(strong)==strong.Self&&RoomData(third,"host")==strong.Self.ToString()&&RoomData(third,"phase")=="playing",
                      "the start that moves the host: host "+third.Host+" owner "+Owner(third));
                foreach(var c in clients){var x=c;As(x,()=>x.ReportLoading(100));}
                Step(20);Check(strong.StartAt>0&&clients.All(c=>c.StartAt==strong.StartAt),"the shared start under the new host");
                // The host leaves the running match: the record it writes on its way out is lost, the successor steps in.
                As(strong,strong.Cancel);clients.Remove(strong);Step(20);
                Check(clients.All(c=>c.Started&&c.Host==maker.Self&&c.Error=="")&&Owner(maker)==maker.Self&&RoomData(third,"host")==maker.Self.ToString(),"the running match after its host left: host "+third.Host);});
            // "물리 담당이 강제 종료 됐을 때 혹은 나갔을 때 남은 사람에게 pc 성능이 가장 좋은 사람에게 바로! 전이 … 기존 대기실에서
            // 진행": a host whose game dies. Steam takes a crashed game out of the room at once.
            Test("R644: a waiting-room host that crashes is followed by the best PC left, in the same room; its manager's role passes on and the room starts",()=>{
                PublicRoom(new[]{900,700,500,600,650});var dead=clients[0];var heir=clients[1];ulong room=dead.Match;
                Check(clients.All(c=>c.Host==dead.Self&&c.Manager==dead.Self),"setup: the maker hosts and manages");
                FakeSteam.Crash(dead.Self);clients.Remove(dead);Step(4);
                Check(clients.All(c=>c.Host==heir.Self&&c.Match==room),"the next in line did not step in at once: host "+heir.Host);
                Step(16);
                // The manager's role goes to the player seated first among those left (the seats' order), on every screen.
                var boss=clients.FirstOrDefault(c=>c.IsManager);
                Check(boss!=null&&clients.All(c=>c.Match==room&&c.Error==""&&c.Host==heir.Self&&c.Roster.Count==4&&c.Manager==boss.Self)&&Owner(heir)==heir.Self,
                      "the room after its host and manager crashed: manager "+heir.Manager+" "+heir.Error);
                Check(boss.CanStartGame&&clients.Count(c=>c.CanStartGame)==1,"the new manager cannot start two against two");
                As(boss,boss.StartGame);Step(10);Check(clients.All(c=>c.Started&&c.Host==heir.Self),"the start after the crash");});
            // "컴퓨터 강제 종료 됐을 때 해당 플레이어가 안나가졌음 … 물리담당 이였는데 컴퓨터 과열로 꺼졌는데 그 나간 플레이어가 아직
            // 매칭 대기실에 있었음 꽤 긴 시간 동안": a PC that loses power stays in Steam's room - and its owner - for a long
            // while. The others stop hearing it on the lobby's stream; after 3 seconds the next PC hosts, and the dead
            // one is off every screen. The room itself can only be written again once Steam lets go of it.
            Test("R644: a waiting-room host that loses power is replaced after 3 seconds of silence and taken off the roster; once Steam drops it the room is written again and starts",()=>{
                PublicRoom(new[]{900,700,500,600,650});var dead=clients[0];var heir=clients[1];ulong room=dead.Match;
                PowerOff(dead);
                foreach(var c in clients){var x=c;As(x,()=>x.ReportHostSilence(SteamSession.WaitingQuietAfter+.1f));}
                Step(4);Check(clients.All(c=>c.Host==dead.Self&&c.Roster.Count==5),"the host was replaced before it had been silent for 3 seconds");
                foreach(var c in clients){var x=c;As(x,()=>x.ReportHostSilence(SteamSession.WaitingSilence+.1f));}
                Step(2);Check(clients.All(c=>c.Host==heir.Self&&c.Match==room)&&heir.IsHost,"the next in line did not take the silent host's role: host "+heir.Host);
                Step(24);
                Check(Owner(heir)==dead.Self&&clients.All(c=>c.RoomHeld&&c.Roster.Count==4&&!c.Roster.ContainsKey(dead.Self)&&c.Error==""&&c.Match==room),
                      "the dead PC is still on someone's roster, or the room is not held: "+string.Join(" ",clients.Select(c=>c.Roster.Count+(c.RoomHeld?"h":"-"))));
                Check(clients.All(c=>!c.CanStartGame)&&heir.Status==SteamSession.RoomHeldMessage,"a room that cannot be written offered its start: "+heir.Status);
                // Steam lets go of the dead PC at last.
                FakeSteam.Crash(dead.Self);Step(12);
                var boss=clients.FirstOrDefault(c=>c.IsManager);
                Check(boss!=null&&Owner(heir)==heir.Self&&RoomData(heir,"host")==heir.Self.ToString()&&clients.All(c=>!c.RoomHeld&&c.Host==heir.Self&&c.Roster.Count==4&&c.Manager==boss.Self&&c.Error==""),
                      "the room after Steam dropped the dead PC: manager "+heir.Manager+" owner "+Owner(heir));
                Check(boss.CanStartGame,"the new manager cannot start");
                As(boss,boss.StartGame);Step(10);Check(clients.All(c=>c.Started&&c.Host==heir.Self),"the start after the power cut");});
            Test("R644: one PC that alone stops hearing the waiting room's host moves nothing; a host taken for dead that is not steps down, hands the room over and keeps its seat",()=>{
                PublicRoom(new[]{900,700,500,600});var host=clients[0];var heir=clients[1];ulong room=host.Match;
                // The next in line alone hears nothing (its own link dropped): the others still hear the host.
                for(int t=0;t<20;t++){As(heir,()=>heir.ReportHostSilence(6));Step(1);}
                Check(clients.All(c=>c.Host==host.Self&&c.WaitingEpoch==1),"one PC's own outage moved the waiting room's host");
                // Everyone stops hearing it (its game hangs for a while), and then it runs again.
                foreach(var c in clients.Skip(1)){var x=c;As(x,()=>x.ReportHostSilence(6));}
                Step(12);
                Check(clients.All(c=>c.Host==heir.Self&&c.Match==room&&c.Error==""&&c.WaitingEpoch==2)&&Owner(heir)==heir.Self&&!host.IsHost,"the silent host was not replaced everywhere: "+host.Host);
                Check(clients.All(c=>!c.RoomHeld&&c.Roster.Count==4&&c.Roster.ContainsKey(host.Self)&&c.Manager==host.Self)&&host.CanStartGame,"a live host lost its seat or its manager's role with the host role");});
            // A seated player (not the host) whose PC dies: the host stops hearing it and gives up its seat after 3
            // seconds, though Steam still lists it. Its party stays ("그 사람만 나가고, 나머지 파티원과 방은 그대로").
            Test("R644: a seated player whose PC loses power gives up its seat after 3 seconds of silence; its party mates and the room stay, and the manager's role passes on if it was the manager",()=>{
                Setup(4);var maker=clients[0];var solo=clients[1];var leader=clients[2];var dead=clients[3];JoinParty(3,2);
                maker.LocalFitness=900;solo.LocalFitness=500;leader.LocalFitness=600;dead.LocalFitness=550;
                As(maker,()=>maker.FindMatch());Step(20);As(solo,()=>solo.FindMatch());Step(20);As(leader,()=>leader.FindMatch());Step(40);
                ulong room=maker.Match;
                Check(clients.All(c=>c.Match==room&&c.Roster.Count==4&&c.Host==maker.Self)&&maker.Roster[leader.Self].Team==maker.Roster[dead.Self].Team,"setup: four seated, the party on one team");
                As(maker,()=>maker.GiveManager(dead.Self));Step(6);Check(clients.All(c=>c.Manager==dead.Self),"setup: the party's member manages the room");
                PowerOff(dead);
                As(maker,()=>maker.ReportPeerSilence(dead.Self,SteamSession.PeerLostAfter-1));Step(6);
                Check(clients.All(c=>c.Roster.Count==4),"a short silence cost a seat");
                As(maker,()=>maker.ReportPeerSilence(dead.Self,SteamSession.PeerLostAfter+.1f));Step(6);
                Check(clients.All(c=>c.Roster.Count==3&&!c.Roster.ContainsKey(dead.Self)&&c.Match==room&&c.Error==""),"the dead PC kept its seat, or someone left with it: "+leader.Error);
                Check(FakeSteam.Lobbies[room].Members.Contains(dead.Self)&&leader.Searching&&clients.All(c=>c.Manager==maker.Self),"the party's leader was pulled out, or the manager's role stayed with the dead PC: "+maker.Manager);
                // Steam drops the dead PC from the room and from its party: the party's leader stays in the room with one seat less.
                FakeSteam.Crash(dead.Self);Step(20);
                Check(clients.All(c=>c.Match==room&&c.Roster.Count==3&&c.Error=="")&&leader.Searching,"the party left the room when Steam dropped its member: "+leader.Error);});
            Test("R644: a party whose leader's PC dies stays seated in the waiting room",()=>{
                Setup(3);var maker=clients[0];var leader=clients[1];var member=clients[2];JoinParty(2,1);
                maker.LocalFitness=900;leader.LocalFitness=600;member.LocalFitness=500;
                As(maker,()=>maker.FindMatch());Step(20);As(leader,()=>leader.FindMatch());Step(40);ulong room=maker.Match;
                Check(clients.All(c=>c.Match==room&&c.Roster.Count==3),"setup: the party seated");
                FakeSteam.Crash(leader.Self);clients.Remove(leader);Step(30);
                Check(member.Match==room&&member.Error==""&&maker.Roster.Count==2&&member.Roster.ContainsKey(member.Self),"the member left the waiting room with its leader: "+member.Error);
                // Its own leave still works, and takes it back to its party alone.
                As(member,member.Cancel);Step(10);Check(member.Match==0&&maker.Match==room&&maker.Roster.Count==1,"the member could not leave afterwards");});
            Test("R644: a waiting-room handover the new host never answers goes back to the old host; one that only comes late is followed once it answers",()=>{
                Setup(2);var creator=clients[0];var strong=clients[1];creator.LocalFitness=900;strong.LocalFitness=1300;
                As(creator,()=>creator.FindMatch(true));Step();As(strong,()=>strong.JoinPrivateMatch(creator.Match));
                Action<SteamSession> alone=x=>{UnityEngine.Time.realtimeSinceStartup+=.3f;As(x,x.Tick);};
                for(int i=0;i<80&&creator.Host!=strong.Self;i++){alone(creator);if(creator.Host!=strong.Self)As(strong,strong.Tick);}
                ulong room=creator.Match;
                Check(creator.Host==strong.Self&&Owner(creator)==creator.Self&&strong.Host==creator.Self,"setup: handed over on the record, the new host has not looked yet");
                // The new host's game hangs: it never answers, so the room stays the old host's, who takes the role back.
                for(int i=0;i<20;i++)alone(creator);
                Check(creator.Host==strong.Self&&Owner(creator)==creator.Self,"the room moved to a host that never answered");
                for(int i=0;i<30;i++)alone(creator);
                Check(creator.IsHost&&Owner(creator)==creator.Self&&creator.WaitingEpoch==3&&creator.Roster.Count==2&&creator.CanStartGame,"the old host did not take the role back: "+creator.Host+" number "+creator.WaitingEpoch);
                // Not handed to it again at once (it would come back every few seconds while that PC hangs).
                for(int i=0;i<40;i++)alone(creator);
                Check(creator.IsHost&&creator.WaitingEpoch==3,"the room went straight back to the PC that had not answered");
                // It runs again: it follows the record, and the room goes to it once it is weighed again and answers.
                Step((int)(SteamSession.UnansweredFor/.3f)+40);
                Check(clients.All(c=>c.Match==room&&c.Error==""&&c.Host==strong.Self)&&Owner(strong)==strong.Self&&creator.CanStartGame,"the handover did not complete once the new host ran again: host "+creator.Host);});
            Test("R644: a waiting room whose host and the next ones in line all lose power goes to the first live PC after them; a search does not walk back into a room that never seats it",()=>{
                PublicRoom(new[]{900,800,700,600});var dead=clients[0];var alsoDead=clients[1];var third=clients[2];var last=clients[3];ulong room=dead.Match;
                Check(RoomData(dead,"successors").StartsWith(alsoDead.Self+","+third.Self),"setup: the room's order: "+RoomData(dead,"successors"));
                PowerOff(dead);PowerOff(alsoDead);
                foreach(var c in clients){var x=c;As(x,()=>x.ReportHostSilence(SteamSession.WaitingSilence+.1f));}
                Step(4);Check(clients.All(c=>c.Host==dead.Self),"someone out of turn stepped in at once");
                Step((int)(SteamSession.PassOverAfter/.3f)+6);
                Check(third.IsHost&&last.Host==third.Self&&clients.All(c=>c.Match==room&&c.Error==""),"the one after the dead next in line did not take the room: host "+last.Host);
                FakeSteam.Crash(dead.Self);FakeSteam.Crash(alsoDead.Self);Step(20);
                Check(Owner(third)==third.Self&&clients.All(c=>c.Host==third.Self&&c.Roster.Count==2&&c.Match==room&&!c.RoomHeld&&c.Error==""),"the room after Steam dropped both: "+third.Roster.Count);
                // Three dead in a row before the first one alive: it waits its turn (a place at a time) and takes the room.
                PublicRoom(new[]{900,800,700,600,500});room=clients[0].Match;var lastAlive=clients[3];
                foreach(var c in clients.Take(3).ToList())PowerOff(c);
                foreach(var c in clients){var x=c;As(x,()=>x.ReportHostSilence(SteamSession.WaitingSilence+.1f));}
                Step((int)(SteamSession.PassOverAfter/.3f)+6);Check(clients.All(c=>c.Host==1),"the third in line stepped in after one turn");
                Step((int)(SteamSession.PassOverAfter/.3f)+6);
                Check(lastAlive.IsHost&&clients.All(c=>c.Host==lastAlive.Self&&c.Match==room&&c.Error==""),"the first live PC in line did not take the room: host "+clients[1].Host);
                foreach(ulong id in new ulong[]{1,2,3})FakeSteam.Crash(id);Step(20);
                Check(Owner(lastAlive)==lastAlive.Self&&clients.All(c=>c.Roster.Count==2&&c.Match==room&&!c.RoomHeld&&c.Error==""),"the room after Steam dropped the three");
                // A room left to a dead PC alone stays listed while Steam keeps it: a search that got no seat there makes its own room.
                Setup(2);var gone=clients[0];var searcher=clients[1];
                As(gone,()=>gone.FindMatch());Step(20);ulong stale=gone.Match;PowerOff(gone);
                As(searcher,()=>searcher.FindMatch());Step(20);
                Check(searcher.Match==stale&&!searcher.Roster.ContainsKey(searcher.Self),"setup: the search walked into the dead PC's room");
                Step(200);
                Check(searcher.Match!=0&&searcher.Match!=stale&&searcher.IsHost&&searcher.Searching&&searcher.Error=="","the search kept walking into a room that never seats it: "+searcher.Match+" "+searcher.Status);});
            // R693 (the user 2026-11-17: random matching stays on the lobby screen and only counts the time, so no screen
            // shows a room or offers its manager a start): a room matchmaking made starts by itself. R962 (the user
            // 2026-11-30: "몇 대 몇으로 게임을 플레이할건지 ... 설정한 후에 게임 매칭"): it seats the size its players picked and
            // starts the moment it is full - the start a minute-old room with even sides gave itself is gone.
            Test("R962: a room matchmaking made seats the size its players picked and starts by itself the moment it is full; short of that it waits however old",()=>{
                Setup(4);var late=clients[3];var first=clients[0];
                foreach(var c in clients.ToArray()){var x=c;bool ok=false;As(x,()=>ok=x.SetSize(2));Check(ok&&x.PartySize==2,"a solo player could not pick two a side: "+x.PartySize);}
                foreach(var c in clients.Take(3).ToArray()){var x=c;As(x,()=>x.FindMatch());Step(20);}
                Step(260);
                Check(clients.Take(3).All(c=>c.Match==first.Match&&c.Match!=0&&!c.Started&&c.RoomSize==2)&&first.TeamCount(0)+first.TeamCount(1)==3&&first.RoomAge>=60&&RoomData(first,"size")=="2",
                      "three of four must wait, however old the room: "+first.TeamCount(0)+" v "+first.TeamCount(1)+" started "+first.Started+" age "+first.RoomAge+" size "+RoomData(first,"size"));
                Check(first.SeatsFree(0)+first.SeatsFree(1)==1&&clients[1].SeatsFree(0)+clients[1].SeatsFree(1)==1,"the room does not count its seats by its size: "+first.SeatsFree(0)+"+"+first.SeatsFree(1));
                As(late,()=>late.FindMatch());Step(60);
                Check(clients.All(c=>c.Match==first.Match&&c.Started&&c.Error==""&&c.StartTeamSize==2),"the fourth player did not start the room: "+late.Error+" "+late.Match);});
            Test("R962: matchmaking only pairs parties that picked the same size",()=>{
                Setup(4);var a=clients[0];var b=clients[1];var c=clients[2];var d=clients[3];
                As(a,()=>a.SetSize(1));As(b,()=>b.SetSize(1));As(c,()=>c.SetSize(2));As(d,()=>d.SetSize(2));
                As(a,()=>a.FindMatch());Step(20);As(c,()=>c.FindMatch());Step(20);
                Check(a.Match!=0&&c.Match!=0&&a.Match!=c.Match&&a.RoomSize==1&&c.RoomSize==2&&!a.Started&&!c.Started,"one a side and two a side met in one room: "+a.Match+" "+c.Match);
                As(d,()=>d.FindMatch());Step(40);
                Check(d.Match==c.Match&&!c.Started&&c.TeamCount(0)+c.TeamCount(1)==2&&a.Match!=c.Match&&!a.Started,"the two-a-side player did not find the two-a-side room: "+d.Match+" "+d.Error);
                As(b,()=>b.FindMatch());Step(40);
                Check(b.Match==a.Match&&a.Started&&b.Started&&a.StartTeamSize==1&&!c.Started,"one against one did not start when its two were in: "+b.Match+" "+b.Error);});
            Test("R962: only an idle leader picks the size, never one smaller than the party; with release rules three a side is the least; a member reads the leader's pick",()=>{
                Setup(3);var a=clients[0];var b=clients[1];var c=clients[2];
                Check(a.PartySize==TeamReservations.TeamSize&&a.MatchSizes.SequenceEqual(new[]{1,2,3,4,5,6}),"setup: the tests queue for six a side; test rules offer one to six");
                bool one=false;As(a,()=>one=a.SetSize(1));Check(one&&a.PartySize==1,"a solo player with test rules could not pick one a side");
                JoinParty(1,0);
                Check(a.PartySize==2&&b.PartySize==2,"a party of two still reads one a side: "+a.PartySize+" "+b.PartySize);
                bool small=true,member=true,four=false;As(a,()=>small=a.SetSize(1));As(b,()=>member=b.SetSize(3));As(a,()=>four=a.SetSize(4));
                Check(!small&&!member&&four&&a.PartySize==4&&b.PartySize==4,"the leader alone picks, never under the party: "+small+member+four+" "+b.PartySize);
                As(a,()=>a.FindMatch());Step(20);bool busy=true;As(a,()=>busy=a.SetSize(5));
                Check(!busy&&a.RoomSize==4&&RoomData(a,"size")=="4","the size changed during the search: "+a.RoomSize);
                var r=new SteamSession("r",false);
                Check(r.MatchSizes.SequenceEqual(new[]{3,4,5,6})&&MatchFormat.Default==5&&r.DefaultMatchSize==5,"release rules offer three to six, five first");
                Check(c.PartySize==TeamReservations.TeamSize,"another player's party changed with it");});
            Test("R693: a room a player made never starts by itself, and seats six a side whatever its maker's party picked",()=>{
                Room(new[]{500,500},()=>{var m=clients[0];As(m,()=>m.SetSize(1));});Step(400);
                Check(clients.All(c=>c.Match!=0&&c.PrivateRoom&&!c.Started&&c.Error==""&&c.RoomSize==TeamReservations.TeamSize),"a private room started by itself or is not six a side");});
            Test("R693: the room's age stays with the room when its host changes",()=>{
                PublicRoom(new[]{250,560});var maker=clients[0];var best=clients[1];
                Check(clients.All(c=>c.Host==best.Self)&&!maker.Started,"setup: the room went to the better PC: host "+maker.Host);
                string born=RoomData(maker,"born");double age=best.RoomAge;
                Check(born!=""&&age>5&&Math.Abs(maker.RoomAge-age)<2,"the new host does not count the room's age on: "+born+" "+age);
                Step(200);
                Check(clients.All(c=>!c.Started&&c.Error==""&&c.RoomSize==TeamReservations.TeamSize)&&RoomData(maker,"born")==born&&RoomData(maker,"size")=="6","the room changed or started by its age: "+maker.Error+best.Error);});
            // R694 (the user 2026-11-17, "방 생성"): in a room a player made, players change sides themselves, a spectator's
            // seat is a place to wait in, the manager moves players on, and the room holds sixteen.
            Test("R694: in a room a player made a player changes sides, takes a spectator's seat and comes back to a side; the room starts",()=>{
                Room(new[]{500,400,300});var maker=clients[0];var b=clients[1];var c=clients[2];
                int side=b.SeatOf(b.Self);
                Check(side>=0&&side<=1&&b.CanTakeSeat(1-side)&&b.CanTakeSeat(2)&&!b.CanTakeSeat(side),"setup: a player may take the other side or a spectator's seat: "+side);
                As(b,()=>b.TakeSeat(1-side));Step(20);
                Check(clients.All(x=>x.SeatOf(b.Self)==1-side&&x.Roster.Count==3&&x.Error==""),"the player did not change sides: "+b.SeatOf(b.Self)+" "+b.Error);
                As(c,()=>c.TakeSeat(2));Step(20);
                Check(clients.All(x=>x.SeatOf(c.Self)==2&&x.Roster.Count==2&&x.Spectators.Count==1&&x.Error==""&&x.Match==maker.Match),"the player is not in a spectator's seat: "+c.Error+" "+c.SeatOf(c.Self));
                As(c,()=>c.TakeSeat(0));Step(20);
                Check(clients.All(x=>x.SeatOf(c.Self)==0&&x.Spectators.Count==0)&&maker.CanStartGame,"the spectator did not take a seat again: "+c.SeatOf(c.Self));
                As(maker,maker.StartGame);Step(40);Check(clients.All(x=>x.Started&&x.Error==""),"the room did not start: "+maker.Error);});
            Test("R694: the manager moves a player on from another PC; only the manager does; a spectator can be put out",()=>{
                Room(new[]{300,500,400});var maker=clients[0];var host=clients[1];var c=clients[2];
                Check(clients.All(x=>x.Host==host.Self&&x.Manager==maker.Self),"setup: the best PC hosts, the maker manages");
                int from=c.SeatOf(c.Self);
                Check(from>=0&&from<=1&&maker.CanMovePlayer(c.Self)&&maker.MoveTarget(c.Self)==1-from&&!c.CanMovePlayer(maker.Self)&&!host.CanMovePlayer(c.Self),"who may move whom");
                As(maker,()=>maker.MovePlayer(c.Self));Step(20);
                Check(clients.All(x=>x.SeatOf(c.Self)==1-from&&x.Error==""),"the manager's move did not happen: "+c.SeatOf(c.Self));
                As(c,()=>c.TakeSeat(2));Step(20);
                Check(maker.SeatOf(c.Self)==2&&maker.CanKick(c.Self),"setup: a spectator the manager may put out");
                As(maker,()=>maker.Kick(c.Self));Step(30);
                Check(c.Match==0&&maker.Spectators.Count==0&&host.Spectators.Count==0&&maker.Roster.Count==2&&maker.Error=="","the spectator was not put out: "+c.Match+" "+c.Error);});
            Test("R694: a room a player made takes the thirteenth player as a spectator",()=>{
                Setup(2);var maker=clients[0];var late=clients[1];
                As(maker,()=>maker.FindMatch(true));Step();
                As(maker,maker.FillRoomWithBots);Step(10);
                Check(maker.Roster.Count==12,"setup: twelve in the room: "+maker.Roster.Count);
                As(late,()=>late.JoinPrivateMatch(maker.Match));Step(40);
                Check(late.Match==maker.Match&&late.Error==""&&late.SeatOf(late.Self)==2&&maker.Spectators.Count==1&&maker.Roster.Count==12,
                      "the thirteenth player is not a spectator: "+late.Error+" seat "+late.SeatOf(late.Self)+" match "+late.Match);});
            Test("R694: a party that fits no single side of a room a player made is seated apart",()=>{
                Setup(3);var maker=clients[0];var lead=clients[1];var mate=clients[2];JoinParty(2,1);
                As(maker,()=>maker.FindMatch(true));Step();
                int mine=maker.SeatOf(maker.Self);
                for(int i=0;i<4;i++)As(maker,()=>maker.AddTestBot(mine));
                for(int i=0;i<5;i++)As(maker,()=>maker.AddTestBot(1-mine));
                Step(10);
                Check(maker.TeamCount(0)==5&&maker.TeamCount(1)==5,"setup: five a side: "+maker.TeamCount(0)+" v "+maker.TeamCount(1));
                As(lead,()=>lead.JoinPrivateMatch(maker.Match));Step(60);
                Check(lead.Match==maker.Match&&mate.Match==maker.Match&&lead.Error==""&&mate.Error==""&&maker.Roster.Count==12
                      &&lead.SeatOf(lead.Self)>=0&&lead.SeatOf(mate.Self)>=0&&lead.SeatOf(lead.Self)<2&&lead.SeatOf(mate.Self)<2&&lead.SeatOf(lead.Self)!=lead.SeatOf(mate.Self),
                      "the party was not seated apart: "+lead.Error+mate.Error+" roster "+maker.Roster.Count+" seats "+lead.SeatOf(lead.Self)+" "+lead.SeatOf(mate.Self));});
            // R695 (the user's first try of the room in Unity, 2026-11-17).
            Test("R695: alone in a room it made, its host takes a spectator's seat and stays; the room does not start; back on a side it may",()=>{
                Setup(1);var solo=clients[0];As(solo,()=>solo.FindMatch(true));Step(10);
                ulong room=solo.Match;Check(room!=0&&solo.CanTakeSeat(2),"setup: a room of one");
                As(solo,()=>solo.TakeSeat(2));Step(40);
                Check(solo.Match==room&&solo.Error==""&&solo.SeatOf(solo.Self)==2&&solo.Roster.Count==0&&solo.IsManager&&solo.IsHost,"the host was thrown out of its own room: "+solo.Error+" match "+solo.Match);
                Check(!solo.CanStartGame,"a room of spectators offers a start");
                As(solo,()=>solo.AddRoomBot());Step(10);As(solo,solo.StartGame);Step(20);
                Check(!solo.Started&&solo.Match==room,"a room with its only person in a spectator's seat started");
                As(solo,()=>solo.TakeSeat(0));Step(20);
                Check(solo.SeatOf(solo.Self)==0&&solo.Spectators.Count==0&&solo.Match==room&&solo.Error=="","the host did not take a seat again: "+solo.Error);});
            Test("R695: a room's manager leaves - the next player manages and hosts, a spectator if nobody is seated; the last one out ends the room",()=>{
                Room(new[]{500,400,300});var maker=clients[0];var b=clients[1];var c=clients[2];ulong room=maker.Match;
                As(c,()=>c.TakeSeat(2));Step(20);
                Check(maker.SeatOf(c.Self)==2,"setup: one spectator");
                As(maker,maker.Cancel);clients.Remove(maker);Step(40);
                Check(b.Match==room&&c.Match==room&&b.Error==""&&c.Error==""&&b.Manager==b.Self&&c.Manager==b.Self&&b.Host==b.Self&&c.SeatOf(c.Self)==2,
                      "the room did not go on under the next player: manager "+b.Manager+" host "+b.Host+" "+b.Error+c.Error);
                As(b,b.Cancel);clients.Remove(b);Step(40);
                Check(c.Match==room&&c.Error==""&&c.Manager==c.Self&&c.Host==c.Self&&c.SeatOf(c.Self)==2,"a room left to a spectator did not go on under it: "+c.Error+" manager "+c.Manager+" host "+c.Host);
                As(c,c.Cancel);Step(10);
                Check(c.Match==0&&!FakeSteam.Lobbies.ContainsKey(room),"the empty room is still there");});
            Test("R695: a party Steam failed to make is made again by itself",()=>{
                FakeSteam.Reset();clients=new List<SteamSession>();FakeSteam.User=1;FakeSteam.CreateFails=2;
                var c=new SteamSession();c.Initialize();clients.Add(c);Step(4);
                Check(c.Party==0&&c.Error!="","setup: no party, and the reason shown: "+c.Error);
                Step(60);
                Check(c.Party!=0&&c.IsLeader&&c.PartyMembers.Length==1,"the party was not made again: "+c.Error);});
            // R697 (the user 2026-11-17: "3단계 진행"): the spectators' seats watch the match (Pawn Rush).
            Test("R697: a Pawn Rush room starts with a spectator in its seat; the spectator goes into the match off the roster and is sent to; leaving, it is struck off",()=>{
                Room(new[]{500,400,300});var maker=clients[0];var b=clients[1];var c=clients[2];
                As(c,()=>c.TakeSeat(2));Step(20);
                Check(maker.SeatOf(c.Self)==2&&maker.SpectatingAllowed&&maker.CanStartGame,"a Pawn Rush room with a spectator must offer a start: "+maker.SeatOf(c.Self));
                As(maker,maker.StartGame);Step(40);
                Check(clients.All(x=>x.Started&&x.Error==""&&x.Match==maker.Match),"the room did not start for everyone, the spectator too: "+c.Started+" "+c.Error);
                Check(clients.All(x=>x.Roster.Count==2&&!x.Roster.ContainsKey(c.Self)&&x.IsSpectator(c.Self)&&x.Spectators.Count==1),"the spectator is on the roster, or lost: "+maker.Spectators.Count);
                Check(maker.Host!=c.Self&&clients.All(x=>x.IsPeer(c.Self))&&c.IsPeer(c.Host),"the spectator hosts the match, or is no peer");
                As(c,c.Cancel);clients.Remove(c);Step(20);
                Check(maker.Spectators.Count==0&&b.Spectators.Count==0&&maker.Started&&b.Started&&maker.Error==""&&b.Error=="","a spectator that left is still listed: "+maker.Spectators.Count);});
            Test("R697: a room's host in a spectator's seat hands the match to a PC that plays",()=>{
                Room(new[]{600,400,300});var maker=clients[0];var b=clients[1];var c=clients[2];
                Check(clients.All(x=>x.Host==maker.Self&&x.Manager==maker.Self),"setup: the maker hosts and manages");
                As(maker,()=>maker.TakeSeat(2));Step(20);
                Check(clients.All(x=>x.SeatOf(maker.Self)==2&&x.Roster.Count==2)&&maker.CanStartGame,"setup: the host watches, two play");
                As(maker,maker.StartGame);Step(60);
                Check(clients.All(x=>x.Started&&x.Error=="")&&clients.All(x=>x.Host==b.Self)&&maker.IsSpectator(maker.Self)&&!maker.IsHost,
                      "the match was not handed to the best PC that plays: host "+maker.Host+" "+maker.Error+b.Error+c.Error);});
            Test("R697: another mode's room does not start with a spectator",()=>{
                Setup(3);var maker=clients[0];
                As(maker,()=>maker.SetMode(GameModes.SwordFight.Key));Step();
                As(maker,()=>maker.FindMatch(true));Step();
                for(int i=1;i<clients.Count;i++){var x=clients[i];As(x,()=>x.JoinPrivateMatch(maker.Match));}
                Step(20);var c=clients[2];
                Check(clients.All(x=>x.Match==maker.Match&&x.Roster.Count==3)&&!maker.SpectatingAllowed,"setup: a sword fight room of three");
                As(c,()=>c.TakeSeat(2));Step(20);
                Check(maker.SeatOf(c.Self)==2&&!maker.CanStartGame,"a sword fight room with a spectator offers a start");
                As(maker,maker.StartGame);Step(20);Check(clients.All(x=>!x.Started),"a sword fight room started with a spectator");});
            // R703 (the user 2026-11-17: five ways for the round's flow, the manager's to switch).
            Test("R703: the manager of a room a player made sets the round's flow rules, from another PC too; nobody else does, and not in a public room",()=>{
                Room(new[]{300,500,400});var maker=clients[0];var host=clients[1];var c=clients[2];
                Check(clients.All(x=>x.Host==host.Self&&x.Manager==maker.Self&&x.RoomRules==0),"setup: the best PC hosts, the maker manages, no rules yet");
                Check(maker.CanSetRules&&!host.CanSetRules&&!c.CanSetRules,"who may set the rules");
                int rules=new PawnRushRules{Finish=PawnRushRules.FinishPeople}.Encode();   // (R1234: the relief and the pad are settled)
                As(maker,()=>maker.SetRules(new PawnRushRules{Relief=PawnRushRules.ReliefBoth,After=PawnRushRules.AfterDelay}.Encode()+2+8));Step(20);Check(clients.All(x=>x.RoomRules==0),"a settled rule was picked");
                As(c,()=>c.SetRules(rules));Step(20);Check(clients.All(x=>x.RoomRules==0),"a player who does not manage set the rules");
                As(maker,()=>maker.SetRules(rules));Step(20);
                Check(clients.All(x=>x.RoomRules==rules&&x.Error==""),"the manager's rules did not reach the room: "+maker.RoomRules);
                As(maker,()=>maker.SetRules(0));Step(20);Check(clients.All(x=>x.RoomRules==0),"the rules were not put back");
                As(maker,()=>maker.SetRules(rules));Step(20);As(maker,maker.StartGame);Step(40);
                Check(clients.All(x=>x.Started&&x.RoomRules==rules),"the rules did not stay with the started match");
                PublicRoom(new[]{500,400});var first=clients[0];
                Check(!first.CanSetRules,"a public room's manager may set rules");
                As(first,()=>first.SetRules(rules));Step(20);Check(clients.All(x=>x.RoomRules==0),"a public room took rules");});
            // R1214 (dy 2026-12-27 and 12-28): the mode and the size of a room that is there.
            Test("R1214: the manager changes the mode and the size of a room from another PC; nobody else does; everyone stays; it starts as changed",()=>{
                Room(new[]{300,500,400});var maker=clients[0];var host=clients[1];var c=clients[2];ulong room=maker.Match;
                Check(clients.All(x=>x.Host==host.Self&&x.Manager==maker.Self&&x.RoomSize==6&&x.MatchMode==GameModes.KingRush),"setup: the best PC hosts, the maker manages");
                Check(maker.CanSetRoomMode&&!host.CanSetRoomMode&&!c.CanSetRoomMode&&maker.CanSetRoomSize(4)&&!maker.CanSetRoomSize(6)&&!maker.CanSetRoomSize(2)&&!maker.CanSetRoomSize(7)&&!host.CanSetRoomSize(4),"who may change what");
                As(c,()=>{c.SetRoomMode(GameModes.SwordFight.Key);c.SetRoomSize(4);});Step(20);
                Check(clients.All(x=>x.RoomSize==6&&x.MatchMode==GameModes.KingRush),"a player who does not manage changed the room");
                As(maker,()=>{maker.SetBotPick(3,false,2);maker.SetBotPick(3,true,1);maker.FillRoomWithBots();});Step(20);Check(maker.Roster.Count==12,"setup: full of bots");
                As(maker,()=>{maker.SetRoomMode(GameModes.SwordFight.Key);maker.SetRoomSize(4);Check(!maker.CanStartGame,"a start may overtake the change");});Step(20);
                Check(clients.All(x=>x.Match==room&&x.Error==""&&x.RoomSize==4&&x.MatchMode==GameModes.SwordFight&&x.Roster.Count==8&&x.TeamCount(0)==4&&x.TeamCount(1)==4&&x.SeatOf(maker.Self)>=0&&x.SeatOf(host.Self)>=0&&x.SeatOf(c.Self)>=0),"the change did not reach the room: "+maker.RoomSize+" "+maker.Roster.Count+" "+maker.Error);
                Check(BotSeatPicks.Type(maker.RoomBotPicks,3)==0&&BotSeatPicks.Level(maker.RoomBotPicks,3)==1&&clients.All(x=>x.NoteShowing),"a bot's type of the other game, or nobody was told");
                As(maker,()=>{maker.SetRoomSize(5);maker.SetRoomMode(GameModes.KingRush.Key);});Step(20);
                Check(clients.All(x=>x.RoomSize==5&&x.MatchMode==GameModes.KingRush&&x.Roster.Count==8)&&maker.CanStartGame,"not changed back, or no start");
                As(maker,maker.StartGame);Step(40);
                Check(clients.All(x=>x.Started&&x.RoomSize==5&&x.MatchMode==GameModes.KingRush&&!x.CanSetRoomMode),"the room did not start as changed: "+maker.Error);
                PublicRoom(new[]{500,400});var first=clients[0];Check(!first.CanSetRoomMode&&!first.CanSetRoomSize(3),"a public room may be changed");});
            Test("R1214: a smaller size moves people over, then to the spectators' seats, and nobody leaves; a new host keeps it",()=>{
                Room(new[]{500,450,400,350,300,250,200});var maker=clients[0];ulong room=maker.Match;
                foreach(var x in clients)if(x.SeatOf(x.Self)==1)As(x,()=>x.TakeSeat(0));Step(20);
                Check(maker.TeamCount(0)==6&&maker.TeamCount(1)==1,"setup: six against one: "+maker.TeamCount(0));
                As(maker,()=>maker.SetRoomSize(3));Step(20);
                Check(clients.All(x=>x.Match==room&&x.Error==""&&x.RoomSize==3&&x.TeamCount(0)==3&&x.TeamCount(1)==3&&x.Spectators.Count==1&&x.SeatOf(maker.Self)==0),"the seats: "+maker.TeamCount(0)+" "+maker.TeamCount(1)+" "+maker.Spectators.Count);
                As(maker,maker.CancelMatching);Step(60);
                var left=clients.Where(x=>x!=maker).ToList();
                Check(left.All(x=>x.Match==room&&x.RoomSize==3&&x.Roster.Count+x.Spectators.Count==6),"the next host lost the size or a player: "+left[0].Roster.Count+" "+left[0].Error);});
            // R1117 (the user 2026-12-18: "방생성에서 현재 있는 모든 코스 맵이랑 미니게임을 선택 할 수 있게 해줘서 그게 실제로 나오게 해").
            Test("R1117: the manager of a room a player made picks the course's sections, from another PC too; nobody else does, and not in a public room",()=>{
                Room(new[]{300,500,400});var maker=clients[0];var host=clients[1];var c=clients[2];
                Check(clients.All(x=>x.RoomCourse==0),"setup: every slot drawn");
                int course=PawnRushCoursePicks.With(PawnRushCoursePicks.With(0,0,4),3,7);
                As(c,()=>c.SetCourse(course));Step(20);Check(clients.All(x=>x.RoomCourse==0),"a player who does not manage picked the course");
                As(maker,()=>maker.SetCourse(course));Step(20);
                Check(clients.All(x=>x.RoomCourse==course&&x.Error==""),"the manager's course did not reach the room: "+maker.RoomCourse);
                Check(PawnRushCoursePicks.Get(host.RoomCourse,0)==4&&PawnRushCoursePicks.Get(host.RoomCourse,3)==7&&PawnRushCoursePicks.Get(host.RoomCourse,2)==0,"the slots read back");
                As(maker,()=>maker.SetCourse(-5));Step(20);Check(clients.All(x=>x.RoomCourse==0),"a number below 0 is not every slot drawn");
                As(maker,()=>maker.SetCourse(course));Step(20);As(maker,maker.StartGame);Step(40);
                Check(clients.All(x=>x.Started&&x.RoomCourse==course),"the course did not stay with the started match");
                PublicRoom(new[]{500,400});var first=clients[0];
                As(first,()=>first.SetCourse(course));Step(20);Check(clients.All(x=>x.RoomCourse==0),"a public room took a course");});
            // R1124 follow-up (the user 2026-12-20: "방 생성에서 방 설정 누르면 봇 성격 고르는 걸로 해서 만들어").
            Test("R1124: the manager of a room a player made picks its bots' play types and levels seat by seat, from another PC too; nobody else does, nor after the start, nor in a public room",()=>{
                Room(new[]{300,500,400});var maker=clients[0];var host=clients[1];var c=clients[2];
                Check(clients.All(x=>x.RoomBotPicks==""),"setup: every seat drawn");
                As(c,()=>c.SetBotPick(2,false,3));Step(20);Check(clients.All(x=>x.RoomBotPicks==""),"a player who does not manage picked a bot's type");
                As(maker,()=>maker.SetBotPick(2,false,3));Step(20);
                Check(clients.All(x=>BotSeatPicks.Type(x.RoomBotPicks,2)==3&&x.Error==""),"the manager's pick did not reach the room: "+maker.RoomBotPicks);
                As(maker,()=>maker.SetBotPick(BotSeatPicks.AllSeats,true,1));Step(20);
                Check(clients.All(x=>BotSeatPicks.Level(x.RoomBotPicks,7)==1&&BotSeatPicks.Level(x.RoomBotPicks,2)==1&&BotSeatPicks.Type(x.RoomBotPicks,2)==3&&BotSeatPicks.Type(x.RoomBotPicks,7)==0),"every seat's level, the seat's type kept: "+host.RoomBotPicks);
                As(maker,()=>maker.SetBotPick(2,false,9));Step(20);Check(clients.All(x=>BotSeatPicks.Type(x.RoomBotPicks,2)==0),"a type past the list is not drawn");
                As(maker,()=>maker.SetBotPick(2,false,3));Step(20);As(maker,maker.StartGame);Step(40);
                Check(clients.All(x=>x.Started&&BotSeatPicks.Type(x.RoomBotPicks,2)==3),"the picks did not stay with the started match");
                As(maker,()=>maker.SetBotPick(2,false,5));Step(20);Check(clients.All(x=>BotSeatPicks.Type(x.RoomBotPicks,2)==3),"a started match took a pick");
                PublicRoom(new[]{500,400});var first=clients[0];
                As(first,()=>first.SetBotPick(0,false,1));Step(20);Check(clients.All(x=>x.RoomBotPicks==""),"a public room took a pick");});
            // R745 (the user 2026-11-21, "각 팀 2명 이상"): which started matches count for the 순위 boards - a room matchmaking
            // made, people only, two a side or more - as every PC in the match reads it from the room.
            Test("R745: a match matchmaking made of people, two a side, is a ranked one on every PC and for a player who comes back; one a side, a bot or a room a player made is not",()=>{
                PublicRoom(new[]{500,400,300,200});var maker=clients[0];ulong room=maker.Match;
                Check(clients.All(c=>!c.RankedMatch),"a waiting room is no ranked match yet");
                Check(maker.CanStartGame&&maker.TeamCount(0)==2&&maker.TeamCount(1)==2,"setup: two a side may start: "+maker.TeamCount(0)+" v "+maker.TeamCount(1));
                As(maker,maker.StartGame);Step(6);
                Check(clients.All(c=>c.Started&&c.RankedMatch),"2 v 2 of people from matchmaking: private "+RoomData(maker,"private")+" seats "+RoomData(maker,"seats")+" starters "+RoomData(maker,"starters"));
                foreach(var c in clients.ToArray()){var x=c;As(x,()=>x.ReportLoading(100));}
                Step(10);Check(maker.StartAt>0,"setup: the shared start");
                var leaver=clients[3];As(leaver,leaver.Cancel);Step(5);
                Check(clients.Take(3).All(c=>c.Started&&c.RankedMatch)&&!leaver.RankedMatch,"it stays a ranked match for the ones still in it; the leaver is in none");
                Check(leaver.CanRejoin&&leaver.RejoinMatch==room,"setup: the leaver may go back: "+leaver.Error);
                As(leaver,leaver.Rejoin);for(int t=0;t<60&&!leaver.Started;t++)Step(1);
                Check(leaver.Match==room&&leaver.Started&&leaver.RankedMatch,"the player who came back reads another answer: "+leaver.Error);
                Setup(2);Duel(clients[0],clients[1]);
                Check(clients.All(c=>c.Started&&!c.RankedMatch),"1 v 1 counted as a ranked match");
                PublicRoom(new[]{500,400,300});var first=clients[0];
                bool ok=false;As(first,()=>ok=first.AddRoomBot());Step(6);
                Check(ok&&first.TeamCount(0)==2&&first.TeamCount(1)==2,"setup: a bot evens the sides: "+first.TeamCount(0)+" v "+first.TeamCount(1));
                As(first,first.StartGame);Step(6);
                Check(clients.All(c=>c.Started&&!c.RankedMatch),"a match with a bot counted as a ranked match: seats "+RoomData(first,"seats")+" starters "+RoomData(first,"starters"));
                Room(new[]{500,400,300,200});var owner=clients[0];
                As(owner,owner.StartGame);Step(6);
                Check(clients.All(c=>c.Started&&c.PrivateRoom&&!c.RankedMatch),"a room a player made counted as a ranked match");});
            // ---- R918: the waiting room is the practice yard, a room of its own (Docs/Player/PRACTICE_YARD_DESIGN_v0.2.md §4-A).
            // The user 11-29: modes and match rooms meet in one yard; a match found takes only its own players; the party
            // goes in with its leader and out with its leader's 파티와 나가기 (the leader's alone); twelve at most.
            Test("R918: players matching for different modes - Pawn Rush and Sword Fight - meet in one yard, each keeping its own match room and mode; the first one there simulates it on every PC",()=>{
                Setup(3);var a=clients[0];var b=clients[1];var c=clients[2];
                Queue(a,GameModes.KingRush);Step(20);Queue(b,GameModes.SwordFight);Step(20);Queue(c,GameModes.KingRush);Step(20);
                Check(a.Match!=0&&c.Match==a.Match&&b.Match!=0&&b.Match!=a.Match,"setup: a Pawn Rush room of two and a Sword Fight room");
                ulong kr=a.Match,sf=b.Match;
                Check(clients.All(x=>x.YardOfferNow==SteamSession.YardOffer.Browse&&x.Yard==0&&!x.YardWanted),"a player alone is not offered the yard");
                Check(Go(a),"a could not go");YStep(6);
                Check(a.Yard!=0&&a.YardScene&&InYard(a).SequenceEqual(new[]{a.Self})&&OwnerSeenBy(a)==a.Self&&a.YardLead==1,"a is not alone in a yard it made: "+State(clients));
                ulong room=a.Yard;var lobby=FakeSteam.Lobbies[room];
                Check(lobby.Type==ELobbyType.k_ELobbyTypeInvisible&&lobby.Limit==YardRoom.Capacity&&YardData(room,"kind")=="yard"&&YardData(room,"yardv")==YardRoom.Version
                      &&YardData(room,"protocol")==SteamSession.Protocol&&YardData(room,"mode")=="","the yard's room is not invisible, twelve and without a mode");
                Check(Go(b),"b (Sword Fight) could not go");YStep(6);Check(Go(c),"c could not go");YStep(6);
                Check(clients.All(x=>x.Yard==room&&x.YardScene&&x.YardWanted),"they did not meet in one yard: "+State(clients));
                Check(clients.All(x=>InYard(x).SequenceEqual(clients.Select(y=>y.Self).OrderBy(y=>y))),"not every PC sees all three in the yard");
                Check(Agreed(clients)==a.Self&&b.YardLead==0&&c.YardLead==0,"the first one there does not simulate it on every PC: "+string.Join(",",clients.Select(OwnerSeenBy)));
                Check(YardData(room,"free")=="9","the yard's seats left: "+YardData(room,"free"));
                Check(a.Match==kr&&c.Match==kr&&b.Match==sf&&a.MatchMode.Key==GameModes.KingRush.Key&&b.MatchMode.Key==GameModes.SwordFight.Key,"the yard changed the match rooms or their modes");
                Check(clients.All(x=>x.Busy&&!x.Started&&x.Error==""&&x.YardOfferNow==SteamSession.YardOffer.None),"the matching was touched, or a button is left in the yard");});
            Test("R918: two that go at the same moment make two yards, and the newer one's player moves to the older; a player still looking for its match room is in the yard meanwhile, its search and the yard's taking turns",()=>{
                Setup(2);var a=clients[0];var b=clients[1];
                Queue(a,GameModes.KingRush);Queue(b,GameModes.SwordFight);
                Check(a.Match==0&&b.Match==0&&a.YardOfferNow==SteamSession.YardOffer.Browse,"the yard is not offered while the match room is looked for");
                Check(Go(a)&&Go(b),"they could not go");YStep(4);
                Check(a.Yard!=0&&b.Yard!=0&&a.Yard!=b.Yard,"setup: two yards made at the same moment: "+State(clients));
                ulong older=Math.Min(a.Yard,b.Yard),newer=Math.Max(a.Yard,b.Yard);
                YStep(40);
                Check(a.Yard==older&&b.Yard==older&&!FakeSteam.Lobbies.ContainsKey(newer),"the newer yard's player did not move to the older: "+State(clients));
                Check(Agreed(clients)!=0&&InYard(a).Count==2&&InYard(b).Count==2,"two in one yard do not agree on who simulates it");
                Check(a.Match!=0&&b.Match!=0&&a.Match!=b.Match&&a.Error==""&&b.Error=="","the match searches did not go on meanwhile: "+a.Match+" / "+b.Match);});
            Test("R918: a match found takes only its own players out of the yard, to their match; the others stay and one of them keeps the yard",()=>{
                Setup(5);var a=clients[0];var b=clients[1];var c=clients[2];var d=clients[3];var e=clients[4];
                foreach(var x in new[]{a,c,d,e}){var y=x;As(y,()=>y.SetSize(2));}
                Queue(a,GameModes.KingRush);Step(20);Queue(b,GameModes.SwordFight);Step(20);Queue(c,GameModes.KingRush);Step(20);
                Check(c.Match==a.Match&&b.Match!=a.Match&&!a.Started&&a.RoomSize==2,"setup: a Pawn Rush room with two of its four and a Sword Fight room of one");
                Go(a);YStep(6);Go(b);Go(c);YStep(8);
                var three=new[]{a,b,c};ulong room=a.Yard,kr=a.Match,sf=b.Match;
                Check(three.All(x=>x.Yard==room)&&Agreed(three)==a.Self,"setup: the three in a's yard: "+State(clients));
                Queue(d,GameModes.KingRush);YStep(8);Queue(e,GameModes.KingRush);
                for(int t=0;t<200&&!a.Started;t++)YStep(1);
                Check(a.Started&&c.Started&&d.Started&&e.Started&&a.Match==kr&&c.Match==kr,"setup: the Pawn Rush match started when its four were in: "+a.Error+d.Error+e.Error);
                for(int t=0;t<80&&(a.Yard!=0||c.Yard!=0||OwnerSeenBy(b)!=b.Self);t++)YStep(1);
                Check(a.Yard==0&&c.Yard==0&&!a.YardWanted&&!c.YardWanted,"the match's players are still in the yard: "+State(clients));
                Check(b.Yard==room&&b.YardWanted&&!b.Started&&b.Match==sf&&b.Busy&&InYard(b).SequenceEqual(new[]{b.Self})&&OwnerSeenBy(b)==b.Self,"the other player did not stay in the yard, alone: "+State(clients));
                Check(SteamList(room).SequenceEqual(new[]{b.Self})&&YardData(room,"free")=="11","Steam still lists the match's players in the yard");});
            Test("R918: a match that starts with no warning: the PC simulating the yard says it is going and stays a moment for its last word to reach the next one; the others go at once",()=>{
                Setup(3);var a=clients[0];var b=clients[1];var c=clients[2];
                b.LocalFitness=300;c.LocalFitness=100;
                Queue(a,GameModes.KingRush);Step(20);Queue(b,GameModes.SwordFight);Step(20);Queue(c,GameModes.KingRush);Step(20);
                Go(a);YStep(6);Go(b);Go(c);YStep(8);
                ulong room=a.Yard;
                Check(Agreed(clients)==a.Self&&!a.MatchSoon&&a.IsManager&&a.CanStartGame,"setup: a simulates the yard and may start its room now");
                As(a,a.StartGame);YStep(2);
                Check(a.Started&&c.Started&&!b.Started,"setup: a's match started");
                Check(SteamList(room).Contains(a.Self)&&!SteamList(room).Contains(c.Self)&&Member(room,a,"soon")=="1"&&OwnerSeenBy(b)==b.Self&&OwnerSeenBy(a)==b.Self,
                      "the PC simulating the yard did not stay, saying it is going, while the next one took it over: "+State(clients)+" owner "+OwnerSeenBy(b));
                YStep(6);
                Check(a.Yard==0&&SteamList(room).SequenceEqual(new[]{b.Self})&&OwnerSeenBy(b)==b.Self&&b.YardLead>0,"it did not go after its moment");});
            Test("R918: the PC simulating the yard goes back to the lobby: it says so and stays a moment, the others agree on the best machine left meanwhile, the room's seats are kept by its next Steam owner",()=>{
                Setup(3);var a=clients[0];var b=clients[1];var c=clients[2];
                a.LocalFitness=100;b.LocalFitness=300;c.LocalFitness=900;
                Queue(a,GameModes.KingRush);Step(20);Queue(b,GameModes.SwordFight);Step(20);Queue(c,GameModes.KingRush);Step(20);
                Go(a);YStep(6);Go(b);Go(c);YStep(8);
                ulong room=a.Yard;
                Check(Agreed(clients)==a.Self&&FakeSteam.Lobbies[room].Owner==a.Self,"setup: the first one there simulates it, better PCs or not");
                Out(a);YStep(1);
                Check(SteamList(room).Contains(a.Self)&&Member(room,a,"soon")=="1"&&Agreed(new[]{b,c})==c.Self,"it did not say it was going, or the others did not move on to the best machine left");
                YStep(8);
                Check(a.Yard==0&&!a.YardWanted&&a.Busy&&!SteamList(room).Contains(a.Self)&&Agreed(new[]{b,c})==c.Self&&c.YardLead>0,"it did not go after its moment: "+State(clients));
                Check(FakeSteam.Lobbies[room].Owner!=a.Self&&YardData(room,"free")=="10","the room's seats left were not kept by its next Steam owner: "+YardData(room,"free"));});
            Test("R918: a party's leader goes to the yard and the whole party goes with it; a member has no button of its own while its party is not there - only the line that it goes with its leader",()=>{
                Setup(4);var other=clients[3];
                Queue(other,GameModes.SwordFight);Step(20);
                var party=MakeParty(0,3,GameModes.KingRush);var l=party[0];var m1=party[1];var m2=party[2];
                Check(l.YardOfferNow==SteamSession.YardOffer.Browse&&m1.YardOfferNow==SteamSession.YardOffer.WithLeader&&m2.YardOfferNow==SteamSession.YardOffer.WithLeader,
                      "the offers: "+l.YardOfferNow+" / "+m1.YardOfferNow+" / "+m2.YardOfferNow);
                Check(!Go(m1)&&!m1.YardWanted,"a member went to the yard on its own");
                Go(other);YStep(6);ulong room=other.Yard;
                Check(Go(l),"the leader could not go");YStep(8);
                Check(party.All(x=>x.Yard==room&&x.YardScene&&x.YardWanted),"the party did not go into the yard together: "+State(clients));
                Check(PartyCall(l)==YardRoom.Call(room,1),"the party's call: "+PartyCall(l));
                Check(clients.All(x=>InYard(x).Count==4)&&Agreed(clients)==other.Self,"not four in the yard with the first one there simulating it");
                Check(party.All(x=>x.YardOfferNow==SteamSession.YardOffer.None)&&YardData(room,"free")=="8"&&Member(room,l,"hold")=="",
                      "in the yard: a button, or seats still held: free "+YardData(room,"free")+" hold '"+Member(room,l,"hold")+"'");
                Check(party.All(x=>x.Match==l.Match&&x.Busy&&!x.Started)&&other.Match!=l.Match,"the matching changed");});
            Test("R918: 파티와 나가기 - the leader without it goes back alone (its party stays, still called) and its 둘러보기 takes it back to them; with it the whole party goes back, the matching going on",()=>{
                Setup(4);var other=clients[3];Queue(other,GameModes.SwordFight);Step(20);
                var party=MakeParty(0,3,GameModes.KingRush);var l=party[0];var m1=party[1];var m2=party[2];
                Go(other);YStep(6);ulong room=other.Yard;Go(l);YStep(8);
                Check(party.All(x=>x.Yard==room),"setup: the party in the yard");
                Out(l,false);YStep(6);
                Check(l.Yard==0&&!l.YardWanted&&!l.YardScene&&l.Busy&&l.Match!=0,"the leader did not go back alone, still matching: "+State(party));
                Check(m1.Yard==room&&m2.Yard==room&&PartyCall(l)==YardRoom.Call(room,1),"its party did not stay in the yard, called: "+State(party)+" "+PartyCall(l));
                Check(l.YardOfferNow==SteamSession.YardOffer.Browse,"the leader is not offered the yard again");
                YStep(20);Check(PartyCall(l)==YardRoom.Call(room,1)&&m1.Yard==room&&m2.Yard==room,"the call went while the party was still there");
                Go(l);YStep(8);
                Check(l.Yard==room&&PartyCall(l)==YardRoom.Call(room,2)&&InYard(other).Count==4,"the leader did not go back to its party's yard: "+State(party));
                Out(l,true);YStep(8);
                Check(party.All(x=>x.Yard==0&&!x.YardWanted&&!x.YardScene),"파티와 나가기 did not take the whole party out: "+State(party));
                Check(PartyCall(l)==""&&party.All(x=>x.Busy&&!x.Started&&x.Match==l.Match&&x.Error==""),"the matching did not go on, or the call stayed");
                Check(other.Yard==room&&InYard(other).SequenceEqual(new[]{other.Self})&&OwnerSeenBy(other)==other.Self,"the other player did not stay, alone");});
            Test("R918: a member goes back alone (its own 파티와 나가기 is not the party's) and is not pulled back in until its leader calls again; it can go back to its party by itself",()=>{
                Setup(3);var party=MakeParty(0,3,GameModes.KingRush);var l=party[0];var m1=party[1];var m2=party[2];
                Go(l);YStep(8);ulong room=l.Yard;
                Check(party.All(x=>x.Yard==room),"setup: the party in the yard: "+State(party));
                Out(m1,true);YStep(6);
                Check(m1.Yard==0&&!m1.YardWanted&&l.Yard==room&&m2.Yard==room&&PartyCall(l)==YardRoom.Call(room,1),"a member's 파티와 나가기 took more than itself out: "+State(party));
                Check(m1.YardOfferNow==SteamSession.YardOffer.JoinParty,"it is not offered its party's yard: "+m1.YardOfferNow);
                YStep(20);Check(m1.Yard==0&&!m1.YardWanted,"it was pulled back in with nobody calling");
                Check(Go(m1),"it could not go back");YStep(6);
                Check(m1.Yard==room&&PartyCall(l)==YardRoom.Call(room,1),"it did not get back to its party's yard by itself: "+State(party));
                Out(m1);YStep(4);Out(l);YStep(8);
                Check(m2.Yard==room&&l.Yard==0&&m1.Yard==0&&PartyCall(l)==YardRoom.Call(room,1)&&InYard(m2).SequenceEqual(new[]{m2.Self})&&OwnerSeenBy(m2)==m2.Self,
                      "setup: only m2 left in the party's yard, simulating it: "+State(party));
                Go(l);YStep(8);
                Check(party.All(x=>x.Yard==room)&&PartyCall(l)==YardRoom.Call(room,2),"the leader's new call did not take the whole party in, the member in the lobby too: "+State(party));
                Out(m1);Out(m2);YStep(4);Out(l);YStep(20);
                Check(party.All(x=>x.Yard==0)&&PartyCall(l)=="","the call stayed with nobody of the party in the yard: "+PartyCall(l));});
            Test("R918: a party of three does not go into a yard with two seats left: its leader makes another yard for it",()=>{
                Setup(13);var solos=clients.Take(10).ToList();
                foreach(var s in solos)Queue(s,GameModes.SwordFight);Step(30);
                Check(solos.All(s=>s.Match!=0),"setup: the ten matching");
                foreach(var s in solos){Go(s);YStep(4);}YStep(6);
                ulong full=solos[0].Yard;
                Check(solos.All(s=>s.Yard==full)&&SteamList(full).Count==10&&YardData(full,"free")=="2","setup: a yard of ten: "+State(solos)+" free "+YardData(full,"free"));
                var party=MakeParty(10,3,GameModes.KingRush);var l=party[0];
                Go(l);YStep(10);
                Check(party.All(x=>x.Yard!=0&&x.Yard==l.Yard)&&l.Yard!=full&&SteamList(full).Count==10,"the party did not go to a yard of its own: "+State(party));
                Check(PartyCall(l)==YardRoom.Call(l.Yard,1)&&Agreed(party)==l.Self,"the party's own yard");});
            Test("R918: seats are held for a party's members on their way in, and nobody else takes them meanwhile",()=>{
                Setup(13);var solos=clients.Take(9).ToList();
                foreach(var s in solos)Queue(s,GameModes.SwordFight);Step(30);
                foreach(var s in solos){Go(s);YStep(4);}YStep(6);
                ulong room=solos[0].Yard;
                Check(solos.All(s=>s.Yard==room)&&YardData(room,"free")=="3","setup: a yard of nine: "+YardData(room,"free"));
                var party=MakeParty(9,3,GameModes.KingRush);var l=party[0];var m1=party[1];var m2=party[2];var late=clients[12];
                Queue(late,GameModes.KingRush);Step(20);
                Pause(m1,m2);   // the members' PCs are slow to follow
                Go(l);YStep(4);
                Check(l.Yard==room&&Member(room,l,"hold").StartsWith(YardRoom.Ids(new[]{m1.Self,m2.Self})+";")&&YardData(room,"free")=="0",
                      "the leader did not hold its members' seats: hold '"+Member(room,l,"hold")+"' free "+YardData(room,"free"));
                Go(late);YStep(8);
                Check(late.Yard!=0&&late.Yard!=room&&SteamList(room).Count==10,"a player took a held seat: "+State(clients)+" "+SteamList(room).Count);
                Resume();YStep(8);
                Check(party.All(x=>x.Yard==room)&&SteamList(room).Count==12&&Member(room,l,"hold")==""&&YardData(room,"free")=="0","the members did not get their seats: "+State(party));});
            Test("R918: a seat held for a member that does not come is let go after 25 s",()=>{
                Setup(4);var s=clients[0];Queue(s,GameModes.SwordFight);Step(20);Go(s);YStep(6);ulong room=s.Yard;
                var party=MakeParty(1,3,GameModes.KingRush);var l=party[0];var m1=party[1];var m2=party[2];
                Pause(m2);Go(l);YStep(8);
                Check(l.Yard==room&&m1.Yard==room&&YardData(room,"free")=="8"&&Member(room,l,"hold").StartsWith(m2.Self+";"),
                      "setup: one seat held for the member on its way: free "+YardData(room,"free")+" hold '"+Member(room,l,"hold")+"'");
                YStep(90);
                Check(YardData(room,"free")=="9"&&Member(room,l,"hold")=="","the held seat was not let go: free "+YardData(room,"free")+" hold '"+Member(room,l,"hold")+"'");
                Resume();YStep(8);
                Check(m2.Yard==room,"the member that came late did not get in (there was a seat)");});
            Test("R918: a yard that filled under a party anyway (Steam lets nobody past its seats): the member left out says so, and the leader takes the whole party to a yard with seats for it",()=>{
                Setup(12);var solos=clients.Take(9).ToList();
                foreach(var s in solos)Queue(s,GameModes.SwordFight);Step(30);
                foreach(var s in solos){Go(s);YStep(4);}YStep(6);
                ulong room=solos[0].Yard;
                var party=MakeParty(9,3,GameModes.KingRush);var l=party[0];var m1=party[1];var m2=party[2];
                Pause(m1,m2);Go(l);YStep(4);
                Check(l.Yard==room,"setup: the leader in the yard of nine");
                FakeSteam.Lobbies[room].Limit=11;   // the yard fills meanwhile: one seat for the two members
                Resume();YStep(24);
                Check(party.All(x=>x.Yard!=0&&x.Yard==l.Yard)&&l.Yard!=room,"the party did not go, all of it, to another yard: "+State(party));
                Check(SteamList(room).Count==9&&PartyCall(l)==YardRoom.Call(l.Yard,1),"the full yard: "+SteamList(room).Count+" call "+PartyCall(l));});
            Test("R918: the leader back from the lobby finds its party's yard full: it takes the whole party to a yard with seats for it",()=>{
                Setup(13);var solos=clients.Take(8).ToList();var x1=clients[11];var x2=clients[12];
                foreach(var s in solos)Queue(s,GameModes.SwordFight);Queue(x1,GameModes.SwordFight);Queue(x2,GameModes.SwordFight);Step(30);
                foreach(var s in solos){Go(s);YStep(4);}YStep(6);
                ulong room=solos[0].Yard;
                var party=MakeParty(8,3,GameModes.KingRush);var l=party[0];var m1=party[1];var m2=party[2];
                Go(l);YStep(10);
                Check(party.All(x=>x.Yard==room)&&SteamList(room).Count==11,"setup: the party in a yard of eleven: "+State(party));
                Out(l);YStep(6);Go(x1);YStep(6);Go(x2);YStep(6);
                Check(x1.Yard==room&&x2.Yard==room&&SteamList(room).Count==12,"setup: the yard full while the leader is in the lobby: "+SteamList(room).Count);
                Go(l);YStep(16);
                Check(party.All(x=>x.Yard!=0&&x.Yard==l.Yard)&&l.Yard!=room&&PartyCall(l)==YardRoom.Call(l.Yard,2),"the party did not move, all of it, to a yard with seats: "+State(party)+" "+PartyCall(l));
                Check(SteamList(room).Count==10,"the full yard: "+SteamList(room).Count);});
            Test("R918: yards made at the same moment come together - a player alone moves to a party's busier yard; a party alone moves, all of it, to a yard of several parties (those never move)",()=>{
                Setup(5);var s=clients[0];var s2=clients[4];Queue(s,GameModes.SwordFight);Queue(s2,GameModes.SwordFight);Step(20);
                var party=MakeParty(1,3,GameModes.KingRush);var l=party[0];
                Go(s);Go(l);YStep(6);
                Check(s.Yard!=0&&l.Yard!=0&&s.Yard<l.Yard&&party.All(x=>x.Yard==l.Yard),"setup: the party in a newer yard of its own: "+State(clients));
                ulong older=s.Yard,newer=l.Yard;
                YStep(40);
                Check(s.Yard==newer&&party.All(x=>x.Yard==newer)&&!FakeSteam.Lobbies.ContainsKey(older)&&PartyCall(l)==YardRoom.Call(newer,1),
                      "the player alone did not move to the party's busier yard (or the party moved): "+State(clients)+" "+PartyCall(l));
                Check(InYard(s).Count==4&&Agreed(party.Concat(new[]{s}))==l.Self,"four in one yard, its first one simulating it: "+string.Join(",",clients.Select(OwnerSeenBy)));
                // Now the other way round: the party alone in its yard, two players of two parties in another.
                Out(l,true);Out(s);YStep(8);
                Check(clients.All(x=>x.Yard==0),"setup: everybody out");
                Go(s);Go(l);YStep(6);
                ulong mixed=s.Yard,partyYard=l.Yard;
                Check(mixed!=0&&partyYard!=0&&mixed!=partyYard&&party.All(x=>x.Yard==partyYard),"setup: two yards again: "+State(clients));
                FakeSteam.Lobbies[partyYard].Joinable=false;Go(s2);YStep(4);FakeSteam.Lobbies[partyYard].Joinable=true;
                Check(s2.Yard==mixed&&YardData(mixed,"groups")=="2"&&YardData(partyYard,"groups")=="1","setup: two players of two parties in one yard: "+State(clients)+" groups "+YardData(mixed,"groups"));
                YStep(40);
                Check(clients.All(x=>x.Yard==mixed)&&!FakeSteam.Lobbies.ContainsKey(partyYard)&&PartyCall(l)==YardRoom.Call(mixed,2),
                      "the party alone did not move, all of it, to the yard of several parties: "+State(clients)+" "+PartyCall(l));
                Check(InYard(s2).Count==5&&YardData(mixed,"groups")=="3"&&YardData(mixed,"free")=="7","five in one yard: groups "+YardData(mixed,"groups")+" free "+YardData(mixed,"free"));});
            Test("R918: the PC simulating the yard dies (Steam keeps it in the room a while): once most of the others hear it no more they agree on the best machine left, which keeps the yard when Steam drops the dead one",()=>{
                Setup(3);var a=clients[0];var b=clients[1];var c=clients[2];
                a.LocalFitness=100;b.LocalFitness=300;c.LocalFitness=900;
                Queue(a,GameModes.KingRush);Step(20);Queue(b,GameModes.SwordFight);Step(20);Queue(c,GameModes.KingRush);Step(20);
                Go(a);YStep(6);Go(b);Go(c);YStep(8);ulong room=a.Yard;
                Check(Agreed(clients)==a.Self,"setup: a simulates the yard");
                PowerOff(a);YStep(6);
                Check(Agreed(new[]{b,c})==a.Self&&SteamList(room).Contains(a.Self),"the yard left a PC nobody has said is silent");
                As(b,()=>b.YardOwnerSilence(a.Self,1.5f));YStep(2);
                Check(Agreed(new[]{b,c})==a.Self&&Member(room,b,"deaf")=="","a moment's silence counted as silence");
                As(b,()=>b.YardOwnerSilence(a.Self,2.5f));YStep(2);
                Check(Agreed(new[]{b,c})==a.Self&&Member(room,b,"deaf")==a.Self.ToString(),"one of the two not hearing it moved the yard, or did not say so");
                As(c,()=>c.YardOwnerSilence(a.Self,2.5f));YStep(2);
                Check(Agreed(new[]{b,c})==c.Self&&c.YardLead>0&&b.YardLead==0,"the two did not agree on the best machine left: "+OwnerSeenBy(b)+" / "+OwnerSeenBy(c));
                FakeSteam.Crash(a.Self);YStep(6);
                Check(!SteamList(room).Contains(a.Self)&&Agreed(new[]{b,c})==c.Self&&InYard(b).Count==2,"Steam dropping the dead PC moved the yard again");
                Check(Member(room,b,"deaf")==""&&Member(room,c,"deaf")=="","a player gone is still listed as not heard");});
            Test("R918: a PC that froze a moment and is back does not take the yard back; one player's bad line does not move it",()=>{
                Setup(3);var a=clients[0];var b=clients[1];var c=clients[2];
                a.LocalFitness=100;b.LocalFitness=300;c.LocalFitness=900;
                Queue(a,GameModes.KingRush);Step(20);Queue(b,GameModes.SwordFight);Step(20);Queue(c,GameModes.KingRush);Step(20);
                Go(a);YStep(6);Go(b);Go(c);YStep(8);ulong room=a.Yard;
                As(b,()=>b.YardOwnerSilence(a.Self,2.5f));As(c,()=>c.YardOwnerSilence(a.Self,2.5f));YStep(2);
                Check(Agreed(clients)==c.Self&&a.YardLead==0&&c.YardLead>0,"the PC back from its freeze kept the yard, or the others did not move it: "+string.Join(",",clients.Select(OwnerSeenBy)));
                As(c,()=>c.YardHeard(a.Self));
                var seen=new List<ulong>();for(int t=0;t<20;t++){YStep(1);seen.Add(Agreed(clients));}
                Check(seen.All(o=>o==c.Self)&&Member(room,c,"deaf")=="","the yard went back to the PC that froze: "+string.Join(",",seen));
                As(b,()=>b.YardOwnerSilence(c.Self,2.5f));YStep(4);
                Check(Agreed(clients)==c.Self&&Member(room,b,"deaf").Contains(c.Self.ToString()),"one player's bad line moved the yard");});
            Test("R918: two in the yard that stop hearing each other do not swing it to and fro; it stays with the one that has it",()=>{
                Setup(2);var a=clients[0];var b=clients[1];
                Queue(a,GameModes.KingRush);Queue(b,GameModes.SwordFight);Step(20);
                Go(a);YStep(6);Go(b);YStep(8);ulong room=a.Yard;
                Check(b.Yard==room&&Agreed(clients)==a.Self,"setup");
                As(b,()=>b.YardOwnerSilence(a.Self,2.5f));YStep(2);
                Check(Agreed(clients)==b.Self,"the one heard no more kept it");
                As(a,()=>a.YardOwnerSilence(b.Self,2.5f));
                var seen=new List<ulong>();for(int t=0;t<30;t++){YStep(1);seen.Add(Agreed(clients));}
                Check(seen.All(o=>o==b.Self),"the yard swung: "+string.Join(",",seen));
                As(a,()=>a.YardHeard(b.Self));As(b,()=>b.YardHeard(a.Self));YStep(6);
                Check(Agreed(clients)==b.Self&&Member(room,a,"deaf")==""&&Member(room,b,"deaf")=="","the line back: "+Member(room,a,"deaf")+" / "+Member(room,b,"deaf"));});
            Test("R918: the matching called off takes its players out of the yard (a party's call with it); a member that gave up only its own seat goes alone and is not called in again",()=>{
                Setup(4);var other=clients[3];Queue(other,GameModes.SwordFight);Step(20);
                var party=MakeParty(0,3,GameModes.KingRush);var l=party[0];var m1=party[1];var m2=party[2];
                Go(other);YStep(6);ulong room=other.Yard;Go(l);YStep(8);
                Check(party.All(x=>x.Yard==room),"setup: the party in the yard");
                As(m1,m1.Cancel);YStep(8);
                Check(m1.Match==0&&m1.WaitingForParty&&m1.Yard==0&&!m1.YardWanted&&m1.YardOfferNow==SteamSession.YardOffer.None,"the member that gave up its seat is still in the yard: "+State(party));
                Check(l.Yard==room&&m2.Yard==room&&l.Match!=0&&m2.Match==l.Match&&l.Busy,"the rest of the party left with it");
                Out(l);YStep(4);Go(l);YStep(8);
                Check(l.Yard==room&&m1.Yard==0&&!m1.YardWanted&&PartyCall(l)==YardRoom.Call(room,2),"a member that is not matching was called in: "+State(party));
                As(l,l.Cancel);YStep(12);
                Check(party.All(x=>x.Yard==0&&!x.YardWanted&&!x.Busy)&&PartyCall(l)=="","the matching called off left the party in the yard, or its call: "+State(party)+" "+PartyCall(l));
                Check(other.Yard==room&&other.YardWanted&&InYard(other).SequenceEqual(new[]{other.Self}),"the other player was taken out too");});
            Test("R918: the party's leader's PC dies while its party waits: the new leader carries the call on - nobody is pulled in or out - and can call and take the party out",()=>{
                Setup(4);var other=clients[3];Queue(other,GameModes.SwordFight);Step(20);
                var party=MakeParty(0,3,GameModes.KingRush);var l=party[0];var m1=party[1];var m2=party[2];
                Go(other);YStep(6);ulong room=other.Yard;Go(l);YStep(8);
                Out(m1);YStep(4);
                string call=PartyCall(l);
                Check(call==YardRoom.Call(room,1)&&m1.Yard==0&&m2.Yard==room,"setup: m1 back in the lobby, m2 in the yard");
                PowerOff(l);FakeSteam.Crash(l.Self);YStep(10);
                Check(m1.IsLeader&&m1.Match!=0&&m2.Match==m1.Match&&m1.Busy&&m2.Busy,"setup: the party matching on under m1: "+m1.Error);
                Check(PartyCall(m1)==call&&m1.Yard==0&&!m1.YardWanted&&m2.Yard==room,"the new leader's call pulled somebody in or out: "+PartyCall(m1)+" "+State(new[]{m1,m2}));
                Check(m1.YardOfferNow==SteamSession.YardOffer.Browse,"the new leader is not offered the yard");
                Go(m1);YStep(8);
                Check(m1.Yard==room&&PartyCall(m1)==YardRoom.Call(room,2),"the new leader's call did not count on from the old one's: "+PartyCall(m1));
                Out(m1,true);YStep(8);
                Check(m1.Yard==0&&m2.Yard==0&&!m2.YardWanted&&PartyCall(m1)=="","the new leader could not take the party out: "+State(new[]{m1,m2}));});
            Test("R918: a player whose yard scene is not up yet is in the room but not in the yard - nobody draws it, it does not simulate - and does not take the yard over once it is",()=>{
                Setup(2);var a=clients[0];var b=clients[1];
                Queue(a,GameModes.KingRush);Queue(b,GameModes.SwordFight);Step(20);
                Lagging.Add(b.Self);Go(b);YStep(6);Go(a);YStep(8);
                Check(b.Yard!=0&&a.Yard==b.Yard&&!b.YardScene,"setup: b first in the room, its scene still loading");
                Check(InYard(a).SequenceEqual(new[]{a.Self})&&InYard(b).SequenceEqual(new[]{a.Self})&&Agreed(clients)==a.Self,"a player whose scene is not up counts as in the yard");
                Lagging.Clear();YStep(4);
                Check(InYard(a).Count==2&&Agreed(clients)==a.Self,"the slow one took the yard over once its scene was up");});
            Test("R918: a yard of another version, of another build, or with no seat left is never joined",()=>{
                Setup(1);var a=clients[0];Queue(a,GameModes.KingRush);Step(20);
                ulong n=5000;
                foreach(var (key,value) in new[]{("yardv","0"),("build","other"),("free","0")})
                {
                    var stale=new FakeSteam.Lobby{Id=++n,Owner=99,Limit=12,Type=ELobbyType.k_ELobbyTypeInvisible};stale.Members.Add(99);
                    stale.Data["kind"]="yard";stale.Data["protocol"]=SteamSession.Protocol;stale.Data["build"]=a.Build;stale.Data["yardv"]=YardRoom.Version;stale.Data["free"]="11";stale.Data[key]=value;
                    FakeSteam.Lobbies[stale.Id]=stale;
                }
                Go(a);YStep(8);
                Check(a.Yard!=0&&a.Yard<5000&&InYard(a).SequenceEqual(new[]{a.Self}),"it went into a yard it should not have: "+a.Yard);});
            Test("R918: Steam fails to make the yard's room: the player is in the yard alone meanwhile, tries again, and its matching never notices",()=>{
                Setup(1);var a=clients[0];Queue(a,GameModes.KingRush);Step(20);ulong match=a.Match;
                FakeSteam.CreateFails=2;Go(a);YStep(6);
                Check(a.Yard==0&&a.YardWanted&&a.YardScene,"not alone in the yard meanwhile");
                YStep(60);
                Check(a.Yard!=0&&FakeSteam.CreateFails==0,"it did not try again");
                Check(a.Match==match&&a.Busy&&a.Error=="","the matching noticed: "+a.Error);});
            Test("R918: the matching called off while the yard's room is still being looked for or made leaves nothing behind",()=>{
                Setup(1);var a=clients[0];
                for(int wait=1;wait<=2;wait++)
                {
                    Queue(a,GameModes.KingRush);Step(20);
                    Go(a);Step(wait);As(a,a.Cancel);YStep(10);
                    Check(a.Yard==0&&!a.YardWanted&&!a.YardScene&&!FakeSteam.Lobbies.Values.Any(l=>l.Members.Contains(a.Self)&&l.Data.TryGetValue("kind",out var k)&&k=="yard")
                          &&!FakeSteam.Lobbies.Values.Any(l=>l.Members.Contains(a.Self)&&!l.Data.ContainsKey("kind")),"a yard's room was left behind ("+wait+")");
                }});
            Test("R918: a player met in the yard - another match room, another mode - shows the name it chose",()=>{
                Setup(2);var a=clients[0];var b=clients[1];
                a.LocalName="번개 폰";b.LocalName="철벽 룩";
                Queue(a,GameModes.KingRush);Queue(b,GameModes.SwordFight);Step(20);Go(a);YStep(6);Go(b);YStep(8);
                Check(a.Match!=b.Match&&a.Yard==b.Yard&&a.Yard!=0,"setup: two match rooms, one yard");
                string bn=null,an=null;As(a,()=>bn=a.Name(b.Self));As(b,()=>an=b.Name(a.Self));
                Check(bn=="철벽 룩"&&an=="번개 폰","the names from the yard: "+bn+" / "+an);});
            Test("R918: twelve at most in a yard - thirteen going in at odd moments, some at the same moment: one yard of twelve, the thirteenth in one of its own",()=>{
                Setup(13);
                foreach(var c in clients)Queue(c,c.Self%2==0?GameModes.KingRush:GameModes.SwordFight);
                Step(30);
                for(int i=0;i<13;i++){Go(clients[i]);YStep(i%3);}
                YStep(120);
                var rooms=clients.GroupBy(c=>c.Yard).ToList();
                Check(clients.All(c=>c.Yard!=0&&c.YardWanted&&c.Busy),"somebody is not in a yard: "+State(clients));
                Check(rooms.All(g=>SteamList(g.Key).Count<=YardRoom.Capacity&&g.Count()==SteamList(g.Key).Count),"a yard of more than twelve, or Steam lists somebody else in it");
                Check(rooms.Count==2&&rooms.Any(g=>g.Count()==12),"not one yard of twelve and one of one: "+string.Join(" ",rooms.Select(g=>g.Key+":"+g.Count())));
                Check(rooms.All(g=>Agreed(g)!=0&&InYard(g.First()).Count==g.Count()),"a yard whose players do not agree on who simulates it");
                Check(rooms.All(g=>YardData(g.Key,"free")==(YardRoom.Capacity-g.Count()).ToString()),"a yard's seats left are wrong");});
            Test("R918: three parties going at the same moment into a yard with seats for two of them: two get in, whole; the third goes, whole, to another",()=>{
                Setup(15);var solos=clients.Take(6).ToList();
                foreach(var s in solos)Queue(s,GameModes.SwordFight);Step(30);
                foreach(var s in solos){Go(s);YStep(4);}YStep(6);
                ulong room=solos[0].Yard;
                Check(solos.All(s=>s.Yard==room)&&YardData(room,"free")=="6","setup: a yard of six");
                var p1=MakeParty(6,3,GameModes.KingRush);var p2=MakeParty(9,3,GameModes.SwordFight);var p3=MakeParty(12,3,GameModes.KingRush);
                var parties=new[]{p1,p2,p3};var all=p1.Concat(p2).Concat(p3).ToList();
                Go(p1[0]);Go(p2[0]);Go(p3[0]);YStep(20);
                Check(parties.All(p=>p.All(x=>x.Yard!=0&&x.Yard==p[0].Yard)),"a party was split: "+State(all));
                Check(parties.Count(p=>p[0].Yard==room)==2&&SteamList(room).Count==12&&YardData(room,"free")=="0","not two of the parties in the yard of six: "+State(all));
                Check(parties.Where(p=>p[0].Yard!=room).All(p=>SteamList(p[0].Yard).Count==3&&PartyCall(p[0])==YardRoom.Call(p[0].Yard,1)),"the third party's own yard");});
            Test("R918: the game closed in the yard: its seat goes at once and the yard is handed on",()=>{
                Setup(2);var a=clients[0];var b=clients[1];
                Queue(a,GameModes.KingRush);Queue(b,GameModes.SwordFight);Step(20);
                Go(a);YStep(6);Go(b);YStep(8);ulong room=a.Yard;
                Check(b.Yard==room&&Agreed(clients)==a.Self,"setup");
                As(a,a.Dispose);clients.Remove(a);YStep(4);
                Check(SteamList(room).SequenceEqual(new[]{b.Self})&&InYard(b).SequenceEqual(new[]{b.Self})&&OwnerSeenBy(b)==b.Self&&b.YardLead>0,"the closed game is still in the yard: "+State(clients));});
            Test("R918: a member going back to its party's full yard: with its leader there the whole party moves to a yard with seats; with its leader in the lobby it waits in the yard alone and gets in once a seat is free",()=>{
                Setup(14);var solos=clients.Take(9).ToList();var x=clients[12];var y=clients[13];
                foreach(var s in solos)Queue(s,GameModes.SwordFight);Queue(x,GameModes.SwordFight);Queue(y,GameModes.SwordFight);Step(30);
                foreach(var s in solos){Go(s);YStep(4);}YStep(6);
                ulong room=solos[0].Yard;
                var party=MakeParty(9,3,GameModes.KingRush);var l=party[0];var m1=party[1];var m2=party[2];
                Go(l);YStep(10);
                Check(party.All(p=>p.Yard==room)&&SteamList(room).Count==12,"setup: the party in a full yard");
                Out(m1);YStep(4);Go(x);YStep(8);
                Check(m1.Yard==0&&x.Yard==room&&SteamList(room).Count==12,"setup: m1 out, its seat taken: "+State(clients));
                Check(Go(m1),"m1 could not go back");YStep(24);
                Check(party.All(p=>p.Yard!=0&&p.Yard==l.Yard)&&l.Yard!=room&&SteamList(room).Count==10,"with its leader there the party did not move, whole, to a yard with seats: "+State(party));
                ulong second=l.Yard;
                // The leader in the lobby: m1 back in the lobby too, the party's yard filled up again.
                Out(l);Out(m1);YStep(8);   // the leader simulated the party's yard: it stays YardRoom.HandOverSeconds
                Check(m2.Yard==second&&l.Yard==0&&m1.Yard==0,"setup: only m2 in the party's yard: "+State(party));
                FakeSteam.Lobbies[second].Limit=1;   // the yard fills up meanwhile
                Check(Go(m1),"m1 could not go back");YStep(8);
                Check(m1.YardWanted&&m1.YardScene&&m1.Yard==0&&m2.Yard==second&&l.Yard==0,"m1 did not wait in the yard alone: "+State(party));
                FakeSteam.Lobbies[second].Limit=12;YStep(30);
                Check(m1.Yard==second&&m2.Yard==second&&!l.YardWanted,"m1 did not get in once a seat was free: "+State(party));});
            Test("R918: no yard for a room a player made, nor for a player on its way back into a match it left",()=>{
                Setup(3);var a=clients[0];var b=clients[1];var c=clients[2];
                As(a,()=>a.FindMatch(true));Step(10);
                Check(a.Match!=0&&a.PrivateRoom&&a.YardOfferNow==SteamSession.YardOffer.None&&!Go(a)&&!a.YardWanted,"a room a player made offers the yard");
                As(a,a.Cancel);Step(4);
                Duel(b,c);
                As(b,b.Cancel);Step(20);
                Check(b.CanRejoin&&b.YardOfferNow==SteamSession.YardOffer.None&&!Go(b),"a player that may go back into its match is offered the yard");
                As(b,b.Rejoin);Step(2);
                Check(b.YardOfferNow==SteamSession.YardOffer.None&&!Go(b),"a player on its way back into its match is offered the yard");});
            Test("R918: a match found with its players split between the yard and the lobby: every one of them goes to it, and the yard keeps only the others",()=>{
                Setup(5);var party=MakeParty(0,2,GameModes.KingRush);var l=party[0];var m=party[1];var s1=clients[2];var s2=clients[3];var other=clients[4];
                Queue(s1,GameModes.KingRush);Step(20);Queue(s2,GameModes.KingRush);Step(20);Queue(other,GameModes.SwordFight);Step(20);
                Check(s1.Match==l.Match&&s2.Match==l.Match&&l.TeamCount(0)==2&&l.TeamCount(1)==2,"setup: two a side in one Pawn Rush room");
                Go(other);YStep(6);ulong room=other.Yard;Go(l);YStep(8);Go(s1);YStep(8);Out(m);YStep(4);
                Check(l.Yard==room&&s1.Yard==room&&m.Yard==0&&s2.Yard==0&&other.Yard==room,"setup: the match's players split between the yard and the lobby: "+State(clients));
                var manager=clients.First(x=>x.IsManager&&x.Match==l.Match);
                As(manager,manager.StartGame);YStep(10);
                Check(new[]{l,m,s1,s2}.All(x=>x.Started&&x.Match==l.Match&&x.Yard==0&&!x.YardWanted),"not every player of the match went to it: "+State(clients));
                Check(PartyCall(l)==""&&other.Yard==room&&!other.Started&&InYard(other).SequenceEqual(new[]{other.Self})&&OwnerSeenBy(other)==other.Self,"the yard did not keep only the other player");});
            // R962: "a match about to start that does not after all" was a case of the minute's start (a room of even sides
            // a minute old, then a player gone): a room now starts only when it is full, so that test went with it.
            Test("R918: Steam's connection lost for long: the matching ends, and once Steam is back the yard's room is left as well",()=>{
                Setup(2);var a=clients[0];var b=clients[1];
                Queue(a,GameModes.KingRush);Queue(b,GameModes.SwordFight);Step(20);
                Go(a);YStep(6);Go(b);YStep(8);ulong room=a.Yard;
                FakeSteam.LoggedOff.Add(b.Self);YStep(45);
                Check(!b.Busy&&b.Error!="","setup: b's matching ended with Steam gone: "+b.Error);
                FakeSteam.LoggedOff.Remove(b.Self);YStep(10);
                Check(b.Yard==0&&!b.YardWanted&&!b.YardScene&&!SteamList(room).Contains(b.Self),"b is still in the yard: "+State(clients));
                Check(a.Yard==room&&InYard(a).SequenceEqual(new[]{a.Self}),"a's yard");});
            Test("R918: with Steam slow to pass a room's data and its owner on, players going in at odd moments still end up in one yard",()=>{
                Setup(4,i=>{FakeSteam.DataDelay=1f;FakeSteam.OwnerDelay=1f;return new SteamSession();});
                var modes=new[]{GameModes.KingRush,GameModes.SwordFight,GameModes.SwordFight,GameModes.KingRush};
                for(int i=0;i<4;i++)Queue(clients[i],modes[i]);Step(30);
                for(int i=0;i<4;i++){Go(clients[i]);YStep(1+i);}
                YStep(90);
                Check(clients.All(x=>x.Yard!=0&&x.Yard==clients[0].Yard),"they did not end up in one yard: "+State(clients));
                Check(Agreed(clients)!=0&&InYard(clients[2]).Count==4&&clients.All(x=>x.Error==""&&x.Busy),"one yard of four with one simulating it: "+string.Join(",",clients.Select(OwnerSeenBy)));});
            // ---- R1009 (the user 12-05: "매칭을 안돌린 사람이랑 매칭 돌린 사람도 같이 들어 올 수 있게"): the lobby's mode screen
            // has a 연습장 card - a player not matching goes into the same yards as the matching ones and stays until it goes
            // out itself; a player that went in matching still goes back once its matching ends without a match.
            Test("R1009: a player not matching goes into the yard and meets a matching one there; the visit lasts, and the matching one alone goes back when its matching is called off",()=>{
                Setup(2);var idle=clients[0];var busy=clients[1];
                Check(!idle.Busy&&idle.YardOfferNow==SteamSession.YardOffer.Browse,"a player not matching is not offered the yard: "+idle.YardOfferNow);
                Queue(busy,GameModes.KingRush);Step(20);
                Check(Go(busy),"the matching one could not go");YStep(6);ulong room=busy.Yard;
                Check(Go(idle),"the one not matching could not go");YStep(8);
                Check(room!=0&&idle.Yard==room&&idle.YardScene&&idle.YardVisit&&!busy.YardVisit&&InYard(idle).Count==2&&InYard(busy).Count==2,"they did not meet in one yard: "+State(clients));
                Check(idle.YardOfferNow==SteamSession.YardOffer.None&&!idle.Busy&&busy.Busy&&busy.Error=="","in the yard: a button left, or a matching touched");
                YStep(40);
                Check(idle.Yard==room&&idle.YardWanted&&!idle.Busy,"the visit ended by itself: "+State(clients));
                As(busy,busy.Cancel);
                for(int t=0;t<60&&(busy.Yard!=0||OwnerSeenBy(idle)!=idle.Self);t++)YStep(1);
                Check(busy.Yard==0&&!busy.YardWanted&&!busy.Busy,"the matching called off did not take its player out: "+State(clients));
                Check(idle.Yard==room&&idle.YardWanted&&InYard(idle).SequenceEqual(new[]{idle.Self})&&OwnerSeenBy(idle)==idle.Self,"the visitor did not stay and keep the yard: "+State(clients));
                Check(busy.YardOfferNow==SteamSession.YardOffer.Browse,"the one back in the lobby may not visit: "+busy.YardOfferNow);
                Out(idle);YStep(8);
                Check(idle.Yard==0&&!idle.YardWanted&&!idle.YardVisit&&!FakeSteam.Lobbies.ContainsKey(room),"the visitor's own way out left something behind: "+State(clients));});
            Test("R1009: a party not matching goes in with its leader; a matching started and called off from the lobby meanwhile keeps its members in; one back in the lobby has 연습장에서 파티 합류",()=>{
                Setup(3);JoinParty(1,0);JoinParty(2,0);var l=clients[0];var m1=clients[1];var m2=clients[2];
                Check(l.YardOfferNow==SteamSession.YardOffer.Browse&&m1.YardOfferNow==SteamSession.YardOffer.WithLeader&&m2.YardOfferNow==SteamSession.YardOffer.WithLeader,
                      "the offers: "+l.YardOfferNow+" / "+m1.YardOfferNow+" / "+m2.YardOfferNow);
                Check(!Go(m1)&&!m1.YardWanted,"a member went to the yard on its own");
                Check(Go(l),"the leader could not go");YStep(8);ulong room=l.Yard;
                Check(room!=0&&clients.All(x=>x.Yard==room&&x.YardScene&&x.YardVisit&&!x.Busy)&&PartyCall(l)==YardRoom.Call(room,1),"the party did not go in together: "+State(clients)+" "+PartyCall(l));
                YStep(40);
                Check(clients.All(x=>x.Yard==room&&x.YardWanted),"the visit ended by itself: "+State(clients));
                // The leader simulates the yard (the first one there): it says it is going and stays a moment (R918).
                Out(l);for(int t=0;t<30&&l.Yard!=0;t++)YStep(1);
                Check(l.Yard==0&&!l.YardWanted&&m1.Yard==room&&m2.Yard==room&&PartyCall(l)==YardRoom.Call(room,1),"the leader did not go back alone, its party staying, called: "+State(clients)+" "+PartyCall(l));
                Queue(l,GameModes.KingRush);YStep(25);
                Check(clients.All(x=>x.Busy&&x.Match!=0&&x.Match==l.Match),"setup: the party matching from the lobby: "+l.Error);
                Check(m1.Yard==room&&m2.Yard==room&&m1.YardWanted&&m2.YardWanted&&l.Yard==0,"the matching started took the members out, or the leader in: "+State(clients));
                As(l,l.Cancel);YStep(20);
                Check(clients.All(x=>!x.Busy&&x.Match==0),"setup: the matching called off");
                Check(m1.Yard==room&&m2.Yard==room&&m1.YardWanted&&m2.YardWanted&&PartyCall(l)==YardRoom.Call(room,1),"the matching called off took the members on a visit out, or the call: "+State(clients)+" "+PartyCall(l));
                Out(m1);for(int t=0;t<30&&m1.Yard!=0;t++)YStep(1);
                Check(m1.Yard==0&&m1.YardOfferNow==SteamSession.YardOffer.JoinParty,"a member back in the lobby is not offered its party's yard: "+m1.YardOfferNow);
                Check(Go(m1),"it could not go back");YStep(8);
                Check(m1.Yard==room&&m1.YardVisit,"it did not get back to its party: "+State(clients));
                Go(l);YStep(8);
                Check(clients.All(x=>x.Yard==room)&&PartyCall(l)==YardRoom.Call(room,2),"the leader did not get back to its party's yard: "+State(clients));
                Out(l,true);for(int t=0;t<30&&clients.Any(x=>x.Yard!=0);t++)YStep(1);
                Check(clients.All(x=>x.Yard==0&&!x.YardWanted&&!x.YardVisit)&&PartyCall(l)=="","파티와 나가기 did not take the whole party out: "+State(clients)+" "+PartyCall(l));});
            // ---- R1047 (the user 12-09: "광장(연습장)에서도 게임 매칭 잡을 수 있게"): the yard's Esc menu starts a random matching
            // for a visitor leading its party (PracticeYardBootstrap.StartMatching = SetMode + FindMatch, as the lobby's).
            Test("R1047: a visitor starts a random matching from the yard and stays while it runs; called off there it stays; matched, it goes to the match from the yard",()=>{
                Setup(2);var a=clients[0];var b=clients[1];
                Check(Go(a),"the visitor could not go");YStep(8);ulong room=a.Yard;
                Check(room!=0&&a.YardVisit&&!a.Busy,"setup: a visit without a matching: "+State(clients));
                Queue(a,GameModes.KingRush);YStep(20);
                Check(a.Busy&&a.Match!=0&&a.Error==""&&a.Yard==room&&a.YardWanted&&a.YardVisit,"the matching started in the yard took the visitor out: "+State(clients)+" "+a.Error);
                YStep(40);
                Check(a.Busy&&a.Yard==room&&a.YardWanted,"the visit ended while the matching ran: "+State(clients));
                As(a,a.Cancel);YStep(20);
                Check(!a.Busy&&a.Match==0&&a.Yard==room&&a.YardWanted&&a.YardVisit,"the matching called off took the visitor out: "+State(clients));
                Queue(a,GameModes.KingRush);YStep(20);Queue(b,GameModes.KingRush);YStep(20);
                Check(a.Match!=0&&b.Match==a.Match&&a.Yard==room&&b.Yard==0,"setup: the yard's player and the lobby's in one room: "+State(clients));
                var manager=clients.First(x=>x.IsManager&&x.Match==a.Match);
                As(manager,manager.StartGame);YStep(10);
                Check(a.Started&&b.Started&&a.Yard==0&&!a.YardWanted&&!a.YardVisit,"the match did not take the yard's player to it: "+State(clients));});
            // ---- R1009 (the user 12-05: "나머지 커밍 순에 방생성을 넣어줘서 여기는 스크림 방 같은 형식으로 … 친구끼리 6대6을 할
            // 수도 있고 4대4 이런식으로 다양하게"): the mode screen's 방 생성 card makes a room of the size picked on it, three
            // to six a side - the room says it, a PC that joins by its number reads it, a side takes no more; a room made
            // without a size seats six as before, and a size under the party with its bots is the party's.
            Test("R1009: a room made at four a side seats four a side - its size, a joiner's, a side's last seat; without a size six",()=>{
                Setup(2);var maker=clients[0];var guest=clients[1];
                As(maker,()=>maker.FindMatch(true,4));Step();
                Check(maker.Match!=0&&maker.PrivateRoom&&maker.RoomSize==4&&RoomData(maker,"size")=="4","the room was not made at four a side: "+maker.RoomSize+" "+RoomData(maker,"size"));
                As(guest,()=>guest.JoinPrivateMatch(maker.Match));Step(20);
                Check(guest.Match==maker.Match&&guest.RoomSize==4&&guest.QueueSize==4,"the joiner does not read four a side: "+guest.RoomSize);
                int team=maker.Roster[maker.Self].Team;
                for(int i=0;i<8&&maker.CanAddTestBot(team);i++)As(maker,()=>maker.AddTestBot(team));
                Check(maker.TeamCount(team)==4&&!maker.CanAddTestBot(team),"a side of a four-a-side room does not stop at four: "+maker.TeamCount(team));
                Check(maker.CanStartGame,"the room cannot start");
                As(maker,maker.Cancel);Step(10);
                Check(!maker.Busy&&maker.Match==0,"setup: the maker left its room");
                As(maker,()=>maker.FindMatch(true));Step();
                Check(maker.Match!=0&&maker.RoomSize==TeamReservations.TeamSize,"a room made without a size is not six a side: "+maker.RoomSize);});
            Test("R1009: a room made smaller than its party seats the whole party on a side",()=>{
                Setup(3);JoinParty(1,0);JoinParty(2,0);var leader=clients[0];As(leader,()=>leader.SetPartyBots(1));
                As(leader,()=>leader.FindMatch(true,3));Step(20);
                Check(leader.Match!=0&&leader.RoomSize==4,"three people and a bot made a room under four a side: "+leader.RoomSize);
                Check(clients.All(c=>c.Match==leader.Match),"the party did not all go in: "+string.Join(",",clients.Select(c=>c.Match)));});
            // ---- R1023 (the user's 12-07 playtest: "관전석은 N대 N에 포함 안되게"): a room's size does not count its spectators'
            // seats - a party of people bigger than a side keeps the size picked, seated apart on both sides.
            Test("R1023: a party of four people making a room of three a side gets three a side, seated two and two; of five, three and two",()=>{
                Setup(4);JoinParty(1,0);JoinParty(2,0);JoinParty(3,0);var leader=clients[0];
                As(leader,()=>leader.FindMatch(true,3));Step(30);
                Check(leader.Match!=0&&leader.RoomSize==3&&RoomData(leader,"size")=="3","four people made a room that is not three a side: "+leader.RoomSize);
                Check(clients.All(c=>c.Match==leader.Match),"the party did not all go in: "+string.Join(",",clients.Select(c=>c.Match)));
                Check(leader.TeamCount(0)==2&&leader.TeamCount(1)==2&&leader.Spectators.Count==0,"not two and two: "+leader.TeamCount(0)+" "+leader.TeamCount(1)+" spec "+leader.Spectators.Count);
                Check(clients.All(c=>c.Roster.ContainsKey(c.Self)),"someone has no seat");
                Setup(5);for(int i=1;i<5;i++)JoinParty(i,0);leader=clients[0];
                As(leader,()=>leader.FindMatch(true,3));Step(30);
                Check(leader.Match!=0&&leader.RoomSize==3,"five people made a room that is not three a side: "+leader.RoomSize);
                Check(clients.All(c=>c.Match==leader.Match)&&leader.Roster.Count+leader.Spectators.Count==5,"the five are not all placed: "+leader.Roster.Count+" + "+leader.Spectators.Count);});
            // ---- R1011: gaps A, C, D, E and G of the 12-05 matchmaking load simulation, and Sword Fight's four a side ----
            // Gap A: Steam moves a waiting room to the PC it was handed to; a party asks for seats in that very moment, before
            // the new host's first poll has read the last host's books. It used to be answered from empty books, and once the
            // books were read the party's leader sat alone ("seat:") and the seats of the two on their way were gone.
            Test("R1011 (gap A): a waiting room's new host answers no seat request before it has read the last host's books; a party asking in that moment keeps all its seats",()=>{
                Setup(2,i=>{FakeSteam.OwnerDelay=1;return new SteamSession();});
                var maker=clients[0];var heir=clients[1];maker.LocalFitness=500;heir.LocalFitness=900;
                As(maker,()=>maker.FindMatch());Step(20);
                ulong room=maker.Match;Check(room!=0&&maker.IsHost&&!maker.PrivateRoom,"setup: the maker's public waiting room");
                // A modified client's party of three: 77 in Steam's room, 78 and 79 on their way.
                FakeSteam.Lobbies[room].Members.Add(77);
                byte[] ask=System.Text.Encoding.UTF8.GetBytes("{\"kind\":\"reserve\",\"ticket\":\"t77\",\"party\":77,\"members\":[77,78,79]}");
                As(heir,()=>heir.FindMatch());
                int since=-1,asked=0;
                for(int t=0;t<120&&(since<0||t-since<15);t++)
                {
                    // From the moment the maker has handed the room on while Steam still has it as the owner, 77 asks every step.
                    if(since<0&&maker.Host==heir.Self&&FakeSteam.Lobbies[room].Owner==maker.Self)since=t;
                    if(since>=0&&asked<12){FakeSteam.User=77;SteamMatchmaking.SendLobbyChatMsg(new CSteamID(room),ask,ask.Length);asked++;}
                    Step(1);
                }
                Check(since>=0,"setup: the room was not handed on with Steam behind: host "+maker.Host+" owner "+FakeSteam.Lobbies[room].Owner);
                Check(heir.IsHost&&Owner(heir)==heir.Self&&RoomData(heir,"grant_77")=="t77|ok","the party got no seats: '"+RoomData(heir,"grant_77")+"'");
                string books=RoomData(heir,"resv");
                Check(books.Contains("\"members\":[77,78,79]")&&!books.Contains("seat:77"),"the party's seats shrank to its leader's: "+books);});
            // Gap C: a member following its leader is turned away by Steam for a moment (leaders without seats came in to ask).
            Test("R1011 (gap C): a party member Steam turns away for a moment tries again and gets in; the party's matching goes on",()=>{
                Setup(2);JoinParty(1,0);var leader=clients[0];var member=clients[1];
                Pause(member);As(leader,()=>leader.FindMatch(true));Step(3);
                ulong room=leader.Match;Check(room!=0,"setup: the leader's room");
                FakeSteam.Lobbies[room].Limit=1;Resume();Step(12);
                Check(member.Match==0&&member.Error==""&&leader.Match==room&&leader.Searching&&leader.Error=="","the party gave up while Steam was full: "+member.Error+" / "+leader.Status);
                FakeSteam.Lobbies[room].Limit=12+SteamSession.SpectatorSeats;Step(12);
                Check(member.Match==room&&leader.Roster.Count==2&&member.Roster.Count==2&&leader.Error==""&&member.Error=="","the member did not get in once there was room: "+member.Match+" "+member.Error);});
            Test("R1011 (gap C): a party member Steam keeps turning away gives up after 20 s, and its leader says it could not get in - not that it cancelled",()=>{
                Setup(2);JoinParty(1,0);var leader=clients[0];var member=clients[1];
                Pause(member);As(leader,()=>leader.FindMatch(true));Step(3);
                ulong room=leader.Match;Check(room!=0,"setup: the leader's room");
                FakeSteam.Lobbies[room].Limit=1;Resume();Step(60);
                Check(member.Match==0&&member.Error==""&&leader.Match==room,"setup: still trying at 18 s: "+member.Error);
                Step(20);
                Check(clients.All(c=>c.Match==0&&!c.Searching&&c.Party==leader.Party),"the party did not stop: "+leader.Match+" "+member.Match);
                Check(leader.Status=="파티원이 경기에 들어가지 못해 매칭을 멈췄습니다.","the leader's line: "+leader.Status);});
            // Gap E: a room a player made seats twelve and four spectators, and Steam lists all sixteen.
            Test("R1011 (gap E): in a room a player made, the thirteenth and fourteenth people in Steam's room are heard and get spectators' seats",()=>{
                Setup(14);var maker=clients[0];
                As(maker,()=>maker.FindMatch(true));Step();
                foreach(var c in clients.Skip(1)){var x=c;As(x,()=>x.JoinPrivateMatch(maker.Match));Step(6);}
                Step(20);
                Check(maker.Roster.Count==12&&clients.All(c=>c.Match==maker.Match&&c.Error==""),"setup: twelve seated, nobody turned out: "+maker.Roster.Count+" "+string.Join(",",clients.Where(c=>c.Error!="").Select(c=>c.Self+":"+c.Error)));
                var late=clients.Skip(12).ToList();
                Check(late.All(c=>c.SeatOf(c.Self)==2)&&maker.Spectators.Count==2,"those past twelve have no seats: "+string.Join(",",late.Select(c=>c.SeatOf(c.Self)))+" spectators "+maker.Spectators.Count);});
            // Gap G: the waiting room's answers to seat requests (grant_<leader>) of those no longer in it go.
            Test("R1011 (gap G): a waiting room forgets its answer to one who asked and left once its seats go; one still in the room keeps its answer",()=>{
                Setup(1);var maker=clients[0];As(maker,()=>maker.FindMatch());Step(20);
                ulong room=maker.Match;Check(room!=0&&maker.IsHost,"setup: a public waiting room");
                var lobby=FakeSteam.Lobbies[room];lobby.Members.Add(77);lobby.Members.Add(88);
                Check(Ask(maker,77,"t77",77)=="t77|ok"&&Ask(maker,88,"t88",88,89)=="t88|ok","setup: two answers");
                lobby.Members.Remove(88);   // 88 asked for itself and 89 and went; the seats stand their 25 s
                Step(20);
                Check(RoomData(maker,"grant_77")=="t77|ok"&&RoomData(maker,"grant_88")=="t88|ok","an answer went while its seats still stood");
                Step(90);
                Check(RoomData(maker,"grant_77")=="t77|ok"&&RoomData(maker,"grant_88")=="","the answer of one who left stayed: '"+RoomData(maker,"grant_88")+"'");});
            // Gap D: [3,1,1] v [1,1,1,1,1] at six a side, and a party of two.
            Test("R1011 (gap D): a public room moves a whole party across so a party of two that fits neither side sits down; the room fills and starts",()=>{
                Setup(12);var three=MakeParty(0,3,GameModes.KingRush);ulong room=three[0].Match;
                foreach(var s in clients.Skip(3).Take(7)){Queue(s,GameModes.KingRush);Step(20);}
                var host=three[0];
                Check(clients.Take(10).All(c=>c.Match==room)&&host.TeamCount(0)==5&&host.TeamCount(1)==5,"setup: ten in the room, five a side: "+host.TeamCount(0)+" v "+host.TeamCount(1));
                Check(RoomData(host,"fit")=="2","the room does not say it seats a party of two: "+RoomData(host,"fit"));
                JoinParty(11,10);var pair=clients.Skip(10).ToList();Queue(pair[0],GameModes.KingRush);Step(40);
                Check(clients.All(c=>c.Match==room&&c.Started),"the party of two did not sit down, or the room did not start: "+string.Join(",",clients.Select(c=>c.Match)));
                int t3=host.Roster[three[0].Self].Team;
                Check(three.All(c=>host.Roster[c.Self].Team==t3)&&host.Roster[pair[0].Self].Team==host.Roster[pair[1].Self].Team,"a party was split");
                Check(host.TeamCount(0)==6&&host.TeamCount(1)==6,"the sides: "+host.TeamCount(0)+" v "+host.TeamCount(1));});
            // (R1037: rooms gather into the fuller one - it was the older one - so the party alone in the older room goes to
            // the newer room once the single player has made that one the fuller.)
            Test("R1011 (gap D): parties in two waiting rooms gather, whole, into the fuller one, and it starts",()=>{
                Setup(6);JoinParty(1,0);JoinParty(3,2);
                var x=clients[0];var y=clients[2];var s1=clients[4];var s2=clients[5];
                foreach(var c in new[]{x,y,s1,s2}){var l=c;As(l,()=>l.SetSize(3));}
                Queue(x,GameModes.KingRush);Queue(y,GameModes.KingRush);Step(20);
                ulong a=x.Match,b=y.Match;
                Check(a!=0&&b!=0&&a<b&&clients[1].Match==a&&clients[3].Match==b,"setup: two rooms made at the same moment: "+a+" "+b);
                // The older room shut to newcomers for a while: the player alone goes into the newer one, with a party in it.
                FakeSteam.Lobbies[a].Joinable=false;Queue(s1,GameModes.KingRush);Step(8);if(FakeSteam.Lobbies.TryGetValue(a,out var older))older.Joinable=true;
                Check(s1.Match==b&&y.Match==b&&x.Match==a,"setup: [2] in the older room, [2] v [1] in the newer: "+s1.Match+" "+y.Match+" "+x.Match);
                Queue(s2,GameModes.KingRush);
                for(int t=0;t<200&&!clients.All(c=>c.Started);t++)Step(1);
                Check(clients.All(c=>c.Match==b&&c.Started),"the rooms did not gather and start: "+string.Join(",",clients.Select(c=>c.Match+(c.Started?"s":""))));
                Check(x.Roster[x.Self].Team==x.Roster[clients[1].Self].Team&&x.Roster[y.Self].Team==x.Roster[clients[3].Self].Team,"a party was split");});
            // The user 12-05: "소드 파이트는 4대4 고정". The mode screen picks four a side; a party (with its bots) bigger than that is
            // told why, here as well as on screen, and may still make a room of its own.
            Test("R1011: a party of five reads that Sword Fight's random matching takes parties of up to four, and may make a Sword Fight room of its own",()=>{
                Setup(5);for(int i=1;i<5;i++)JoinParty(i,0);var leader=clients[0];
                As(leader,()=>leader.SetMode(GameModes.SwordFight.Key));Step();
                As(leader,()=>leader.FindMatch());Step();
                Check(!leader.Busy&&leader.Match==0&&leader.TooBigForMode&&leader.Error=="소드 파이트 매칭은 4명까지인 파티만 할 수 있습니다.","a party of five went into Sword Fight's random matching: "+leader.Error);
                As(leader,()=>leader.FindMatch(true));Step(20);
                Check(leader.Match!=0&&leader.PrivateRoom&&leader.Error==""&&clients.All(c=>c.Match==leader.Match),"a party of five could not make a Sword Fight room of its own: "+leader.Error);});
            Test("R1011: four and a bot are five for Sword Fight's random matching; four alone go",()=>{
                Setup(4);for(int i=1;i<4;i++)JoinParty(i,0);var leader=clients[0];
                As(leader,()=>leader.SetMode(GameModes.SwordFight.Key));As(leader,()=>leader.SetPartyBots(1));Step();
                As(leader,()=>leader.FindMatch());Step();
                Check(!leader.Busy&&leader.TooBigForMode&&leader.Error=="소드 파이트 매칭은 4명까지인 파티만 할 수 있습니다.","four and a bot went in: "+leader.Error);
                As(leader,()=>leader.SetPartyBots(0));As(leader,()=>leader.FindMatch());Step(20);
                Check(leader.Busy&&!leader.TooBigForMode&&leader.Error=="","four alone could not match: "+leader.Error);});
            // ---- R1037: gaps K, L, M, N, J and I of the 12-09 matchmaking load simulation (SESSION §15 · §16) ----
            // Gap K: a waiting room changes hands; within the 3 s its new host holds the seats the last host gave (R689), a
            // seated player calls its matching off and the last seat fills. The room used to start with the leaver among
            // its starters - a side one short.
            Test("R1037 (gap K): a waiting room that has just changed hands does not start while it holds the seat of someone who left; it starts once it is really full",()=>{
                Setup(6,i=>{FakeSteam.OwnerDelay=2;return new SteamSession();});
                foreach(var c in clients){var l=c;l.LocalFitness=400;As(l,()=>l.SetSize(3));}
                var maker=clients[0];var leaver=clients[1];var best=clients[4];var late=clients[5];maker.LocalFitness=500;best.LocalFitness=900;
                foreach(var c in clients.Take(4)){Queue(c,GameModes.KingRush);Step(20);}
                ulong room=maker.Match;Check(room!=0&&clients.Take(4).All(c=>c.Match==room)&&maker.IsHost&&maker.Roster.Count==4,"setup: four of six seated in the maker's room");
                Queue(best,GameModes.KingRush);
                for(int t=0;t<120&&!(best.Match==room&&best.IsHost);t++)Step(1);
                for(int t=0;t<40&&Owner(best)!=best.Self;t++)Step(1);
                Step(1);
                Check(best.IsHost&&Owner(best)==best.Self&&best.Roster.Count==5,"setup: the room is the better PC's, five seated: "+best.Roster.Count);
                // Inside the hold: one of the seated leaves, and the sixth player comes for the last seat.
                As(leaver,leaver.Cancel);Queue(late,GameModes.KingRush);
                Step(8);
                Check(clients.All(c=>!c.Started)&&RoomData(best,"starters")=="","the room started with the leaver's seat counted: starters "+RoomData(best,"starters"));
                Step(20);
                Check(clients.All(c=>!c.Started)&&late.Match==room&&best.Roster.Count==5&&best.Roster.ContainsKey(late.Self)&&!best.Roster.ContainsKey(leaver.Self),
                      "after the hold: five seated without the leaver, not started: "+best.Roster.Count+" "+string.Join(",",clients.Select(c=>c.Match+(c.Started?"s":""))));
                Queue(leaver,GameModes.KingRush);
                for(int t=0;t<120&&!clients.All(c=>c.Started);t++)Step(1);
                Check(clients.All(c=>c.Match==room&&c.Started)&&best.Roster.Count==6,"the room did not start once six were really in it: "+string.Join(",",clients.Select(c=>c.Match+(c.Started?"s":""))));});
            // Gap L: a host alone on its room's roster used to move on to an older room although a party had just come into
            // Steam's room to ask for seats.
            Test("R1037 (gap L): a host alone on its roster does not move on to another room while someone else is in Steam's room; once they are gone it does",()=>{
                Setup(2);var x=clients[0];var y=clients[1];
                Queue(x,GameModes.KingRush);Queue(y,GameModes.KingRush);Step(10);
                ulong a=x.Match,b=y.Match;
                Check(a!=0&&b!=0&&a<b&&x.IsHost&&y.IsHost,"setup: two rooms made at the same moment: "+a+" "+b);
                FakeSteam.Lobbies[b].Members.Add(77);   // came in, has not asked for its seat yet
                Step(80);
                Check(y.Match==b&&x.Match==a&&y.Error==""&&y.Searching,"the host left a newcomer behind in its room: "+y.Match+" "+y.Error);
                FakeSteam.Lobbies[b].Members.Remove(77);
                for(int t=0;t<120&&y.Match!=a;t++)Step(1);
                Step(10);
                Check(y.Match==a&&x.Match==a&&x.Roster.Count==2&&y.Error=="","the rooms did not gather once the newcomer had gone: "+x.Match+" "+y.Match+" "+y.Error);});
            // Gap M: a member that cannot get into the party's room. The party's matching used to stop
            // ("파티원이 경기에 들어가지 못해 매칭을 멈췄습니다.") and the players pressed 매칭 again.
            Test("R1037 (gap M): a party whose member could not get into its room looks for another room by itself, and the member follows",()=>{
                Setup(2);JoinParty(1,0);var leader=clients[0];var member=clients[1];
                Pause(member);Queue(leader,GameModes.KingRush);Step(20);
                ulong room=leader.Match;Check(room!=0&&leader.IsHost&&!leader.PrivateRoom,"setup: the leader's public waiting room");
                FakeSteam.Lobbies[room].Limit=1;Resume();
                string line="";
                for(int t=0;t<120&&leader.Match==room;t++){Step(1);if(leader.Match!=room)line=leader.Status;}
                Check(leader.Match!=room&&leader.Searching&&leader.Error==""&&line=="파티원이 들어오지 못해 다시 찾는 중...","the leader did not search again by itself: match "+leader.Match+" searching "+leader.Searching+" '"+line+"' "+leader.Error);
                for(int t=0;t<120&&!(leader.Match!=0&&member.Match==leader.Match&&leader.Roster.Count==2);t++)Step(1);
                Check(leader.Match!=0&&leader.Match!=room&&member.Match==leader.Match&&leader.Roster.Count==2&&member.Roster.ContainsKey(member.Self)&&leader.Error==""&&member.Error=="",
                      "the party did not come together in another room: "+leader.Match+" "+member.Match+" '"+leader.Error+"' '"+member.Error+"'");});
            Test("R1037 (gap M): after "+SteamSession.AutoRetries+" searches of its own for a member that never gets in, the party's matching stops with the line; a new press starts the count again",()=>{
                Setup(2);JoinParty(1,0);var leader=clients[0];var member=clients[1];
                FakeSteam.Denied.Add(member.Self);int lines=UnityEngine.Debug.Lines.Count;
                Queue(leader,GameModes.KingRush);
                for(int t=0;t<600&&leader.Searching;t++)Step(1);
                int again=UnityEngine.Debug.Lines.Skip(lines).Count(l=>l.Contains("방에서 나와 다시 찾음("));
                Check(!leader.Searching&&leader.Match==0&&leader.Status=="파티원이 경기에 들어가지 못해 매칭을 멈췄습니다."&&again==SteamSession.AutoRetries,
                      "the party's matching: searching "+leader.Searching+", searched again "+again+" times, '"+leader.Status+"'");
                FakeSteam.Denied.Clear();Step(4);
                As(leader,()=>leader.FindMatch());
                for(int t=0;t<120&&!(leader.Match!=0&&member.Match==leader.Match&&leader.Roster.Count==2);t++)Step(1);
                Check(leader.Searching&&member.Match==leader.Match&&leader.Roster.Count==2&&leader.Error=="","pressing 매칭 again did not seat the party: "+leader.Match+" "+member.Match+" '"+leader.Error+"'");});
            // Gap N: the waiting line read "/12명" whatever the room's size.
            Test("R1037 (gap N): the waiting line counts the room's own seats - 8 for Sword Fight's four a side, 6 for three a side, 12 for six",()=>{
                Setup(3);var sword=clients[0];var three=clients[1];var six=clients[2];
                As(three,()=>three.SetSize(3));As(sword,()=>sword.SetSize(4));
                Queue(sword,GameModes.SwordFight);Queue(three,GameModes.KingRush);Queue(six,GameModes.KingRush);
                Step(60);
                Check(sword.Match!=0&&three.Match!=0&&six.Match!=0&&sword.Match!=three.Match&&three.Match!=six.Match,"setup: three rooms: "+sword.Match+" "+three.Match+" "+six.Match);
                Check(sword.Status=="매칭 중 (8명 중 1명)"&&three.Status=="매칭 중 (6명 중 1명)"&&six.Status=="매칭 중 (12명 중 1명)","the waiting lines: '"+sword.Status+"' '"+three.Status+"' '"+six.Status+"'");});
            // Gaps J and I: with a few rooms to choose from a searcher goes to the fullest (it was the oldest), and rooms
            // gather into the fuller one (it was into the older one, whatever it held).
            Test("R1037 (gaps J, I): of two waiting rooms a searcher goes into the fuller, not the older, and the older room's player follows there",()=>{
                Setup(4);JoinParty(2,1);var solo=clients[0];var pair=clients[1];var late=clients[3];
                Queue(solo,GameModes.KingRush);Queue(pair,GameModes.KingRush);Step(12);
                ulong a=solo.Match,b=pair.Match;
                Check(a!=0&&b!=0&&a<b&&clients[2].Match==b&&pair.Roster.Count==2,"setup: one player in the older room, a party of two in the newer: "+a+" "+b);
                Queue(late,GameModes.KingRush);Step(8);
                Check(late.Match==b,"the searcher went into room "+late.Match+", not the fuller "+b);
                for(int t=0;t<200&&solo.Match!=b;t++)Step(1);
                Step(10);
                Check(clients.All(c=>c.Match==b&&c.Error=="")&&pair.Roster.Count==4,"the rooms did not gather in the fuller one: "+string.Join(",",clients.Select(c=>c.Match)));});
            // Gap I: {2 | 3} and {3} at three a side - eight people, a full match's worth among them, and no way together: the
            // three alone do not fit the room of five, and nobody leaves a fuller room for an emptier one. After the room of
            // five has stood still for a while its party of three goes sideways and fills the other room.
            Test("R1037 (gap I): a waiting room that stands still lets a party go to another room; the leftover parties make a full match",()=>{
                Setup(8);foreach(int i in new[]{0,2,5}){var l=clients[i];As(l,()=>l.SetSize(3));}
                var two=MakeParty(0,2,GameModes.KingRush);ulong a=two[0].Match;
                var first=MakeParty(2,3,GameModes.KingRush);
                var second=MakeParty(5,3,GameModes.KingRush);ulong b=second[0].Match;
                Check(first[0].Match==a&&b!=a&&two[0].IsHost&&second[0].IsHost,"setup: [2 | 3] in one room and [3] in another: "+a+" "+first[0].Match+" "+b);
                Step(100);
                Check(clients.All(c=>!c.Started)&&first.All(c=>c.Match==a)&&second.All(c=>c.Match==b),"the rooms changed before any had stood still for "+SteamSession.StaleAfter+" s: "+string.Join(",",clients.Select(c=>c.Match)));
                for(int t=0;t<400&&!second.All(c=>c.Started);t++)Step(1);
                Step(10);
                Check(first.Concat(second).All(c=>c.Match==b&&c.Started)&&two.All(c=>c.Match==a&&!c.Started&&c.Error==""),
                      "the two parties of three did not make a match: "+string.Join(",",clients.Select(c=>c.Match+(c.Started?"s":""))));
                var host=second[0];int t1=host.Roster[first[0].Self].Team,t2=host.Roster[second[0].Self].Team;
                Check(t1!=t2&&first.All(c=>host.Roster[c.Self].Team==t1)&&second.All(c=>host.Roster[c.Self].Team==t2),"a party was split");});
            // ---- R1138: gap P of the 12-22 matchmaking load simulation (SESSION §18) ----
            // A party calls its matching off and searches again a moment later, back into the room it left. The room still has it
            // seated: its host was one of them, and what a room's owner writes on its way out is lost (Steam takes room data
            // from the owner only: FakeSteam.DataDelay). The leader took its old place on the roster for its seat and called its
            // party in; the next host then gave up the old seat of a member its Steam did not list yet, the member left with
            // "예약이 해제되었거나 파티원 연결이 끊겼습니다" and the leader went on alone.
            // The room: a player who made it (Steam gives it to that one when its owner leaves), the next best PC, and a party of
            // `size`; `more` players still in the lobby. `host`: whose PC hosts it - 0 the party's leader, 1 a member, 2 the next
            // best PC. `side`: seats a side; `made`: a room a player made, come to by its number.
            Func<int,int,int,int,bool,List<SteamSession>> gapRoom=(size,host,more,side,made)=>{
                Setup(2+size+more,i=>{FakeSteam.DataDelay=.5f;FakeSteam.OwnerDelay=1;return new SteamSession();});
                foreach(var c in clients){var l=c;l.LocalFitness=400+(int)l.Self;As(l,()=>l.SetSize(side));}
                var maker=clients[0];var next=clients[1];var party=clients.Skip(2).Take(size).ToList();var best=host==2?next:party[host];best.LocalFitness=900;
                if(!made){Queue(maker,GameModes.KingRush);Step(20);Queue(next,GameModes.KingRush);Step(25);MakeParty(2,size,GameModes.KingRush);}
                else
                {
                    As(maker,()=>maker.FindMatch(true,side));Step(10);As(next,()=>next.JoinPrivateMatch(maker.Match));Step(20);
                    for(int i=1;i<size;i++)JoinParty(2+i,2);
                    As(party[0],()=>party[0].JoinPrivateMatch(maker.Match));Step(25);
                }
                Step(20);
                Check(maker.Match!=0&&clients.Take(2+size).All(c=>c.Match==maker.Match&&maker.SeatOf(c.Self)>=0)&&best.IsHost&&Owner(best)==best.Self,"setup: all in one room, the best PC hosting and owning it");
                return party;};
            // The party together: in one room, on each other's rosters, on one side.
            Func<List<SteamSession>,bool> together=party=>party.All(c=>c.Match!=0&&c.Match==party[0].Match&&c.Error==""&&party.All(o=>c.Roster.ContainsKey(o.Self)))
                &&party.Select(c=>party[0].Roster[c.Self].Team).Distinct().Count()==1;
            // Within 30 s, and for 4.5 s on end (a roster of before can name everyone for a moment); in `room` when one is given, the
            // two who stayed there still in it and seeing them.
            Action<List<SteamSession>,ulong,string,Action> sits=(party,room,what,step)=>{
                int stood=0;for(int t=0;t<100&&stood<15;t++){step();stood=together(party)?stood+1:0;}
                Check(stood>=15,what+"the party is not together: "+string.Join(" ",party.Select(c=>c.Self+":"+c.Match+"/"+c.Roster.Count)));
                Check(room==0||(party[0].Match==room&&clients.Take(2).All(c=>c.Match==room&&c.Error==""&&party.All(o=>c.Roster.ContainsKey(o.Self)))),
                      what+"the party or the others lost the room "+room+": "+string.Join(" ",clients.Select(c=>c.Match)));};
            Action plain=()=>Step(1);
            // `ticks`: how many steps (0.3 s) until the leader searches again. `late`: how long the Steam of the two who stay takes to
            // list one who comes in.
            // `atOnce`: the leader is out in the same moment (its host being asked first gives the room time to write it down: R1150).
            Action<int,int,int,float,bool> cameBack=(size,host,ticks,late,atOnce)=>{
                var party=gapRoom(size,host,0,6,false);var leader=party[0];ulong room=leader.Match;
                CallOff(leader,atOnce);
                var inside=new HashSet<ulong>(FakeSteam.Lobbies[room].Members);var unseen=new List<KeyValuePair<float,ulong>>();
                Action one=()=>{
                    Step(1);FakeSteam.Lobby l;if(late<=0||!FakeSteam.Lobbies.TryGetValue(room,out l))return;
                    float now=UnityEngine.Time.realtimeSinceStartup;
                    foreach(ulong id in l.Members.Where(m=>!inside.Contains(m)))
                    {foreach(var c in clients.Take(2))FakeSteam.Unseen.Add((c.Self,id));unseen.Add(new KeyValuePair<float,ulong>(now+late-.01f,id));}
                    inside=new HashSet<ulong>(l.Members);
                    foreach(var u in unseen.Where(u=>now>=u.Key).ToList()){unseen.Remove(u);foreach(var c in clients.Take(2))FakeSteam.Unseen.Remove((c.Self,u.Value));}};
                for(int t=0;t<ticks;t++)one();
                As(leader,()=>leader.FindMatch());
                sits(party,room,"a party of "+size+" back after "+(ticks*.3).ToString("0.0")+" s, listed "+late.ToString("0.0")+" s late"+(atOnce?", out at once: ":": "),one);
                foreach(var c in clients.ToArray())As(c,c.Dispose);};
            foreach(int who in new[]{1,0,2}){int host=who;
            Test("R1138 (gap P): a party that calls its matching off and searches again is together in the room it left - "+(host==0?"its leader":host==1?"a member":"another PC")+" had hosted it",()=>{
                foreach(int size in new[]{2,3,4,1})foreach(int ticks in new[]{3,10,11,13,15,33})foreach(float late in size==2?new[]{.9f,.3f,0}:new[]{.9f})
                    if(host==2||size>host)foreach(bool atOnce in new[]{true,false})cameBack(size,host,ticks,late,atOnce);});}
            Test("R1138 (gap P): a member whose game stands still while its party comes back gets its seat as well",()=>{
                foreach(bool atOnce in new[]{true,false})foreach(int host in new[]{1,0,2}){
                    var party=gapRoom(3,host,0,6,false);var leader=party[0];ulong room=leader.Match;
                    CallOff(leader,atOnce);Step(10);Pause(party[2]);As(leader,()=>leader.FindMatch());Step(40);
                    Check(leader.Match==room&&party[1].Match==room&&party[2].Match==0,"setup: two of the three are back ("+host+"): "+leader.Match+" "+party[1].Match);
                    Resume();sits(party,room,"a member 12 s late ("+host+"): ",plain);
                    // Still in the room when its leader is back: the seats are given once it has left as well (it would lose its new
                    // one on its way out).
                    party=gapRoom(3,host,0,6,false);leader=party[0];room=leader.Match;
                    if(atOnce)CallOff(leader,true);else As(leader,leader.Cancel);
                    Pause(party[1]);for(int t=0;t<15&&leader.Leaving;t++)Step(1);Step(2);As(leader,()=>leader.FindMatch());Step(10);
                    Check(leader.Match==room&&party[1].Match==room&&party[2].Match==0,"setup: one of them never left the room ("+host+"): "+leader.Match+" "+party[2].Match);
                    Resume();sits(party,room,"a member still in the room ("+host+"): ",plain);}});
            // The room's record still names the leader its host: nobody has stepped in yet (their games stand still for a moment).
            // It had no books then, and closed the room under everybody once Steam gave it the room.
            Test("R1138 (gap P): a leader back in a room that still names it the host takes the room up again, and nobody loses it",()=>{
                foreach(int away in new[]{2,4,8}){
                    var party=gapRoom(2,0,0,6,false);var leader=party[0];ulong room=leader.Match;
                    As(leader,leader.Cancel);Pause(clients[0],clients[1]);Step(away);As(leader,()=>leader.FindMatch());Step(3);
                    Check(leader.Match==room&&RoomData(leader,"host")==leader.Self.ToString()&&Owner(leader)!=leader.Self,"setup: the room names the leader its host and is another's");
                    clients.InsertRange(0,Paused);Paused.Clear();
                    sits(party,room,"back after "+(away*.3).ToString("0.0")+" s: ",plain);}});
            // Three a side, four in it when the party calls off; two more come, and a third at the moment the party searches: one
            // seat is left, and the party goes to a room of its own, whole.
            Test("R1138 (gap P): the room fills up while the party is away: the party goes elsewhere, together",()=>{
                foreach(bool atOnce in new[]{true,false})foreach(int ticks in new[]{20,24}){
                    var party=gapRoom(2,1,3,3,false);var leader=party[0];ulong room=leader.Match;
                    CallOff(leader,atOnce);Step(ticks);
                    for(int i=4;i<6;i++){Queue(clients[i],GameModes.KingRush);Step(12);}
                    Queue(clients[6],GameModes.KingRush);Step(1);As(leader,()=>leader.FindMatch());
                    sits(party,0,"",plain);
                    Check(leader.Match!=room&&new[]{0,1,4,5,6}.All(i=>clients[i].Match==room&&clients[i].Error==""&&clients[i].Roster.Count==5),
                          "the five in the room lost it, or the party is in it: "+string.Join(" ",clients.Select(c=>c.Match+"/"+c.Roster.Count)));}});
            // Three a side, the leader's PC hosting, and a better PC on its way in as the party calls off: the room goes to one host
            // and right away to the next, and the leader comes back in between, answered by neither. The last host's Steam had not
            // listed the member for longer than the hold: it gave up that seat at once, two more players took what was left, and the
            // room started with the leader alone, in its old seat (LeaderHere).
            Test("R1138 (gap P): a room that changes hands twice while the party comes back keeps both its seats, and starts with both",()=>{
                foreach(var at in new[]{new[]{5,4,6},new[]{5,14,16},new[]{7,10,12},new[]{12,4,6},new[]{12,12,12}}){
                    var party=gapRoom(2,0,3,3,false);var leader=party[0];ulong room=leader.Match;clients[4].LocalFitness=2000;
                    for(int t=-3;t<at[2]+40;t++){
                        if(t==-3)Queue(clients[4],GameModes.KingRush);if(t==0)As(leader,leader.Cancel);if(t==at[0])As(leader,()=>leader.FindMatch());
                        if(t==at[1])Queue(clients[5],GameModes.KingRush);if(t==at[2])Queue(clients[6],GameModes.KingRush);
                        Step(1);}
                    Check(clients.Take(5).All(c=>c.Match==room&&c.Started&&c.Error==""&&c.Roster.Count==6)&&together(party)&&clients.Skip(5).Count(c=>c.Match==room&&c.Started)==1&&clients.All(c=>c.Match!=0&&c.Error==""),
                          "back after "+(at[0]*.3).ToString("0.0")+" s, the others in at "+at[1]+" and "+at[2]+": "+string.Join(" ",clients.Select(c=>c.Match+(c.Started?"s":"")+"/"+c.Roster.Count)));}});
            // Called off a second time once it has its seats back, its members still on the way in: the room keeps those seats 25 s
            // and is full but for them. The party finds them (KeepsOurSeats); it opened a room of its own, and neither filled up.
            Test("R1138 (gap P): a party that calls off again before all of it is back finds the seats the room keeps for it",()=>{
                foreach(bool atOnce in new[]{true,false})foreach(int size in new[]{2,3})foreach(int ticks in new[]{2,5,20}){
                    var party=gapRoom(size,2,4-size,3,false);var leader=party[0];ulong room=leader.Match;
                    CallOff(leader,atOnce);Step(10);for(int i=2+size;i<6;i++)Queue(clients[i],GameModes.KingRush);Step(15);
                    var others=clients.Where(c=>!party.Contains(c)).ToList();string what="a party of "+size+" back "+(ticks*.3).ToString("0.0")+" s after the second time: ";
                    Check(others.All(c=>c.Match==room&&!c.Started&&c.Roster.Count==6-size),what+"setup: the others are not in the room: "+string.Join(" ",clients.Select(c=>c.Match+"/"+c.Roster.Count)));
                    As(leader,()=>leader.FindMatch());for(int t=0;t<40&&RoomData(others[0],"fit")!="0";t++)Step(1);
                    Check(RoomData(others[0],"fit")=="0"&&leader.Match==room&&party.Skip(1).All(c=>c.Match==0),what+"setup: the party has no seats, or its members are in: "+string.Join(" ",clients.Select(c=>c.Match)));
                    CallOff(leader,atOnce);Step(ticks);As(leader,()=>leader.FindMatch());Step(60);
                    Check(clients.All(c=>c.Match==room&&c.Started&&c.Error==""&&c.Roster.Count==6)&&together(party),what+string.Join(" ",clients.Select(c=>c.Match+(c.Started?"s":"")+"/"+c.Roster.Count)));}});
            // Better PCs come in while the party goes and comes twice, so the room changes hands as its leader is back in its old seat
            // and nobody can hear it ask yet: the PC that had just taken the full room over started it with the leader alone.
            // `others`, `off`, `back`: the steps (0.3 s) at which two more players queue, the leader calls off again, and searches again.
            Test("R1138 (gap P): a full room that has just changed hands hears a leader back in its old seat before it starts",()=>{
                foreach(bool atOnce in new[]{true,false})foreach(var (others,off,back) in new[]{(18,20,28),(19,21,29),(20,21,30),(20,23,30),(22,20,24)}){
                    var party=gapRoom(2,1,3,3,false);var leader=party[0];FakeSteam.DataDelay=1;FakeSteam.OwnerDelay=.5f;
                    clients[4].LocalFitness=1737;clients[5].LocalFitness=1518;clients[6].LocalFitness=1584;
                    for(int t=0;t<back+30;t++){
                        if(t==0||t==off){if(atOnce)CallOff(leader,true);else As(leader,leader.Cancel);}if(t==9||t==back)As(leader,()=>leader.FindMatch());
                        if(t==8)Queue(clients[5],GameModes.KingRush);if(t==others){Queue(clients[4],GameModes.KingRush);Queue(clients[6],GameModes.KingRush);}
                        Step(1);}
                    Check(leader.Started==party[1].Started,"others "+others+", off "+off+", back "+back+": the leader "+(leader.Started?"":"not ")+"in a match, its mate "+(party[1].Started?"":"not "));
                    foreach(var c in clients.ToArray())As(c,c.Dispose);}});
            // Back in another party: the seat the leader had goes, whoever sits in the old party with it.
            Test("R1138 (gap P): a leader back with someone else is seated with them; the member it left in the lobby has no seat",()=>{
                var party=gapRoom(2,1,1,6,false);var leader=party[0];var old=party[1];var friend=clients[4];ulong room=leader.Match;
                CallOff(leader);Step(3);As(old,old.LeaveParty);JoinParty(4,2);As(leader,()=>leader.FindMatch());
                sits(new List<SteamSession>{leader,friend},room,"",plain);
                Check(old.Match==0&&clients.Take(2).All(c=>!c.Roster.ContainsKey(old.Self)&&c.Roster.Count==4),"the old member still has a seat: "+old.Match);});
            // A room a player made, back by its number: together on a side with the room for it, else apart, the last among the
            // spectators.
            Test("R1138 (gap P): a party that leaves a room a player made and comes back by its number has all its seats again, together or apart",()=>{
                foreach(int size in new[]{2,4,5})foreach(int host in new[]{1,0})foreach(int ticks in new[]{2,8,12}){
                    var party=gapRoom(size,host,0,3,true);var leader=party[0];ulong room=leader.Match;
                    As(leader,leader.Cancel);Step(ticks);As(leader,()=>leader.JoinPrivateMatch(room));Step(60);
                    string what="a party of "+size+" back after "+(ticks*.3).ToString("0.0")+" s ("+host+"): ";
                    Check(clients.All(c=>c.Match==room&&c.Error==""),what+"not everyone is in the room: "+string.Join(" ",clients.Select(c=>c.Match)));
                    int seats=Math.Min(6,2+size),watching=2+size-seats;
                    Check(clients.All(c=>clients.All(o=>c.SeatOf(o.Self)>=0)&&c.TeamCount(0)+c.TeamCount(1)==seats&&c.Spectators.Count==watching),
                          what+"seats "+string.Join(" ",clients.Select(c=>clients[0].SeatOf(c.Self)))+", "+clients[0].TeamCount(0)+" v "+clients[0].TeamCount(1)+", "+clients[0].Spectators.Count+" watching");
                    if(size==2)Check(together(party),what+"the party was split");}});
            // The same party the first time it comes: the host answers its leader and, the leader's PC being the best, hands it the
            // room in the same breath. As the host the leader never read that answer: it sat in the room alone, its party left in
            // the lobby (and one past the sides lost its spectator's seat on its way in: the next host did not know it was coming).
            Test("R1138: a party seated apart is all in a room a player made, though its leader's PC takes the room over as it is seated",()=>{
                foreach(int size in new[]{4,5})for(int phase=0;phase<5;phase++){
                    Setup(2+size,i=>{FakeSteam.DataDelay=.5f;FakeSteam.OwnerDelay=1;return new SteamSession();});
                    foreach(var c in clients){var l=c;l.LocalFitness=400+(int)l.Self;As(l,()=>l.SetSize(3));}
                    var maker=clients[0];var next=clients[1];var leader=clients[2];leader.LocalFitness=900;
                    As(maker,()=>maker.FindMatch(true,3));Step(10);As(next,()=>next.JoinPrivateMatch(maker.Match));Step(20);
                    for(int i=1;i<size;i++)JoinParty(2+i,2);
                    Step(phase);ulong room=maker.Match;As(leader,()=>leader.JoinPrivateMatch(room));Step(40);
                    Check(leader.IsHost&&Owner(leader)==leader.Self,"setup: the leader's PC does not host the room");
                    Check(clients.All(c=>c.Match==room&&c.Error==""&&clients.All(o=>c.SeatOf(o.Self)>=0))&&leader.TeamCount(0)==3&&leader.TeamCount(1)==3&&leader.Spectators.Count==size-4,
                          "a party of "+size+" ("+phase+"): "+string.Join(" ",clients.Select(c=>c.Match+"/"+leader.SeatOf(c.Self))));}});
            // The net under it: a room nobody can write (Steam is slow to move it) answers nobody. After AnswerWait the leader goes
            // by the roster as it always did.
            Test("R1138: a leader nobody can answer for "+SteamSession.AnswerWait+" s goes by the room's roster as before, and its party follows",()=>{
                var party=gapRoom(2,1,0,6,false);var leader=party[0];ulong room=leader.Match;
                FakeSteam.OwnerDelay=45;CallOff(leader,true);Step(10);As(leader,()=>leader.FindMatch());Step(25);
                Check(leader.Match==room&&leader.Roster.ContainsKey(leader.Self)&&party[1].Match==0&&FakeSteam.Lobbies[leader.Party].Data["route"]=="search",
                      "the leader took its old place on the roster for its seat: "+FakeSteam.Lobbies[leader.Party].Data["route"]+" "+party[1].Match);
                Step(20);Check(leader.Match==room&&together(party),"the party did not follow once nobody had answered: "+party[1].Match+" "+leader.Error);
                Step(120);Check(leader.Match==room&&together(party)&&clients.All(c=>c.Match==room&&c.Error==""),"the party lost its seats once the room was the next host's: "+string.Join(" ",clients.Select(c=>c.Match)));});
            // The PC that hosts and owns the room loses power as the party calls off, and Steam lets go of it (`cut` steps on) about
            // AnswerWait after the leader is back: the leader took the roster a moment before the next host could hear it and called its
            // party in, and that host gave up the seats of those its Steam did not list yet (one who comes in is listed there `late`
            // seconds after it does). A new owner has the time to answer.
            Test("R1138: a room whose dead host Steam lets go of only as its leader stops waiting still seats the whole party",()=>{
                foreach(float late in new[]{1.5f,2.1f})foreach(int size in new[]{2,3})for(int cut=39;cut<46;cut++){
                    var party=gapRoom(size,2,0,6,false);var leader=party[0];var maker=clients[0];var dead=clients[1];ulong room=leader.Match;
                    maker.LocalFitness=850;Step(10);CallOff(leader,true);PowerOff(dead);
                    int t=0;var listed=new Dictionary<ulong,float>();
                    Func<ulong,bool> inside=id=>{FakeSteam.Lobby lobby;return FakeSteam.Lobbies.TryGetValue(room,out lobby)&&lobby.Members.Contains(id);};
                    Action one=()=>{
                        t++;foreach(var c in clients){var l=c;As(l,()=>l.ReportHostSilence(l.Host==dead.Self?t*.3f:0));}
                        if(t==cut)FakeSteam.Crash(dead.Self);
                        foreach(var c in party)if(!inside(c.Self)){listed.Remove(c.Self);FakeSteam.Unseen.Add((maker.Self,c.Self));}
                        Step(1);float now=UnityEngine.Time.realtimeSinceStartup;
                        foreach(var c in party)if(inside(c.Self)){
                            if(!listed.ContainsKey(c.Self))listed[c.Self]=now+late-.01f;
                            if(now>=listed[c.Self])FakeSteam.Unseen.Remove((maker.Self,c.Self));}};
                    for(int i=0;i<10;i++)one();As(leader,()=>leader.FindMatch());
                    sits(party,room,"a party of "+size+", the dead PC gone after "+(cut*.3).ToString("0.0")+" s, listed "+late.ToString("0.0")+" s late: ",one);
                    foreach(var c in clients.ToArray())As(c,c.Dispose);}});
            // A new ticket by itself is no way to hold seats: only the first request's 25 s count, then its sender's cooldown.
            Test("R1138: made-up members asked for again under new tickets still run out 25 s after the first request",()=>{
                Setup(1);var host=clients[0];As(host,()=>host.FindMatch(true));Step();
                ulong cheat=99;FakeSteam.Lobbies[host.Match].Members.Add(cheat);
                Check(Ask(host,cheat,"a1",cheat,501,502)=="a1|ok","setup: three seats held");Step(35);
                Check(Ask(host,cheat,"a2",cheat,501,502)=="a2|ok"&&Ask(host,cheat,"a3",cheat,601)=="a3|full"&&host.TeamCount(0)+host.TeamCount(1)==4,"the same people under a new ticket, or others: "+RoomData(host,"grant_"+cheat));
                Step(50);
                Check(RoomData(host,"grant_"+cheat)=="a2|expired"&&host.TeamCount(0)+host.TeamCount(1)==1&&Ask(host,cheat,"a4",cheat,501,502)=="a4|full","a new ticket held the seats longer: "+RoomData(host,"grant_"+cheat));});
            // ---- R1149 (the 12-22 build test): the PC that ran the match drew 6 frames a second for its last 73 s and kept the role,
            // because the best machine hosts from the start on, so that nobody's is ever 1.5 times as strong.
            // A match of these machines under way (its go passed, every scene up), the first the host.
            Action<int[]> under=machines=>{
                Room(machines);var maker=clients[0];
                As(maker,maker.StartGame);Step(8);foreach(var x in clients){var y=x;As(y,()=>y.ReportLoading(100));}
                for(int t=0;t<100&&!(maker.StartAt>0&&SteamUtils.GetServerRealTime()>maker.StartAt+SteamSession.LiveElectSettle+1);t++)Step(1);
                Check(clients.All(x=>x.Started&&x.Host==maker.Self&&x.Epoch==1)&&maker.StartAt>0,"setup: a match under way under the best PC: "+maker.Host);};
            // So many ticks with every PC's frames as long as given (ms; the last one's for the rest).
            Action<int,float[]> frames=(ticks,ms)=>{
                for(int t=0;t<ticks;t++){for(int i=0;i<clients.Count;i++){var c=clients[i];float f=ms[Math.Min(i,ms.Length-1)];As(c,()=>c.ReportFrame(f));}Step(1);}};
            Test("R1149: a host whose game all but stops gives the match to a PC of its own class, once, and not to a much weaker one",()=>{
                foreach(int other in new[]{800,700})
                {
                    under(new[]{1000,other,300});var a=clients[0];var b=clients[1];var c=clients[2];
                    // Slow, but it plays: as before, nobody here is worth the move.
                    frames(200,new[]{60f,16f});Check(clients.All(x=>x.Host==a.Self&&x.Epoch==1),"a host at 17 frames a second gave the match to a PC no stronger");
                    int passed=0;while(passed<60&&a.IsHost){frames(1,new[]{170f,16f});passed++;}
                    bool moved=other==800;
                    Check(b.IsHost==moved&&clients.All(x=>x.Host==(moved?b.Self:a.Self)&&x.Started&&x.Epoch==(moved?2:1)),"a host at 6 frames a second with a "+other+" beside it: host "+a.Host+" number "+a.Epoch);
                    if(moved)Check(passed*.3f>=FrameMonitor.StallSeconds&&passed*.3f<15,"it kept the match for "+(passed*.3f)+" s");
                    Step(5);
                    // (Half of it once it has given the match up; one nobody could relieve is worth what it was.)
                    Check(clients.All(x=>x.MachineScore(a.Self)==(moved?500:1000)&&x.MachineScore(b.Self)==other&&x.MachineScore(c.Self)==300),"what the room takes its machine for: "+c.MachineScore(a.Self));
                    // The old host plays well again and the new one is slow in turn, then all but stops as well: the role rests.
                    frames(200,new[]{16f,60f,16f});frames(200,new[]{16f,170f,16f});
                    Check(clients.All(x=>x.Host==(moved?b.Self:a.Self)&&x.Epoch==(moved?2:1)),"the role went on moving: host "+a.Host+" number "+a.Epoch);
                    // Another room weighs that PC as it is.
                    ulong room=a.Match;foreach(var x in clients.ToArray())As(x,x.LeaveRoom);Step(40);As(a,()=>a.FindMatch(true));Step(10);
                    Check(a.Match!=0&&a.Match!=room&&a.MachineScore(a.Self)==1000,"it counts for less in the next room too: "+a.MachineScore(a.Self));
                    foreach(var x in clients.ToArray())As(x,x.Dispose);
                }});
            Test("R1149: every PC of a match all but stops in turn: the role goes round once at the most and rests",()=>{
                under(new[]{1000,950,900,850});var first=clients[0];
                for(int round=0;round<8;round++)
                {
                    ulong host=first.Host;
                    frames(200,clients.Select(x=>x.Self==host?170f:16f).ToArray());
                    Check(clients.All(x=>x.Started&&x.Host==first.Host)&&clients.Count(x=>x.IsHost)==1&&Owner(first)==first.Host,"the PCs do not agree on the host");
                }
                Check(first.Epoch==4,"the role moved "+(first.Epoch-1)+" times among four PCs");});
            Test("R1149: a host that all but stops does not give the match to a PC whose scene is still loading, nor once it is decided",()=>{
                under(new[]{1000,900,300});var a=clients[0];var b=clients[1];
                As(b,()=>b.ReportLoading(40));Step(3);
                frames(250,new[]{170f,16f});Check(clients.All(x=>x.Host==a.Self&&x.Epoch==1),"a PC still loading was given the match");
                As(b,()=>b.ReportLoading(100));frames(5,new[]{170f,16f});
                Check(b.IsHost&&clients.All(x=>x.Host==b.Self&&x.Epoch==2),"loaded, it was not given the match: "+a.Host);
                foreach(var x in clients.ToArray())As(x,x.Dispose);
                under(new[]{1000,900,300});a=clients[0];As(a,a.EndMatch);Step(3);
                frames(250,new[]{170f,16f});Check(clients.All(x=>x.Host==a.Self&&x.Epoch==1),"a decided match moved to another PC");});
            // 12-22: the slowest of four PCs was given a match its host left as it loaded - at that moment its frames were the quickest.
            Test("R1149: a host that leaves while the scenes load leaves the match to the best machine, whatever the frames of that moment; later the frames count",()=>{
                foreach(bool loading in new[]{true,false})
                {
                    if(loading){Room(new[]{1000,800,600});var maker=clients[0];As(maker,maker.StartGame);Step(8);foreach(var x in clients){var y=x;As(y,()=>y.ReportLoading(40));}}
                    else under(new[]{1000,800,600});
                    var a=clients[0];var b=clients[1];var c=clients[2];
                    Check(clients.All(x=>x.Started&&x.Host==a.Self)&&(a.StartAt==0)==loading,"setup: "+a.StartAt);
                    frames(30,new[]{16f,200f,16f});
                    ulong next=loading?b.Self:c.Self;
                    Check(a.PublishedSuccessors().SequenceEqual(loading?new[]{b.Self,c.Self}:new[]{c.Self,b.Self}),(loading?"loading":"racing")+": the order of succession "+RoomData(a,"successors"));
                    As(a,a.LeaveRoom);Step(10);
                    Check(b.Host==next&&c.Host==next&&b.Started&&c.Started&&b.Epoch==2,(loading?"loading":"racing")+": the match went to "+b.Host);
                    foreach(var x in clients.ToArray())As(x,x.Dispose);
                }});
            Test("R1149: each PC knows whether it managed the room as the match began: not one the room came to during it, nor a manager come back",()=>{
                Room(new[]{900,800,700});var a=clients[0];var b=clients[1];var c=clients[2];
                As(a,()=>a.GiveManager(c.Self));Step(3);As(c,c.StartGame);Step(10);
                Check(clients.All(x=>x.Started&&x.Manager==c.Self)&&a.StartAt==0&&c.ManagedStart&&!a.ManagedStart&&!b.ManagedStart,"as it began");
                foreach(var x in clients){var y=x;As(y,()=>y.ReportLoading(100));}
                for(int t=0;t<100&&a.StartAt==0;t++)Step(1);Check(a.StartAt>0&&c.ManagedStart,"setup: the go");
                As(c,()=>c.GiveManager(b.Self));Step(3);Check(b.IsManager&&!b.ManagedStart&&c.ManagedStart&&!c.IsManager,"handed on during the match");
                ulong room=a.Match;As(c,c.Cancel);Step(5);As(c,c.Rejoin);Step(40);
                Check(c.Match==room&&c.Started&&!c.ManagedStart,"come back into the match: "+c.Error);
                As(b,()=>b.GiveManager(c.Self));Step(3);Check(c.IsManager&&!c.ManagedStart,"and given the room again");});
            Test("R1149: a host nobody could relieve keeps its score, and once it plays well again it keeps the match when somebody leaves",()=>{
                foreach(int other in new[]{740,560})
                {
                    under(new[]{1000,other,400,300});var a=clients[0];var d=clients[3];frames(160,new[]{16f});   // (the role rests for 45 s after the start)
                    frames(60,new[]{170f,16f});Check(clients.All(x=>x.Host==a.Self&&x.Epoch==1&&x.MachineScore(a.Self)==1000),"nobody to relieve it: host "+a.Host+", its score "+a.MachineScore(a.Self));
                    frames(60,new[]{16f});As(d,d.Cancel);As(d,d.Dispose);clients.Remove(d);frames(60,new[]{16f});
                    Check(clients.All(x=>x.Host==a.Self&&x.Epoch==1),"a player left, and a host that plays well lost the match to "+a.Host);
                    foreach(var x in clients.ToArray())As(x,x.Dispose);
                }});
            Test("R1149: the room's next match weighs the machines anew, the one that all but stopped in the last as well",()=>{
                under(new[]{1000,800,400});var a=clients[0];var b=clients[1];ulong room=a.Match;frames(160,new[]{16f});
                frames(60,new[]{170f,16f});Check(clients.All(x=>x.Host==b.Self&&x.MachineScore(a.Self)==500),"setup: the match did not move: "+a.Host);frames(20,new[]{16f});
                foreach(var x in clients.ToArray())As(x,x.SawResult);As(b,b.EndMatch);Step(5);foreach(var x in clients.ToArray())As(x,x.Cancel);Step(40);
                Check(clients.All(x=>x.Match==room&&!x.Started&&x.Host==a.Self&&x.MachineScore(a.Self)==1000),"the room open again: host "+a.Host+", its score "+b.MachineScore(a.Self));
                As(a,a.StartGame);Step(8);foreach(var x in clients){var y=x;As(y,()=>y.ReportLoading(100));}
                for(int t=0;t<100&&!(a.StartAt>0&&SteamUtils.GetServerRealTime()>a.StartAt+SteamSession.LiveElectSettle+1);t++)Step(1);
                Check(clients.All(x=>x.Started&&x.Host==a.Self),"the next match started under "+a.Host);frames(160,new[]{16f});
                frames(60,new[]{170f,16f});Check(clients.All(x=>x.Host==b.Self),"it all but stopped in the next match too, and kept it");});
            Test("R1149: a host that all but stops gives the match to nobody who runs worse than it at that moment, or hardly better",()=>{
                under(new[]{1000,800,400});var a=clients[0];var b=clients[1];frames(160,new[]{16f});
                frames(100,new[]{170f,250f,16f});Check(clients.All(x=>x.Host==a.Self&&x.Epoch==1),"six frames a second gave the match to four");
                frames(30,new[]{170f,16f});Check(clients.All(x=>x.Host==b.Self&&x.Epoch==2),"the other PC runs well again: host "+a.Host);
                foreach(var x in clients.ToArray())As(x,x.Dispose);
                foreach(var slow in new[]{new[]{170f,200f},new[]{200f,170f,180f,190f}})
                {
                    under(new[]{1000,950,900,850});a=clients[0];
                    frames(1000,slow);Check(clients.All(x=>x.Host==a.Self&&x.Epoch==1),"where the place was heavy for everyone the match went round: number "+a.Epoch);
                    foreach(var x in clients.ToArray())As(x,x.Dispose);
                }});
            Test("R1149: a host that stands still again and again with a few quick frames between, as on 12-22, is relieved in a quarter of a minute",()=>{
                // (With many quick ones between, the average by the frame says that it plays as well as ever.)
                foreach(bool many in new[]{false,true})
                {
                    under(many?new[]{902,700,600}:new[]{902,846,817,735});var a=clients[0];int ticks=0;double most=0;frames(160,new[]{16f});
                    for(;ticks<100&&a.IsHost;ticks++)
                    {
                        As(a,()=>{a.ReportFrame(many?1000:250);for(int i=0;i<(many?20:3);i++)a.ReportFrame(many?10:20);most=Math.Max(most,a.FrameMs);});
                        foreach(var x in clients.Skip(1)){var y=x;As(y,()=>y.ReportFrame(16));}
                        Step(1);
                    }
                    Check(clients.All(x=>x.Host==clients[1].Self&&x.Epoch==2)&&ticks*.3f<13&&most<(many?HostFitness.SlowFrameMs:FrameMonitor.StallMs),"host "+a.Host+" after "+ticks*.3f+" s, "+most+" ms by the frame");
                    foreach(var x in clients.ToArray())As(x,x.Dispose);
                }});
            // The start itself went by the frames of its moment: a PC that stuttered just then was last in line, and when the room's
            // host watched, the match started under a weaker one.
            Test("R1149: as a match starts the machines decide who is next, and who hosts it for a room host that watches",()=>{
                Room(new[]{1000,900,700});var a=clients[0];var b=clients[1];var c=clients[2];
                frames(40,new[]{16f,80f,16f});As(a,a.StartGame);
                Check(a.Started&&a.PublishedSuccessors().SequenceEqual(new[]{b.Self,c.Self}),"the first order of succession: "+RoomData(a,"successors"));
                Step(1);FakeSteam.Crash(a.Self);clients.Remove(a);Step(20);
                Check(b.IsHost&&c.Host==b.Self&&b.Started&&c.Started,"the host gone a moment later, the match went to "+c.Host);
                foreach(var x in clients.ToArray())As(x,x.Dispose);
                Room(new[]{1000,900,700,300});a=clients[0];b=clients[1];As(a,()=>a.TakeSeat(2));Step(20);
                Check(a.IsHost&&a.IsSpectator(a.Self),"setup: the best PC watches");
                frames(40,new[]{16f,80f,16f});As(a,a.StartGame);Step(8);
                Check(clients.All(x=>x.Started&&x.Host==b.Self),"the match started under "+a.Host);});
            Test("R1149: a host that goes as the scenes load leaves the match to the best machine, which keeps it; in the race one that is still loading comes last",()=>{
                Room(new[]{1000,800,600});var a=clients[0];var b=clients[1];var c=clients[2];As(a,a.StartGame);Step(8);
                foreach(var x in clients){var y=x;As(y,()=>y.ReportLoading(y==b?30:100));}
                frames(10,new[]{16f,90f,16f});Check(a.PublishedSuccessors().SequenceEqual(new[]{b.Self,c.Self}),"loading: the order of succession "+RoomData(a,"successors"));
                As(a,a.LeaveRoom);As(a,a.Dispose);clients.Remove(a);frames(20,new[]{90f,16f});As(b,()=>b.ReportLoading(100));
                int wait=0;for(;wait<200&&c.StartAt==0;wait++)frames(1,new[]{16f});
                Check(b.IsHost&&c.Host==b.Self&&c.StartAt>0&&wait*.3f<4,"the start was set "+wait*.3f+" s after its host was ready, host "+c.Host);
                int number=b.Epoch;frames(80,new[]{16f});Check(clients.All(x=>x.Host==b.Self&&x.Epoch==number),"the match moved on in the race: host "+c.Host+", number "+c.Epoch);
                foreach(var x in clients.ToArray())As(x,x.Dispose);
                // The race under way: one that has just come back and is still loading is not next either.
                under(new[]{1000,900,600});a=clients[0];b=clients[1];c=clients[2];
                As(b,()=>b.Cancel("out"));Step(5);As(b,b.Rejoin);for(int t=0;t<60&&!b.Started;t++)Step(1);
                Check(b.Started,"setup: not back in the match: "+b.Error);As(b,()=>b.ReportLoading(40));frames(10,new[]{16f});
                Check(a.PublishedSuccessors().SequenceEqual(new[]{c.Self,b.Self}),"racing: the order of succession "+RoomData(a,"successors"));
                As(a,a.LeaveRoom);As(a,a.Dispose);clients.Remove(a);Step(4);Check(c.IsHost&&b.Host==c.Self,"the match went to one still loading: "+c.Host);});
            // ---- R1150 (the user 12-23: "매칭 취소 겹치는 문제도 고쳐 주고"): gap R of the load simulation - 매칭 취소 pressed in the
            // moment the room starts. The room has one seat to go: its maker (the best PC, its host), others alone and a party of
            // `size`, `side` a side. One more player, the last client, is still in the lobby: its search takes the last seat.
            Action<int> fine=ticks=>{for(int t=0;t<ticks;t++){UnityEngine.Time.realtimeSinceStartup+=.1f;foreach(var c in clients.ToArray())As(c,c.Tick);}};
            Func<int,int,float,List<SteamSession>> lastSeat=(size,side,delay)=>{
                int alone=side*2-1-size;
                Setup(alone+size+1,i=>{FakeSteam.DataDelay=delay;FakeSteam.OwnerDelay=1;return new SteamSession();});
                foreach(var c in clients){var l=c;l.LocalFitness=400+(int)l.Self;As(l,()=>l.SetSize(side));}
                clients[0].LocalFitness=900;
                for(int i=0;i<alone;i++){Queue(clients[i],GameModes.KingRush);Step(20);}
                var party=MakeParty(alone,size,GameModes.KingRush);Step(10);
                Check(clients.Take(side*2-1).All(c=>c.Match==clients[0].Match&&c.Match!=0&&!c.Started)&&clients[0].IsHost&&Owner(clients[0])==clients[0].Self,"setup: a room with one seat to go, its best PC the host");
                return party;};
            // Nobody plays a match short or outside it: one under way has all its starters in it, as many as it has seats, and a party is
            // in one all together or not at all.
            Action<List<SteamSession>,int,string> whole=(party,side,what)=>{
                foreach(var room in FakeSteam.Lobbies.Values.Where(l=>l.Data.TryGetValue("phase",out var p)&&p=="playing").ToList())
                {
                    var starters=Starters.Decode(room.Data.TryGetValue("starters",out var text)?text:"");
                    Check(starters.Count==side*2&&starters.All(s=>clients.Any(c=>c.Self==s.Id&&c.Match==room.Id&&c.Started)),what+"the match is not whole: "+string.Join(" ",starters.Select(s=>s.Id))+" of them there "+clients.Count(c=>c.Match==room.Id&&c.Started));
                }
                Check(party.Select(c=>c.Started?c.Match:0).Distinct().Count()==1,what+"the party is split: "+string.Join(" ",party.Select(c=>c.Self+":"+c.Match+(c.Started?"s":""))));};
            Test("R1150 (gap R): a party that calls its matching off as the last seat fills is in the match together or out of it together, and no match starts short",()=>{
                int undone=0,gone=0;
                foreach(float delay in new[]{.1f,.5f})foreach(int size in new[]{2,3})for(int press=0;press<=30;press++)
                {
                    var party=lastSeat(size,3,delay);var leader=party[0];ulong room=leader.Match;string what="pressed "+press*.1f+" s after the last search, data "+delay+" s late, a party of "+size+": ";
                    Queue(clients.Last(),GameModes.KingRush);fine(press);
                    if(leader.Started){foreach(var c in clients.ToArray())As(c,c.Dispose);continue;}   // too late to press: its loading screen is up
                    As(leader,leader.CancelMatching);Check(leader.Match==room&&(leader.Leaving||RoomData(leader,"phase")=="playing"),what+"the room's host was not asked: "+leader.Status);
                    int asked=0;while(leader.Leaving){fine(1);Check(++asked<=(int)(SteamSession.LeaveWait*10)+4,what+"the cancel hangs");}
                    if(leader.Started||leader.Match==room){undone++;Check(leader.LeaveUndone!=""||!leader.Started,what+"nothing says the cancel was undone");}
                    else{gone++;Check(leader.LeaveUndone==""&&!leader.Searching&&leader.Error=="",what+"the cancel that went through: "+leader.Status);}
                    fine(80);whole(party,3,what);
                    Check(party.All(c=>c.Started==leader.Started)&&(leader.Started?leader.Match==room:party.All(c=>c.Match==0)),what+"the party after it: "+string.Join(" ",party.Select(c=>c.Self+":"+c.Match)));
                    foreach(var c in clients.ToArray())As(c,c.Dispose);
                }
                Check(undone>=4&&gone>=4,"the moment was missed: "+undone+" undone, "+gone+" gone");});
            Test("R1150 (gap R): a member that calls off as the last seat fills is in the match with its party, or out alone before it starts",()=>{
                int undone=0,gone=0;
                foreach(float delay in new[]{.1f,.5f})for(int press=0;press<=30;press++)
                {
                    var party=lastSeat(3,3,delay);var member=party[2];ulong room=member.Match;string what="a member, pressed "+press*.1f+" s after the last search, data "+delay+" s late: ";
                    Queue(clients.Last(),GameModes.KingRush);fine(press);
                    if(member.Started){foreach(var c in clients.ToArray())As(c,c.Dispose);continue;}
                    As(member,member.CancelMatching);for(int t=0;t<24&&member.Leaving;t++)fine(1);Check(!member.Leaving,what+"the cancel hangs");
                    fine(60);
                    if(member.Started){undone++;whole(party,3,what);}
                    else
                    {
                        // As before (R644): that one alone goes, its party and the room stay as they were, one seat to go again.
                        gone++;Check(member.Match==0&&party.Take(2).All(c=>c.Match==room&&!c.Started&&c.Error=="")&&clients[0].Match==room&&!clients[0].Started,what+"the room without it: "+string.Join(" ",clients.Select(c=>c.Self+":"+c.Match+(c.Started?"s":""))));
                    }
                    foreach(var c in clients.ToArray())As(c,c.Dispose);
                }
                Check(undone>=2&&gone>=2,"the moment was missed: "+undone+" undone, "+gone+" gone");});
            Test("R1150: the room does not start under a party on its way out, though its last seat fills meanwhile, and starts once another has its seats",()=>{
                var party=lastSeat(2,3,.5f);var leader=party[0];ulong room=leader.Match;var host=clients[0];var last=clients.Last();
                // The leader's PC takes 2 s to go once it has asked (a slow frame, a slow link): its member too.
                As(leader,leader.CancelMatching);Queue(last,GameModes.KingRush);Pause(party.ToArray());
                bool full=false;
                for(int t=0;t<20;t++){fine(1);full|=host.Roster.Count==6;Check(!host.Started&&RoomData(host,"phase")=="waiting",(t+1)*.1f+" s: the room started with the party on its way out");}
                Check(full&&RoomData(host,"leaving").StartsWith(leader.Self+":"),"setup: the last seat did not fill meanwhile: "+host.Roster.Count+" "+RoomData(host,"leaving"));
                Resume();fine(25);
                Check(party.All(c=>c.Match==0&&!c.Leaving&&c.Error=="")&&!host.Started&&host.Match==room&&host.Roster.Count==4&&RoomData(host,"leaving")=="","the party did not get out: "+string.Join(" ",party.Select(c=>c.Match))+" room "+host.Roster.Count+" '"+RoomData(host,"leaving")+"'");
                As(leader,()=>leader.FindMatch());fine(80);
                Check(clients.All(c=>c.Started&&c.Match==room),"the room did not start with the party back: "+string.Join(" ",clients.Select(c=>c.Self+":"+c.Match+(c.Started?"s":""))));whole(party,3,"back: ");});
            Test("R1150: a start is held "+SteamSession.LeaveHold+" s at the longest for one cancel and "+SteamSession.LeaveHolds+" times for one player, however often they ask, and for nobody else's word",()=>{
                foreach(string how in new[]{"one cancel","a new one every time","a stranger's"})
                {
                    bool stranger=how=="a stranger's";
                    var party=lastSeat(2,3,0);var host=clients[0];var last=clients.Last();ulong by=party[1].Self;
                    // A modified game that says "leave" twice a second and stays. The stranger's name seats of others' as well: only its own count.
                    Action ask=()=>{byte[] b=System.Text.Encoding.UTF8.GetBytes("{\"kind\":\"leave\",\"ticket\":\""+(stranger?"zz not a token":how=="one cancel"?"0123abcd":Guid.NewGuid().ToString("N").Substring(0,8))+"\",\"party\":"+by+",\"members\":["+by+","+clients[1].Self+","+party[0].Self+",99]}");
                        FakeSteam.User=by;SteamMatchmaking.SendLobbyChatMsg(new CSteamID(host.Match),b,b.Length);};
                    ask();fine(3);
                    Check(stranger?RoomData(host,"leaving")=="":RoomData(host,"leaving").EndsWith(":"+by+"."+party[0].Self),"who is on the way out: '"+RoomData(host,"leaving")+"'");
                    Queue(last,GameModes.KingRush);int full=-1,started=-1;
                    for(int t=0;t<120&&started<0;t++){if(t%5==0)ask();fine(1);if(full<0&&host.Roster.Count==6)full=t;if(host.Started)started=t;}
                    Check(full>=0&&started>=0&&started<=(stranger?full+10:(int)(SteamSession.LeaveHold*10)*(how=="one cancel"?1:SteamSession.LeaveHolds)+4),how+": seats full at "+full*.1f+" s, started at "+started*.1f+" s");
                    fine(30);whole(party,3,"held: ");foreach(var c in clients.ToArray())As(c,c.Dispose);
                }});
            Test("R1150: a modified game that asks for its seat and for its way out in turns, or goes out and comes back for them, holds a start "+SteamSession.LeaveHolds+" times and no more",()=>{
                foreach(bool goes in new[]{false,true})
                {
                    var one=lastSeat(1,3,0)[0];var host=clients[0];ulong room=host.Match,by=one.Self,own=one.Party;var here=FakeSteam.Lobbies[room];var last=clients.Last();
                    clients.Remove(one);   // (from here on it says and does only this)
                    Action<string,string> say=(kind,ticket)=>{byte[] b=System.Text.Encoding.UTF8.GetBytes("{\"kind\":\""+kind+"\",\"ticket\":\""+ticket+"\",\"party\":"+own+",\"members\":["+by+"]}");
                        FakeSteam.User=by;SteamMatchmaking.SendLobbyChatMsg(new CSteamID(room),b,b.Length);};
                    int full=-1,started=-1;
                    for(int t=0;t<400&&started<0;t++)
                    {
                        if(t==3)Queue(last,GameModes.KingRush);
                        int beat=t%30;
                        if(goes&&beat==29&&here.Members.Contains(by)){FakeSteam.User=by;SteamMatchmaking.LeaveLobby(new CSteamID(room));}
                        else if(goes&&beat==1&&!here.Members.Contains(by))here.Members.Add(by);
                        if(here.Members.Contains(by)&&(goes?beat==1||beat==2:t%5==0)){say("reserve",Guid.NewGuid().ToString("N"));say("leave",Guid.NewGuid().ToString("N").Substring(0,8));}
                        fine(1);if(full<0&&host.Roster.Count==6)full=t;if(host.Started)started=t;
                    }
                    Check(full>=0&&started>=0&&started<=full+(int)(SteamSession.LeaveHold*10)*SteamSession.LeaveHolds+40,(goes?"out and in: ":"in turns: ")+"seats full at "+full*.1f+" s, started at "+started*.1f+" s");
                    foreach(var c in clients.ToArray())As(c,c.Dispose);As(one,one.Dispose);
                }});
            Test("R1150: with no answer from the room's host the cancel goes through by itself after "+SteamSession.LeaveWait+" s, the whole party out as before",()=>{
                foreach(bool dead in new[]{true,false})
                {
                    var party=lastSeat(2,3,.5f);var leader=party[0];ulong room=leader.Match;var host=clients[0];
                    if(dead)PowerOff(host);else Pause(host);
                    As(leader,leader.CancelMatching);fine(18);Check(leader.Leaving&&leader.Match==room,"it did not wait for the host");
                    fine(8);Check(!leader.Leaving&&leader.Match==0&&!leader.Searching&&leader.Error=="","it did not go: "+leader.Match);fine(15);
                    Check(party[1].Match==0&&party[1].Error=="","its member stayed: "+party[1].Match);
                    if(!dead){Resume();fine(20);Check(!host.Started&&host.Match==room&&host.Roster.Count==3,"the host back: "+host.Roster.Count);}
                    foreach(var c in clients.ToArray())As(c,c.Dispose);
                }});
            Test("R1150: the host that takes the room over goes on waiting for a party on its way out, and one that asks its PC's successor is answered",()=>{
                foreach(int asked in new[]{0,6})   // the leader asks as the host goes, or 0.6 s before it does (its answer is in the room)
                {
                    var party=lastSeat(2,3,.2f);var leader=party[0];ulong room=leader.Match;var host=clients[0];var next=clients[1];next.LocalFitness=890;Step(5);
                    if(asked>0){Pause(party.ToArray());As(leader,()=>leader.CancelMatching());fine(asked);}
                    As(host,host.LeaveParty);clients.Remove(host);Queue(clients.Last(),GameModes.KingRush);
                    if(asked==0)As(leader,leader.CancelMatching);
                    fine(12);if(asked>0)Resume();
                    for(int t=0;t<60;t++){fine(1);whole(party,3,"the host gone, "+t*.1f+" s: ");}
                    Check(party.All(c=>c.Match==0&&!c.Leaving&&!c.Started)&&next.Match==room&&!next.Started&&next.IsHost,"after the host's change: "+string.Join(" ",clients.Select(c=>c.Self+":"+c.Match+(c.Started?"s":""))));
                    foreach(var c in clients.ToArray())As(c,c.Dispose);
                }});
            Test("R1150: out at once as before - the host itself, a room a player made, a search with no room yet, Steam gone; and a cancel pressed as the match starts leaves nobody's match",()=>{
                var party=lastSeat(2,3,.5f);var host=clients[0];ulong room=host.Match;
                As(host,host.CancelMatching);Check(!host.Leaving&&host.Match==0,"the host waited for itself");Step(10);Check(party.All(c=>c.Match==room&&c.Error==""),"the room lost the others");
                FakeSteam.LoggedOff.Add(party[0].Self);As(party[0],party[0].CancelMatching);Check(!party[0].Leaving&&party[0].Match==0,"with Steam gone it waited for an answer");
                foreach(var c in clients.ToArray())As(c,c.Dispose);
                Room(new[]{900,500,400});var guest=clients[2];As(guest,guest.CancelMatching);Check(!guest.Leaving&&guest.Match==0,"out of a room a player made it waited");
                foreach(var c in clients.ToArray())As(c,c.Dispose);
                Setup(1);var alone=clients[0];As(alone,()=>alone.FindMatch());As(alone,alone.CancelMatching);Check(!alone.Leaving&&alone.Match==0&&!alone.Searching,"a search with no room yet");
                foreach(var c in clients.ToArray())As(c,c.Dispose);
                party=lastSeat(2,3,.5f);room=party[0].Match;Queue(clients.Last(),GameModes.KingRush);for(int t=0;t<100&&!party[0].Started;t++)fine(1);
                Check(party[0].Started,"setup: the match did not start");foreach(var c in party)As(c,c.CancelMatching);fine(20);
                Check(clients.All(c=>c.Started&&c.Match==room&&!c.Leaving),"매칭 취소 in the frame of the start took a player out of the match");
                Check(party.All(c=>c.LeaveUndone==Loc.T(SteamSession.LeaveUndoneMessage))&&clients.Except(party).All(c=>c.LeaveUndone==""),"nothing told those who had pressed it too late, or others were told");
                // Out of the match by the match's own menu, as ever: that one alone, and its party plays on.
                As(party[0],party[0].Cancel);Check(party[0].Match==0&&!party[0].Leaving,"out of the match");fine(10);Check(party[1].Match==room&&party[1].Started,"its party went with it");});
            Test("R1150: the word that a cancel was undone stands "+SteamSession.LeaveUndoneShows+" s in the match, and a cancel under way ends with the party left or the game closed",()=>{
                SteamSession leader=null;List<SteamSession> party=null;
                for(int press=2;press<30;press++)
                {
                    party=lastSeat(2,3,.5f);leader=party[0];Queue(clients.Last(),GameModes.KingRush);fine(press);
                    As(leader,leader.CancelMatching);for(int t=0;t<30&&leader.Leaving;t++)fine(1);
                    if(leader.Match!=0)break;foreach(var c in clients.ToArray())As(c,c.Dispose);
                }
                fine(10);Check(leader.Started&&leader.LeaveUndone==Loc.T(SteamSession.LeaveUndoneMessage)&&party[1].Started&&party[1].LeaveUndone=="","setup: no cancel was undone, or its party was told too");
                fine((int)(SteamSession.LeaveUndoneShows*10)-30);Check(leader.LeaveUndone!="","gone too soon");fine(30);Check(leader.LeaveUndone=="","still there");
                foreach(var c in clients.ToArray())As(c,c.Dispose);
                party=lastSeat(2,3,.5f);As(party[1],party[1].CancelMatching);Check(party[1].Leaving,"setup: no cancel under way");
                As(party[1],party[1].LeaveParty);Check(!party[1].Leaving&&party[1].Match==0,"the party left: the cancel goes on");
                As(party[0],party[0].CancelMatching);Check(party[0].Leaving,"setup: no cancel under way");As(party[0],party[0].Dispose);clients.Remove(party[0]);Step(20);
                Check(!clients[0].Started&&clients[0].Roster.Count==3&&RoomData(clients[0],"leaving")=="","the room after a game closed on its way out: "+clients[0].Roster.Count);});
            Test("R1150: the practice yard waits while the matching is being called off, and who goes in afterwards stays in, with its party",()=>{
                foreach(int size in new[]{1,2})
                {
                    var party=lastSeat(size,3,.2f);var leader=party[0];
                    As(leader,leader.CancelMatching);bool went=Go(leader);Check(leader.Leaving&&!went&&!leader.YardWanted,"into the yard in the middle of a cancel");
                    for(int t=0;t<24&&leader.Leaving;t++)fine(1);
                    went=Go(leader);Check(!leader.Leaving&&leader.Match==0&&went&&leader.YardVisit,"the cancel gone through, the yard did not take it");
                    for(int t=0;t<60;t++){fine(1);Scenes();}
                    Check(party.All(c=>c.YardWanted&&c.YardVisit&&c.Yard!=0&&c.Yard==leader.Yard),"6 s later: "+State(party));
                    foreach(var c in clients.ToArray())As(c,c.Dispose);
                }});
            Test("R1150: an invite accepted while the matching is being called off is gone into as soon as it is, and stays on its card when the match has started instead",()=>{
                foreach(bool card in new[]{true,false})foreach(int after in new[]{0,2})
                {
                    lastSeat(1,3,.2f);var p=clients[4];var friend=clients[5];
                    As(friend,()=>friend.InviteToParty(p.Self));fine(3);Check(p.Invites.Count==1,"setup: no invite");
                    As(p,p.CancelMatching);fine(after);Check(p.Leaving,"setup: the cancel is over");
                    As(p,()=>{if(card)p.AcceptInvite(friend.Party);else p.JoinParty(friend.Party);});
                    Check(p.Leaving&&p.Error==""&&p.Invites.Count==1,"refused in the middle of a cancel: "+p.Error);
                    fine(40);Check(p.Party==friend.Party&&p.Match==0&&p.Error==""&&p.Invites.Count==0,"4 s later: party "+p.Party+" of "+friend.Party+" "+p.Error);
                    foreach(var c in clients.ToArray())As(c,c.Dispose);
                }
                bool undone=false;
                for(int press=2;press<30&&!undone;press++)
                {
                    lastSeat(1,3,.5f);var p=clients[4];var friend=clients[5];ulong own=p.Party;
                    As(friend,()=>friend.InviteToParty(p.Self));fine(3);Queue(friend,GameModes.KingRush);fine(press);
                    As(p,p.CancelMatching);bool asked=p.Leaving;As(p,()=>p.AcceptInvite(friend.Party));fine(30);
                    undone=asked&&p.Started;if(undone)Check(p.Party==own&&p.Invites.Count==1&&p.LeaveUndone!="","undone: party "+p.Party+", invites "+p.Invites.Count);
                    foreach(var c in clients.ToArray())As(c,c.Dispose);
                }
                Check(undone,"no cancel was undone");});
            Test("R1150: a party that has called off "+SteamSession.LeaveHolds+" times in one room is waited for again "+SteamSession.LeaveHoldsFor+" s later",()=>{
                int asked=0;
                for(int press=0;press<=4;press++)
                {
                    var party=lastSeat(2,3,.2f);var leader=party[0];var host=clients[0];var last=clients.Last();ulong room=leader.Match;string what="the cancel "+press*.1f+" s after the last search came in: ";
                    for(int n=0;n<SteamSession.LeaveHolds;n++)
                    {
                        As(leader,leader.CancelMatching);for(int i=0;i<60&&party.Any(c=>c.Match!=0);i++)fine(1);fine(5);As(leader,()=>leader.FindMatch());int t=0;
                        for(;t<120&&!(party.All(c=>c.Match==room&&c.Roster.ContainsKey(c.Self)&&host.Roster.ContainsKey(c.Self))&&RoomData(host,"grant_"+leader.Self).EndsWith("|ok"));t++)fine(1);
                        Check(t<120&&!host.Started,what+"setup: not back in that room");
                    }
                    fine((int)(SteamSession.LeaveHoldsFor*10));Queue(last,GameModes.KingRush);for(int t=0;t<60&&last.Match==0;t++)fine(1);fine(press);
                    if(!leader.Started){asked++;As(leader,leader.CancelMatching);}
                    fine(80);whole(party,3,what);foreach(var c in clients.ToArray())As(c,c.Dispose);
                }
                Check(asked>=3,"the moment was missed: asked "+asked);});
            Test("R1150: a leader with a party goes into no other party in the middle of its cancel - the rest would stay behind in the room - and after it as ever",()=>{
                foreach(float delay in new[]{0f,.2f,.5f})foreach(int after in new[]{0,1,2})
                {
                    var party=lastSeat(2,3,delay);var leader=party[0];var member=party[1];var friend=clients.Last();ulong own=leader.Party;string what="data "+delay+" s late, accepted "+after*.1f+" s after the cancel: ";
                    As(friend,()=>friend.InviteToParty(leader.Self));fine(3);Check(leader.Invites.Count==1,"setup: no invite");
                    As(leader,leader.CancelMatching);fine(after);if(!leader.Leaving){Check(delay==0f,"setup: the cancel is over");foreach(var c in clients.ToArray())As(c,c.Dispose);continue;}
                    As(leader,()=>leader.AcceptInvite(friend.Party));
                    Check(leader.Leaving&&leader.Error!=""&&leader.Invites.Count==1,what+"not told to call off first: '"+leader.Error+"', invites "+leader.Invites.Count);
                    fine(40);Check(party.All(c=>c.Match==0&&!c.Searching&&c.Party==own),what+"4 s later: "+string.Join(" ",party.Select(c=>c.Self+":"+c.Match+" in "+c.Party)));
                    As(leader,()=>leader.AcceptInvite(friend.Party));fine(30);
                    Check(leader.Party==friend.Party&&leader.Invites.Count==0&&member.Match==0&&member.Party==own,what+"accepted once more: party "+leader.Party+", the member's match "+member.Match);
                    foreach(var c in clients.ToArray())As(c,c.Dispose);
                }});
            Test("R1150: an invite accepted while matching is refused, as ever, but stays on its card to be taken after the cancel",()=>{
                foreach(int size in new[]{1,2})
                {
                    var party=lastSeat(size,3,.2f);var p=party[0];var friend=clients.Last();
                    As(friend,()=>friend.InviteToParty(p.Self));fine(3);As(p,()=>p.AcceptInvite(friend.Party));
                    Check(p.Match!=0&&!p.Leaving&&p.Error!=""&&p.Invites.Count==1,"while matching: match "+p.Match+", '"+p.Error+"', invites "+p.Invites.Count);
                    As(p,p.CancelMatching);fine(30);Check(p.Match==0&&p.Invites.Count==1&&p.Error=="","3 s after the cancel: match "+p.Match+", invites "+p.Invites.Count+", still told '"+p.Error+"'");
                    As(p,()=>p.AcceptInvite(friend.Party));Check(p.Error=="","accepted after the cancel and told '"+p.Error+"'");fine(30);
                    Check(p.Party==friend.Party&&p.Invites.Count==0,"after the cancel: party "+p.Party+" of "+friend.Party+", '"+p.Error+"'");
                    foreach(var c in clients.ToArray())As(c,c.Dispose);
                }});
            Test("R1150: an invite accepted in the middle of a cancel and declined before it is over leaves the player in its own party",()=>{
                foreach(int after in new[]{0,1,2})
                {
                    lastSeat(1,3,.2f);var p=clients[4];var friend=clients[5];ulong own=p.Party;
                    As(friend,()=>friend.InviteToParty(p.Self));fine(3);
                    As(p,p.CancelMatching);As(p,()=>p.AcceptInvite(friend.Party));fine(after);Check(p.Leaving&&p.Invites.Count==1&&p.Error=="","setup: the cancel is over, or told '"+p.Error+"'");
                    As(p,()=>p.DeclineInvite(friend.Party));fine(40);
                    Check(p.Party==own&&p.Match==0&&p.Invites.Count==0,"4 s later in "+(p.Party==friend.Party?"the party it declined":"party "+p.Party));
                    foreach(var c in clients.ToArray())As(c,c.Dispose);
                }});
            Test("R1150: a party that called off while the room's host stood still, and is back in the same room, is waited for when it calls off again",()=>{
                int back=0,asked=0;
                for(int press=0;press<=8;press++)
                {
                    var party=lastSeat(1,3,.2f);var leader=party[0];var host=clients[0];ulong room=leader.Match;string what="the second cancel "+press*.1f+" s after the last search came in: ";
                    // Its host stands still for 2 s and more: the cancel goes through without an answer, and the search finds the room again.
                    As(leader,leader.CancelMatching);Pause(host);
                    for(int t=0;t<30&&leader.Leaving;t++)fine(1);Check(!leader.Leaving&&leader.Match==0,"setup: the cancel did not go through by itself");
                    fine(3);As(leader,()=>leader.FindMatch());fine(12);Resume();fine(80);
                    if(leader.Match!=room){foreach(var c in clients.ToArray())As(c,c.Dispose);continue;}
                    back++;Check(leader.Roster.ContainsKey(leader.Self)&&RoomData(host,"leaving")=="",what+"back in its seat, still on the way out: '"+RoomData(host,"leaving")+"'");
                    Queue(clients.Last(),GameModes.KingRush);for(int t=0;t<40&&clients.Last().Match==0;t++)fine(1);fine(press);
                    if(!leader.Started){asked++;As(leader,leader.CancelMatching);}
                    fine(80);whole(party,3,what);foreach(var c in clients.ToArray())As(c,c.Dispose);
                }
                Check(back>=5&&asked>=5,"the moment was missed: back "+back+", asked again "+asked);});
            Test("R1150: a party back in the same room moments after it called off is waited for anew when it calls off again",()=>{
                int asked=0;
                // Why the host still has the first cancel's word: its own PC stood still for so many tenths of a second, or the member did,
                // slow to follow its leader out. (Those pairs are where the second cancel fell into the room's start.)
                foreach(var (hostStood,delay,still,stay) in new[]{(false,.1f,30,0),(false,.1f,40,10),(false,.2f,40,0),(true,.5f,30,25),(true,.5f,20,20),(true,.5f,23,20)})for(int press=0;press<=4;press++)
                {
                    var party=lastSeat(hostStood?1:2,3,delay);var leader=party[0];var host=clients[0];var last=clients.Last();ulong room=leader.Match;
                    string what=(hostStood?"the host":"the member")+" stood still for "+still*.1f+" s, data "+delay+" s late, back for "+stay*.1f+" s, the second cancel "+press*.1f+" s after the last search came in: ";
                    if(hostStood)Pause(host);As(leader,leader.CancelMatching);if(!hostStood)Pause(party[1]);
                    int t=0;for(;t<40&&leader.Leaving;t++)fine(1);fine(2);As(leader,()=>leader.FindMatch());for(t+=2;t<still;t++)fine(1);Resume();
                    for(t=0;t<120&&!(party.All(c=>c.Match==room&&c.Roster.ContainsKey(c.Self)&&host.Roster.ContainsKey(c.Self))&&RoomData(host,"grant_"+leader.Self).EndsWith("|ok"));t++)fine(1);
                    Check(t<120,what+"setup: not back in that room");
                    fine(stay);Queue(last,GameModes.KingRush);for(t=0;t<60&&last.Match==0;t++)fine(1);fine(press);
                    if(!leader.Started){asked++;As(leader,leader.CancelMatching);}
                    fine(80);whole(party,3,what);foreach(var c in clients.ToArray())As(c,c.Dispose);
                }
                Check(asked>=20,"the moment was missed: asked again "+asked);});
            Test("R1150: a cancel asked while the room changes hands is heard by the next host before it starts the room",()=>{
                int moved=0,gone=0,undone=0;
                for(int last=0;last<=24;last+=3)for(int press=0;press<=30;press+=2)
                {
                    var party=lastSeat(2,3,.5f);var leader=party[0];var host=clients[0];string what="the last seat asked for at "+last*.1f+" s, the cancel at "+press*.1f+" s: ";
                    clients[1].LocalFitness=1400;   // the room moves to that PC within the next seconds
                    bool pressed=false;
                    for(int t=0;t<60;t++)
                    {
                        if(t==last)Queue(clients.Last(),GameModes.KingRush);
                        if(t==press&&!leader.Started){As(leader,leader.CancelMatching);pressed=true;}
                        fine(1);
                    }
                    if(!host.IsHost)moved++;
                    fine(30);if(pressed){if(leader.Started)undone++;else gone++;}
                    whole(party,3,what);foreach(var c in clients.ToArray())As(c,c.Dispose);
                }
                Check(moved>=40&&gone>=40&&undone>=5,"the moment was missed: "+moved+" moved, "+gone+" gone, "+undone+" undone");});
            Test("R1150: those with no seat in the room hold its start up for nobody, however they come and go",()=>{
                lastSeat(1,3,.2f);var host=clients[0];ulong room=host.Match;Queue(clients.Last(),GameModes.KingRush);int full=-1,started=-1;
                for(int t=0;t<120&&started<0;t++)
                {
                    // Two modified games by turns: into Steam's room (it takes more people than it has seats), "leave", out 2.8 s later.
                    ulong id=901+(ulong)(t/14%2);var l=FakeSteam.Lobbies[room];
                    if(t%14==0){FakeSteam.User=1802+1-id;if(l.Members.Contains(1802+1-id))SteamMatchmaking.LeaveLobby(new CSteamID(room));if(l.Members.Count<l.Limit)l.Members.Add(id);}
                    if(t%5==0&&l.Members.Contains(id)){byte[] b=System.Text.Encoding.UTF8.GetBytes("{\"kind\":\"leave\",\"ticket\":\""+(t+16).ToString("x8")+"\",\"party\":"+id+",\"members\":["+id+"]}");
                        FakeSteam.User=id;SteamMatchmaking.SendLobbyChatMsg(new CSteamID(room),b,b.Length);}
                    fine(1);if(full<0&&host.Roster.Count==6)full=t;if(host.Started)started=t;
                }
                Check(full>=0&&started>=0&&started<=full+10,"seats full at "+full*.1f+" s, started at "+started*.1f+" s");});
            Test("R1150: a party that calls off before it has its seats asks for them no more on its way out, and nobody of it is called in",()=>{
                foreach(bool still in new[]{true,false})for(int press=0;press<=6;press++)
                {
                    string what=press*.1f+" s after it came in"+(still?", the host standing still: ":": ");
                    Setup(4,i=>{FakeSteam.DataDelay=.2f;FakeSteam.OwnerDelay=1;return new SteamSession();});
                    foreach(var c in clients){var l=c;l.LocalFitness=400;As(l,()=>l.SetSize(3));}clients[0].LocalFitness=900;
                    JoinParty(2,1);var host=clients[0];var leader=clients[1];Queue(host,GameModes.KingRush);Step(20);Queue(leader,GameModes.KingRush);
                    for(int t=0;t<60&&leader.Match!=host.Match;t++)fine(1);Check(leader.Match!=0&&leader.Match==host.Match,"setup: not in the host's room");
                    // (Standing still for a moment, the room's host hears the request and the cancel in one go.)
                    var member=clients[2];if(still)Pause(host);fine(press);bool seated=leader.Roster.ContainsKey(leader.Self),called=false;As(leader,leader.CancelMatching);
                    for(int t=0;t<32;t++){if(t==12)Resume();fine(1);called|=member.Match!=0;}
                    Check(seated||!called,what+"its party was called into the room it was leaving");
                    Check(leader.Match==0&&!leader.Leaving&&!leader.Searching&&member.Match==0&&member.Error=="",what+"not out of it: "+leader.Match+" "+member.Match+" "+member.Error);
                    foreach(var c in clients.ToArray())As(c,c.Dispose);
                }});
            // ---- R1048 (the user 12-09: "커스텀 매치 끝나고 게임 재시작 시 그 인원 그대로 다시 커스텀 맵 화면으로 돌아오는거"): a room a
            // player made opens again after its match, same number, same seats; everyone done with the result is on its screen.
            Action<SteamSession,ulong> playOut=(maker,room)=>{
                As(maker,maker.StartGame);Step(40);Check(clients.All(x=>x.Started&&x.Match==room),"setup: the match did not start: "+maker.Error);
                var host=clients.First(x=>x.IsHost);
                foreach(var x in clients.ToArray())As(x,x.SawResult);
                As(host,host.EndMatch);Step(5);Check(RoomData(host,"ended")=="1","setup: the match is not over");};
            Test("R1048: a room a player made opens again after its match - the same people, seats, bots and manager, and the next match starts once all are back",()=>{
                Room(new[]{500,400,300,350});var maker=clients[0];ulong room=maker.Match;
                As(maker,()=>maker.AddTestBot(0));Step(10);
                Check(maker.TestBots(0)==1&&maker.Roster.Count==5,"setup: a test bot: "+maker.TestBots(0));
                var seats=clients.ToDictionary(x=>x.Self,x=>maker.SeatOf(x.Self));
                playOut(maker,room);
                var host=clients.First(x=>x.IsHost);
                // A player back before the room's host: it waits on the room's screen and stays out of the finished match.
                var early=clients.First(x=>x!=host);
                As(early,early.Cancel);Step(20);
                Check(early.Match==room&&!early.Started&&early.BackInRoom&&early.RoomReopening&&early.Error==""&&RoomData(host,"phase")=="playing"&&host.Started,
                      "the early one did not wait on the room's screen: started "+early.Started+" phase "+RoomData(host,"phase")+" "+early.Error);
                // The host back: the room is a waiting room again, under its own number.
                As(host,host.Cancel);Step(20);
                Check(RoomData(host,"phase")=="waiting"&&RoomData(host,"round")=="1"&&RoomData(host,"ended")==""&&RoomData(host,"starters")==""&&RoomData(host,"go")==""&&FakeSteam.Lobbies[room].Joinable,
                      "the room did not open again: phase "+RoomData(host,"phase")+" round "+RoomData(host,"round")+" ended "+RoomData(host,"ended"));
                Check(clients.All(x=>x.Match==room&&!x.Started&&x.Error==""&&x.Roster.Count==5&&x.Manager==maker.Self&&x.Host==host.Self),
                      "not everyone is in the room again: "+string.Join(" ",clients.Select(x=>x.Match+"/"+x.Roster.Count+"/"+x.Manager)));
                Check(clients.All(x=>clients.All(y=>x.SeatOf(y.Self)==seats[y.Self]))&&maker.TestBots(0)==1,"the seats or the bot changed: "+maker.TestBots(0));
                // The others are still on their result: the start waits for them.
                var away=clients.Where(x=>x!=host&&x!=early).ToList();
                Check(away.All(x=>x.AwayInResult&&!x.BackInRoom)&&clients.All(x=>x.AwayCount==away.Count)&&!maker.CanStartGame&&!clients.Any(x=>x.CanStartGame),
                      "the room could start with players still on their result: "+string.Join(" ",clients.Select(x=>x.AwayCount)));
                foreach(var x in away)As(x,x.Cancel);Step(20);
                Check(clients.All(x=>x.AwayCount==0&&x.BackInRoom&&x.Match==room&&x.Error=="")&&maker.CanStartGame,"everyone is back but the room cannot start: "+maker.Error);
                // The next match, in the same room, with the same seats.
                As(maker,maker.StartGame);Step(40);
                Check(clients.All(x=>x.Started&&x.Match==room&&x.Error==""&&x.Roster.Count==5)&&clients.All(x=>clients.All(y=>x.SeatOf(y.Self)==seats[y.Self])),
                      "the next match did not start as the last: "+string.Join(" ",clients.Select(x=>x.Started+"/"+x.Error)));
                // And the one after it: the room opens again a second time.
                var host2=clients.First(x=>x.IsHost);
                foreach(var x in clients)As(x,x.SawResult);
                As(host2,host2.EndMatch);Step(5);
                foreach(var x in clients.Where(x=>x!=host2).Concat(new[]{host2}).ToList())As(x,x.Cancel);Step(30);
                Check(RoomData(host2,"round")=="2"&&RoomData(host2,"phase")=="waiting"&&clients.All(x=>x.Match==room&&!x.Started&&x.AwayCount==0&&x.Error=="")&&maker.CanStartGame,
                      "the room did not open a second time: round "+RoomData(host2,"round"));});
            Test("R1048: a player who closes the game on the result gives its seat up; a public room still sends everyone to the lobby",()=>{
                Room(new[]{500,400,300});var maker=clients[0];ulong room=maker.Match;
                playOut(maker,room);
                var host=clients.First(x=>x.IsHost);var gone=clients.First(x=>x!=host&&x!=maker);
                As(gone,gone.LeaveRoom);Step(5);
                Check(gone.Match==0&&!gone.Started,"the leaver is still in the room");
                foreach(var x in clients.Where(x=>x!=gone))As(x,x.Cancel);Step(30);
                Check(clients.Where(x=>x!=gone).All(x=>x.Match==room&&!x.Started&&x.Roster.Count==2&&!x.Roster.ContainsKey(gone.Self)&&x.Error=="")&&maker.CanStartGame,
                      "the room did not open again without the leaver: "+string.Join(" ",clients.Select(x=>x.Roster.Count)));
                foreach(var x in clients.ToArray())As(x,x.Dispose);
                Setup(2);var a=clients[0];var b=clients[1];Duel(a,b);ulong pub=a.Match;
                foreach(var x in clients)As(x,x.SawResult);
                var h=clients.First(x=>x.IsHost);As(h,h.EndMatch);Step(5);
                foreach(var x in clients)As(x,x.Cancel);Step(10);
                Check(clients.All(x=>x.Match==0&&!x.Started&&!x.BackInRoom),"a public room kept its players after the match: "+a.Match+" "+b.Match);});
            Test("R1048: the room's host closes the game on the result; the next PC opens the room again",()=>{
                Room(new[]{500,400,300});var maker=clients[0];ulong room=maker.Match;
                playOut(maker,room);
                var host=clients.First(x=>x.IsHost);
                foreach(var x in clients.Where(x=>x!=host).ToList())As(x,x.Cancel);Step(5);
                FakeSteam.Crash(host.Self);clients.Remove(host);
                for(int t=0;t<120&&RoomData(clients[0],"phase")!="waiting";t++)Step(1);
                Step(20);
                Check(RoomData(clients[0],"phase")=="waiting"&&RoomData(clients[0],"round")=="1"&&clients.All(x=>x.Match==room&&!x.Started&&x.Roster.Count==2&&x.Error=="")&&
                      clients.Count(x=>x.IsHost)==1&&clients.Any(x=>x.CanStartGame),
                      "the room did not open again under the next PC: phase "+RoomData(clients[0],"phase")+" "+string.Join(" ",clients.Select(x=>x.Match+"/"+x.Roster.Count+"/"+x.IsHost+"/"+x.Error)));});
            // R1138: the host leaves on the result with a party behind it. Its member, the best PC left, takes the finished match
            // over, goes back to the room's screen and follows its leader out before the room has opened again.
            Test("R1138: a party that ran a room's match leaves on the result: the room is handed on to those who stay, not closed under them",()=>{
                Setup(4);int[] fit={401,402,900,404};for(int i=0;i<4;i++)clients[i].LocalFitness=fit[i];
                var maker=clients[0];As(maker,()=>maker.FindMatch(true));Step(10);ulong room=maker.Match;
                var other=clients[1];As(other,()=>other.JoinPrivateMatch(room));Step(20);
                JoinParty(3,2);var lead=clients[2];var member=clients[3];As(lead,()=>lead.JoinPrivateMatch(room));Step(45);
                Check(maker.CanStartGame&&clients.All(x=>x.Match==room&&x.Roster.Count==4),"setup: four in the room: "+lead.Error);
                playOut(maker,room);Check(lead.IsHost,"setup: the party's leader ran the match");
                As(lead,lead.LeaveRoom);Step(3);
                Check(member.IsHost,"setup: its member runs the finished match");
                foreach(var x in new[]{maker,other,member})if(x.Match==room)As(x,x.Cancel);
                // (The seats of those not in Steam's list are held 3 s, R689.)
                for(int t=0;t<120&&!(maker.CanStartGame&&maker.Roster.Count==2);t++)Step(1);
                Check(lead.Match==0&&member.Match==0,"the party did not leave together: "+lead.Match+" "+member.Match);
                Check(maker.Match==room&&other.Match==room&&maker.Error==""&&other.Error==""&&maker.Roster.Count==2&&maker.CanStartGame,
                      "the room closed under those who stayed: "+maker.Match+"/"+maker.Roster.Count+" "+maker.Error+" | "+other.Error);
                As(maker,maker.StartGame);Step(40);
                Check(maker.Started&&other.Started&&maker.Match==room&&other.Match==room,"their next match did not start: "+maker.Error);});
            // ---- R1134 (found beside the 60 a second): the second match of a room a player made.
            Test("R1134: players back from the result after the room had opened again do not mark the next match as over: a new host goes on with it, a player who falls out of it may come back",()=>{
                Room(new[]{500,400,300,350});var maker=clients[0];ulong room=maker.Match;
                playOut(maker,room);
                var host=clients.First(x=>x.IsHost);var late=clients.Where(x=>x!=host).ToList();
                As(host,host.Cancel);Step(20);
                Check(RoomData(host,"round")=="1"&&late.All(x=>x.AwayInResult),"setup: the room is open and the others are on their result");
                foreach(var x in late)As(x,x.Cancel);Step(20);
                Check(clients.All(x=>x.AwayCount==0&&x.BackInRoom&&x.Match==room)&&maker.CanStartGame,"setup: everyone is back: "+maker.Error);
                As(maker,maker.StartGame);foreach(var x in clients)As(x,()=>x.ReportLoading(100));Step(40);
                Check(clients.All(x=>x.Started&&x.Match==room&&!x.MatchEnded),"setup: the next match: "+maker.Error);
                var second=clients.First(x=>x.IsHost);
                FakeSteam.Crash(second.Self);clients.Remove(second);
                for(int t=0;t<120&&!clients.Any(x=>x.IsHost);t++)Step(1);
                Step(20);
                Check(clients.Count(x=>x.IsHost)==1&&RoomData(clients[0],"ended")==""&&clients.All(x=>x.Started&&x.Match==room&&!x.MatchEnded&&x.Error==""),
                      "the new host ended the running match: ended '"+RoomData(clients[0],"ended")+"' "+string.Join(" ",clients.Select(x=>x.Started+"/"+x.MatchEnded)));
                // One of them leaves the running match: out of it, not back to its room's screen, and with a way back in.
                var leaver=clients.First(x=>!x.IsHost);
                As(leaver,leaver.Cancel);Step(5);
                Check(leaver.Match==0&&!leaver.BackInRoom&&leaver.CanRejoin&&leaver.RejoinMatch==room,"the leaver: match "+leaver.Match+" back "+leaver.BackInRoom+" may return "+leaver.CanRejoin);
                As(leaver,leaver.Rejoin);for(int t=0;t<60&&!leaver.Started;t++)Step(1);
                Check(leaver.Match==room&&leaver.Started&&!leaver.MatchEnded,"it did not come back: "+leaver.Error);});
            Test("R1134: a player who leaves its result in the very moment the room opens again is back in it, and the next match starts",()=>{
                Room(new[]{500,400,300});var maker=clients[0];ulong room=maker.Match;
                playOut(maker,room);
                var host=clients.First(x=>x.IsHost);var others=clients.Where(x=>x!=host).ToList();
                As(host,host.Cancel);
                // The host's PC opens the room; the others have not looked at it since.
                for(int t=0;t<40&&RoomData(host,"round")!="1";t++){UnityEngine.Time.realtimeSinceStartup+=.3f;As(host,host.Tick);}
                Check(RoomData(host,"round")=="1"&&RoomData(host,"phase")=="waiting"&&others.All(x=>x.Started),"setup: the room is open, the others still in the last match: "+RoomData(host,"round"));
                foreach(var x in others)As(x,x.Cancel);
                Step(20);
                Check(clients.All(x=>x.AwayCount==0&&x.BackInRoom&&!x.RoomReopening&&x.Match==room&&x.Error=="")&&maker.CanStartGame,
                      "everyone went back and the room cannot start: "+string.Join(" ",clients.Select(x=>x.AwayCount+"/"+x.RoomReopening))+" "+maker.Error);
                As(maker,maker.StartGame);Step(40);
                Check(clients.All(x=>x.Started&&x.Match==room&&!x.MatchEnded&&x.Error==""),"the next match did not start: "+string.Join(" ",clients.Select(x=>x.Started+"/"+x.Error)));});
            Test("R1134: a player who left the room for good after its match and comes back by its number plays the next one like anyone",()=>{
                Room(new[]{500,400,300});var maker=clients[0];ulong room=maker.Match;
                playOut(maker,room);
                var host=clients.First(x=>x.IsHost);var gone=clients.First(x=>x!=host&&x!=maker);
                As(gone,gone.LeaveRoom);Step(5);Check(gone.Match==0,"setup: it left the room");
                foreach(var x in clients.Where(x=>x!=gone).ToList())As(x,x.Cancel);Step(30);
                As(gone,()=>gone.JoinPrivateMatch(room));Step(20);
                Check(clients.All(x=>x.Match==room&&x.Roster.Count==3&&x.AwayCount==0)&&maker.CanStartGame,"setup: it is in the room again: "+gone.Error+maker.Error);
                As(maker,maker.StartGame);foreach(var x in clients)As(x,()=>x.ReportLoading(100));Step(40);
                Check(clients.All(x=>x.Started&&x.Match==room&&!x.MatchEnded),"setup: the next match: "+maker.Error);
                As(gone,gone.Cancel);Step(5);
                Check(gone.Match==0&&!gone.BackInRoom&&gone.CanRejoin&&gone.RejoinMatch==room,"its result was taken for seen already: match "+gone.Match+" back "+gone.BackInRoom+" may return "+gone.CanRejoin);});
            Test("R1134: a room opened again and left by its host before the next PC had looked at it once goes on under that PC, whoever Steam gives the room to",()=>{
                // (the next in line by its machine is the second or the third who came: Steam's new owner is the one or the other)
                foreach(var fit in new[]{new[]{900,800,300},new[]{900,300,800}})foreach(bool crash in new[]{false,true}){
                    Room(fit);var maker=clients.First(x=>x.IsManager);ulong room=maker.Match;string how=" ("+string.Join("/",fit)+(crash?", crashed)":", left)");
                    playOut(maker,room);
                    var host=clients.First(x=>x.IsHost);var next=clients.Where(x=>x!=host).OrderByDescending(x=>x.LocalFitness).First();var third=clients.First(x=>x!=host&&x!=next);
                    As(host,host.Cancel);
                    // The next one's frame hangs meanwhile (its lobby loads, or its window is held).
                    for(int t=0;t<40&&RoomData(host,"round")!="1";t++){UnityEngine.Time.realtimeSinceStartup+=.3f;As(host,host.Tick);As(third,third.Tick);}
                    Check(RoomData(host,"round")=="1"&&RoomData(host,"phase")=="waiting","setup: the room is open again"+how);
                    for(int t=0;t<3;t++){UnityEngine.Time.realtimeSinceStartup+=.3f;As(host,host.Tick);As(third,third.Tick);}
                    if(crash)FakeSteam.Crash(host.Self);else As(host,host.LeaveRoom);
                    clients.Remove(host);
                    Step(5);foreach(var x in clients.ToArray())As(x,x.Cancel);
                    int waited=0;for(;waited<200&&!clients.Any(x=>x.CanStartGame);waited++)Step(1);
                    Check(clients.All(x=>x.Match==room&&x.Error==""&&x.Roster.Count==2)&&clients.Count(x=>x.IsHost)==1&&clients.Any(x=>x.CanStartGame),
                          "the room did not go on"+how+": "+string.Join(" ",clients.Select(x=>x.Match+"/"+x.Roster.Count+"/"+x.IsHost+"/"+x.Status+"/"+x.Error)));
                    var starts=clients.First(x=>x.CanStartGame);
                    As(starts,starts.StartGame);foreach(var x in clients)As(x,()=>x.ReportLoading(100));Step(40);
                    Check(clients.All(x=>x.Started&&x.Match==room),"the next match did not start"+how+": "+starts.Error);
                    foreach(var x in clients.ToArray())As(x,x.Dispose);}});
            Test("R1134: a player whose match is over as it comes back into it goes back to the room's screen like the others, before the room is open again or after",()=>{
                foreach(bool opened in new[]{false,true}){
                    Room(new[]{900,500,300,400});var mgr=clients.First(x=>x.IsManager);ulong room=mgr.Match;
                    As(mgr,mgr.StartGame);foreach(var x in clients)As(x,()=>x.ReportLoading(100));Step(40);
                    Check(clients.All(x=>x.Started),"setup: the match");
                    var host=clients.First(x=>x.IsHost);var late=clients.First(x=>x!=host&&x!=mgr);
                    As(late,late.LeaveByChoice);Step(3);Check(late.CanRejoin,"setup: it may go back");
                    As(late,late.Rejoin);for(int t=0;t<60&&!late.Started;t++)Step(1);
                    Check(late.Started&&late.Match==room&&!late.MatchEnded,"setup: it is back in its seat and its scene loads");
                    foreach(var x in clients)if(x!=late)As(x,x.SawResult);
                    As(host,host.EndMatch);Step(5);
                    // What its scene link reads then (SteamPawnRushLink.OverWithoutUs): the match is over, and once the room is open again
                    // this PC is one still on its result.
                    Check(late.Started&&late.MatchEnded,"the late one does not see that the match is over");
                    if(opened){foreach(var x in clients.ToArray())if(x!=late)As(x,x.Cancel);Step(12);Check(RoomData(mgr,"round")=="1"&&late.AwayInResult&&!late.Started&&!clients.Any(x=>x.CanStartGame),"setup: the room waits for it");}
                    As(late,()=>late.Cancel("the race ended without this PC"));Step(3);
                    Check(late.Match==room&&late.BackInRoom&&!late.Started&&late.Error=="","it is not on the room's screen: "+late.Match+" "+late.Error);
                    if(!opened){foreach(var x in clients.ToArray())if(x!=late)As(x,x.Cancel);}
                    Step(20);
                    Check(clients.All(x=>x.Match==room&&x.AwayCount==0&&x.Error=="")&&clients.Any(x=>x.CanStartGame),"the room cannot start again: "+string.Join(" ",clients.Select(x=>x.AwayCount+"/"+x.Error)));
                    foreach(var x in clients.ToArray())As(x,x.Dispose);}});
            Test("R1134: every PC notes when it saw each match of a room start - later than anything of the match before it, and not again while it runs",()=>{
                Room(new[]{500,400,300});var maker=clients[0];ulong room=maker.Match;
                Check(clients.All(x=>x.StartedHere==0),"before any match");
                float before=UnityEngine.Time.realtimeSinceStartup;
                As(maker,maker.StartGame);Step(40);
                var first=clients.ToDictionary(x=>x.Self,x=>x.StartedHere);
                Check(clients.All(x=>x.Started&&first[x.Self]>=before&&first[x.Self]<=UnityEngine.Time.realtimeSinceStartup-6),"the first start: "+string.Join(" ",first.Values)+" from "+before);
                Step(200);Check(clients.All(x=>x.StartedHere==first[x.Self]),"it moved while the match ran");
                var host=clients.First(x=>x.IsHost);foreach(var x in clients)As(x,x.SawResult);As(host,host.EndMatch);Step(5);
                foreach(var x in clients.ToArray())As(x,x.Cancel);Step(30);
                Check(clients.All(x=>!x.Started&&x.StartedHere==first[x.Self])&&maker.CanStartGame,"back in the room: "+maker.Error);
                float over=UnityEngine.Time.realtimeSinceStartup;
                As(maker,maker.StartGame);Step(40);
                Check(clients.All(x=>x.Started&&x.Match==room&&x.StartedHere>=over),"the second start: "+string.Join(" ",clients.Select(x=>x.StartedHere))+" from "+over);});
            // ---- R1052 (the 12-09 test with 11 PCs): a player left, its host left 8 s later and handed the running match to
            // that player - still in the host's Steam list - and three PCs took the match over within a second. A host's link
            // reports how long it has not heard each player (ReportPeerSilence); a PC's Steam list may lag (FakeSteam.Unseen).
            Func<int> hosts=()=>clients.Count(x=>x.IsHost);
            Test("R1052: a host never hands a running match to a player its link stopped hearing, nor names it to come after it; a host on record that never answers is replaced",()=>{
                Room(new[]{900,800,700,600});var a=clients[0];var b=clients[1];var c=clients[2];var d=clients[3];ulong room=a.Match;
                As(a,a.StartGame);foreach(var x in clients)As(x,()=>x.ReportLoading(100));Step(40);
                Check(a.IsHost&&clients.All(x=>x.Started)&&RoomData(a,"successors")==$"{b.Self},{c.Self},{d.Self}","setup: "+RoomData(a,"successors"));
                bool toGhost=false;FakeSteam.Wrote=(l,key,value)=>{if(key=="host"&&value==b.Self.ToString())toGhost=true;};
                // B closes its game. The host's Steam still lists it (C's and D's do not), and the host's link no longer hears it.
                As(b,b.Cancel);clients.Remove(b);var steam=FakeSteam.Lobbies[room];steam.Members.Add(b.Self);
                FakeSteam.Unseen.Add((c.Self,b.Self));FakeSteam.Unseen.Add((d.Self,b.Self));
                float silent=0;
                for(int t=0;t<27;t++)
                {
                    silent+=.3f;float s=silent;
                    As(a,()=>{a.ReportPeerSilence(b.Self,s);a.ReportPeerSilence(c.Self,0);a.ReportPeerSilence(d.Self,0);});Step(1);
                    if(s>=SteamSession.PeerLostAfter+2.4f)Check(!HostElection.Decode(RoomData(a,"successors")).Contains(b.Self),"the host still names the player it does not hear to come after it: "+RoomData(a,"successors"));
                }
                Check(a.IsHost&&a.Started&&a.Roster.ContainsKey(b.Self),"setup: the player Steam still lists lost its seat (it may still be loading)");
                // The host leaves 8 s after it: the match goes to the next PC it hears, and everyone follows that one.
                As(a,a.Cancel);clients.Remove(a);
                for(int t=0;t<20;t++){Step(1);Check(hosts()<=1,"two hosts at once");}
                Check(!toGhost&&c.IsHost&&d.Host==c.Self&&c.Epoch==d.Epoch&&Owner(c)==c.Self&&RoomData(c,"host")==c.Self.ToString()&&clients.All(x=>x.Started&&x.Error==""),
                      "the match went to the player who had left: record "+RoomData(c,"host")+", C hosts "+c.IsHost+", D follows "+d.Host);
                // Again with nothing from the host's link (B froze a moment before, still in every list): the match goes to B,
                // which never answers. The others replace it as a host that went silent, and the room is never B's.
                Room(new[]{900,800,700,600});a=clients[0];b=clients[1];c=clients[2];d=clients[3];room=a.Match;
                As(a,a.StartGame);foreach(var x in clients)As(x,()=>x.ReportLoading(100));Step(40);
                Check(a.IsHost&&RoomData(a,"successors").StartsWith(b.Self+","),"setup: "+RoomData(a,"successors"));
                PowerOff(b);steam=FakeSteam.Lobbies[room];steam.Members.Remove(b.Self);steam.Members.Add(b.Self);
                As(a,a.Cancel);clients.Remove(a);
                // Each PC's link hears the host it follows only if that PC runs.
                Action hear=()=>{foreach(var x in clients){var y=x;As(y,()=>y.ReportHostSilence(clients.Any(h=>h.Self==y.Host&&h.IsHost)?0:5));}};
                bool handed=false;
                for(int t=0;t<25;t++)
                {
                    hear();Step(1);handed|=c.Host==b.Self;
                    Check(hosts()<=1&&Owner(c)!=b.Self,"two hosts at once, or the room went to the PC that never answered");
                }
                Check(handed,"setup: the match was not handed to the frozen player");
                Check(c.IsHost&&d.Host==c.Self&&c.Epoch==d.Epoch&&Owner(c)==c.Self&&RoomData(c,"host")==c.Self.ToString()&&clients.All(x=>x.Started&&x.Error==""),
                      "the host on record that never answered was not replaced: C hosts "+c.IsHost+", D follows "+d.Host+", record "+RoomData(c,"host"));
                Check(!SteamEdition.TellsHost||c.Note.Contains("연결이 끊겨"),"the line does not say the host's connection was lost: "+c.Note);});
            Test("R1052: a running match's host crashes while one PC's Steam list lags: that PC waits its turn and never takes the match beside the next in line",()=>{
                Room(new[]{900,800,700,600,500});var a=clients[0];var b=clients[1];var c=clients[2];var d=clients[3];var e=clients[4];
                As(a,a.StartGame);foreach(var x in clients)As(x,()=>x.ReportLoading(100));Step(40);
                Check(a.IsHost&&RoomData(a,"successors")==$"{b.Self},{c.Self},{d.Self},{e.Self}","setup: "+RoomData(a,"successors"));
                // C's Steam does not list B for a moment (PITFALLS §51) just as the host's game dies.
                FakeSteam.Unseen.Add((c.Self,b.Self));FakeSteam.Crash(a.Self);clients.Remove(a);
                for(int t=0;t<6;t++){Step(1);Check(!c.IsHost&&hosts()<=1,"the PC whose list lagged took the match: hosts "+hosts());}
                Check(b.IsHost&&d.Host==b.Self&&e.Host==b.Self,"setup: the next in line did not step in: "+d.Host+" "+e.Host);
                FakeSteam.Unseen.Clear();
                for(int t=0;t<30;t++){Step(1);Check(!c.IsHost&&hosts()<=1,"the PC whose list lagged took the match: hosts "+hosts());}
                Check(b.IsHost&&clients.All(x=>x.Host==b.Self&&x.Epoch==b.Epoch&&x.Started&&x.Error=="")&&Owner(b)==b.Self&&RoomData(b,"host")==b.Self.ToString(),
                      "not everyone follows the next in line: "+string.Join(" ",clients.Select(x=>x.Self+">"+x.Host+"@"+x.Epoch)));});
            Test("R1052: leavers one after another - a player the host's link lost, the host, the next host, one gone before it took the role, a crash - never make two hosts, and the record names nobody outside the room",()=>{
                Room(new[]{900,800,700,600,500,400,300});var a=clients[0];var b=clients[1];var c=clients[2];var d=clients[3];var e=clients[4];var f=clients[5];var g=clients[6];ulong room=a.Match;
                As(a,a.StartGame);foreach(var x in clients)As(x,()=>x.ReportLoading(100));Step(40);
                Check(a.IsHost&&clients.All(x=>x.Started),"setup: a running match of seven");
                var steam=FakeSteam.Lobbies[room];string bad="";
                FakeSteam.Wrote=(l,key,value)=>{if(l.Id==room&&key=="host"&&(value==b.Self.ToString()||!l.Members.Any(m=>m.ToString()==value)))bad+=value+" ";};
                // B closes its game; only the host's Steam still lists it, and the host's link no longer hears it.
                As(b,b.Cancel);clients.Remove(b);steam.Members.Add(b.Self);
                foreach(var x in clients)if(x!=a)FakeSteam.Unseen.Add((x.Self,b.Self));
                float silent=0;
                Action tick=()=>{silent+=.3f;float s=silent;if(a.Match!=0&&a.IsHost)As(a,()=>a.ReportPeerSilence(b.Self,s));Step(1);
                                  Check(hosts()<=1,"two hosts at once: "+string.Join(" ",clients.Where(x=>x.IsHost).Select(x=>x.Self)));};
                for(int t=0;t<15;t++)tick();
                // The host leaves.
                As(a,a.Cancel);clients.Remove(a);
                for(int t=0;t<5;t++)tick();
                Check(c.IsHost&&clients.All(x=>x.Host==c.Self),"setup: C did not take the match: "+string.Join(" ",clients.Select(x=>x.Host)));
                // C leaves and hands the match to D, which leaves before it has looked at the room again.
                As(c,c.Cancel);As(d,d.Cancel);clients.Remove(c);clients.Remove(d);
                Check(RoomData(e,"host")==d.Self.ToString(),"setup: the match was not handed to D: "+RoomData(e,"host"));
                for(int t=0;t<25;t++)tick();
                Check(e.IsHost&&clients.All(x=>x.Host==e.Self&&x.Epoch==e.Epoch),"E did not take over from the PC that left before it took the role: "+string.Join(" ",clients.Select(x=>x.Self+">"+x.Host)));
                // E's game dies: F, next in line, steps in, and G follows.
                FakeSteam.Crash(e.Self);clients.Remove(e);
                for(int t=0;t<15;t++)tick();
                Check(f.IsHost&&g.Host==f.Self&&f.Epoch==g.Epoch&&Owner(f)==f.Self&&RoomData(f,"host")==f.Self.ToString()&&clients.All(x=>x.Started&&x.Error==""),
                      "F did not take the match over: "+g.Host+" / record "+RoomData(f,"host"));
                Check(bad=="","the room's record named the player gone or a PC outside the room: "+bad);});
            Test("R1052: a spectator whose game crashed watches the running match again after a restart; a stranger with the room's number still stays out; a decided match takes nobody back",()=>{
                Room(new[]{500,400,300});var maker=clients[0];var c=clients[2];ulong room=maker.Match;
                string kept="";c.SaveRejoin=v=>kept=v;
                As(c,()=>c.TakeSeat(2));Step(20);
                Check(maker.SeatOf(c.Self)==2&&maker.CanStartGame,"setup: a spectator in its seat");
                As(maker,maker.StartGame);Step(40);
                var host=clients.First(x=>x.IsHost);
                Check(clients.All(x=>x.Started&&x.IsSpectator(c.Self)&&!x.Roster.ContainsKey(c.Self))&&RoomData(host,"watchers")==c.Self.ToString()&&kept==room.ToString(),
                      "setup: the match did not start with its spectator: watchers "+RoomData(host,"watchers")+" kept "+kept);
                // The spectator's game dies: it is struck off the room's list, and the door stays open for it.
                FakeSteam.Crash(c.Self);clients.Remove(c);Step(10);
                Check(!host.IsSpectator(c.Self)&&host.Spectators.Count==0&&FakeSteam.Lobbies[room].Joinable&&RoomData(host,"watchers")==c.Self.ToString(),"the door is shut on the spectator that crashed");
                // Not for a stranger with the room's number.
                FakeSteam.User=50;var stranger=new SteamSession();stranger.DefaultMatchSize=TeamReservations.TeamSize;stranger.Initialize();clients.Add(stranger);Step(5);
                As(stranger,()=>stranger.JoinPrivateMatch(room));Step(40);
                Check(stranger.Match==0&&!stranger.Started&&!stranger.CanRejoin&&!host.IsSpectator(stranger.Self)&&host.Roster.Count==2,"a stranger got into the running match: "+stranger.Error);
                As(stranger,stranger.Dispose);clients.Remove(stranger);
                // The game started again finds its match (kept by the game between runs) and watches it again.
                FakeSteam.User=c.Self;var again=new SteamSession();again.DefaultMatchSize=TeamReservations.TeamSize;again.LoadRejoin=()=>kept;again.SaveRejoin=v=>kept=v;
                again.Initialize();clients.Add(again);Step(20);
                Check(again.CanRejoin&&again.RejoinMatch==room&&again.RejoinMode!=null,"the spectator's game started again is not offered its match: "+again.Error);
                As(again,again.Rejoin);Step(40);
                Check(again.Match==room&&again.Started&&again.Error==""&&!again.CanRejoin&&clients.All(x=>x.IsSpectator(c.Self)&&!x.Roster.ContainsKey(c.Self)&&x.Roster.Count==2),
                      "the spectator did not come back to watch: "+again.Error+" / "+again.Status);
                Step(3);Check(!FakeSteam.Lobbies[room].Joinable&&RoomData(host,"spec")==c.Self.ToString(),"the door is still open with the spectator back: spec "+RoomData(host,"spec"));
                Check(Ask(host,c.Self,"w9",c.Self)=="w9|ok"&&RoomData(host,"spec")==c.Self.ToString(),"the same request again was not simply answered: spec "+RoomData(host,"spec"));
                // Leaving by choice is no crash: it has stopped watching, and nothing holds it out of its next match.
                As(again,again.LeaveByChoice);Step(5);
                Check(again.Match==0&&!again.CanRejoin&&kept==""&&again.Error=="","a spectator that chose to leave is held to the match: kept "+kept+" "+again.Error);
                // Once the match is decided, a spectator whose game dies is not offered it again.
                foreach(var x in clients)As(x,x.SawResult);
                As(host,host.EndMatch);Step(5);
                FakeSteam.Crash(c.Self);clients.Remove(again);Step(5);
                FakeSteam.User=c.Self;var late=new SteamSession();late.DefaultMatchSize=TeamReservations.TeamSize;late.LoadRejoin=()=>room.ToString();late.Initialize();clients.Add(late);Step(20);
                Check(!late.CanRejoin&&late.RejoinMatch==0,"a decided match is offered to its spectator");});
            // ---- R1138 (R2): a match's course is drawn from the room's number and its round (PawnRushSections.MatchSeed), read by each
            // PC twice: as its entrance screen comes up (MatchLoader.Prime) and as its scene does, up to half a minute later
            // (SteamPawnRushLink.Attach). Everyone in the match must read the same both times, whatever happens in between.
            Test("R1138 (R2): a room that plays on - a player who left comes back by its number, two hosts in a row drop out while the scenes load and come back, the host leaves on the result: every PC reads one round for a match, another for the next",()=>{
                Room(new[]{500,400,300});ulong room=clients[0].Match;
                FakeSteam.DataDelay=.6f;FakeSteam.OwnerDelay=.4f;
                var played=new List<(ulong,int)>();
                Func<SteamSession,(ulong,int)> reads=c=>{(ulong,int) v=default;As(c,()=>v=(c.Match,c.RoomRound));return v;};
                Func<ulong,SteamSession> restarted=id=>{
                    FakeSteam.User=id;var c=new SteamSession();c.DefaultMatchSize=TeamReservations.TeamSize;c.LoadRejoin=()=>room.ToString();c.Initialize();clients.Add(c);return c;};
                Action<string,Action> play=(what,loading)=>{
                    for(int t=0;t<100&&!clients.Any(x=>x.CanStartGame);t++)Step(1);
                    var manager=clients.FirstOrDefault(x=>x.CanStartGame);Check(manager!=null&&clients.Count==3&&clients.All(x=>x.Match==room&&!x.Started),what+": the room cannot start");
                    As(manager,manager.StartGame);
                    var shown=new Dictionary<ulong,(ulong,int)>();
                    for(int t=0;t<60&&shown.Count<3;t++){Step(1);foreach(var c in clients)if(c.Started&&!shown.ContainsKey(c.Self))shown[c.Self]=reads(c);}
                    Check(shown.Count==3,what+": the match did not start for everyone");
                    loading?.Invoke();
                    for(int t=0;t<100&&!(clients.Count==3&&clients.All(c=>c.Started&&c.Match==room));t++)Step(1);
                    Check(clients.Count==3&&clients.All(c=>c.Started&&c.Match==room&&!c.MatchEnded),what+": not everyone is in the match");
                    var built=clients.Select(reads).ToList();
                    Check(shown.Values.Concat(built).All(v=>v.Equals(built[0])),what+": the PCs draw different courses: shown "+string.Join(" ",shown.Values)+" built "+string.Join(" ",built));
                    Check(played.All(v=>PawnRushSections.MatchSeed(v.Item1,v.Item2)!=PawnRushSections.MatchSeed(built[0].Item1,built[0].Item2)),what+": the course of a match before it again: round "+built[0].Item2);
                    played.Add(built[0]);
                    foreach(var c in clients)As(c,()=>c.ReportLoading(100));Step(10);
                    var host=clients.First(x=>x.IsHost);
                    foreach(var c in clients)As(c,c.SawResult);As(host,host.EndMatch);Step(8);
                    Check(clients.All(c=>reads(c).Equals(built[0])),what+": the round moved on under the result");};
                Action<ulong> dropOut=id=>{var c=clients.First(x=>x.Self==id);FakeSteam.Crash(id);clients.Remove(c);};
                Func<SteamSession,bool> comeBack=c=>{for(int t=0;t<100&&!c.CanRejoin;t++)Step(1);As(c,c.Rejoin);for(int t=0;t<100&&!c.Started;t++)Step(1);return c.Started;};
                play("the first match",null);
                // One leaves the room on its result, the others open it again; it comes back by the room's number.
                var gone=clients.First(x=>!x.IsHost&&!x.IsManager);
                As(gone,gone.LeaveRoom);foreach(var c in clients.Where(x=>x!=gone))As(c,c.Cancel);Step(40);
                As(gone,()=>gone.JoinPrivateMatch(room));Step(40);
                play("the second match",()=>{
                    ulong first=clients.First(x=>x.IsHost).Self;dropOut(first);
                    for(int t=0;t<150&&!clients.Any(x=>x.IsHost);t++)Step(1);Step(20);
                    var back=restarted(first);Check(comeBack(back),"the first host did not come back: "+back.Error);
                    ulong second=clients.First(x=>x.IsHost).Self;Check(second!=first,"setup: another PC runs the match");dropOut(second);
                    for(int t=0;t<150&&!clients.Any(x=>x.IsHost);t++)Step(1);Step(20);
                    back=restarted(second);Check(comeBack(back),"the second host did not come back: "+back.Error);});
                // The host leaves on the result: another PC opens the room again, and the one that left comes back.
                var left=clients.First(x=>x.IsHost);
                foreach(var c in clients.Where(x=>x!=left))As(c,c.Cancel);Step(3);
                As(left,left.LeaveRoom);Step(60);
                As(left,()=>left.JoinPrivateMatch(room));Step(40);
                play("the third match",null);
                Check(string.Join(",",played.Select(v=>v.Item2))=="0,1,2","the rounds: "+string.Join(",",played.Select(v=>v.Item2)));});
            // ---- R1157: 다시 매칭 on a random match's result ----
            Test("R1157: a rematch leaves the finished match and looks for the next one, in the same mode, and only for who pressed it",()=>{
                Setup(2);var a=clients[0];var b=clients[1];
                As(a,()=>a.SetMode(GameModes.SwordFight.Key));As(b,()=>b.SetMode(GameModes.SwordFight.Key));Duel(a,b);ulong room=a.Match;
                bool asked=true;As(a,()=>asked=a.AskRematch());
                Check(!a.CanRematch&&!asked&&!a.Rematching,"a rematch was taken in a match still running");
                foreach(var c in clients)As(c,c.SawResult);Check(a.CanRematch&&b.CanRematch,"the result offers no rematch");
                As(a,a.EndMatch);Step(3);
                As(a,()=>asked=a.AskRematch());Check(asked&&a.Rematching&&a.Match==room,"the wish was not taken");
                As(a,a.Cancel);Check(a.Match==0&&!a.Searching,"the leaving itself searches: the runtime must see this PC without a match first");
                As(b,b.Cancel);Step(20);
                Check((a.Searching||a.Match!=0)&&a.Match!=room&&!a.Rematching&&a.Error=="","the rematch does not search: "+a.Error);
                Check(a.PartyMode.Key==GameModes.SwordFight.Key&&a.PartySize==MatchFormat.SwordFightSize,"another mode or size: "+a.PartyMode.Key+" "+a.PartySize);
                Step(40);Check(b.Match==0&&!b.Busy&&!b.Rematching,"the player who only went to the lobby was put into a search");});
            Test("R1157: a party's rematch - its members leave their result with it and all look together, whoever is out first",()=>{
                foreach(bool memberFirst in new[]{false,true})
                {
                    Setup(3);var leader=clients[0];var member=clients[1];var solo=clients[2];JoinParty(1,0);
                    As(leader,()=>leader.FindMatch());Step(20);As(solo,()=>solo.FindMatch());Step(20);ulong room=leader.Match;
                    Check(member.Match==room&&solo.Match==room,"setup: one room");
                    // (uneven sides: the host starts it as the last seat would)
                    var host=clients.First(c=>c.IsHost);var starter=clients.First(c=>c.IsManager);
                    if(!starter.CanStartGame){As(solo,()=>solo.Cancel("out"));Setup(4);leader=clients[0];member=clients[1];solo=clients[2];var fourth=clients[3];JoinParty(1,0);
                        foreach(var c in new[]{leader,solo,fourth}){var x=c;As(x,()=>x.FindMatch());Step(20);}
                        room=leader.Match;starter=clients.First(c=>c.IsManager);}
                    As(starter,starter.StartGame);Step(6);Check(clients.All(c=>c.Started&&c.Match==room),"setup: under way");
                    foreach(var c in clients)As(c,c.SawResult);host=clients.First(c=>c.IsHost);As(host,host.EndMatch);Step(4);
                    Check(!member.PartyGoesAgain,"the member is called before its leader pressed");
                    bool asked=true;As(member,()=>asked=member.AskRematch());Check(!asked,"a member started the party's rematch");
                    if(memberFirst){As(member,member.Cancel);Step(4);Check(member.WaitingForParty,"setup: the member waits for its party");}
                    As(leader,()=>leader.AskRematch());As(leader,leader.Cancel);Step(5);
                    if(!memberFirst)
                    {
                        Check(member.PartyGoesAgain&&leader.Rematching&&!leader.Searching&&leader.Match==0,"the leader does not wait for its member, or the member is not told");
                        Check(!solo.PartyGoesAgain,"another party is called");
                        As(member,member.Cancel);
                    }
                    Step(60);
                    Check(leader.Match!=0&&leader.Match!=room&&member.Match==leader.Match&&leader.Roster.Count>=2&&leader.Roster.ContainsKey(member.Self)&&!leader.Rematching&&leader.Error==""&&member.Error=="",
                          (memberFirst?"member first":"leader first")+": the party is not in a new room together: "+leader.Error+" / "+member.Error);
                }});
            Test("R1157: a rematch lets go by itself - a member who stays, another mode, a new party, a desertion's stop - and a made room has none",()=>{
                Action party=()=>{Setup(4);JoinParty(1,0);foreach(var c in new[]{clients[0],clients[2],clients[3]}){var x=c;As(x,()=>x.FindMatch());Step(20);}
                    var m=clients.First(c=>c.IsManager);As(m,m.StartGame);Step(6);Check(clients.All(c=>c.Started),"setup: under way");
                    foreach(var c in clients)As(c,c.SawResult);var h=clients.First(c=>c.IsHost);As(h,h.EndMatch);Step(4);
                    As(clients[0],()=>clients[0].AskRematch());As(clients[0],clients[0].Cancel);Step(5);Check(clients[0].Rematching,"setup: waiting for the member");};
                party();var a=clients[0];
                for(float t=0;t<SteamSession.RematchWait+3;t+=.3f)Step(1);
                Check(!a.Rematching&&!a.Busy,"still waiting past RematchWait");As(clients[1],clients[1].Cancel);Step(20);Check(!a.Busy,"a search began long after the press");
                party();a=clients[0];As(a,()=>a.SetMode(GameModes.SwordFight.Key));Step(4);Check(!a.Rematching,"another mode was picked and the rematch went on");
                As(clients[1],clients[1].Cancel);Step(20);Check(!a.Busy,"searching for a mode nobody pressed for");
                party();a=clients[0];As(a,a.LeaveParty);Step(20);Check(!a.Rematching&&!a.Busy,"a new party of one went looking by itself");
                // a stop on matchmaking: FindMatch says why, as the lobby's button does
                Setup(2);a=clients[0];var b=clients[1];var store=new Dictionary<ulong,string>();Duel(a,b);foreach(var c in clients)As(c,c.SawResult);As(a,a.EndMatch);Step(3);
                store[a.Self]=LeavePenalty.Encode(Enumerable.Repeat(SteamUtils.GetServerRealTime()-5d,LeavePenalty.Free+3).ToList());Penalised(a,store);
                Check(a.PenaltyNotice!="","setup: a stop");As(a,()=>a.AskRematch());As(a,a.Cancel);Step(20);Check(!a.Busy&&!a.Rematching&&a.Error!="","a stopped player got into a search");
                Room(new[]{900,500});a=clients[0];As(a,a.StartGame);Step(6);foreach(var c in clients)As(c,c.SawResult);As(a,a.EndMatch);Step(3);
                Check(a.PrivateRoom&&!a.CanRematch,"a room a player made offers a rematch");});
            // ---- R1183 (user 12-24: "핵, 보안 문제를 점검해줘"): a room's owner, or anybody in it, whose game is not ours ----
            Test("R1183: a ranked match with a bot in it stays unranked whatever the room says, and its start is a sane one",()=>{
                PublicRoom(new[]{500,400,300});var a=clients[0];bool ok=false;As(a,()=>ok=a.AddRoomBot());Step(6);As(a,a.StartGame);Step(6);
                Check(ok&&clients.All(c=>c.Started&&!c.RankedMatch),"setup: a match with a bot");
                var data=FakeSteam.Lobbies[a.Match].Data;string own=data["starters"];ulong bot=a.Roster.Keys.First(BotIdentity.IsBot);
                data["starters"]=own.Replace(bot.ToString(),"77777");Step(2);Check(clients.All(c=>!c.RankedMatch),"a bot written out of the line-up made it ranked");data["starters"]=own;
                double now=SteamUtils.GetServerRealTime();
                foreach(var c in clients.ToArray()){var x=c;As(x,()=>x.ReportLoading(100));}Step(10);double start=a.StartAt;Check(start>0,"setup: the start");
                data["begun"]="1e300";Check(clients.Skip(1).All(c=>c.BegunAt==0),"begun years ahead");
                foreach(var bad in new[]{"1","1e300",(now+1e6).ToString(System.Globalization.CultureInfo.InvariantCulture)}){data["go"]=bad;Check(clients.Skip(1).All(c=>c.StartAt==0),"go "+bad);}
                data["go"]=start.ToString("F3",System.Globalization.CultureInfo.InvariantCulture);Check(clients.All(c=>Math.Abs(c.StartAt-start)<.01),"the honest one again");});
            Test("R1183: a random room's owner picks neither its course nor its rules nor its bots",()=>{
                PublicRoom(new[]{500,400,300,200});var a=clients[0];var data=FakeSteam.Lobbies[a.Match].Data;
                data["course"]=PawnRushCoursePicks.With(0,0,4).ToString();data["rules"]="3";data["botpicks"]=BotSeatPicks.With("",0,true,1);Step(4);
                Check(clients.All(c=>c.RoomCourse==0&&c.RoomRules==0&&c.RoomBotPicks==""),"read before the start");
                As(a,a.StartGame);Step(6);Check(clients.All(c=>c.Started&&c.RoomCourse==0&&c.RoomRules==0&&c.RoomBotPicks==""),"read in the match");});
            Test("R1183: a match that never answers lets its player go: after two tries there is nothing to go back to, and a new match can be looked for",()=>{
                PublicRoom(new[]{500,400,300,200});var a=clients[0];As(a,a.StartGame);Step(6);var c=clients[3];ulong room=a.Match;As(c,c.Cancel);Step(5);
                Check(c.CanRejoin,"setup: the way back");
                // The three left are one changed game: the room looks alive and nobody answers.
                clients.Clear();clients.Add(c);Action alive=()=>FakeSteam.Lobbies[room].Data["beat"]=((long)SteamUtils.GetServerRealTime()).ToString();
                for(int n=0;n<2;n++){alive();Check(c.CanRejoin,"try "+n);As(c,c.Rejoin);Step(3);Check(c.Match==room,"setup: in the room, asking");for(int t=0;t<140&&c.Match!=0;t++){alive();Step(1);}Check(c.Match==0,"still waiting in it");for(int t=0;t<12;t++){alive();Step(1);}}
                Check(!c.CanRejoin,"still held to it");   // (a way back that worked in between starts the count over: the next test)
                As(c,()=>c.FindMatch());Step(10);Check(c.Busy,"no new match can be looked for: "+c.Error);});
            Test("R1183: a way back that worked starts the count of unanswered ones over",()=>{
                PublicRoom(new[]{500,400,300,200});var a=clients[0];As(a,a.StartGame);Step(6);var c=clients[3];ulong room=a.Match;var rest=clients.Take(3).ToList();
                Action<bool> back=answered=>{As(c,c.Cancel);Step(5);Check(c.CanRejoin,"setup: the way back");if(!answered)foreach(var x in rest)clients.Remove(x);As(c,c.Rejoin);
                    for(int t=0;t<140;t++){if(!answered)FakeSteam.Lobbies[room].Data["beat"]=((long)SteamUtils.GetServerRealTime()).ToString();Step(1);if(c.Started||(t>5&&c.Match==0))break;}
                    if(!answered)clients.InsertRange(0,rest);Check(c.Started==answered,"answered "+answered+": started "+c.Started);Step(5);};
                back(false);Check(c.CanRejoin,"one unanswered try");back(true);Check(c.Match==room,"setup: back in");back(false);Check(c.CanRejoin,"one before and one after a way back that worked made two");});
            Test("R1183: a room's stamp from the future is not one, nor is a stop longer than any stop",()=>{
                PublicRoom(new[]{500,400,300,200});var a=clients[0];As(a,a.StartGame);Step(6);var c=clients[3];ulong room=a.Match;As(c,c.Cancel);Step(5);Check(c.CanRejoin,"setup");
                clients.Clear();clients.Add(c);FakeSteam.Lobbies[room].Data["beat"]="99999999999";Step(20);Check(!c.CanRejoin,"a room of the year 5138");
                Setup(2);JoinParty(1,0);var lead=clients[0];double now=SteamUtils.GetServerRealTime();
                Action<double> says=until=>FakeSteam.Lobbies[lead.Party].MemberData[(clients[1].Self,"ban")]=((long)until).ToString();
                clients.RemoveRange(1,1);var mate=FakeSteam.Lobbies[lead.Party].Members.First(m=>m!=lead.Self);
                FakeSteam.Lobbies[lead.Party].MemberData[(mate,"ban")]=((long)now+600).ToString();FakeSteam.User=lead.Self;Check(lead.PenaltyNotice!="","an honest stop");
                FakeSteam.Lobbies[lead.Party].MemberData[(mate,"ban")]=((long)now+999999).ToString();FakeSteam.User=lead.Self;Check(lead.PenaltyNotice=="","a stop of eleven days: "+lead.PenaltyNotice);});
            Test("R1183: in a release build nobody is put out of a room matchmaking made",()=>{
                Setup(4,i=>new SteamSession("r",false));foreach(var c in clients.ToArray()){var x=c;As(x,()=>x.FindMatch());Step(20);}
                var m=clients.First(c=>c.IsManager);var other=clients.First(c=>c!=m&&c.Party!=m.Party);Check(m.Roster.Count==4&&!m.PrivateRoom,"setup");
                Check(clients.All(c=>c==m||!m.CanKick(c.Self)),"the button is there");As(m,()=>m.Kick(other.Self));Step(6);Check(m.Roster.Count==4&&other.Match==m.Match,"a stranger was put out");});
            Test("R1183: a party's lobby number is nowhere outside the party",()=>{
                Setup(4);JoinParty(1,0);foreach(var c in new[]{clients[0],clients[2],clients[3]}){var x=c;As(x,()=>x.FindMatch());Step(20);}
                var a=clients[0];Check(a.Roster.Count==4&&clients.All(c=>c.Match==a.Match),"setup");Step(20);
                foreach(var lobby in FakeSteam.Lobbies.Values)foreach(var c in clients){string id=c.Party.ToString();if(lobby.Id==c.Party)continue;
                    // (A whole number: a party's mark is a long random one, and once in eighty runs the digits of 1003 were in it.)
                    Func<string,bool> has=v=>System.Text.RegularExpressions.Regex.IsMatch(v,"(?<![0-9])"+id+"(?![0-9])");
                    Check(!lobby.Data.Values.Any(has)&&!lobby.MemberData.Values.Any(has),"party "+id+" is written in room "+lobby.Id);}});
            Test("R1183: a flood of chat lines stops at the budget, a player no longer in the room is not heard",()=>{
                Room(new[]{900,800,700,600});var h=clients[0];var bad=clients[1];
                Action<string> say=text=>{byte[] b=System.Text.Encoding.UTF8.GetBytes(ChatText.Encode(ChatChannel.All,0,text));As(bad,()=>SteamMatchmaking.SendLobbyChatMsg(new CSteamID(h.Match),b,b.Length));};
                Func<SteamSession,int> heard=c=>c.Chat.In(ChatChannel.All).Count(e=>e.Sender==bad.Self);
                for(int i=0;i<200;i++)say("도배 "+i);Step(1);
                Check(clients.All(c=>c==bad||(heard(c)>=ChatText.Burst&&heard(c)<=ChatText.Burst+2)),"lines let through: "+string.Join(" ",clients.Select(heard)));
                Step(40);As(h,()=>h.Kick(bad.Self));say("다시 왔다");Step(4);Check(!h.Chat.Entries.Any(e=>e.Text=="다시 왔다"),"heard after being put out");});
            Console.WriteLine($"{passed} simulated session tests passed (not Steam integration tests).");return 0;
        }
        catch(Exception e){Console.Error.WriteLine(e);return 1;}
    }
}
