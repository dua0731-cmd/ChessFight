// R1197: what the game does when Steam answers badly, late or not at all, and which rooms random matching asks for
// (Core/MatchFixes.cs, SteamSession.Answers.cs; Docs/Network/SESSION.md §22, whose letters the gaps go by). Part of
// SessionFlowTests, against its stand-in for Steam: not a test of Steam itself.
// Most scenes are played twice: without the part they are about - the fault has to be there, or the scene shows nothing, and
// a build without the fixes really plays as before - and with everything on.
using System;
using System.Collections.Generic;
using System.Linq;
using ChessFight.Network;
using Steamworks;

public static partial class SessionFlowTests
{
    // Everything on, or all but the part named: "holes", "full", "parts", "rest". "none": nothing (a game started with -oldMatching).
    static void Fixes(string without="")
    {MatchFixes.On=without!="none";MatchFixes.Holes=without!="holes";MatchFixes.FullRooms=without!="full";MatchFixes.Parts=without!="parts";MatchFixes.Rest=without!="rest";}
    static void Fixed(string name,Action play)
    {
        bool was=MatchFixes.On;
        Test("R1197: "+name,()=>{Fixes();try{play();}finally{Fixes();MatchFixes.On=was;}});
    }
    static void Mended(string part,string name,Action<bool> play)
    {
        bool was=MatchFixes.On;
        foreach(bool with in new[]{false,true})
        {
            bool on=with;
            Test("R1197: "+name+(on?"":" - without the fix the fault is there"),()=>{Fixes(on?"":part);try{play(on);}finally{Fixes();MatchFixes.On=was;}});
        }
    }
    static float Moment=>UnityEngine.Time.realtimeSinceStartup;
    static void Until(float moment){while(Moment<moment)Step(1);}
    // Until something has come so many times (a list), for as long as two minutes: a fix that is broken must fail, not hang.
    static void Comes<T>(List<T> list,int count){for(int i=0;i<400&&list.Count<count;i++)Step(1);Check(list.Count>=count,"only "+list.Count+" of "+count+" came");}
    static int Joins(SteamSession c){int n;return FakeSteam.JoinCount.TryGetValue(c.Self,out n)?n:0;}
    static string DataOf(ulong room,string key){FakeSteam.Lobby l;string v;return FakeSteam.Lobbies.TryGetValue(room,out l)&&l.Data.TryGetValue(key,out v)?v:null;}
    static bool InRoom(ulong room,SteamSession c){FakeSteam.Lobby l;return FakeSteam.Lobbies.TryGetValue(room,out l)&&l.Members.Contains(c.Self);}
    // Release builds: random matching starts a room only when it is full.
    static void Players(int count,int size=0)
    {Setup(count,i=>new SteamSession("r",false));if(size>0)foreach(var c in clients.ToArray()){var x=c;x.LocalFitness=500;x.DefaultMatchSize=size;As(x,()=>x.SetSize(size));}}
    static void Press(SteamSession c,int steps){As(c,()=>c.FindMatch());Step(steps);}
    // Steam takes a player's PC out of every room it is in (a drop of its connection), and hands on what it owned.
    static void OutOfItsRooms(SteamSession c)
    {foreach(var l in FakeSteam.Lobbies.Values.ToList())if(l.Members.Remove(c.Self)){if(l.Owner==c.Self)l.Owner=l.Members.FirstOrDefault();if(l.Members.Count==0)FakeSteam.Lobbies.Remove(l.Id);}}
    // Steam answers this player's searches and nothing else, until `seconds` have gone by or its matching has ended.
    static void OnlySearches(SteamSession x,float seconds)
    {
        FakeSteam.Listing=(user,filters)=>{if(user==x.Self)FakeSteam.Silent.Clear();};
        for(float t=Moment;Moment-t<seconds&&x.Searching;){FakeSteam.Silent.Add(x.Self);Step(1);}FakeSteam.Listing=null;FakeSteam.Silent.Clear();
    }
    // Rooms of strangers: `room` copied, with `people` in each. `stale`: full or shut, and still on the list.
    static void Strangers(ulong room,int from,int rooms,int people,bool stale,string fit)
    {
        for(int i=0;i<rooms;i++)
        {
            ulong id=(ulong)(from+i);
            var l=new FakeSteam.Lobby{Id=id,Owner=9000+id*20,Limit=12,Type=ELobbyType.k_ELobbyTypePublic,Stale=stale,Joinable=!stale};
            for(int p=0;p<people;p++)l.Members.Add(l.Owner+(ulong)p);
            foreach(var kv in FakeSteam.Lobbies[room].Data)l.Data[kv.Key]=kv.Value;
            l.Data["fit"]=fit;l.Data["free0"]=l.Data["free1"]=fit;l.Data["host"]=l.Owner.ToString();l.Data.Remove("resv");l.Data.Remove("roster");
            FakeSteam.Lobbies[id]=l;
        }
    }

    // `size` a side, full, its start waiting for the last one's machine score, and one of each side goes.
    static void FullRoomThins(bool on,int size,bool crash)
    {
        Players(2*size+2,size);clients[2*size-1].LocalFitness=0;
        for(int i=0;i<2*size-1;i++)Press(clients[i],20);
        var last=clients[2*size-1];As(last,()=>last.FindMatch());for(int i=0;i<60&&clients[0].Roster.Count<2*size;i++)Step(1);
        var host=clients.First(c=>c.IsHost);Check(host.Roster.Count==2*size&&!host.Started,"setup: the start did not wait for the score");
        Func<int,SteamSession> of=team=>clients.First(c=>{PawnState seat;return c!=host&&c!=last&&host.Roster.TryGetValue(c.Self,out seat)&&seat.Team==team;});
        foreach(var x in new[]{of(0),of(1)})if(crash){PowerOff(x);FakeSteam.Crash(x.Self);}else CallOff(x,true);
        Step(40);Check(host.Started==!on,on?"it started with fewer than the room seats":"the fault is not there any more");
        if(!on){Check(host.Roster.Count<2*size,"the start had everybody");return;}
        foreach(var x in clients.Where(c=>c.Match==0&&!c.Searching).ToArray().Take(2))Press(x,20);
        for(int i=0;i<60&&!host.Started;i++)Step(1);
        Check(host.Started&&host.Roster.Count==2*size,"the room filled again and did not start");
    }

    // A party of two in a room whose host dies, with it the record of the party's seats, while the party's second member is still
    // on its way: others take the seats and the match begins without that member (gap AB).
    static void LateMember()
    {
        Players(8,3);SteamSession a=clients[0],late=clients[1],h=clients[2],n1=clients[6],n2=clients[7];JoinParty(1,0);As(a,()=>a.SetSize(3));
        for(int i=2;i<6;i++)Press(clients[i],20);
        As(a,()=>a.FindMatch());
        for(int i=0;i<80&&!(a.Match!=0&&a.Roster.ContainsKey(a.Self));i++){Step(1);if(late.Match==0&&!Paused.Contains(late)&&a.Match!=0&&a.Match==h.Match)Pause(late);}
        Check(Paused.Contains(late),"setup: the member was not late");
        FakeSteam.Lobbies[a.Match].Data.Remove("resv");PowerOff(h);FakeSteam.Crash(h.Self);Step(4);Resume();Step(10);
        Press(n1,12);Press(n2,60);
    }

    static void MatchFixTests()
    {
        // ---- One failure of Steam no longer ends the matching, and a full room keeps its party ----
        foreach(int size in new[]{4,5})foreach(bool crash in new[]{false,true})
        {int s=size;bool c=crash;Mended("holes",s+" a side, full, its start waiting for a score, and one of each side "+(c?"crashes":"goes")+": no start until it is full again (gap AC)",on=>FullRoomThins(on,s,c));}

        Mended("holes","Steam fails twice to make a match room: the matching gets over it (gap U)",on=>
        {
            Players(1);var a=clients[0];FakeSteam.CreateFails=2;As(a,()=>a.FindMatch());Step(120);FakeSteam.CreateFails=0;
            Check((a.Match!=0)==on&&a.Searching==on,on?"it did not get over it":"the fault is not there any more");
        });
        Fixed("a Steam that makes no room at all: seven tries, two to thirty seconds apart, then the matching ends and says why",()=>
        {
            Players(1);var a=clients[0];var asked=new List<float>();FakeSteam.CreateFails=1000;float t=Moment;As(a,()=>a.FindMatch());
            for(int left=1000;Moment-t<400&&a.Searching;Step(1))if(FakeSteam.CreateFails<left){left=FakeSteam.CreateFails;asked.Add(Moment);}
            FakeSteam.CreateFails=0;var gaps=asked.Zip(asked.Skip(1),(x,y)=>y-x).ToList();
            Check(!a.Searching&&a.Match==0&&a.Error.StartsWith("Steam 방을 만들지 못했습니다"),"it did not end, or does not say why: "+a.Error);
            Check(asked.Count>=6&&asked.Count<=SteamSession.MakeTries&&gaps.All(g=>g>1.5f&&g<50)&&gaps.Last()>gaps.First()*4,"the tries came at "+string.Join(" ",asked.Select(x=>(x-t).ToString("0"))));
            Press(a,40);Check(a.Match!=0&&a.Error=="","a new press does not start afresh: "+a.Error);
        });

        Fixed("a press begins afresh: calling off after five rooms Steam did not make, the next matching has all its tries again",()=>
        {
            Players(1);var a=clients[0];FakeSteam.CreateFails=1000;As(a,()=>a.FindMatch());for(int i=0;i<600&&FakeSteam.CreateFails>995;i++)Step(1);
            Check(FakeSteam.CreateFails==995&&a.Searching,"setup: not five tries");CallOff(a);Step(4);float t=Moment;As(a,()=>a.FindMatch());
            for(int i=0;i<1400&&a.Searching;i++)Step(1);int tries=995-FakeSteam.CreateFails;FakeSteam.CreateFails=0;
            Check(tries==SteamSession.MakeTries&&Moment-t>60,"tries of the second matching: "+tries+" in "+(Moment-t).ToString("0")+" s");
        });
        Fixed("a room of a player's own that Steam does not make ends with the reason: no other try, and no room of strangers",()=>
        {
            Players(2);SteamSession a=clients[0],x=clients[1];Press(a,30);FakeSteam.CreateFails=1;As(x,()=>x.FindMatch(true));Step(60);
            Check(!x.Searching&&x.Match==0&&x.Error.StartsWith("Steam 방을 만들지 못했습니다"),"it went on to "+x.Match+": "+x.Error);
        });
        Fixed("Steam's every answer comes back as failed for a minute: the matching gets over it, whatever it had asked for",()=>
        {
            foreach(int calls in new[]{0,1,2})   // it begins with the search, with the join after it, with the making of a room
            {
                Players(2);SteamSession a=clients[0],x=clients[1];if(calls!=2)Press(a,30);
                if(calls==0)FakeSteam.Failing.Add(x.Self);else if(calls==1)FakeSteam.Enqueue(x.Self,()=>FakeSteam.Failing.Add(x.Self));
                As(x,()=>x.FindMatch());if(calls==2){Step(2);FakeSteam.Failing.Add(x.Self);}
                Step(200);Check(Joins(x)==(calls==1?1:0),"setup: joins "+Joins(x));Check(x.Searching&&x.Match==0&&x.Error=="","it ended ("+calls+"): "+x.Error);
                FakeSteam.Failing.Clear();Step(120);Check(x.Match!=0&&(calls==2||x.Match==a.Match),"no room once Steam answers again ("+calls+"): "+x.Error);
                foreach(var c in clients.ToArray())As(c,c.Dispose);
            }
        });

        Fixed("a room that was made at last wipes the failures before it out: after it the next one has all its tries again, within one matching",()=>
        {
            Players(2);JoinParty(1,0);SteamSession a=clients[0],b=clients[1];FakeSteam.CreateFails=5;As(a,()=>a.FindMatch());Pause(b);
            for(int i=0;i<900&&a.Match==0;i++)Step(1);Check(a.Match!=0&&FakeSteam.CreateFails==0,"setup: no room after five failures: "+a.Error);
            // Its member does not come, its seats run out, and it looks for a room again (R1037).
            FakeSteam.CreateFails=5;for(int i=0;i<400&&a.Match!=0;i++)Step(1);Check(a.Match==0&&a.Searching,"setup: it did not look again: "+a.Error);
            for(int i=0;i<900&&a.Match==0&&a.Searching;i++)Step(1);Check(a.Match!=0&&a.Error=="","the failures of before count on: "+a.Error);
        });
        Mended("holes","a search Steam does not answer: the matching goes on with the next (gap U)",on=>
        {
            Players(2);SteamSession a=clients[0],x=clients[1];Press(a,30);
            FakeSteam.Silent.Add(x.Self);Press(x,75);
            Check(x.Searching==on&&(x.Error=="")==on&&x.Match==0,on?"it gave up: "+x.Error:"the fault is not there any more");
            FakeSteam.Silent.Clear();Step(40);if(on)Check(x.Match==a.Match&&x.Match!=0,"it did not come in once Steam answered: "+x.Error);
        });
        Fixed("four calls in a row without an answer end the matching as one did before",()=>
        {
            Players(2);SteamSession a=clients[0],x=clients[1];Press(a,30);FakeSteam.Silent.Add(x.Self);float t=Moment;As(x,()=>x.FindMatch());
            Until(t+70);Check(x.Searching&&x.Error=="","it ended after fewer than four: "+x.Error);
            Until(t+110);Check(!x.Searching&&x.Error.StartsWith("Steam 응답이 없습니다"),"it did not end: "+x.Error);
            FakeSteam.Silent.Clear();FakeSteam.Late(x.Self);Step(10);Check(x.Match==0&&!x.Searching,"a late answer started something");
            Press(x,40);Check(x.Match==a.Match&&x.Match!=0,"a new press does not work: "+x.Error);
        });
        Fixed("five calls without an answer, answered ones between them: not four in a row, so the matching goes on",()=>
        {
            Players(1);var x=clients[0];Press(x,30);
            for(int n=0;n<5;n++){FakeSteam.Silent.Add(x.Self);Until(Moment+34);FakeSteam.Silent.Clear();Until(Moment+30);Check(x.Searching&&x.Error=="","it ended after "+(n+1)+": "+x.Error);}
        });
        // (The second reviewer's: any answer wiped the count, a search has one every time, and so the matching never ended.)
        Fixed("Steam answers the searches and none of the joins: four of them, each into another room, and then the matching ends and says why",()=>
        {
            Players(2,5);SteamSession a=clients[0],x=clients[1];Press(a,30);Strangers(a.Match,501,5,3,false,"5");float t=Moment;As(x,()=>x.FindMatch());OnlySearches(x,60);
            Check(x.Searching&&x.Error==""&&Joins(x)>=2,"it ended after "+Joins(x)+" joins: "+x.Error);OnlySearches(x,140);
            Check(!x.Searching&&x.Match==0&&x.Error.StartsWith("Steam 응답이 없습니다")&&Joins(x)==4&&Moment-t>75&&Moment-t<130,"after "+(Moment-t).ToString("0")+" s and "+Joins(x)+" joins: "+x.Searching+" "+x.Error);
            var rooms=FakeSteam.Lobbies.Values.Where(l=>l.Id==a.Match||l.Id>500&&l.Id<510).Count(l=>l.Members.Contains(x.Self));Check(rooms==0,"still in "+rooms+" rooms it gave up");
            Press(x,40);Check(x.Match!=0&&x.Error=="","a new press does not work: "+x.Error);
        });
        Fixed("Steam answers the searches and never a room asked for: four of them, and then the matching ends and says why",()=>
        {
            Players(1);var x=clients[0];float t=Moment;As(x,()=>x.FindMatch());OnlySearches(x,60);Check(x.Searching&&x.Error=="","it ended after "+(Moment-t).ToString("0")+" s: "+x.Error);OnlySearches(x,160);
            Check(!x.Searching&&x.Match==0&&x.Error.StartsWith("Steam 응답이 없습니다")&&Moment-t>75&&Moment-t<150,"after "+(Moment-t).ToString("0")+" s: "+x.Searching+" "+x.Error);
        });
        Fixed("three joins without an answer, one that is turned away, and three more: not four in a row, so the matching goes on",()=>
        {
            Players(2,5);SteamSession a=clients[0],x=clients[1];Press(a,30);Strangers(a.Match,501,9,3,false,"5");As(x,()=>x.FindMatch());
            Action<int> lost=n=>
            {
                FakeSteam.Listing=(user,filters)=>{if(user==x.Self)FakeSteam.Silent.Clear();};
                for(int to=Joins(x)+n,i=0;i<500&&x.Searching&&Joins(x)<to;i++){FakeSteam.Silent.Add(x.Self);Step(1);}FakeSteam.Silent.Add(x.Self);Until(Moment+21);FakeSteam.Listing=null;FakeSteam.Silent.Clear();
            };
            lost(3);Check(x.Searching&&x.Error==""&&Joins(x)==3,"it ended after "+Joins(x)+": "+x.Error);
            foreach(var l in FakeSteam.Lobbies.Values)if(l.Limit==12){l.Stale=true;l.Joinable=false;}for(int i=0;i<60&&Joins(x)==3;i++)Step(1);Step(1);foreach(var l in FakeSteam.Lobbies.Values){l.Stale=false;l.Joinable=true;}
            Check(Joins(x)>3&&x.Match==0&&x.Searching,"setup: none was turned away");lost(3);Check(x.Searching&&x.Error=="","it ended after three more: "+x.Error);
        });
        Mended("holes","a seated party's search for a fuller room that Steam does not answer: the party keeps its seats (gap U)",on=>
        {
            Players(4);JoinParty(2,1);SteamSession h=clients[0],a=clients[1],b=clients[2];Press(h,20);Press(clients[3],20);Press(a,30);
            Check(a.Match==h.Match&&b.Match==h.Match&&h.IsHost&&a.Roster.Count==4,"setup: not all in one room");FakeSteam.Silent.Add(a.Self);
            int kept=0;for(int i=0;i<150;i++){Step(1);if(a.Match==h.Match&&b.Match==h.Match&&a.Error=="")kept++;}
            Check(kept==150==on,on?"the party lost its room: "+a.Error:"the fault is not there any more");
        });
        Mended("holes","a seated leader's search for a fuller room that Steam does not answer, and the match begins meanwhile: it plays on",on=>
        {
            Players(6,3);for(int i=0;i<4;i++)Press(clients[i],20);var h=clients.First(c=>c.IsHost);ulong room=h.Match;
            var a=clients.Take(4).First(c=>!c.IsHost&&Owner(h)!=c.Self);FakeSteam.Silent.Add(a.Self);for(int i=0;i<400&&!FakeSteam.Held.Any(x=>x.user==a.Self);i++)Step(1);float asked=Moment;
            Press(clients[4],8);Press(clients[5],1);for(int i=0;i<40&&!a.Started;i++)Step(1);Check(a.Started&&FakeSteam.Held.Any(x=>x.user==a.Self)&&Moment-asked<15,"setup: the match did not begin with the search on its way");
            Until(asked+30);Check((a.Started&&a.Match==room&&a.Error=="")==on,on?"it is out of its match: "+a.Error:"the fault is not there any more");if(!on)return;
            FakeSteam.Silent.Clear();FakeSteam.Late(a.Self);Step(4);Check(clients.All(c=>c.Started&&c.Match==room&&c.Roster.Count==6),"the late answer took it out");
        });
        Mended("holes","the answer to a join given up comes when this PC sits in that very room by a later one: it stays",on=>
        {
            Players(2);SteamSession a=clients[0],x=clients[1];Press(a,30);ulong room=a.Match;
            // The search is answered and the join after it is not, though Steam did let this PC in.
            FakeSteam.Silent.Add(x.Self);As(x,()=>x.FindMatch());FakeSteam.Late(x.Self);Step(4);
            Check(x.Match==0&&InRoom(room,x)&&Joins(x)==1,"setup: no join on its way");
            Step(70);Check(!on||!InRoom(room,x)&&x.Searching&&x.Error=="","given up, and still in the room for Steam: "+x.Error);
            FakeSteam.Silent.Clear();
            // Before, the matching had ended: the player presses again. Now that room is left out for a while, and gone to later.
            if(on){Step(20);Check(x.Match!=room,"it went straight back to the room that did not answer");}
            if(!on)As(x,()=>x.FindMatch());for(int i=0;i<600&&!(x.Match==room&&a.Roster.Count==2);i++)Step(1);
            Check(x.Match==room&&a.Match==room&&a.Roster.Count==2,"setup: the two did not meet: "+x.Match+" "+a.Match+" "+x.Error);
            FakeSteam.Late(x.Self);Step(2);Check(InRoom(room,x)==on,on?"the late answer took it out of its room":"the fault is not there any more");
        });
        Mended("holes","the player calls the matching off while Steam is silent about a join: out of that room too",on=>
        {
            Players(2);SteamSession a=clients[0],x=clients[1];Press(a,30);ulong room=a.Match;
            FakeSteam.Silent.Add(x.Self);As(x,()=>x.FindMatch());FakeSteam.Late(x.Self);Step(4);
            Check(x.Match==0&&InRoom(room,x)&&Joins(x)==1,"setup: no join on its way");
            CallOff(x);Step(20);
            Check(InRoom(room,x)==!on&&!x.Searching,on?"called off, and still in the room for Steam":"the fault is not there any more");
            FakeSteam.Silent.Clear();FakeSteam.Late(x.Self);Step(4);Check(!InRoom(room,x),"the late answer left it in the room");
            if(!on)return;Press(x,60);Check(x.Match==a.Match&&x.Match!=0,"a new press does not work: "+x.Error);
        });
        Mended("holes","a leader takes its party to a fuller room while Steam is silent about its member's join into the first: the member is out of that one, and in the fuller one in the end",on=>
        {
            Players(7);JoinParty(2,1);SteamSession h=clients[0],a=clients[1],b=clients[2];for(int i=3;i<7;i++)Press(clients[i],i==3?20:12);ulong fuller=clients[3].Match;
            Check(clients.Skip(3).All(c=>c.Match==fuller&&fuller!=0),"setup: not four in a room");FakeSteam.Lobbies[fuller].Type=ELobbyType.k_ELobbyTypePrivate;
            Press(h,20);ulong room=h.Match;FakeSteam.Silent.Add(b.Self);As(a,()=>a.FindMatch());for(int i=0;i<60&&Joins(b)<2;i++)Step(1);float t=Moment;
            Check(a.Match==room&&b.Match==0&&InRoom(room,b),"setup: the member's join is not on its way");FakeSteam.Lobbies[fuller].Type=ELobbyType.k_ELobbyTypePublic;
            for(int i=0;i<64&&a.Match!=fuller;i++)Step(1);Check(a.Match==fuller&&Moment-t<19.5f,"setup: the leader did not go to the fuller room in time");FakeSteam.Silent.Clear();Step(6);
            Check(InRoom(room,b)==!on,on?"still in the first room for Steam":"the fault is not there any more");
            if(on){Step(80);Check(clients.All(c=>c.Match==fuller&&c.Error==""&&c.Roster.Count==7),"not all seven in the fuller room: "+string.Join(" ",clients.Select(c=>c.Match+"/"+c.Roster.Count)));}
        });
        Mended("holes","a leader calls the matching off while Steam is silent about its member's join: the member is out of that room too",on=>
        {
            Players(3);JoinParty(2,1);SteamSession h=clients[0],a=clients[1],b=clients[2];Press(h,20);ulong room=h.Match;FakeSteam.Silent.Add(b.Self);As(a,()=>a.FindMatch());
            for(int i=0;i<60&&Joins(b)<2;i++)Step(1);Check(a.Match==room&&b.Match==0&&InRoom(room,b),"setup: the member's join is not on its way");
            CallOff(a);Step(10);Check(InRoom(room,b)==!on&&a.Match==0&&!a.Searching,on?"still in the room for Steam":"the fault is not there any more");
            FakeSteam.Silent.Clear();FakeSteam.Late(b.Self);Step(4);if(on){Press(a,50);Check(a.Match==room&&b.Match==room&&a.Roster.ContainsKey(b.Self),"the next press does not bring both in: "+a.Match+" "+b.Match);}
        });
        Mended("holes","called off and pressed again, and the first join's answer comes while the second, into the same room, is on its way: it gets in",on=>
        {
            Players(2);SteamSession a=clients[0],x=clients[1];Press(a,30);ulong room=a.Match;Action<List<(ulong,Action)>> comes=late=>{FakeSteam.Held.AddRange(late);FakeSteam.Late(x.Self);};
            FakeSteam.Silent.Add(x.Self);As(x,()=>x.FindMatch());FakeSteam.Late(x.Self);Step(2);var first=FakeSteam.Held.ToList();FakeSteam.Held.Clear();CallOff(x);
            Press(x,2);FakeSteam.Late(x.Self);Step(2);var second=FakeSteam.Held.ToList();FakeSteam.Held.Clear();FakeSteam.Silent.Clear();
            Check(Joins(x)==2&&x.Match==0&&x.Searching&&first.Count==1&&second.Count==1,"setup: not two joins, both on their way: "+Joins(x)+" "+first.Count+" "+second.Count);
            comes(first);Step(1);comes(second);Step(2);
            Check((x.Match==room&&InRoom(room,x))==on,on?"the first answer took it out of the room":"the fault is not there any more");
            if(on){Step(20);Check(x.Roster.Count==2&&a.Roster.Count==2,"it has no seat");}
        });
        Mended("holes","a friend's party Steam is silent about: given up, and out of it",on=>
        {
            Players(2);SteamSession a=clients[0],x=clients[1];ulong party=a.Party;
            FakeSteam.Silent.Add(x.Self);As(x,()=>x.JoinParty(party));Step(4);
            Check(x.Party==0&&InRoom(party,x),"setup: no join on its way");FakeSteam.Silent.Clear();
            Step(120);Check(InRoom(party,x)==!on&&x.Party!=0&&x.Party!=party,on?"given up, and still in the party for Steam":"the fault is not there any more");
        });
        Mended("holes","a friend's party given up and asked for again, and the first answer comes once this player is in it: it stays",on=>
        {
            Players(2);SteamSession a=clients[0],x=clients[1];ulong party=a.Party;
            FakeSteam.Silent.Add(x.Self);As(x,()=>x.JoinParty(party));Step(4);Check(x.Party==0&&InRoom(party,x),"setup: no join on its way");
            FakeSteam.Silent.Clear();Step(120);As(x,()=>x.JoinParty(party));Step(8);Check(x.Party==party&&a.PartyMembers.Length==2,"setup: not in the party: "+x.Error);
            FakeSteam.Late(x.Self);Step(8);Check((InRoom(party,x)&&a.PartyMembers.Length==2)==on,on?"the late answer took it out of its party":"the fault is not there any more");
        });
        Fixed("a room asked for by its number that Steam does not answer about ends as before, and no other room is looked for",()=>
        {
            Players(2);SteamSession a=clients[0],x=clients[1];As(a,()=>a.FindMatch(true));Step(20);int lists=0;
            FakeSteam.Listing=(user,filters)=>{string kind;if(user==x.Self&&filters.TryGetValue("kind",out kind)&&kind=="match")lists++;};
            FakeSteam.Silent.Add(x.Self);As(x,()=>x.JoinPrivateMatch(a.Match));Step(80);
            Check(!x.Searching&&x.Match==0&&x.Error.StartsWith("Steam 응답이 없습니다")&&lists==0,"searches "+lists+": "+x.Error);
        });
        Fixed("a member whose join on its leader's way is not answered tells the party, and the party is together in the end",()=>
        {
            Players(3);JoinParty(2,1);SteamSession h=clients[0],a=clients[1],b=clients[2];Press(h,20);FakeSteam.Silent.Add(b.Self);As(a,()=>a.FindMatch());
            for(int i=0;i<60&&Joins(b)<2;i++)Step(1);Check(a.Match==h.Match&&Joins(b)==2,"setup: the member is not on its way");
            FakeSteam.Lobbies[h.Match].Members.Remove(b.Self);FakeSteam.Silent.Clear();   // Steam has not let it in
            for(int i=0;i<500&&!(a.Match!=0&&a.Match==b.Match&&a.Roster.ContainsKey(b.Self));i++)Step(1);
            Check(a.Match!=0&&a.Match==b.Match&&a.Roster.ContainsKey(b.Self)&&a.Searching&&a.Error==""&&b.Error=="","not together: "+a.Match+" "+b.Match);
        });
        Mended("holes","a join given up that Steam had let in after all leaves nobody on the room's roster who is not there",on=>
        {
            Players(3);JoinParty(2,1);SteamSession h=clients[0],a=clients[1],b=clients[2];Press(h,20);FakeSteam.Silent.Add(b.Self);As(a,()=>a.FindMatch());
            for(int i=0;i<60&&Joins(b)<2;i++)Step(1);ulong room=h.Match;Step(12);
            Check(a.Match==room&&b.Match==0&&InRoom(room,b)&&h.Roster.ContainsKey(b.Self),"setup: the room does not take it for one that is there");Step(70);
            Check(h.Roster.ContainsKey(b.Self)==!on&&InRoom(room,b)==!on,on?"it is still on the room's list":"the fault is not there any more");
            if(on){FakeSteam.Silent.Clear();for(int i=0;i<300&&!(a.Match!=0&&a.Match==b.Match&&a.Roster.ContainsKey(b.Self));i++)Step(1);Check(a.Match!=0&&a.Match==b.Match&&a.Roster.ContainsKey(b.Self)&&a.Searching&&a.Error==""&&b.Error=="","the party is not together: "+a.Match+" "+b.Match);}
        });
        Mended("holes","a member's join that is never answered though Steam had let it in, and the room fills once it has given up: the party does not go into the match without it",on=>
        {
            Players(9,4);JoinParty(2,1);SteamSession h=clients[0],a=clients[1],b=clients[2];As(a,()=>a.SetSize(4));Press(h,20);FakeSteam.Silent.Add(b.Self);As(a,()=>a.FindMatch());
            for(int i=0;i<60&&Joins(b)<2;i++)Step(1);ulong room=h.Match;Step(12);Check(a.Match==room&&b.Match==0&&InRoom(room,b)&&h.Roster.ContainsKey(b.Self),"setup: the room does not take it for one that is there");
            for(int i=3;i<7;i++)Press(clients[i],2);for(int i=0;i<100&&b.Error=="";i++)Step(1);FakeSteam.Silent.Clear();Step(10);
            Press(clients[7],20);Press(clients[8],20);Step(60);
            Check((a.Started&&!b.Started)==!on,on?"it went into the match without its member":"the fault is not there any more");
            if(on)Check(a.Match!=0&&a.Match==b.Match&&a.Roster.ContainsKey(b.Self)&&a.Error==""&&b.Error=="","the party is not together: "+a.Match+" "+b.Match+" "+a.Error+b.Error);
        });
        Mended("holes","what a member's last try failed of is off its screen once it sits in a room with its party again",on=>
        {
            Players(8,3);JoinParty(1,0);SteamSession a=clients[0],b=clients[1];Press(a,1);FakeSteam.Silent.Add(b.Self);for(int i=2;i<6;i++)Press(clients[i],8);
            for(int i=0;i<60&&!a.Started;i++)Step(1);Check(a.Started&&b.Match==0,"setup: the match did not begin without the member");for(int i=0;i<100&&b.Error=="";i++)Step(1);
            Check(b.Error.StartsWith("Steam 응답이 없습니다"),"setup: it did not give up: "+b.Error);FakeSteam.Silent.Clear();FakeSteam.Late(b.Self);
            var h=clients.First(c=>c.IsHost);foreach(var c in clients.ToArray())As(c,c.SawResult);As(h,h.EndMatch);Step(5);foreach(var c in clients.ToArray())if(c!=b)As(c,c.Cancel);Step(20);Check(a.Match==0&&b.Error!="","setup: the match is not over");Press(a,40);
            Check(a.Match!=0&&a.Match==b.Match&&b.Roster.ContainsKey(b.Self),"setup: the two are not in a room again: "+a.Match+" "+b.Match);Check((b.Error=="")==on,on?"still there: "+b.Error:"the fault is not there any more");
        });

        Mended("holes","three rooms in a row that turn it away: the next search comes soon (gap T)",on=>
        {
            Players(2);SteamSession a=clients[0],x=clients[1];Press(a,30);Strangers(a.Match,501,8,9,true,"5");FakeSteam.Lobbies[a.Match].Joinable=false;
            var at=new List<float>();FakeSteam.Listing=(user,filters)=>{if(user==x.Self)at.Add(Moment);};
            MatchFixes.FullRooms=false;As(x,()=>x.FindMatch());Comes(at,3);
            // The search, its answer, three joins and their answers (a step each), and then 0.3 to 1 s, or 1 to 3 s.
            float between=at[2]-at[1];Check(on?between<2.6f:between>2.9f,"between two searches "+between.ToString("0.0")+" s");
        });

        Mended("holes","Steam drops everybody and takes them out of their party rooms: the leader can match again (gap Q)",on=>
        {
            Players(2);JoinParty(1,0);var a=clients[0];Step(3);
            foreach(var c in clients)FakeSteam.LoggedOff.Add(c.Self);
            foreach(var c in clients)foreach(var l in FakeSteam.Lobbies.Values.ToList())
            {l.Members.Remove(c.Self);if(l.Owner==c.Self)l.Owner=l.Members.FirstOrDefault();if(l.Members.Count==0)FakeSteam.Lobbies.Remove(l.Id);}
            Step(4);foreach(var c in clients)FakeSteam.LoggedOff.Remove(c.Self);Step(30);
            Check(FakeSteam.Lobbies.ContainsKey(a.Party)==on,on?"no new party room":"the fault is not there any more");if(!on)return;
            Check(clients.All(c=>c.Party!=0&&c.PartyMembers.Length==1&&c.IsLeader),"not each in a party of its own");
            Press(a,40);Check(a.Match!=0,"it still cannot match: "+a.Error);
        });
        Fixed("a party room this player is on the list of is never given up: alone, in a party of two, and with Steam away for a while",()=>
        {
            Players(3);JoinParty(1,0);var rooms=clients.Select(c=>c.Party).ToList();Step(60);
            FakeSteam.LoggedOff.Add(clients[0].Self);Step(20);FakeSteam.LoggedOff.Clear();Step(60);
            // (Its own list may miss a friend for a moment: that is not this player's name.)
            FakeSteam.Unseen.Add((clients[0].Self,clients[1].Self));Step(40);FakeSteam.Unseen.Clear();Step(10);
            Check(clients.Select(c=>c.Party).SequenceEqual(rooms)&&clients[0].PartyMembers.Length==2,"a party was made anew: "+string.Join(" ",clients.Select(c=>c.Party)));
        });

        Fixed("its own name off its party's list for two seconds: the party stays",()=>
        {
            Players(2);JoinParty(1,0);SteamSession a=clients[0],b=clients[1];ulong party=a.Party;Step(5);
            for(int n=0;n<3;n++){FakeSteam.Unseen.Add((b.Self,b.Self));Step(6);FakeSteam.Unseen.Clear();Step(20);Check(a.Party==party&&b.Party==party&&a.PartyMembers.Length==2,"the party broke at the "+(n+1)+". gap: "+a.Party+" "+b.Party);}
        });
        Fixed("the leader's name goes off its party's list - of that room only - while the party sits in a waiting room: both keep their seats and play",()=>
        {
            Players(6,3);JoinParty(1,0);SteamSession a=clients[0],b=clients[1];ulong party=a.Party;for(int i=2;i<5;i++)Press(clients[i],i==2?20:12);Press(a,20);ulong room=a.Match;Check(room!=0&&clients.Take(5).All(c=>c.Match==room)&&a.Roster.Count==5,"setup: not five in a room");
            var l=FakeSteam.Lobbies[party];l.Members.Remove(a.Self);l.Owner=b.Self;for(int i=0;i<60;i++){Step(1);Check(a.Match==room&&a.Roster.ContainsKey(a.Self)&&a.Error=="","the leader is out of its seat: "+a.Match+" "+a.Error);}
            Press(clients[5],40);Check(clients.All(c=>c.Started&&c.Match==room),"they do not play: "+State(clients));
        });
        // (The second reviewer's: a party that was whole was left for a new one of its own.)
        Fixed("Steam is gone for a few seconds and its list of members comes back a little later: the party stays one",()=>
        {
            foreach(bool before in new[]{true,false})foreach(int drop in new[]{8,20,30})foreach(int back in new[]{1,8,14})
            {
                Players(3);JoinParty(1,0);SteamSession a=clients[0],m=clients[1];Step(3);ulong party=a.Party;if(before){FakeSteam.Unseen.Add((a.Self,a.Self));Step(1);}
                FakeSteam.LoggedOff.Add(a.Self);if(!before)Step(1);FakeSteam.Unseen.Add((a.Self,a.Self));Step(drop);FakeSteam.LoggedOff.Remove(a.Self);Step(back);FakeSteam.Unseen.Clear();Step(20);
                Check(a.Party==party&&m.Party==party&&a.PartyMembers.Length==2&&m.PartyMembers.Length==2&&a.IsLeader,"gone "+(drop*.3).ToString("0.0")+" s, the list "+(back*.3).ToString("0.0")+" s later: "+a.PartyMembers.Length+" and "+m.PartyMembers.Length+" in the party");
                foreach(var c in clients.ToArray())As(c,c.Dispose);
            }
        });
        Fixed("the same in the practice yard: nobody goes out of it and in again",()=>
        {
            foreach(int back in new[]{1,8,14})
            {
                Players(3);SteamSession a=clients[0],x=clients[1];Go(a);YStep(20);Go(x);YStep(20);ulong yard=x.Yard;Check(yard!=0&&a.Yard==yard,"setup: not in one yard");int joins=Joins(x);
                FakeSteam.LoggedOff.Add(x.Self);YStep(1);FakeSteam.Unseen.Add((x.Self,x.Self));YStep(20);FakeSteam.LoggedOff.Remove(x.Self);YStep(back);FakeSteam.Unseen.Clear();YStep(20);
                Check(x.Yard==yard&&Joins(x)==joins&&InRoom(yard,x),"the list "+(back*.3).ToString("0.0")+" s later: "+(x.Yard==yard?"the same yard":"another yard")+", joins "+(Joins(x)-joins));foreach(var c in clients.ToArray())As(c,c.Dispose);
            }
            // Its name off the list for a second, four times, ten seconds apart; and for a second as Steam goes away.
            {
                Players(3);SteamSession a=clients[0],x=clients[1];Go(a);YStep(20);Go(x);YStep(20);ulong yard=x.Yard;Check(yard!=0&&a.Yard==yard,"setup: not in one yard");int joins=Joins(x);
                for(int n=0;n<4;n++){FakeSteam.Unseen.Add((x.Self,x.Self));YStep(3);FakeSteam.Unseen.Clear();YStep(33);Check(x.Yard==yard&&Joins(x)==joins,"it went out at the "+(n+1)+". gap");}
                FakeSteam.Unseen.Add((x.Self,x.Self));YStep(3);FakeSteam.LoggedOff.Add(x.Self);YStep(20);FakeSteam.LoggedOff.Remove(x.Self);YStep(8);FakeSteam.Unseen.Clear();YStep(20);Check(x.Yard==yard&&Joins(x)==joins,"it went out after Steam was gone");
            }
        });
        Fixed("a Steam that does not list this player in any room of its own: a new party after six seconds, and each next one later than the last; listed again, the first wait again",()=>
        {
            Players(1);var a=clients[0];Step(10);ulong last=a.Party;var at=new List<float>();FakeSteam.Unseen.Add((a.Self,a.Self));float t=Moment;
            while(Moment-t<220){Step(1);if(a.Party!=0&&a.Party!=last){last=a.Party;at.Add(Moment-t);}}
            var gaps=at.Zip(at.Skip(1),(p,q)=>q-p).ToList();Check(at.Count>=5&&at.Count<=6&&at[0]>5.5f&&at[0]<8&&gaps[0]>11&&gaps[1]>23&&gaps[2]>47,"new parties after "+string.Join(" ",at.Select(m=>m.ToString("0"))));
            FakeSteam.Unseen.Clear();Step(20);Check(a.Party==last&&a.PartyMembers.Length==1&&a.IsLeader&&!a.Searching,"it was left once it was listed again");
            FakeSteam.Unseen.Add((a.Self,a.Self));t=Moment;for(int i=0;i<60&&a.Party==last;i++)Step(1);Check(a.Party!=last&&Moment-t<9,"after it had been listed the wait is still long: "+(Moment-t).ToString("0")+" s");
        });
        Fixed("why the matching ended stays on the screen as the party is made anew, and only that Steam was gone does not",()=>
        {
            Players(3,3);JoinParty(1,0);SteamSession x=clients[0];Press(x,20);ulong party=x.Party;FakeSteam.LoggedOff.Add(x.Self);OutOfItsRooms(x);Step(17);FakeSteam.LoggedOff.Remove(x.Self);
            string said="";for(int i=0;i<200&&x.Party==party;i++){Step(1);if(x.Error!="")said=x.Error;}Step(3);
            Check(x.Party!=party&&x.Party!=0&&x.IsLeader&&!x.Searching&&said!="","setup: no new party after its matching ended: "+said);Check(x.Error==said,"it reads \""+x.Error+"\", not \""+said+"\"");
            Press(x,20);Check(x.Error==""&&x.Match!=0,"a new press does not work: "+x.Error);foreach(var c in clients.ToArray())As(c,c.Dispose);
            Players(2);x=clients[0];Step(4);party=x.Party;FakeSteam.LoggedOff.Add(x.Self);OutOfItsRooms(x);Step(45);Check(x.Error.StartsWith("Steam 연결이 끊겼습니다"),"setup: it does not say that Steam is gone: "+x.Error);
            FakeSteam.LoggedOff.Remove(x.Self);for(int i=0;i<100&&(x.Party==party||x.Party==0);i++)Step(1);Step(3);Check(x.Party!=party&&x.Party!=0&&x.Error=="","Steam is back, and it reads \""+x.Error+"\"");
        });
        Mended("holes","the host's PC dies as it starts the match, before its words have reached Steam: the door is open again, and the five and a new one play",on=>
        {
            foreach(int died in new[]{1,2,3})
            {
                Players(7,3);SteamSession y=clients[6];Press(clients[0],20);ulong room=clients[0].Match;for(int i=1;i<5;i++)Press(clients[i],12);FakeSteam.DataDelay=1;As(clients[5],()=>clients[5].FindMatch());
                for(int i=0;i<200&&!clients.Any(c=>c.Started);i++)Step(1);var host=clients.First(c=>c.Started);Step(died-1);PowerOff(host);FakeSteam.Crash(host.Self);Step(40);
                Check(DataOf(room,"phase")=="waiting"&&FakeSteam.Lobbies[room].Members.Count==5&&clients.All(c=>c==y||c.Match==room),"setup: the five are not in the room, still waiting: "+DataOf(room,"phase"));
                Check(FakeSteam.Lobbies[room].Joinable==on,on?"its door is shut":"the fault is not there any more");float t=Moment;As(y,()=>y.FindMatch());while(on&&Moment-t<15&&clients.Count(c=>c.Started)<6)Step(1);
                if(on)Check(clients.Count(c=>c.Started)==6&&y.Match==room,"the five and a new one do not play: "+State(clients));foreach(var c in clients.ToArray())As(c,c.Dispose);
            }
        });
        Mended("holes","the same in a room a player made: a friend can come in by its number again",on=>
        {
            Players(5);SteamSession a=clients[0],y=clients[4];As(a,()=>a.FindMatch(true));Step(20);ulong room=a.Match;for(int i=1;i<4;i++){var c=clients[i];As(c,()=>c.JoinPrivateMatch(room));Step(12);}
            Check(clients.Take(4).All(c=>c.Match==room&&c.Roster.Count==4),"setup: not four in the room");FakeSteam.DataDelay=1;var m=clients.First(c=>c.IsManager);As(m,()=>m.StartGame());for(int i=0;i<60&&!clients.Any(c=>c.Started);i++)Step(1);
            var host=clients.First(c=>c.Started);Step(1);PowerOff(host);FakeSteam.Crash(host.Self);Step(40);Check(DataOf(room,"phase")=="waiting"&&DataOf(room,"private")=="1","setup: not a waiting room of its own: "+DataOf(room,"phase"));
            As(y,()=>y.JoinPrivateMatch(room));Step(20);Check((y.Match==room&&y.Roster.ContainsKey(y.Self))==on&&FakeSteam.Lobbies[room].Joinable==on,on?"it cannot come in: "+y.Error:"the fault is not there any more");
        });
        Mended("holes","a leader is cut off from Steam as it shuts its own room to go to a fuller one: the member still in it is found by the next who press",on=>
        {
            Players(7,3);SteamSession l=clients[0],m=clients[1];JoinParty(1,0);FakeSteam.DataDelay=.3f;Press(l,12);ulong mine=l.Match;Check(mine!=0&&m.Match==mine,"setup: no room of their own");
            var own=FakeSteam.Lobbies[mine];own.Type=ELobbyType.k_ELobbyTypePrivate;Press(clients[2],16);Press(clients[3],10);Press(clients[4],10);own.Type=ELobbyType.k_ELobbyTypePublic;ulong other=clients[2].Match;Check(other!=0&&other!=mine&&clients[4].Match==other,"setup: no fuller room");
            for(int i=0;i<200&&l.Match==mine;i++)Step(1);Check(l.Match!=mine,"setup: it did not go");FakeSteam.LoggedOff.Add(l.Self);OutOfItsRooms(l);Step(40);Check(m.Match==mine&&m.IsHost,"setup: the member is not in its room");
            Check(own.Joinable==on,on?"its door is shut":"the fault is not there any more");if(!on)return;FakeSteam.Lobbies[other].Type=ELobbyType.k_ELobbyTypePrivate;Press(clients[5],20);Check(clients[5].Match==mine&&m.Roster.Count==2,"the next one does not find it");
        });
        Fixed("nobody was matching when Steam took a player out of its party's room: nothing is said of a matching called off, and it does not go where that party goes",()=>
        {
            Players(3,3);JoinParty(1,0);SteamSession x=clients[0],friend=clients[1];ulong party=x.Party;FakeSteam.LoggedOff.Add(x.Self);OutOfItsRooms(x);Step(6);Press(friend,20);
            Check(friend.IsLeader&&friend.Match!=0&&x.Party==party&&x.Error=="","setup: the friend does not lead it, or found no room: "+x.Error);FakeSteam.LoggedOff.Remove(x.Self);
            string said="";for(int i=0;i<60;i++){Step(1);if(x.Error!="")said=x.Error;Check(x.Match==0,"it went after its old party");}Check(said==""&&x.Party!=party&&x.Party!=0&&x.IsLeader,"it says: "+said+", its party "+x.Party);
        });
        Fixed("Steam is gone for longer than it is waited for, and back with the party whole: the line that it is gone goes too",()=>
        {
            Players(2);JoinParty(1,0);SteamSession x=clients[0];ulong party=x.Party;FakeSteam.LoggedOff.Add(x.Self);Step(45);Check(x.Error.StartsWith("Steam 연결이 끊겼습니다"),"setup: it does not say that Steam is gone: "+x.Error);
            FakeSteam.LoggedOff.Remove(x.Self);Step(10);Check(x.Party==party&&x.PartyMembers.Length==2&&x.Error=="","it reads: "+x.Error);
        });
        // (Not Mended: without the fixes nobody shuts such a room, gap Z.)
        Fixed("a room nobody could run is shut, and has a host again before the word of it has reached Steam: its door is open",()=>
        {
            foreach(float delay in new[]{0f,.5f,1f,2f})for(int unseen=3;unseen<=12;unseen++)
            {
                Players(4);SteamSession h=clients[0],s=clients[1],x=clients[2],y=clients[3];Press(h,20);Press(s,30);ulong room=h.Match;Pause(h);As(x,()=>x.FindMatch());for(int i=0;i<30&&x.Match==0;i++)Step(1);
                Check(s.Match==room&&s.Roster.Count==2&&x.Match==room,"setup: two seated and one without a seat");var l=FakeSteam.Lobbies[room];l.Members.Remove(s.Self);l.Members.Add(s.Self);FakeSteam.Unseen.Add((x.Self,s.Self));FakeSteam.DataDelay=delay;
                Paused.Remove(h);FakeSteam.Crash(h.Self);Step(unseen);FakeSteam.Unseen.Clear();Step(30);Check(!FakeSteam.Lobbies.ContainsKey(room)||l.Joinable&&DataOf(room,"open")=="1","data "+delay+" s, "+(unseen*.3).ToString("0.0")+" s: joinable "+l.Joinable+", open "+DataOf(room,"open"));
                Press(y,60);Check(y.Match==room&&s.Match==room&&s.Roster.ContainsKey(y.Self),"data "+delay+" s, "+(unseen*.3).ToString("0.0")+" s: a new one does not come in");foreach(var c in clients.ToArray())As(c,c.Dispose);
            }
        });
        // (Found by the reviewer's deals of faults: the start knew the member's score from the room it had just left.)
        Mended("holes","a match starts as Steam lets a member in behind its leader, and names that very member its host: nobody is thrown out",on=>
        {
            Players(6,3);JoinParty(4,3);JoinParty(5,3);SteamSession lead=clients[3],m=clients[5];m.LocalFitness=900;for(int i=0;i<3;i++)Press(clients[i],20);ulong room=clients[0].Match;Check(clients[2].Match==room,"setup: not three in a room");
            FakeSteam.Lobbies[room].MemberData[(m.Self,"base")]="900";FakeSteam.Lobbies[room].MemberData[(m.Self,"fit")]="900";FakeSteam.Silent.Add(m.Self);As(lead,()=>lead.FindMatch());
            for(int i=0;i<60&&DataOf(room,"phase")!="playing";i++)Step(1);Check(DataOf(room,"phase")=="playing"&&DataOf(room,"host")==m.Self.ToString()&&m.Match==0,"setup: the match did not name it while it was on its way in");
            FakeSteam.Silent.Clear();FakeSteam.Late(m.Self);float t=Moment,its=-1;for(int i=0;i<80;i++){Step(1);if(its<0&&FakeSteam.Lobbies[room].Owner==m.Self)its=Moment-t;}
            Check(clients.All(c=>c.Started&&c.Match==room&&c.Roster.Count==6&&c.Host==m.Self)==on,on?"they are not all in the match: "+State(clients):"the fault is not there any more");
            if(on)Check(its>=0&&its<7,"the room itself was the new host's after "+its.ToString("0.0")+" s");
        });
        Mended("holes","Steam takes the host of a match out of its rooms for a few seconds: it is in a party again, the way back into its match on offer, and does not stand there searching",on=>
        {
            Players(6,3);SteamSession x=clients[0];x.LocalFitness=900;foreach(var c in clients)Press(c,6);for(int i=0;i<100&&clients.Any(c=>!c.Started);i++)Step(1);Step(10);ulong room=x.Match;Check(clients.All(c=>c.Started)&&x.IsHost,"setup: no match with it as the host");
            FakeSteam.LoggedOff.Add(x.Self);OutOfItsRooms(x);Step(6);FakeSteam.LoggedOff.Remove(x.Self);Step(60);
            Check((x.Match==0&&!x.Searching&&x.IsLeader&&x.CanRejoin)==on,on?"match "+x.Match+", searching "+x.Searching+", leader "+x.IsLeader+", a way back "+x.CanRejoin:"the fault is not there any more");if(!on)return;
            As(x,x.Rejoin);Step(60);Check(clients.All(c=>c.Started&&c.Match==room&&c.Roster.Count==6),"it does not come back into its match: "+State(clients));
        });
        Fixed("a friend's party that Steam does not answer for, though it had let this player in: it is not left on that party's list, and the friend finds a match",()=>
        {
            Players(6,3);SteamSession a=clients[0],b=clients[1];FakeSteam.Silent.Add(b.Self);As(b,()=>b.JoinParty(a.Party));Step(4);Check(InRoom(a.Party,b)&&b.Party==0,"setup: Steam did not let it in, or answered");for(int i=0;i<100&&b.Error=="";i++)Step(1);FakeSteam.Silent.Clear();Step(30);
            Check(!InRoom(a.Party,b)&&a.PartyMembers.Length==1&&b.Party!=0&&b.Party!=a.Party&&b.IsLeader,"it is still on that party's list, or has none of its own: "+a.PartyMembers.Length+" "+b.Party);
            foreach(var c in clients)Press(c,6);for(int i=0;i<100&&clients.Any(c=>!c.Started);i++)Step(1);Check(clients.All(c=>c.Started),"no match: "+State(clients));
        });
        Fixed("its party's room lost while it still searches, Steam making no room or saying nothing: it has a party again by itself, and finds its match",()=>
        {
            foreach(bool silent in new[]{false,true})
            {
                Players(6,3);var x=clients[0];ulong party=x.Party;if(silent)FakeSteam.Silent.Add(x.Self);else FakeSteam.CreateFails=1000;As(x,()=>x.FindMatch());Step(14);
                Check(x.Searching&&x.Match==0&&party!=0,"setup: it does not search");FakeSteam.Lobbies.Remove(party);float t=Moment;while(Moment-t<12)Step(1);
                FakeSteam.CreateFails=0;FakeSteam.Silent.Clear();while(Moment-t<60&&(x.Party==0||x.Party==party||!x.IsLeader))Step(1);
                Check(x.Party!=0&&x.Party!=party&&x.IsLeader&&!x.Searching&&x.Match==0,(silent?"silent: ":"no rooms: ")+"it has no party of its own, or searches without one: "+x.Party+" "+x.Searching+" "+x.Error);
                foreach(var c in clients.ToArray())Press(c,6);for(int i=0;i<200&&clients.Any(c=>!c.Started);i++)Step(1);Check(clients.All(c=>c.Started),(silent?"silent: ":"no rooms: ")+"no match: "+State(clients));
                foreach(var c in clients.ToArray())As(c,c.Dispose);
            }
        });
        Fixed("its party's room lost in a match: the match goes on, no party is made in it, and one is made anew after it",()=>
        {
            Players(6,3);foreach(var c in clients.ToArray())Press(c,14);for(int i=0;i<200&&!clients.All(c=>c.Started);i++)Step(1);
            var x=clients[1];ulong room=x.Match,party=x.Party;Check(room!=0&&x.Started,"setup: no match");
            FakeSteam.Lobbies.Remove(party);int made=0;for(int i=0;i<60;i++){Step(1);if(x.Party!=party)made++;}
            Check(x.Match==room&&x.Started&&x.Roster.ContainsKey(x.Self)&&made==0,"it lost its match, or made a party in it: "+x.Match+" "+made+" "+x.Error);
            CallOff(x);Step(60);Check(x.Match==0&&x.Party!=0&&x.Party!=party&&x.IsLeader,"no party anew once it is out: "+x.Party+" "+x.Error);
        });

        Mended("holes","a waiting room whose host has gone, and only a PC without a seat is left: it is shut and draws nobody in (gap Z)",on=>
        {
            Players(3);SteamSession h=clients[0],x=clients[1],y=clients[2];Press(h,30);ulong room=h.Match;
            Pause(h);As(x,()=>x.FindMatch());for(int i=0;i<30&&x.Match==0;i++)Step(1);Step(2);
            Check(x.Match==room&&!x.Roster.ContainsKey(x.Self),"setup: it is not in the room without a seat");
            Paused.Remove(h);FakeSteam.Crash(h.Self);Step(6);
            Check(DataOf(room,"open")==(on?"0":"1")&&FakeSteam.Lobbies[room].Joinable==!on,on?"the door stands open: "+DataOf(room,"open"):"the fault is not there any more");
            As(y,()=>y.FindMatch());bool drawn=false;for(int i=0;i<12;i++){Step(1);drawn|=InRoom(room,y);}
            Check(drawn==!on,on?"it drew another one in":"the fault is not there any more");
            Step(120);Check(x.Match!=0&&x.Match==y.Match&&x.Match!=room&&x.Roster.Count==2,"the two did not find each other after that: "+x.Match+" "+y.Match+" "+x.Error+y.Error);
        });
        Fixed("a room whose next host is off the list for half a second is not shut",()=>
        {
            Players(3);SteamSession h=clients[0],s=clients[1],x=clients[2];Press(h,20);Press(s,30);ulong room=h.Match;Check(s.Match==room&&s.Roster.Count==2,"setup: two in a room");
            Pause(h);As(x,()=>x.FindMatch());for(int i=0;i<30&&x.Match==0;i++)Step(1);Check(x.Match==room,"setup: it is not in the room");
            var l=FakeSteam.Lobbies[room];l.Members.Remove(s.Self);l.Members.Add(s.Self);FakeSteam.Unseen.Add((x.Self,s.Self));Pause(s);
            Paused.Remove(h);FakeSteam.Crash(h.Self);bool shut=false;for(int i=0;i<2;i++){Step(1);shut|=DataOf(room,"open")=="0";}Check(l.Owner==x.Self,"setup: the newcomer does not own the room");
            FakeSteam.Unseen.Clear();Resume();for(int i=0;i<40;i++){Step(1);shut|=DataOf(room,"open")=="0";}
            Check(!shut&&s.IsHost&&s.Match==room,"it was shut, or has no host: "+DataOf(room,"open")+" "+s.IsHost);
        });
        Fixed("a room shut because nobody could be seen to run it opens again with its next host",()=>
        {
            Players(4);SteamSession h=clients[0],s=clients[1],x=clients[2],y=clients[3];Press(h,20);Press(s,30);ulong room=h.Match;Check(s.Match==room&&s.Roster.Count==2,"setup: two in a room");
            Pause(h);As(x,()=>x.FindMatch());for(int i=0;i<30&&x.Match==0;i++)Step(1);Check(x.Match==room,"setup: it is not in the room");
            // Steam gives the room to the newcomer, whose list does not show the seated one yet.
            var l=FakeSteam.Lobbies[room];l.Members.Remove(s.Self);l.Members.Add(s.Self);FakeSteam.Unseen.Add((x.Self,s.Self));
            Paused.Remove(h);FakeSteam.Crash(h.Self);Step(7);Check(l.Owner==x.Self&&DataOf(room,"open")=="0"&&!l.Joinable,"setup: the room is not shut: "+l.Owner+" "+DataOf(room,"open"));
            FakeSteam.Unseen.Clear();Step(30);
            Check(s.Match==room&&s.IsHost&&l.Owner==s.Self&&DataOf(room,"open")=="1"&&l.Joinable,"the next host did not open it: owner "+l.Owner+" open "+DataOf(room,"open"));
            Press(y,40);Check(y.Match==room&&x.Match==room&&s.Roster.Count==3,"not everybody came in: "+x.Match+" "+y.Match+" "+s.Roster.Count);
        });

        Mended("holes","the answer to a search for a fuller room comes as this room starts: the party stays in its match (gap Z)",on=>
        {
            // Two rooms of two, the older one out of sight for a while (or all would be in it); a test build, so that a room's
            // manager may start it with two. The older one's record then says what a room nobody runs any more can say: no seat
            // free, and yet a party of three fits (a room that has started counts as full too, so the older of the two draws).
            Setup(4);foreach(var c in clients)c.LocalFitness=500;SteamSession a1=clients[0],a2=clients[1],h=clients[2],p=clients[3];Press(a1,20);Press(a2,20);ulong older=a1.Match;
            FakeSteam.Lobbies[older].Type=ELobbyType.k_ELobbyTypePrivate;h.LocalFitness=900;Press(h,20);As(p,()=>p.FindMatch());for(int i=0;i<30&&p.Match==0;i++)Step(1);
            ulong room=h.Match;Check(a2.Match==older&&room!=older&&p.Match==room&&h.IsHost,"setup: not two rooms of two");
            FakeSteam.Listing=(user,filters)=>{string kind;if(user!=p.Self||p.Match!=room||!filters.TryGetValue("kind",out kind)||kind!="match")return;var l=FakeSteam.Lobbies[older];l.Type=ELobbyType.k_ELobbyTypePublic;l.Data["free0"]=l.Data["free1"]="0";l.Data["fit"]="3";Pause(p,a1,a2);};
            for(int i=0;i<120&&!Paused.Contains(p);i++)Step(1);Check(Paused.Contains(p)&&h.CanStartGame,"setup: it did not look for a fuller room");
            FakeSteam.Listing=null;FakeSteam.Lobbies[older].Type=ELobbyType.k_ELobbyTypePrivate;As(h,h.StartGame);Step(3);Check(h.Started,"setup: no start");
            Resume();Step(6);Check((p.Match==room&&p.Started)==on,on?"it left its match: "+p.Match:"the fault is not there any more");
        });
        Mended("holes","the record of a start that goes to a better PC takes five seconds to reach Steam: the match begins once, for everybody (gap Y)",on=>
        {
            Players(6,3);var best=clients[5];best.LocalFitness=900;for(int i=0;i<5;i++)Press(clients[i],20);var old=clients.First(c=>c.IsHost);
            FakeSteam.DataDelay=5;FakeSteam.OwnerDelay=1;As(best,()=>best.FindMatch());
            int began=-1;bool fellBack=false;for(int i=0;i<80;i++){Step(1);if(began<0&&clients.All(c=>c.Started))began=i;fellBack|=old.Started==false&&began>=0;}
            bool well=began>=0&&!fellBack&&clients.All(c=>c.Started&&c.Match==old.Match&&c.Host==best.Self&&c.Roster.Count==6)&&Owner(best)==best.Self;
            Check(well==on,on?"it did not: began at "+began+", "+string.Join(" ",clients.Select(c=>c.Self+(c.Started?"s":"")+":"+c.Host)):"the fault is not there any more");
        });

        Fixed("a start that goes to a better PC: the room itself is that PC's a few seconds later, whichever PC hosted the waiting room",()=>
        {
            foreach(int which in new[]{5,0,2})foreach(float delay in new[]{0f,1f,3f})
            {
                Players(6,3);var best=clients[which];best.LocalFitness=900;FakeSteam.DataDelay=.5f;FakeSteam.OwnerDelay=delay;for(int i=0;i<6;i++)Press(clients[i],i<5?20:0);
                for(int i=0;i<200&&!clients.All(c=>c.Started);i++)Step(1);float t=Moment;Check(clients.All(c=>c.Started&&c.Host==best.Self),"setup: not started on the best PC");
                for(int i=0;i<60&&Owner(best)!=best.Self;i++)Step(1);Check(Owner(best)==best.Self&&Moment-t<7.5f,"PC "+best.Self+", an owner's change taking "+delay+" s: the room was its own after "+(Moment-t).ToString("0.0")+" s");
                foreach(var c in clients.ToArray())As(c,c.Dispose);
            }
        });
        Fixed("a better PC whose answer to the start never reaches Steam has the room after thirteen seconds all the same",()=>
        {
            Players(6,3);var best=clients[5];best.LocalFitness=900;FakeSteam.DataDelay=.5f;FakeSteam.OwnerDelay=1;for(int i=0;i<5;i++)Press(clients[i],20);As(best,()=>best.FindMatch());ulong room=clients[0].Match;float t=-1;
            for(int i=0;i<200;i++){Step(1);FakeSteam.Lobbies[room].MemberData.Remove((best.Self,"claim"));if(t<0&&clients.All(c=>c.Started))t=Moment;if(Owner(clients[0])==best.Self||t>0&&Moment-t>40)break;}
            Check(t>0&&Owner(best)==best.Self&&Moment-t>8&&Moment-t<20,"the room was its own after "+(Moment-t).ToString("0.0")+" s");Check(clients.All(c=>c.Started&&c.Match==room&&c.Host==best.Self),"the match did not go on for everybody");
        });

        // ---- "Too many joins" (gaps S and V) ----
        Mended("rest","Steam turns a player's joins away as too many: a room of its own and a rest, and calling off does not end it (gap S)",on=>
        {
            Players(3);SteamSession a=clients[0],x=clients[2];Press(a,30);
            FakeSteam.Limited.Add(x.Self);float t=Moment;Press(x,14);
            if(on)Check(Joins(x)==1&&x.Match!=0&&x.Match!=a.Match,"no room of its own after the first answer 15");
            As(x,x.Cancel);Step(10);As(x,()=>x.FindMatch());Until(t+SteamSession.RestFirst-.5f);
            if(on)Check(Joins(x)==1&&x.Match!=0,"it knocked again during the rest: "+Joins(x));Until(t+44);
            Check(on?Joins(x)<=3:Joins(x)>=10,(on?"it knocked on: ":"the fault is not there any more: ")+Joins(x));
            FakeSteam.Limited.Clear();if(!on)return;
            for(float s=Moment;Moment-s<30&&x.Match!=a.Match;)Step(1);Check(x.Match==a.Match&&x.Match!=0,"half a minute after the limit the two are not together");
        });
        Fixed("a limit that does not go away: the rests grow longer, and there are few joins and few rooms made",()=>
        {
            Players(2);SteamSession a=clients[0],x=clients[1];Press(a,30);FakeSteam.Limited.Add(x.Self);float t=Moment;As(x,()=>x.FindMatch());
            var rooms=new HashSet<ulong>();var at=new List<float>();
            for(int n=0;Moment-t<900;Step(1)){if(Joins(x)>n){n=Joins(x);at.Add(Moment-t);}if(x.Match!=0)rooms.Add(x.Match);}
            // (Without the rest: a join every few seconds for as long as it lasts.)
            Check(at.Count>=10&&at.Count<=16&&x.Searching&&x.Match!=0&&rooms.Count<=at.Count+1,"joins at "+string.Join(" ",at.Select(m=>m.ToString("0")))+", rooms "+rooms.Count);
            // The first ones alike, four a minute; then each longer than the last, and two minutes at the most.
            var gaps=at.Zip(at.Skip(1),(p,q)=>q-p).ToList();string said=string.Join(" ",gaps.Select(g=>g.ToString("0")));
            for(int i=0;i<gaps.Count;i++)Check(gaps[i]>=SteamSession.RestFirst&&gaps[i]<SteamSession.RestMost+15,"a rest too short or too long: "+said);
            Check(gaps.Take(SteamSession.RestsAlike).All(g=>g<SteamSession.RestFirst+6),"the first ones: "+said);Check(gaps[SteamSession.RestsAlike]>SteamSession.RestFirst+6&&gaps[SteamSession.RestsAlike+2]>gaps[SteamSession.RestsAlike]+12&&gaps.Last()>=SteamSession.RestMost,"they do not grow: "+said);
            FakeSteam.Limited.Clear();for(int i=0;i<500&&x.Match!=a.Match;i++)Step(1);Check(x.Match==a.Match,"it never came back to the others");
        });
        Fixed("the rests are short again once a join has worked, and what they are and how long is written down",()=>
        {
            Players(2);SteamSession a=clients[0],x=clients[1];Press(a,30);int from=UnityEngine.Debug.Lines.Count;Func<List<string>> rests=()=>UnityEngine.Debug.Lines.Skip(from).Where(l=>l.Contains("동안 남의 방에 들어가지 않음")).ToList();
            FakeSteam.Limited.Add(x.Self);Press(x,20);Check(x.Match!=0&&x.Match!=a.Match,"setup: no room of its own");
            for(int i=0;i<900&&rests().Count<SteamSession.RestsAlike+2;i++)Step(1);Check(rests().Last().Contains(" 34초 동안 "),"setup: the rests did not grow: "+rests().Last());FakeSteam.Limited.Clear();
            for(int i=0;i<900&&x.Match!=a.Match;i++)Step(1);Check(x.Match==a.Match,"setup: never back with the other");CallOff(x);Step(4);
            FakeSteam.Limited.Add(x.Self);Press(x,20);FakeSteam.Limited.Clear();
            Check(rests().Count==SteamSession.RestsAlike+3&&rests().Last().Contains(" 15초 동안 "),"the rests: "+string.Join(" | ",rests()));
            Check(UnityEngine.Debug.Lines.Skip(from).Count(l=>l.Contains("대기실을 만듦(입장을 쉬는 중)"))==rests().Count,"why the rooms were made is not written down");
        });
        Fixed("joins are turned away and Steam makes no room either: the room of its own is asked for again a little later each time, not at the end of the rest",()=>
        {
            Players(2);SteamSession a=clients[0],x=clients[1];Press(a,30);FakeSteam.Limited.Add(x.Self);FakeSteam.CreateFails=4;As(x,()=>x.FindMatch());
            var tries=new List<float>();for(int left=4,i=0;i<170&&x.Match==0;i++){Step(1);if(FakeSteam.CreateFails<left){left=FakeSteam.CreateFails;tries.Add(Moment);}}
            Check(x.Match!=0&&x.Match!=a.Match&&Joins(x)<=3&&tries.Count==4,"no room of its own: "+x.Error+" joins "+Joins(x)+" tries "+tries.Count);
            var gaps=tries.Zip(tries.Skip(1),(p,q)=>q-p).ToList();Check(gaps[0]>=2&&gaps[1]>=4&&gaps[2]>=8&&gaps[2]<14,"the tries came "+string.Join(" ",gaps.Select(g=>g.ToString("0.0")))+" s apart");
        });
        Fixed("Steam has just failed three times to make a room, and then turns the next join away: the fourth room is asked for when its time has come, not at once",()=>
        {
            Players(2);SteamSession a=clients[0],x=clients[1];Press(a,30);var l=FakeSteam.Lobbies[a.Match];l.Type=ELobbyType.k_ELobbyTypePrivate;FakeSteam.Limited.Add(x.Self);FakeSteam.CreateFails=1000;
            As(x,()=>x.FindMatch());for(int i=0;i<400&&FakeSteam.CreateFails>997;i++)Step(1);float third=Moment;Check(FakeSteam.CreateFails==997&&Joins(x)==0,"setup: not three failures");
            l.Type=ELobbyType.k_ELobbyTypePublic;for(int i=0;i<40&&Joins(x)==0;i++)Step(1);Check(Joins(x)==1&&Moment-third<7,"setup: it did not try the room");
            for(int i=0;i<200&&FakeSteam.CreateFails>996;i++)Step(1);Check(FakeSteam.CreateFails==996&&Moment-third>=8,"the next room was asked for "+(Moment-third).ToString("0.0")+" s after the third failure");
            FakeSteam.CreateFails=0;Step(80);Check(x.Match!=0&&x.Match!=a.Match&&Joins(x)<=2,"no room of its own once Steam makes them: "+x.Error+" joins "+Joins(x));
        });
        Fixed("a party resting from joining does not go sideways out of a room that stands still either",()=>
        {
            Players(3,5);SteamSession a=clients[0],x=clients[1],y=clients[2];y.LocalFitness=900;Press(a,30);var l=FakeSteam.Lobbies[a.Match];FakeSteam.Limited.Add(x.Self);Press(x,20);
            for(int i=0;i<1600&&Joins(x)<9;i++)Step(1);float t=Moment;Pause(a);l.Type=ELobbyType.k_ELobbyTypePrivate;Press(y,40);FakeSteam.Limited.Clear();
            Check(Joins(x)==9&&y.Match==x.Match&&x.Match!=l.Id&&x.Roster.Count==2&&y.IsHost,"setup: not two in a room, the other hosting, in the ninth rest (114 s): joins "+Joins(x));l.Type=ELobbyType.k_ELobbyTypePublic;
            while(Moment-t<105)Step(1);Check(Joins(x)==9&&x.Match==y.Match,"it went sideways during its rest: joins "+Joins(x));
        });
        Fixed("two minutes after a rest the row begins anew, joined or not; and each press during a rest has a room of its own at once",()=>
        {
            Players(2);SteamSession a=clients[0],x=clients[1];Press(a,30);int from=UnityEngine.Debug.Lines.Count;Func<List<int>> rests=()=>UnityEngine.Debug.Lines.Skip(from).Where(l=>l.Contains("동안 남의 방에 들어가지 않음")).Select(l=>int.Parse(l.Split(new[]{"해서 "},StringSplitOptions.None)[1].Split('초')[0])).ToList();
            FakeSteam.Limited.Add(x.Self);Press(x,10);for(int n=0;n<3;n++){CallOff(x);Step(2);Press(x,6);Check(x.Match!=0&&x.Match!=a.Match&&Joins(x)==1,"press "+(n+2)+" during the rest has no room: "+x.Match);}
            for(int i=0;i<900&&rests().Count<6;i++)Step(1);CallOff(x);Until(Moment+34+60);Press(x,10);string said=string.Join(" ",rests());
            Check(rests().Count==7&&rests()[5]==34&&rests()[6]>=50&&rests()[6]<=51,"a minute after the sixth the next one is not longer: "+said);
            CallOff(x);Until(Moment+51+SteamSession.RestForgotten+10);Press(x,10);Check(rests().Count==8&&rests()[7]==15,"the rests: "+string.Join(" ",rests()));
        });
        // The third reviewer's ten (R1197): nine in one room and the tenth, turned away once, in its own. With a minute's rest the nine
        // stood still long enough for the way sideways (R1037): eight and two, seven and three, for minutes. With chances as they come.
        Fixed("ten players for one match, one of them turned away as too many - once, or for a minute and a half: the others stay together, and the match begins",()=>
        {
            foreach(float limit in new[]{0f,90f})for(int deal=0;deal<4;deal++)
            {
                Players(10,5);var dice=new Random(deal*31+7);UnityEngine.Random.Real=(a,b)=>a+(float)dice.NextDouble()*(b-a);UnityEngine.Random.Whole=(a,b)=>dice.Next(a,b);
                var come=new Random(deal*17+3);float t=Moment,until=-1;var when=clients.Select(c=>(c,t+(float)come.NextDouble()*10)).ToList();var x=clients[come.Next(10)];FakeSteam.Limited.Add(x.Self);int most=0;bool parted=false;
                while(Moment-t<limit+45&&!clients.All(c=>c.Started))
                {
                    if(until<0&&Joins(x)>0)until=Moment+limit;if(until>0&&Moment>=until)FakeSteam.Limited.Clear();
                    foreach(var w in when.ToArray())if(Moment>=w.Item2){when.Remove(w);As(w.Item1,()=>w.Item1.FindMatch());}Step(1);
                    int together=clients.Where(c=>c.Match!=0).GroupBy(c=>c.Match).Select(g=>g.Count()).DefaultIfEmpty(0).Max();if(most>=9&&together<9&&!clients.Any(c=>c.Started))parted=true;most=Math.Max(most,together);
                }
                Check(clients.All(c=>c.Started)&&!parted,"deal "+deal+", turned away for "+limit+" s: "+(parted?"they parted, ":"")+"started "+clients.Count(c=>c.Started)+": "+State(clients));
                foreach(var c in clients.ToArray())As(c,c.Dispose);
            }
        });
        // (The rule that keeps the nine together must not keep people from a room whose own cannot move.)
        Fixed("a member whose leader's PC died sits alone in a room it cannot leave, and just enough others stand in another: they come together and play",()=>
        {
            for(int deal=0;deal<4;deal++)
            {
                Players(7,3);var dice=new Random(deal*13+5);UnityEngine.Random.Real=(p,q)=>p+(float)dice.NextDouble()*(q-p);UnityEngine.Random.Whole=(p,q)=>dice.Next(p,q);SteamSession lead=clients[0],left=clients[1];JoinParty(1,0);left.LocalFitness=950;Press(lead,30);ulong room=left.Match;
                PowerOff(lead);FakeSteam.Crash(lead.Self);Step(6);Check(room!=0&&left.Match==room&&left.IsHost,"setup: the member is not in its room");FakeSteam.Lobbies[room].Type=ELobbyType.k_ELobbyTypePrivate;for(int i=1;i<6;i++)Press(clients[i],i==1?20:12);FakeSteam.Lobbies[room].Type=ELobbyType.k_ELobbyTypePublic;
                Check(clients.Count(c=>c.Match!=0&&c.Match==clients[1].Match)==5&&left.Match==room,"setup: not five in another room");float t=Moment;while(Moment-t<300&&!clients.All(c=>c.Started))Step(1);
                Check(clients.All(c=>c.Started),"deal "+deal+": after "+300+" s they do not play: "+State(clients));foreach(var c in clients.ToArray())As(c,c.Dispose);
            }
        });
        Fixed("one goes sideways to a PC that rests from joining, whose rest ends just then: alone in that room it goes back to the others at once, and they play",()=>
        {
            int seen=0;
            for(int deal=0;deal<24&&seen<2;deal++)
            {
                Players(6,3);var dice=new Random(deal*13+5);UnityEngine.Random.Real=(p,q)=>p+(float)dice.NextDouble()*(q-p);UnityEngine.Random.Whole=(p,q)=>dice.Next(p,q);SteamSession x=clients[5],gone=null;
                FakeSteam.Limited.Add(x.Self);for(int i=0;i<5;i++)Press(clients[i],i==0?20:8);Press(x,10);ulong room=clients[0].Match,its=0;Check(room!=0&&clients.Take(5).All(c=>c.Match==room)&&x.Match!=0&&x.Match!=room,"setup: not five in one room and one in its own");
                for(int i=0;i<2400&&gone==null;i++){Step(1);gone=clients.Take(5).FirstOrDefault(c=>c.Match==x.Match&&c.Match!=0&&c.Roster.ContainsKey(c.Self));}Check(gone!=null&&clients.Count(c=>c.Match==room)==4,"setup: nobody went sideways, or more than one");its=x.Match;FakeSteam.Limited.Clear();
                while(x.Match==its&&InRoom(its,gone)&&FakeSteam.Lobbies[its].Members.Count==2)Step(1);
                if(x.Match!=its&&clients.Count(c=>c.Match==its)==1){seen++;float t=Moment;while(Moment-t<25&&!clients.All(c=>c.Started))Step(1);Check(clients.All(c=>c.Started),"deal "+deal+": 25 s after the other had left they do not play: "+State(clients));}
                foreach(var c in clients.ToArray())As(c,c.Dispose);
            }
            Check(seen==2,"setup: it came to pass "+seen+" times in 24 deals");
        });
        Fixed("nine wait, and Steam does not answer the tenth's join: it is with them half a minute later, and they play",()=>
        {
            for(int deal=0;deal<4;deal++)
            {
                Players(10,5);var dice=new Random(deal*13+5);UnityEngine.Random.Real=(p,q)=>p+(float)dice.NextDouble()*(q-p);UnityEngine.Random.Whole=(p,q)=>dice.Next(p,q);for(int i=0;i<9;i++)Press(clients[i],i==0?20:8);Step(20);SteamSession x=clients[9];ulong room=clients[0].Match;
                Check(room!=0&&clients.Take(9).All(c=>c.Match==room),"setup: not nine in one room");float t=Moment;As(x,()=>x.FindMatch());FakeSteam.Silent.Add(x.Self);Step(2);FakeSteam.Silent.Clear();Check(Joins(x)==1&&x.Match==0,"setup: its join was answered, or not made");
                while(Moment-t<60&&!clients.All(c=>c.Started))Step(1);Check(clients.All(c=>c.Started),"deal "+deal+": a minute later they do not play: "+State(clients));foreach(var c in clients.ToArray())As(c,c.Dispose);
            }
        });
        Fixed("a press begins afresh with the calls Steam does not answer too: three of them, called off, pressed again, and one more does not end it",()=>
        {
            Players(1);var x=clients[0];FakeSteam.Silent.Add(x.Self);float t=Moment;As(x,()=>x.FindMatch());Until(t+70);Check(x.Searching&&x.Error=="","setup: it ended after fewer than four: "+x.Error);
            CallOff(x);Step(4);t=Moment;As(x,()=>x.FindMatch());Until(t+30);Check(x.Searching&&x.Error=="","the first call without an answer ended it: "+x.Error);FakeSteam.Silent.Clear();Step(80);Check(x.Match!=0&&x.Error=="","no room once Steam answers: "+x.Error);
        });
        Fixed("the room is its first host's again after the better PC it had gone to died as it started the match: the door is open, and the five and a new one play",()=>
        {
            foreach(int died in new[]{1,2,3})
            {
                Players(7,3);SteamSession first=clients[0],best=clients[1],y=clients[6];best.LocalFitness=950;Press(first,20);ulong room=first.Match;Press(best,30);Check(best.IsHost&&FakeSteam.Lobbies[room].Owner==best.Self&&first.Match==room,"setup: the better PC does not run the room");
                for(int i=2;i<5;i++)Press(clients[i],12);FakeSteam.DataDelay=1;As(clients[5],()=>clients[5].FindMatch());for(int i=0;i<200&&!clients.Any(c=>c.Started);i++)Step(1);Check(best.Started,"setup: another one started it");
                Step(died-1);PowerOff(best);FakeSteam.Crash(best.Self);Step(40);var l=FakeSteam.Lobbies[room];Check(DataOf(room,"phase")=="waiting"&&l.Owner==first.Self&&l.Members.Count==5,"setup: the room is not the first host's again, with five in it: "+DataOf(room,"phase"));
                Check(l.Joinable&&DataOf(room,"open")=="1","its door is shut");float t=Moment;As(y,()=>y.FindMatch());while(Moment-t<15&&clients.Count(c=>c.Started)<6)Step(1);Check(clients.Count(c=>c.Started)==6&&y.Match==room,"they do not play: "+State(clients));foreach(var c in clients.ToArray())As(c,c.Dispose);
            }
        });
        Fixed("a room's host stands still, a newcomer whose room it is meanwhile shuts it and goes: the host, back, opens it again",()=>
        {
            Players(3);SteamSession h=clients[0],x=clients[1],y=clients[2];Press(h,30);ulong room=h.Match;Pause(h);As(x,()=>x.FindMatch());for(int i=0;i<30&&x.Match==0;i++)Step(1);Check(x.Match==room,"setup: it is not in the room");
            var l=FakeSteam.Lobbies[room];l.Owner=x.Self;FakeSteam.Unseen.Add((x.Self,h.Self));Step(8);Check(!l.Joinable&&DataOf(room,"open")=="0","setup: it did not shut the room");FakeSteam.Unseen.Clear();CallOff(x);Step(1);Check(l.Members.Count==1&&l.Owner==h.Self,"setup: the room is not the first one's");
            Resume();Step(10);Check(h.Match!=room||l.Joinable&&DataOf(room,"open")=="1","the host sits behind a shut door");Press(y,60);Check(y.Match!=0&&y.Match==h.Match&&h.Roster.ContainsKey(y.Self),"a new one does not come in: "+State(clients));
        });
        Fixed("the door of a room is opened once, not with every look at it",()=>
        {
            Players(2);SteamSession a=clients[0],b=clients[1];Press(a,20);Press(b,20);Check(a.Match!=0&&b.Match==a.Match,"setup: not in one room");FakeSteam.DoorCalls=0;Step(200);Check(a.Match!=0&&b.Match==a.Match&&FakeSteam.DoorCalls<=1,"in a minute it was set "+FakeSteam.DoorCalls+" times");
        });
        Fixed("one with a seat, and Steam answers none of its searches for a fuller room for four minutes: it keeps its seat, and the next one comes to it",()=>
        {
            Players(2);SteamSession a=clients[0],x=clients[1];Press(a,20);ulong room=a.Match;Check(room!=0,"setup: no room");FakeSteam.Silent.Add(a.Self);int asked=0;FakeSteam.Listing=(user,filters)=>{string kind;if(user==a.Self&&filters.TryGetValue("kind",out kind)&&kind=="match")asked++;};
            float t=Moment;while(Moment-t<240){Step(1);Check(a.Match==room&&a.Error==""&&a.Roster.ContainsKey(a.Self),"it lost its seat after "+(Moment-t).ToString("0")+" s: "+a.Error);}Check(asked>=5,"setup: it asked only "+asked+" times");
            FakeSteam.Listing=null;FakeSteam.Silent.Clear();Press(x,30);Check(x.Match==room&&a.Roster.ContainsKey(x.Self),"the next one did not come: "+State(clients));
        });
        Fixed("a long rest, and the member cannot follow its leader into the rooms made in it: two rooms, and then the leader waits for the end of the rest",()=>
        {
            Players(5,5);JoinParty(2,1);SteamSession a=clients[0],x=clients[1],m=clients[2];As(x,()=>x.SetSize(5));Press(a,20);Press(clients[3],12);Press(clients[4],12);Pause(clients[0],clients[3],clients[4]);FakeSteam.Limited.Add(x.Self);As(x,()=>x.FindMatch());for(int i=0;i<2400&&Joins(x)<10;i++)Step(1);Check(Joins(x)==10,"setup: ten rests in a row");
            FakeSteam.Limited.Clear();FakeSteam.Denied.Add(m.Self);var rooms=new HashSet<ulong>();float t=Moment;while(Moment-t<88){Step(1);if(x.Match!=0)rooms.Add(x.Match);Check(x.Searching&&x.Error=="","the matching ended after "+(Moment-t).ToString("0")+" s: "+x.Error);}
            Check(rooms.Count==SteamSession.RestRooms&&Joins(x)==10,"in one rest it made "+rooms.Count+" rooms and joined "+(Joins(x)-10)+" times");FakeSteam.Denied.Clear();Resume();
            while(Moment-t<190&&!(x.Match!=0&&x.Match==a.Match&&m.Match==a.Match))Step(1);Check(x.Match==a.Match&&m.Match==a.Match&&x.Match!=0,"they did not go to the other one once the rest was over: "+State(clients));
        });
        Fixed("the rests of two PCs turned away in the same moment are not as long as each other: they do not knock in the same moment again",()=>
        {
            Players(3);var dice=new Random(7);UnityEngine.Random.Real=(p,q)=>p+(float)dice.NextDouble()*(q-p);SteamSession a=clients[0],x=clients[1];Press(a,30);FakeSteam.Limited.Add(x.Self);var at=new List<float>();As(x,()=>x.FindMatch());
            for(int n=0,i=0;i<600&&at.Count<5;i++){Step(1);if(Joins(x)>n){n=Joins(x);at.Add(Moment);}}var gaps=at.Zip(at.Skip(1),(p,q)=>q-p).ToList();Check(gaps.Count==4&&gaps.All(g=>g>11&&g<25)&&gaps.Max()-gaps.Min()>1.5f,"the rests: "+string.Join(" ",gaps.Select(g=>g.ToString("0.0"))));
        });
        Fixed("four stand still in one room, and a party of three that has no place there opens another: one of the four goes over to it at once, and six play",()=>
        {
            Players(7,3);JoinParty(5,4);JoinParty(6,4);for(int i=0;i<4;i++)Press(clients[i],i==0?20:12);ulong room=clients[0].Match;Check(room!=0&&clients.Take(4).All(c=>c.Match==room),"setup: not four in one room");
            float t=Moment;Until(t+42);As(clients[4],()=>clients[4].FindMatch());t=Moment;while(Moment-t<60&&clients.Count(c=>c.Started)<6)Step(1);Check(clients.Count(c=>c.Started)==6,"a minute later they do not play: "+State(clients));
        });
        Fixed("the practice yard: turned away once, the next yard is drawn by chance among those as busy, not the oldest again for everybody",()=>
        {
            Players(2);SteamSession a=clients[0],x=clients[1];Go(a);YStep(8);ulong yard=a.Yard;Strangers(yard,701,3,3,false,"0");Action<ELobbyType> list=type=>{foreach(var l in FakeSteam.Lobbies.Values)if(l.Id>700&&l.Id<710){l.Type=type;l.Data["free"]="5";}};
            list(ELobbyType.k_ELobbyTypePrivate);FakeSteam.Denied.Add(x.Self);float next=0;UnityEngine.Random.Real=(p,q)=>{next-=1;return next;};Go(x);for(int i=0;i<40&&Joins(x)<1;i++){YStep(1);if(Joins(x)==1)list(ELobbyType.k_ELobbyTypeInvisible);}FakeSteam.Denied.Clear();
            for(int i=0;i<20&&x.Yard==0;i++)YStep(1);Check(x.Yard==703&&Joins(x)==2,"it went to "+x.Yard+" with join "+Joins(x));
        });
        Fixed("the practice yard: with many as busy as each other the first one asked is drawn by chance; with a few it is the oldest",()=>
        {
            foreach(int yards in new[]{SteamSession.ManyYards+1,SteamSession.ManyYards})
            {
                Players(2);SteamSession a=clients[0],x=clients[1];Go(a);YStep(8);ulong yard=a.Yard;Check(yard!=0,"setup: no yard");Strangers(yard,701,yards,3,false,"0");
                foreach(var l in FakeSteam.Lobbies.Values)if(l.Id>700&&l.Id<720)l.Data["free"]="5";FakeSteam.Lobbies[yard].Type=ELobbyType.k_ELobbyTypePrivate;
                float next=0;UnityEngine.Random.Real=(p,q)=>{next-=1;return next;};Go(x);for(int i=0;i<20&&x.Yard==0;i++)YStep(1);
                ulong first=yards>SteamSession.ManyYards?(ulong)(700+yards):701;Check(x.Yard==first&&Joins(x)==1,yards+" yards: it went to "+x.Yard+" with join "+Joins(x));
                foreach(var c in clients.ToArray())As(c,c.Dispose);
            }
        });
        Fixed("a long rest, and Steam does not answer the room asked for just then: another is asked for, not only once the rest is over",()=>
        {
            Players(2,5);SteamSession a=clients[0],x=clients[1];Press(a,30);FakeSteam.Limited.Add(x.Self);As(x,()=>x.FindMatch());for(int i=0;i<2400&&Joins(x)<10;i++)Step(1);Check(Joins(x)==10,"setup: ten rests in a row");
            FakeSteam.Silent.Add(x.Self);float t=Moment;Until(t+45);Check(x.Match==0&&x.Searching,"setup: a room, or no more matching: "+x.Error);FakeSteam.Silent.Clear();
            while(Moment-t<200&&x.Match==0)Step(1);Check(x.Match!=0&&Moment-t<75&&Joins(x)==10,"a room after "+(Moment-t).ToString("0")+" s, joins "+Joins(x));
        });
        Mended("rest","a party of two, both turned away for a while: no more knocks than Steam takes, and they sit together soon after it",on=>
        {
            Players(3,5);JoinParty(2,1);SteamSession h=clients[0],a=clients[1],b=clients[2];As(a,()=>a.SetSize(5));Press(h,30);FakeSteam.Limited.Add(a.Self);FakeSteam.Limited.Add(b.Self);
            int knocked=Joins(a),after=Joins(b);float t=Moment;As(a,()=>a.FindMatch());Until(t+60);FakeSteam.Limited.Clear();knocked=Joins(a)-knocked;after=Joins(b)-after;
            Check(on?knocked<=4&&after<=8:knocked>=15,"in a minute the leader knocked "+knocked+" times, the member "+after);if(!on)return;
            while(Moment-t<100&&!(a.Match==h.Match&&b.Match==h.Match&&h.Roster.Count==3))Step(1);Check(a.Match==h.Match&&b.Match==h.Match&&h.Roster.Count==3,"they are not together with the other one: "+State(clients));
        });
        Fixed("a party of two, both turned away for more than three minutes: its matching does not end meanwhile, and they sit together soon after that",()=>
        {
            Players(3,5);JoinParty(2,1);SteamSession h=clients[0],a=clients[1],b=clients[2];As(a,()=>a.SetSize(5));Press(h,30);FakeSteam.Limited.Add(a.Self);FakeSteam.Limited.Add(b.Self);
            float t=Moment;As(a,()=>a.FindMatch());while(Moment-t<200){Step(1);Check(a.Searching&&a.Error=="","after "+(Moment-t).ToString("0")+" s its matching has ended: "+a.Error);}FakeSteam.Limited.Clear();
            while(Moment-t<230&&!(a.Match!=0&&b.Match==a.Match&&a.Roster.ContainsKey(a.Self)&&a.Roster.ContainsKey(b.Self)))Step(1);Check(a.Match!=0&&b.Match==a.Match&&a.Roster.ContainsKey(b.Self),"half a minute later they do not sit together: "+State(clients));
        });
        Fixed("a leader that was turned away as too many in an earlier matching: a member that cannot come in ends this one after as many rooms as ever",()=>
        {
            Players(3,5);JoinParty(2,1);SteamSession h=clients[0],a=clients[1],b=clients[2];As(a,()=>a.SetSize(5));Press(h,30);FakeSteam.Limited.Add(a.Self);
            As(a,()=>a.FindMatch());for(int i=0;i<60&&Joins(a)<1;i++)Step(1);Step(2);CallOff(a);FakeSteam.Limited.Clear();Step(80);Check(Joins(a)==1&&a.Match==0&&!a.Searching,"setup: it was not turned away once");
            FakeSteam.Lobbies[h.Match].Type=ELobbyType.k_ELobbyTypePrivate;FakeSteam.Denied.Add(b.Self);int from=UnityEngine.Debug.Lines.Count;float t=Moment;As(a,()=>a.FindMatch());
            while(Moment-t<400&&a.Searching)Step(1);int again=UnityEngine.Debug.Lines.Skip(from).Count(l=>l.Contains("방에서 나와 다시 찾음("));
            Check(!a.Searching&&a.Status.StartsWith("파티원이 경기에 들어가지 못해")&&again==SteamSession.AutoRetries,"it looked again "+again+" times in "+(Moment-t).ToString("0")+" s: "+a.Status);
        });
        Mended("rest","a member on its leader's way that Steam turns away as too many comes after it all the same",on=>
        {
            Players(3);JoinParty(2,1);SteamSession h=clients[0],a=clients[1],b=clients[2];Press(h,20);FakeSteam.Limited.Add(b.Self);As(a,()=>a.FindMatch());
            for(int i=0;i<40&&Joins(b)<2;i++)Step(1);int knocked=Joins(b);Step(12);FakeSteam.Limited.Clear();ulong room=a.Match;
            if(!on){Check(a.Match!=h.Match||b.Error!=""||a.Match==0,"the fault is not there any more");return;}
            Check(room==h.Match&&knocked==2,"setup: the leader is not in the room, or the member did not try");Check(Joins(b)==2,"it knocked again within four seconds: "+Joins(b));Step(30);
            Check(a.Match==room&&b.Match==room&&a.Roster.ContainsKey(b.Self)&&a.Error==""&&b.Error=="","the member did not come: "+b.Match+" "+b.Error);
        });
        Mended("holes","the practice yard: Steam has a player out of the yard without a word: a few seconds later it is in there again, and nobody else moved (gap Q)",on=>
        {
            Players(2);SteamSession a=clients[0],c=clients[1];foreach(var p in clients.ToArray())Press(p,20);Go(a);YStep(8);Go(c);YStep(8);ulong yard=a.Yard;
            Check(yard!=0&&c.Yard==yard&&InRoom(yard,c)&&a.YardMembers().Count==2,"setup: not both in a yard");int before=Joins(c);
            var there=FakeSteam.Lobbies[yard].Members;there.Remove(c.Self);YStep(6);there.Add(c.Self);YStep(8);Check(c.Yard==yard&&Joins(c)==before,"two seconds off the list, and it went out: "+Joins(c));
            there.Remove(c.Self);YStep(40);
            if(!on){Check(c.Yard==yard&&!InRoom(yard,c)&&Joins(c)==before,"the fault is not there any more: "+c.Yard);return;}
            Check(c.Yard==yard&&InRoom(yard,c)&&Joins(c)==before+1,"it is not in there again: "+c.Yard+", joins "+(Joins(c)-before));
            Check(a.Yard==yard&&a.YardMembers().Count==2&&c.Match==a.Match&&c.Match!=0&&c.Searching,"the others, or its matching: "+State(clients));
            As(c,()=>c.LeaveYard(false));YStep(40);Check(c.Yard==0&&!InRoom(yard,c),"it came back after leaving by itself: "+c.Yard);
        });
        Mended("holes","the practice yard: the yard itself is gone from Steam: a player alone and a party have another within half a minute, the party all in one (gap Q)",on=>
        {
            Players(3);JoinParty(2,1);SteamSession a=clients[0],b=clients[1],m=clients[2];Go(a);YStep(8);Go(b);YStep(20);ulong yard=a.Yard;
            Check(yard!=0&&b.Yard==yard&&m.Yard==yard,"setup: not all three in a yard: "+State(clients));
            FakeSteam.Lobbies.Remove(yard);YStep(100);
            Check(on?clients.All(x=>x.Yard!=0&&x.Yard!=yard&&InRoom(x.Yard,x))&&b.Yard==m.Yard:clients.All(x=>x.Yard==yard),(on?"not all of them have one: ":"the fault is not there any more: ")+State(clients));
        });
        Mended("rest","the practice yard: turned away as too many, a player takes a yard of its own instead of knocking on (gap V)",on=>
        {
            Players(3);SteamSession a=clients[0],c=clients[1],x=clients[2];foreach(var p in clients.ToArray())Press(p,20);Go(a);YStep(8);Go(c);YStep(8);ulong yard=a.Yard;
            Check(x.Match==a.Match&&yard!=0&&c.Yard==yard,"setup: a room of three, two of them in a yard");int before=Joins(x);
            Strangers(yard,701,6,3,false,"0");foreach(var l in FakeSteam.Lobbies.Values)if(l.Id>700&&l.Id<710){l.Type=ELobbyType.k_ELobbyTypeInvisible;l.Data["free"]="5";}
            FakeSteam.Limited.Add(x.Self);Go(x);float t=Moment;while(Moment-t<45)YStep(1);
            if(!on){Check(Joins(x)-before>=6,"the fault is not there any more: "+(Joins(x)-before));return;}
            Check(x.Yard!=0&&x.Yard!=yard&&Joins(x)-before<=3,"no yard of its own, or it knocked on: "+(Joins(x)-before));
            Check(x.Match==a.Match&&x.Searching,"the matching suffered: "+x.Error);
            foreach(var l in FakeSteam.Lobbies.Values.Where(l=>l.Id>700&&l.Id<710).ToList())FakeSteam.Lobbies.Remove(l.Id);
            FakeSteam.Limited.Clear();while(Moment-t<140)YStep(1);Check(x.Yard==yard,"after the rest it did not move to the others' yard");
        });
        Mended("rest","the practice yard: three yards in a row that turn it away, and a player takes one of its own (gap V)",on=>
        {
            Players(3);SteamSession a=clients[0],c=clients[1],x=clients[2];foreach(var p in clients.ToArray())Press(p,20);Go(a);YStep(8);Go(c);YStep(8);ulong yard=a.Yard;
            Strangers(yard,701,6,3,false,"0");foreach(var l in FakeSteam.Lobbies.Values)if(l.Id>700&&l.Id<710){l.Type=ELobbyType.k_ELobbyTypeInvisible;l.Data["free"]="5";}
            int before=Joins(x),from=UnityEngine.Debug.Lines.Count;FakeSteam.Denied.Add(x.Self);Go(x);YStep(12);FakeSteam.Denied.Clear();
            Check(on?x.Yard!=0&&x.Yard!=yard&&Joins(x)-before==SteamSession.YardMissedMost:Joins(x)-before>SteamSession.YardMissedMost,(on?"no yard of its own, or it knocked on: ":"the fault is not there any more: ")+(Joins(x)-before));
            if(on)Check(UnityEngine.Debug.Lines.Skip(from).Any(l=>l.Contains("연습장 방을 만듦(찾은 방에 잇달아 못 들어감)")),"why is not written down");
        });
        Mended("rest","the practice yard: a member turned away as too many follows once the rest is over, and its leader stays where it is (gap V)",on=>
        {
            Players(2);JoinParty(1,0);SteamSession a=clients[0],b=clients[1];Press(a,20);Check(a.Match!=0&&b.Match==a.Match,"setup: the party has a room");
            FakeSteam.Limited.Add(b.Self);Go(a);var yards=new HashSet<ulong>();float t=Moment;while(Moment-t<50){YStep(1);if(a.Yard!=0)yards.Add(a.Yard);}
            Check(b.Yard==0,"setup: the member came in");
            if(!on){Check(yards.Count>1,"the fault is not there any more");return;}
            Check(yards.Count==1,"the leader went from yard to yard: "+yards.Count);
            FakeSteam.Limited.Clear();while(Moment-t<130)YStep(1);Check(b.Yard==a.Yard&&a.Yard==yards.First(),"the member did not follow: "+State(clients));
        });
        Fixed("the practice yard: a player still resting from its own matching joins a friend's party and is called to a yard: it comes once the rest is over",()=>
        {
            Players(3);SteamSession a=clients[0],b=clients[1],c=clients[2];Press(c,30);FakeSteam.Limited.Add(b.Self);float t=Moment;Press(b,10);FakeSteam.Limited.Clear();
            Check(Joins(b)==1&&b.Match!=0&&b.Match!=c.Match,"setup: no rest: joins "+Joins(b));CallOff(b);Step(4);JoinParty(1,0);Press(a,10);
            Check(a.Match==c.Match&&b.Match==a.Match&&b.Party==a.Party,"setup: the party is not in the room together: "+a.Match+" "+b.Match+" "+b.Error);
            int before=Joins(b);Go(a);while(Moment-t<SteamSession.RestFirst-.5f)YStep(1);Check(a.Yard!=0&&b.Yard==0&&Joins(b)==before,"it knocked during the rest: "+(Joins(b)-before)+" "+State(clients));
            while(Moment-t<40)YStep(1);Check(b.Yard==a.Yard&&b.Match==a.Match,"it did not come after the rest: "+State(clients));
        });
        Mended("rest","the practice yard: a yard Steam will not make is asked for less and less often (gap V)",on=>
        {
            Players(1);var a=clients[0];Press(a,30);FakeSteam.CreateFails=1000;Go(a);float t=Moment;while(Moment-t<60)YStep(1);
            int tries=1000-FakeSteam.CreateFails;Check(on?tries>=4&&tries<=8:tries>=9,"tries in a minute: "+tries);
            FakeSteam.CreateFails=0;while(Moment-t<75)YStep(1);Check(a.Yard!=0&&a.Match!=0,"no yard a quarter of a minute after Steam makes rooms again");
        });

        // The third reviewer's (R1197): the yards of an equal number of players in an order by chance parted a few players for good.
        Fixed("the practice yard: six players within ten seconds, Steam's room data a second and a half late: all in one yard, whatever the chances",()=>
        {
            for(int deal=0;deal<12;deal++)
            {
                Players(6,5);FakeSteam.DataDelay=1.5f;var dice=new Random(deal*31+7);UnityEngine.Random.Real=(a,b)=>a+(float)dice.NextDouble()*(b-a);
                var come=new Random(deal*17+3);float t=Moment;var when=clients.Select(c=>(c,t+(float)come.NextDouble()*10)).ToList();
                while(Moment-t<60){foreach(var w in when.ToArray())if(Moment>=w.Item2){when.Remove(w);Go(w.Item1);}YStep(1);}
                Check(clients[0].Yard!=0&&clients.All(c=>c.Yard==clients[0].Yard),"deal "+deal+": they are in "+clients.Select(c=>c.Yard).Distinct().Count()+" yards");foreach(var c in clients.ToArray())As(c,c.Dispose);
            }
        });
        Fixed("the practice yard: turned away for a moment every few minutes: every rest is as short as the first, a join that worked between them",()=>
        {
            Players(3,5);SteamSession a=clients[0],c=clients[1],x=clients[2];Go(a);YStep(8);Go(c);YStep(20);ulong yard=a.Yard;Check(yard!=0&&c.Yard==yard,"setup: two in a yard");
            for(int time=0;time<SteamSession.RestsAlike+3;time++)
            {
                FakeSteam.Limited.Add(x.Self);Go(x);float t=Moment;YStep(10);FakeSteam.Limited.Clear();while(Moment-t<200&&x.Yard!=yard)YStep(1);
                Check(x.Yard==yard&&Moment-t<45,"time "+(time+1)+": with the others after "+(Moment-t).ToString("0")+" s");Out(x);YStep(100);
            }
        });
        Fixed("the practice yard: turned away by two yards, it goes back to the lobby; the next visit begins its count anew",()=>
        {
            // (Two yards on its list the first time - with a third there it would ask for that one in the same moment - and six others then.)
            Players(3);SteamSession a=clients[0],c=clients[1],x=clients[2];Go(a);YStep(8);Go(c);YStep(8);ulong yard=a.Yard;
            Strangers(yard,701,8,3,false,"0");Action<ulong,ulong> list=(p,q)=>{foreach(var l in FakeSteam.Lobbies.Values)if(l.Id==yard||l.Id>700&&l.Id<710){l.Type=l.Id>=p&&l.Id<=q?ELobbyType.k_ELobbyTypeInvisible:ELobbyType.k_ELobbyTypePrivate;l.Data["free"]="5";}};
            list(701,702);int before=Joins(x);FakeSteam.Denied.Add(x.Self);Go(x);for(int i=0;i<40&&Joins(x)-before<2;i++)YStep(1);YStep(1);Out(x);YStep(10);Check(x.Yard==0&&Joins(x)-before==2,"setup: it had a yard after two, or asked for a third");
            list(703,708);before=Joins(x);Go(x);YStep(14);Check(Joins(x)-before==SteamSession.YardMissedMost,"it knocked at "+(Joins(x)-before)+" yards before one of its own");
        });

        // ---- Full rooms on the list (gap AA) ----
        // The third reviewer's (R1197): few rooms, and in the best of them a PC that died still stands in Steam's room.
        Fixed("nine seated and a PC that died still standing there, another room of two: the tenth goes to the nine at once, the match begins",()=>
        {
            Players(16,5);var c=clients.ToArray();for(int i=0;i<5;i++)Press(c[i],20);
            var host=clients.First(p=>p.IsHost);var ghost=c[4]==host?c[3]:c[4];ulong room=host.Match;Check(host.Roster.Count==5,"setup: five");
            PowerOff(ghost);As(host,()=>host.ReportPeerSilence(ghost.Self,3.1f));Step(6);Check(host.Roster.Count==4&&InRoom(room,ghost),"setup: the seat of the one that died: "+host.Roster.Count);
            for(int n=5;host.Roster.Count<9&&n<14;n++){Press(c[n],20);As(host,()=>host.ReportPeerSilence(ghost.Self,10f));}
            Check(host.Roster.Count==9&&FakeSteam.Lobbies[room].Members.Count==10,"setup: seated "+host.Roster.Count+", standing "+FakeSteam.Lobbies[room].Members.Count);
            FakeSteam.Lobbies[room].Type=ELobbyType.k_ELobbyTypePrivate;Press(c[14],30);Press(c[15],30);FakeSteam.Lobbies[room].Type=ELobbyType.k_ELobbyTypePublic;Check(c[14].Match!=room&&c[15].Match==c[14].Match,"setup: no other room of two");
            var x=c[10].Match==0?c[10]:c[11];Check(x.Match==0,"setup: nobody left");float t=Moment;Press(x,6);Check(x.Match==room&&host.Started&&host.Roster.ContainsKey(x.Self),"it went to "+(x.Match==room?"the nine":"another room")+", started: "+host.Started);
        });
        foreach(int full in new[]{8,3}){int rooms=full;Mended("full","a list of "+rooms+" full rooms and one with a place: straight to that one (gap AA)",on=>
        {
            Players(2,5);SteamSession a=clients[0],x=clients[1];Press(a,30);Strangers(a.Match,501,rooms,10,true,"1");
            As(x,()=>x.FindMatch());Step(6);int knocked=Joins(x);Step(60);
            Check(on?knocked==1&&x.Match==a.Match:knocked>1,"knocked "+knocked+" times, in "+x.Match);
        });}
        Fixed("a PC that died and still stands in Steam's room: the host says how many of those there are, and no more once Steam has let it go; of a room nobody died in nothing is said",()=>
        {
            Players(4,5);var c=clients.ToArray();foreach(var p in c)Press(p,20);var host=clients.First(p=>p.IsHost);ulong room=host.Match;string said;
            Check(host.Roster.Count==4&&!FakeSteam.Lobbies[room].Data.ContainsKey("gone"),"setup: not four in a room, or it speaks of dead PCs: "+host.Roster.Count);
            var dead=c.First(p=>p!=host);PowerOff(dead);As(host,()=>host.ReportPeerSilence(dead.Self,3.1f));Step(6);
            Check(InRoom(room,dead)&&FakeSteam.Lobbies[room].Data.TryGetValue("gone",out said)&&said=="1","it stands there and its host does not say so");
            FakeSteam.Crash(dead.Self);Step(6);Check(FakeSteam.Lobbies[room].Data.TryGetValue("gone",out said)&&said=="0","Steam has let it go, and the host still speaks of it");
        });
        Mended("full","rooms with one place, by the count, and a party of two: past them all (gap AA)",on=>
        {
            Players(3,5);JoinParty(2,1);SteamSession a=clients[0],x=clients[1];Press(a,30);Strangers(a.Match,501,8,9,true,"2");
            As(x,()=>x.FindMatch());for(int i=0;i<60&&x.Match==0;i++)Step(1);int knocked=Joins(x);Step(30);
            Check(on?knocked==1&&x.Match==a.Match&&clients[2].Match==a.Match:knocked>1,"knocked "+knocked+" times, in "+x.Match);
        });
        Fixed("a fuller room that Steam counts as full is moved to by the search after: the counts are left out of every other one there too",()=>
        {
            Players(4,5);SteamSession a=clients[0],x=clients[3];for(int i=0;i<3;i++)Press(clients[i],20);ulong fuller=a.Match;Check(a.Roster.Count==3,"setup: three in a room");
            var l=FakeSteam.Lobbies[fuller];l.Type=ELobbyType.k_ELobbyTypePrivate;Press(x,30);ulong own=x.Match;Check(own!=0&&own!=fuller,"setup: no room of its own");
            Strangers(fuller,501,1,1,false,"0");FakeSteam.Stands=r=>r.Id==fuller?10:r.Members.Count;l.Type=ELobbyType.k_ELobbyTypePublic;
            float t=Moment;while(x.Match!=fuller&&Moment-t<40)Step(1);Check(x.Match==fuller,"it stayed in a room of its own beside one of three");
        });
        Fixed("a party that called off before all of it was in finds the seats its room still keeps, though Steam counts that room as full",()=>
        {
            Players(3,5);JoinParty(2,1);SteamSession h=clients[0],a=clients[1],b=clients[2];Press(h,20);ulong room=h.Match;As(a,()=>a.FindMatch());
            for(int i=0;i<60&&!a.Roster.ContainsKey(a.Self);i++){Step(1);if(a.Match==room&&b.Match==0&&!Paused.Contains(b))Pause(b);}
            Check(a.Match==room&&a.Roster.ContainsKey(a.Self)&&Paused.Contains(b),"setup: the leader has no seats, or its member is in: "+a.Match);
            CallOff(a);Step(3);Strangers(room,501,1,1,false,"0");FakeSteam.Stands=l=>l.Id==room?10:l.Members.Count;Check(h.Roster.Count==1||h.Roster.ContainsKey(b.Self),"setup");
            int knocked=Joins(a);As(a,()=>a.FindMatch());for(int i=0;i<4;i++)Step(1);Check(InRoom(room,a)&&Joins(a)==knocked+1,"it passed over the room that keeps its seats");
            Resume();Step(40);Check(a.Match==room&&b.Match==room&&a.Roster.ContainsKey(b.Self)&&a.Roster.Count==3,"not all in it: "+a.Match+" "+b.Match);
        });
        Fixed("Steam says the same number of people of every room, or none: the counts leave no room out",()=>
        {
            foreach(int said in new[]{0,10,12,1})
            {
                Players(2,5);SteamSession a=clients[0],x=clients[1];Press(a,30);FakeSteam.Stands=l=>said;int lists=0;
                FakeSteam.Listing=(user,filters)=>{string kind;if(user==x.Self&&x.Match==0&&filters.TryGetValue("kind",out kind)&&kind=="match")lists++;};Press(x,20);
                Check(x.Match==a.Match&&x.Match!=0&&lists==1,"it says "+said+" of every room: not in the other's room by its first search: "+x.Match+", searches "+lists);
                foreach(var c in clients.ToArray())As(c,c.Dispose);
            }
        });
        Fixed("a room with a place that Steam counts as full is found by the search after: the counts are left out of every other one",()=>
        {
            Players(2,5);SteamSession a=clients[0],x=clients[1];Press(a,30);Strangers(a.Match,501,1,1,false,"0");
            FakeSteam.Stands=l=>l.Id==a.Match?10:l.Members.Count;Press(x,40);
            Check(x.Match==a.Match&&x.Match!=0,"not in the room with a place: "+x.Match);
        });
        Fixed("a player whose game was started again finds the room that still has its seat, full or not",()=>
        {
            Players(2,5);SteamSession a=clients[0],x=clients[1];Press(a,20);Press(x,30);ulong room=a.Match;Check(x.Match==room&&a.Roster.Count==2,"setup: two in a room");
            Strangers(room,501,1,1,false,"0");PowerOff(x);FakeSteam.Crash(x.Self);FakeSteam.Stands=l=>l.Id==room?10:l.Members.Count;Pause(a);
            FakeSteam.User=2;var again=new SteamSession("r",false);again.Initialize();clients.Add(again);Step(8);int lists=0;
            FakeSteam.Listing=(user,filters)=>{string kind;if(user==2&&filters.TryGetValue("kind",out kind)&&kind=="match")lists++;};
            As(again,()=>again.FindMatch());for(int i=0;i<20&&!InRoom(room,again);i++)Step(1);
            Check(InRoom(room,again)&&lists==1,"it passed its own room over: searches "+lists);
            Resume();Step(20);Check(again.Match==room&&a.Roster.Count==2,"it is not back in its seat: "+again.Error);
        });

        // ---- More rooms than Steam lists ----
        Fixed("random matching's rooms carry a number from 0 to 3, a room a player makes carries none",()=>
        {
            foreach(bool parts in new[]{true,false})
            {
                MatchFixes.Parts=parts;var seen=new HashSet<string>();
                for(int n=0;n<4;n++)
                {
                    int deal=n;Players(2);UnityEngine.Random.Whole=(a,b)=>a+deal%(b-a);As(clients[0],()=>clients[0].FindMatch());As(clients[1],()=>clients[1].FindMatch(true));Step(30);
                    string open=DataOf(clients[0].Match,"part"),made=DataOf(clients[1].Match,"part");
                    Check(clients[0].Match!=0&&clients[1].Match!=0&&made==null,"a made room has a number: "+made);Check((open!=null)==parts,"the number of a public room: "+open);
                    if(open!=null)seen.Add(open);foreach(var c in clients.ToArray())As(c,c.Dispose);
                }
                Check(!parts||seen.SetEquals(new[]{"0","1","2","3"}),"the numbers: "+string.Join(" ",seen));
            }
        });
        Fixed("only a search after an answer with thirty rooms or more asks for one part; a few in that part, or a new press, and it asks for all again",()=>
        {
            Players(2);SteamSession a=clients[0],x=clients[1];Press(a,30);ulong room=a.Match;Strangers(room,501,28,10,false,"0");
            var asked=new List<string>();FakeSteam.Listing=(user,filters)=>{string kind,part;if(user==x.Self&&filters.TryGetValue("kind",out kind)&&kind=="match")asked.Add(filters.TryGetValue("part",out part)?part:"all");};
            // Its own room is taken off the list, so that it looks on: twenty-eight, then thirty.
            FakeSteam.Lobbies[room].Type=ELobbyType.k_ELobbyTypePrivate;FakeSteam.CreateFails=1000;Pause(a);
            As(x,()=>x.FindMatch());Comes(asked,4);Check(asked.All(p=>p=="all"),"twenty-eight rooms are not a full list: "+string.Join(" ",asked));CallOff(x);Step(4);
            Strangers(room,601,2,10,false,"0");foreach(var l in FakeSteam.Lobbies.Values)if(l.Id>500&&l.Id<700)l.Data["part"]=(l.Id%4).ToString();
            asked.Clear();int deal=0;UnityEngine.Random.Whole=(from,to)=>from+deal++%(to-from);
            As(x,()=>x.FindMatch());Comes(asked,5);
            // Thirty in all: a part has seven or eight, fewer than would make the next search ask for a part too.
            Check(asked[0]=="all"&&asked[1]!="all"&&asked[2]=="all"&&asked[3]!="all"&&asked[4]=="all","asked for: "+string.Join(" ",asked));
            // Forty in all, every one in the two parts asked for: twenty in a part are many, so the search goes on by parts, each time another.
            Strangers(room,701,10,10,false,"0");foreach(var l in FakeSteam.Lobbies.Values)if(l.Id>500)l.Data["part"]=(l.Id%2).ToString();
            CallOff(x);Step(4);asked.Clear();deal=0;UnityEngine.Random.Whole=(from,to)=>from+deal++%2;
            As(x,()=>x.FindMatch());Comes(asked,5);Check(asked[0]=="all"&&asked.Skip(1).SequenceEqual(new[]{"0","1","0","1"}),"asked for: "+string.Join(" ",asked));
            CallOff(x);Step(4);asked.Clear();As(x,()=>x.FindMatch());Comes(asked,1);Check(asked[0]=="all","a new press did not begin with all rooms");
            FakeSteam.CreateFails=0;
        });

        // ---- What a released build does not have: 폰 러쉬 추가판 ----
        Test("R1197: where 폰 러쉬 추가판 is not offered its key is unknown: no versions on the card, no picking it, a party that still has it plays 폰 러쉬, and its rooms are another build's",()=>
        {
            const string fun="pawnrush_plus";
            try
            {
                Setup(3);SteamSession maker=clients[0],guest=clients[1],old=clients[2];bool ok=false;
                As(maker,()=>ok=maker.SetMode(fun));Check(ok,"setup: a test build picks it");As(old,()=>old.SetMode(fun));Step();
                As(maker,()=>maker.FindMatch(true));Step(20);Check(maker.Match!=0&&RoomData(maker,"mode")==fun,"setup: a room that plays it");
                GameModes.PlusOffered=false;
                Check(GameModes.Versions("kingrush")==null&&GameModes.Versions(fun)==null&&GameModes.Find(fun)==null&&GameModes.Resolve(fun)==GameModes.KingRush&&GameModes.Find("kingrush")==GameModes.KingRush&&GameModes.Find("swordfight")==GameModes.SwordFight,"the keys");
                Check(GameModes.PawnRush(fun)&&GameModes.CardKey(fun)=="kingrush","a record of its match is no 폰 러쉬's any more");
                As(guest,()=>ok=guest.SetMode(fun));Check(!ok&&guest.PartyMode==GameModes.KingRush,"it can still be picked");
                Check(old.PartyMode==GameModes.KingRush,"a pick kept from a test build: "+old.PartyMode.Key);
                As(old,()=>old.FindMatch());Step(30);Check(old.Match!=0&&RoomData(old,"mode")=="kingrush"&&RoomData(old,"plus")=="0","it matches in the queue of a mode that is not there: "+RoomData(old,"mode"));
                As(guest,()=>guest.JoinPrivateMatch(maker.Match));Step(20);
                Check(guest.Match==0&&guest.Error.StartsWith("게임 버전이 다릅니다")&&!InRoom(maker.Match,guest),"it went into a room that plays by other rules: "+guest.Error);
                As(old,old.Cancel);Step(20);As(guest,()=>guest.FindMatch(true));Step(20);As(old,()=>old.JoinPrivateMatch(guest.Match));Step(20);
                Check(old.Match==guest.Match&&guest.Match!=0&&guest.Roster.Count==2,"폰 러쉬's own rooms: "+old.Error);
            }
            finally{GameModes.PlusOffered=true;}
        });

        Test("R1197: a match of 폰 러쉬 추가판 to go back to, in a build that does not know it: none, and the matching is free",()=>
        {
            try
            {
                Setup(3);foreach(var x in clients.ToArray()){var y=x;As(y,()=>y.SetMode("pawnrush_plus"));}
                SteamSession a=clients[0],c=clients[2];As(a,()=>a.FindMatch(true));Step(20);ulong room=a.Match;for(int i=1;i<3;i++){var y=clients[i];As(y,()=>y.JoinPrivateMatch(room));Step(20);}
                As(a,a.StartGame);Step(10);Check(clients.All(x=>x.Started)&&RoomData(a,"mode")=="pawnrush_plus","setup: not started");PowerOff(c);FakeSteam.Crash(c.Self);Step(5);
                foreach(bool known in new[]{false,true})
                {
                    string kept=room.ToString();FakeSteam.User=3;GameModes.PlusOffered=known;var again=new SteamSession();again.LoadRejoin=()=>kept;again.SaveRejoin=v=>kept=v;again.Initialize();clients.Add(again);Step(20);
                    bool can=false;As(again,()=>can=again.CanRejoin);Check(can==known,known?"a build that knows it cannot go back":"a match it cannot play is offered");
                    if(!known){As(again,()=>again.FindMatch());Step(4);Check(again.Searching&&again.Error=="","the matching is refused: "+again.Error);}
                    PowerOff(again);FakeSteam.Crash(again.Self);
                }
            }
            finally{GameModes.PlusOffered=true;}
        });

        // ---- What is written down ----
        Fixed("the lines about Steam's answers: every kind of call, how long it took - and no name and no number of a player or a room",()=>
        {
            int from=UnityEngine.Debug.Lines.Count;
            Players(6,3);JoinParty(1,0);foreach(var c in clients)c.LocalName="철벽 룩"+c.Self;Step();FakeSteam.CreateFails=1;Press(clients[2],40);Press(clients[0],20);Press(clients[3],20);Press(clients[4],20);
            var last=clients[5];FakeSteam.Limited.Add(last.Self);Press(last,20);FakeSteam.Limited.Clear();CallOff(last);Until(Moment+80);Press(last,40);
            Check(clients.All(c=>c.Started),"setup: no match: "+string.Join(" ",clients.Select(c=>c.Error)));
            var said=UnityEngine.Debug.Lines.Skip(from).Where(l=>l.StartsWith("[ChessFight] Steam의 답: ")||l.StartsWith("[ChessFight] 매칭 끝, ")).ToList();
            foreach(var part in new[]{"파티 방 만들기 됨 | ","파티 방 입장 됨 | ","매칭 방 검색 방 0개(자리 있음 0, 꽉 참 0, 사람 수 모름 0)","매칭 방 만들기 안 됨(k_EResultFail) | ","매칭 방 만들기 됨 | ",
                                      "매칭 방 검색 방 1개(자리 있음 1, 꽉 참 0, 사람 수 모름 0) | ","매칭 방 입장 됨 | ","매칭 방 입장 안 됨(15, k_EChatRoomEnterResponseRatelimitExceeded), 지난 10초에 입장 1번, 1분에 입장 1번과 방 만들기 ",
                                      "매칭 끝, 경기 없이: 누른 지 ","매칭 끝, 경기 시작: 누른 지 ",", 방 6명, 파티 2명 | "})
                Check(said.Any(l=>l.Contains(part)),"no line with ["+part+"]:\n"+string.Join("\n",said));
            foreach(var line in said)
            {
                string body=System.Text.RegularExpressions.Regex.Replace(line," \\| t [0-9.]+$","");
                Check(body!=line&&!body.Contains("룩")&&!body.Contains("Player")&&!System.Text.RegularExpressions.Regex.IsMatch(body,"[0-9]{4,}"),"a line that names somebody: "+line);
            }
        });
        Fixed("the log tells a member's way, a room joined by its number, this PC's own room and its bots from the rest",()=>
        {
            int from=UnityEngine.Debug.Lines.Count;Func<string,bool> said=part=>UnityEngine.Debug.Lines.Skip(from).Any(l=>l.Contains(part));
            Players(4,3);JoinParty(1,0);As(clients[2],()=>clients[2].FindMatch(true));Step(10);Press(clients[0],60);
            Check(clients[1].Match==clients[0].Match&&clients[1].Match!=0,"setup: the member is not with its leader");
            Check(said("Steam의 답: 파티장이 간 방 입장 됨 | ")&&said("Steam의 답: 만든 방 만들기 됨 | ")&&!said("Steam의 답: 매칭 방 입장 됨")&&!said("Steam의 답: 만든 방 입장"),"a member's join, or a made room");
            Check(said("Steam의 답: 옮길 방 검색 방 1개(자리 있음 0, 꽉 참 0, 사람 수 모름 0, 내 방 1) | "),"this PC's own room among the ones found");
            As(clients[3],()=>clients[3].JoinPrivateMatch(clients[2].Match));Step(10);Check(clients[3].Match==clients[2].Match&&said("Steam의 답: 번호로 들어간 방 입장 됨 | "),"a room joined by its number");
            foreach(var c in clients.ToArray())As(c,c.Dispose);
            Setup(1,i=>new SteamSession("r",true));var b=clients[0];b.LocalFitness=500;As(b,()=>b.SetSize(5));Press(b,30);As(b,b.FillRoomWithBots);Step(30);
            Check(b.Started&&said("매칭 끝, 경기 시작: 누른 지 ")&&said(", 방 1명과 봇 9, 파티 1명 | "),"the bots");
        });
        Fixed("a PC that stood still while Steam's answer lay there says so; the next answer is quick again",()=>
        {
            Players(2);SteamSession a=clients[0],x=clients[1];Press(a,20);int from=UnityEngine.Debug.Lines.Count;As(x,()=>x.FindMatch());UnityEngine.Time.realtimeSinceStartup+=6f;Step(12);
            var said=UnityEngine.Debug.Lines.Skip(from).Where(l=>l.Contains("Steam의 답: ")).ToList();
            Check(said.Count>=2&&System.Text.RegularExpressions.Regex.IsMatch(said[0],"매칭 방 검색 .* \\| 6\\.[0-9]+초\\(이 PC가 멈춰 있던 6\\.[0-9]초 포함\\) \\| t ")&&!said[1].Contains("멈춰"),string.Join("\n",said));
        });
        Fixed("a new press writes its first answer down, the same as the last one or not; answers that fail again and again are one line a minute; a yard's silence is written down too",()=>
        {
            Players(1);var a=clients[0];Func<int,string,int> lines=(from,part)=>UnityEngine.Debug.Lines.Skip(from).Count(l=>l.Contains(part));int at=UnityEngine.Debug.Lines.Count;
            Press(a,30);CallOff(a);Step(4);Check(lines(at,"Steam의 답: 매칭 방 검색 방 0개")==1,"setup: the first press");at=UnityEngine.Debug.Lines.Count;Press(a,5);
            Check(lines(at,"Steam의 답: 매칭 방 검색 방 0개")==1,"the second press has no line of its own");CallOff(a);Step(4);
            FakeSteam.Failing.Add(a.Self);at=UnityEngine.Debug.Lines.Count;float t=Moment;As(a,()=>a.FindMatch());Until(t+55);Check(lines(at,"검색 답을 받지 못함")==1,"lines in 55 s: "+lines(at,"검색 답을 받지 못함"));
            FakeSteam.Failing.Clear();Step(40);Check(a.Match!=0,"setup: no room");at=UnityEngine.Debug.Lines.Count;FakeSteam.Silent.Add(a.Self);Go(a);for(int i=0;i<200&&lines(at,"Steam의 답: 연습장 방 검색에 답이 없음 | 20.")==0;i++)YStep(1);
            Check(lines(at,"Steam의 답: 연습장 방 검색에 답이 없음 | 20.")==1,"a yard's silence");FakeSteam.Silent.Clear();FakeSteam.Late(a.Self);YStep(2);
            Check(lines(at,"Steam의 답: 연습장 방 검색, 기다리지 않게 된 뒤에 온 답 | ")==1,"a yard's late answer");
        });
        Fixed("a search that gives the same answer again and again is written down once a minute",()=>
        {
            Players(1);var a=clients[0];FakeSteam.CreateFails=1000;int from=UnityEngine.Debug.Lines.Count;float t=Moment;As(a,()=>a.FindMatch());Until(t+55);FakeSteam.CreateFails=0;
            int lines=UnityEngine.Debug.Lines.Skip(from).Count(l=>l.Contains("Steam의 답: 매칭 방 검색"));Check(lines==1,"lines in 55 s: "+lines);
        });
        Fixed("a match that begins without one of the party (gap AB, known and not mended) is written down",()=>
        {
            int from=UnityEngine.Debug.Lines.Count;LateMember();SteamSession a=clients[0],late=clients.First(c=>c.Self==2);
            Check(a.Started&&!late.Started,"the fault is not there any more: say so in SESSION §22, and make this scene check that the two are together");
            Check(UnityEngine.Debug.Lines.Skip(from).Any(l=>l.Contains("매칭 끝, 경기 시작")&&l.Contains(", 파티 2명 가운데 1명이 시작 명단에 없음 | ")),"no line says so");
        });

        // ---- Off: as before ----
        Test("R1197: with the fixes off (-oldMatching, and a build without the test switch until MatchFixes.Shipped is true) no part of them is on",()=>
        {
            bool was=MatchFixes.On;Setup(1);
            Fixes("none");Check(!MatchFixes.MendHoles&&!MatchFixes.PassFullRooms&&!MatchFixes.SplitRooms&&!MatchFixes.RestAfterLimit,"a part is on");
            Fixes();Check(MatchFixes.MendHoles&&MatchFixes.PassFullRooms&&MatchFixes.SplitRooms&&MatchFixes.RestAfterLimit,"a part is off");MatchFixes.On=was;
        });
    }
}
