// R1230: how far away an opponent random matching brings (Core/MatchReach.cs, SteamSession.Distance.cs; Docs/Network/SESSION.md
// §25). Part of SessionFlowTests, against its stand-in for Steam: not a test of Steam itself. Each scene says where its players
// live by their pings to Valve's relay cities; whoever it does not name lives in Frankfurt.
using System;
using System.Collections.Generic;
using System.Linq;
using ChessFight.Network;
using Steamworks;

public static partial class SessionFlowTests
{
    static void Reach(string name,Action play,bool on=true)
    {
        bool was=MatchReach.On;
        Test("R1230: "+name,()=>{MatchReach.On=on;UnityEngine.Debug.Lines.Clear();try{play();}finally{MatchReach.On=was;}});
    }
    // "fra 90,iad 20": this player's pings to those cities, and to no other; "" when its Steam has measured none.
    static void Lives(ulong user,string pings)=>FakeSteam.Relays[user]=pings.Split(new[]{','},StringSplitOptions.RemoveEmptyEntries).ToDictionary(p=>p.Split(' ')[0],p=>int.Parse(p.Split(' ')[1]));
    static void Lives(SteamSession c,string pings)=>Lives(c.Self,pings);
    // A release build's players for `mode`, at home from the start in `homes` (one that is null, or not there: Frankfurt).
    static void Players(GameModeInfo mode,int count,params string[] homes)
    {
        Setup(count,i=>{if(i<=homes.Length&&homes[i-1]!=null)Lives((ulong)i,homes[i-1]);return new SteamSession("r",false);});
        foreach(var c in clients.ToArray()){var x=c;As(x,()=>x.SetMode(mode.Key));}
    }
    // The same, the first of them ten seconds in its room.
    static ulong Waits(int count,GameModeInfo mode,params string[] homes)
    {
        Players(mode,count,homes);
        Press(clients[0],34);Check(clients[0].Match!=0&&clients[0].IsHost,"setup: no room to come to");return clients[0].Match;
    }
    // Seconds from now until `x` has its seat in the room; -1 when it has none after `limit`.
    static float Seated(SteamSession x,ulong room,float limit,Action<float> each=null)
    {for(float t=Moment;Moment-t<limit;){Step(1);each?.Invoke(Moment-t);if(x.Match==room&&x.Roster.ContainsKey(x.Self))return Moment-t;}return -1;}
    static float Comes(SteamSession x,ulong room,float limit,Action<float> each=null){As(x,()=>x.FindMatch());return Seated(x,room,limit,each);}
    static List<string> Notes(SteamSession c){var all=new List<string>();string text;bool some=false;As(c,()=>{some=c.TakeFarNote(out text);if(some)all.Add(text);});return all;}
    static string FarNote(SteamSession c){string text="";As(c,()=>{if(!c.TakeFarNote(out text))text="";});return text;}
    static bool Logged(string part)=>UnityEngine.Debug.Lines.Any(l=>l.Contains(part));
    static List<string> FarLines(SteamSession c,ChatChannel channel)=>c.Chat.In(channel).Where(e=>e.Text.Contains("멀리")).Select(e=>e.Text).ToList();
    const string FarWord="가까운 상대가 없어 조금 먼 상대까지 찾습니다.";

    static void MatchReachTests()
    {
        // ---- Off: as it was ----
        Reach("off, nothing of it is written, read or asked for, and the farthest are matched at once",()=>
        {
            ulong room=Waits(4,GameModes.KingRush);FakeSteam.RelayFails=true;JoinParty(3,2);
            SteamSession x=clients[1],a=clients[2],b=clients[3];foreach(var c in new[]{x,a,b})Lives(c,"syd 8,fra 290");
            float came=Comes(x,room,10);Check(came>=0&&came<4,"it came after "+came);
            Check(Comes(a,room,10)<4,"the party did not come");Step(4);Check(b.Match==room,"its member did not come");Step(400);
            As(x,()=>x.Pretend(120));As(x,x.LookFar);
            Check(FakeSteam.Lobbies.Values.All(l=>!l.Data.ContainsKey("near")&&!l.Data.ContainsKey("reach")&&!l.MemberData.Keys.Any(k=>k.Item2=="pings")),"something is written");
            Check(FakeSteam.Reaches.Count>5&&FakeSteam.Reaches.All(r=>!r.far),"a search looked farther");
            Check(clients.All(c=>!c.CanLookFar&&!c.LooksFar&&FarNote(c)==""),"something is offered or said");Check(!Logged("매칭 거리"),"something is in the log");
        },false);

        // ---- On: near ones as before, and the four stages ----
        foreach(var mode in new[]{GameModes.KingRush,GameModes.SwordFight})
        {
            var m=mode;bool sword=GameModes.Sword(m.Key);string name=sword?"Sword Fight":"Pawn Rush";
            Reach(name+": somebody near is matched at once",()=>
            {
                ulong room=Waits(2,m);Check(DataOf(room,"near")=="fra 10","the room says "+DataOf(room,"near"));
                Lives(clients[1],"fra 80,ams 85");float came=Comes(clients[1],room,10);Check(came>=0&&came<4,"it came after "+came);
                Check(FakeSteam.Reaches.All(r=>!r.far),"a search looked farther");
            });
            // (the room says it is 10 ms from Frankfurt)
            foreach(int away in sword?new[]{91,110}:new[]{91,120})
            {int ms=away;Reach(name+", "+ms+" ms away: after twenty seconds, and not before",()=>
            {
                ulong room=Waits(2,m);Lives(clients[1],"fra "+(ms-10));float came=Comes(clients[1],room,60);
                Check(came>=20&&came<31,"it came after "+came);Check(FarNote(clients[0])==""&&FarNote(clients[1])=="","somebody was told");
            });}
            foreach(int away in sword?new[]{111,120}:new[]{121,140})
            {int ms=away;Reach(name+", "+ms+" ms away: after ninety seconds, and the player is told, once",()=>
            {
                ulong room=Waits(2,m);SteamSession a=clients[0],x=clients[1];Lives(x,"fra "+(ms-10));var told=new List<string>();float toldAt=-1;
                float came=Comes(x,room,140,t=>{foreach(var n in Notes(x)){told.Add(n);if(toldAt<0)toldAt=t;}});
                Check(came>=90&&came<101,"it came after "+came);
                Check(told.Count==1&&told[0].StartsWith(FarWord)&&toldAt>=90&&toldAt<=came,"told "+told.Count+" times, first after "+toldAt+": "+string.Join(" | ",told));
                Step(100);Check(FarNote(x)=="","told again");
            });}
            foreach(int away in sword?new[]{121,190}:new[]{141,190})
            {int ms=away;Reach(name+", "+ms+" ms away: only for a player who asks for it",()=>
            {
                ulong room=Waits(2,m);SteamSession a=clients[0],x=clients[1];Lives(x,"fra "+(ms-10));bool early=false;
                Check(Comes(x,room,200,t=>{if(t<90&&x.CanLookFar)early=true;})<0,"it came by itself");
                Check(!early&&x.CanLookFar&&!x.LooksFar,"offered too early, or not at all");As(x,x.LookFar);
                Check(x.LooksFar&&!x.CanLookFar,"pressed, and it does not show");float came=Seated(x,room,30);Check(came>=0&&came<4,"it came after "+came);
            });}
            Reach(name+", 191 ms away: never, asked for or not",()=>
            {
                ulong room=Waits(2,m);SteamSession x=clients[1];Lives(x,"fra 181");
                Check(Comes(x,room,150)<0,"it came by itself");As(x,x.LookFar);Check(Seated(x,room,150)<0,"it came once it was asked for");
                Check(x.Searching&&x.Error==""&&x.Match!=0,"the matching ended: "+x.Error);
            });
        }

        Reach("a new matching begins afresh: near ones only, and nobody has asked for more",()=>
        {
            ulong room=Waits(2,GameModes.KingRush);SteamSession x=clients[1];Lives(x,"fra 150");Comes(x,room,100);As(x,x.LookFar);Check(Seated(x,room,30)>=0,"setup: it did not come");
            CallOff(x);Step(4);Check(x.Match==0&&!x.LooksFar&&!x.CanLookFar,"setup: still at it");
            Check(Comes(x,room,85)<0&&!x.LooksFar&&!x.CanLookFar,"the last matching's asking still counts");
            var told=new List<string>();Seated(x,room,15,t=>told.AddRange(Notes(x)));Check(told.Count==1,"at its own ninety seconds the player is told "+told.Count+" times");
        });
        Reach("where a player is stands while its Steam cannot say",()=>
        {
            ulong room=Waits(2,GameModes.KingRush);SteamSession x=clients[1];Lives(x,"fra 150");Check(Comes(x,room,10)<0,"setup: it came");CallOff(x);Step(4);
            Lives(x,"");Check(Comes(x,room,15)<0,"it came, as if nobody knew where it is");
        });

        // ---- What is not known holds nobody up ----
        Reach("a player whose Steam has measured nothing yet goes in at once, and looks no farther than before",()=>
        {
            ulong room=Waits(3,GameModes.KingRush,null,"","");SteamSession x=clients[1],y=clients[2];
            float came=Comes(x,room,10);Check(came>=0&&came<4,"it came after "+came);
            CallOff(clients[0]);CallOff(x);Step(10);As(y,()=>y.FindMatch());var told=new List<string>();for(int i=0;i<400;i++){Step(1);told.AddRange(Notes(y));}
            Check(told.Count==0&&FakeSteam.Reaches.All(r=>r.user!=y.Self||!r.far)&&!y.CanLookFar&&DataOf(y.Match,"near")==null,"it looked farther, or says so, without knowing how far");
            Lives(y,"fra 9");Step(50);Check(FakeSteam.Reaches.Last(r=>r.user==y.Self).far&&y.CanLookFar&&DataOf(y.Match,"near")=="fra 10","and once it has measured it does not");
        });
        Reach("a room that does not say where it is - an older build's - takes everybody in at once",()=>
        {
            foreach(string word in new[]{null,"","fra","fra ","fra -5","fra 9999999","FRA 10","fra 10 10","한국 10","fra x"," 10"})
            {
                ulong room=Waits(2,GameModes.KingRush);SteamSession a=clients[0],x=clients[1];Lives(x,"fra 240");Pause(a);
                if(word==null)FakeSteam.Lobbies[room].Data.Remove("near");else FakeSteam.Lobbies[room].Data["near"]=word;
                As(x,()=>x.FindMatch());for(int i=0;i<12&&x.Match==0;i++)Step(1);Check(x.Match==room,"'"+word+"': passed over");Resume();
                foreach(var c in clients.ToArray())As(c,c.Dispose);
            }
        });
        Reach("but not one from far away that Steam lists only to a wide search",()=>
        {
            ulong room=Waits(2,GameModes.KingRush);SteamSession a=clients[0],x=clients[1];Pause(a);FakeSteam.Lobbies[room].Data.Remove("near");FakeSteam.Beyond=l=>l.Id==room;
            As(x,()=>x.FindMatch());Step(300);var asked=FakeSteam.Reaches.Where(r=>r.user==x.Self).Select(r=>r.far).ToList();
            Check(Joins(x)==0,"it went in");Check(asked.Contains(true)&&asked.Skip(asked.IndexOf(true)).Contains(false),"it never looked farther, or never again among the near ones: "+string.Join(" ",asked));
            FakeSteam.Beyond=null;Step(70);Check(Joins(x)>0,"once Steam lists it among the near ones it is passed over still");
            CallOff(x);Step(4);int been=Joins(x);FakeSteam.Beyond=l=>l.Id==room;As(x,()=>x.FindMatch());Step(300);Check(Joins(x)==been,"it counts as near because it was in the last matching");
        });
        Reach("a room beyond Steam's near regions is found once the matching looks farther",()=>
        {
            ulong room=Waits(2,GameModes.KingRush);SteamSession x=clients[1];Lives(x,"fra 100,iad 20");FakeSteam.Beyond=l=>l.Id==room;
            float came=Comes(x,room,60);Check(came>=20&&came<31,"it came after "+came);
        });
        Reach("should Steam's pings fail, the matching goes on as it was without them, and says so once",()=>
        {
            foreach(bool late in new[]{false,true})
            {
                ulong room=Waits(3,GameModes.KingRush);SteamSession x=clients[1],y=clients[2];Lives(x,"fra 240");UnityEngine.Debug.Lines.Clear();
                if(late){Check(Comes(x,room,30)<0,"setup: it came");FakeSteam.RelayFails=true;Check(Seated(x,room,320)>=0,"it is still kept apart by what cannot be read");}
                else{FakeSteam.RelayFails=true;float came=Comes(x,room,10);Check(came>=0&&came<4,"it came after "+came);}
                Check(!x.CanLookFar&&!x.LooksFar&&x.Error=="","something is still offered: "+x.Error);
                Step(1000);Check(UnityEngine.Debug.Lines.Count(l=>l.Contains("오류가 나서")&&l.Contains("매칭 거리"))==clients.Count,"said "+UnityEngine.Debug.Lines.Count(l=>l.Contains("오류가 나서"))+" times");
                foreach(var c in clients.ToArray())As(c,c.Dispose);
            }
        });

        // ---- Which rooms, and whose distance ----
        Reach("the nearest first, though the farther room has more people in it",()=>
        {
            // After twenty seconds Steam lists both to it, and it would go into either: Frankfurt, 30 ms from it, and New York, 100.
            Players(GameModes.KingRush,5,"iad 9,fra 125","iad 9,fra 125","iad 9,fra 125","fra 9,iad 125","fra 20,iad 90");
            var x=clients[4];foreach(int i in new[]{0,1,2,3})Press(clients[i],12);ulong far=clients[0].Match,near=clients[3].Match;
            Check(clients[2].Match==far&&near!=far&&near!=0,"setup: not three in New York and one in Frankfurt");FakeSteam.Beyond=l=>l.Id==far||l.Id==near;
            float came=Comes(x,near,60);Check(came>=20&&came<31&&clients[0].Roster.Count==3,"after "+came+" it is in "+x.Match+", the near one is "+near);
        });
        Reach("its party's farthest member counts, and two friends far from each other are not made to wait for it",()=>
        {
            // Three in a room in Frankfurt. London and New York, 80 ms apart, are 31 and 105 from it; Frankfurt and New York, 104 apart, 19 and 105.
            foreach(bool london in new[]{true,false})
            {
                Players(GameModes.KingRush,5,null,null,null,london?"lhr 5,fra 21,iad 75":"fra 9,iad 95",london?"iad 10,lhr 75,fra 95":"iad 9,fra 95");SteamSession a=clients[3],b=clients[4];JoinParty(4,3);
                foreach(int i in new[]{0,1,2})Press(clients[i],12);ulong room=clients[0].Match;Check(clients[2].Match==room,"setup: three in Frankfurt");
                float came=Comes(a,room,60);Step(4);Check((london?came>=20&&came<31:came>=0&&came<4)&&b.Match==room,(london?"London":"Frankfurt")+" took New York to Frankfurt after "+came);
                foreach(var c in clients.ToArray())As(c,c.Dispose);
            }
        });
        Reach("a party that shares its room with others looks no farther than at first",()=>
        {
            Players(GameModes.KingRush,5,null,null,null,"iad 9,fra 95","iad 9,fra 95");
            foreach(int i in new[]{0,1,2})Press(clients[i],12);foreach(int i in new[]{3,4})Press(clients[i],12);
            ulong europe=clients[0].Match,america=clients[3].Match;Check(europe!=america&&clients[4].Match==america,"setup: not two rooms");Step(500);
            Check(clients.Take(3).All(c=>c.Match==europe)&&clients.Skip(3).All(c=>c.Match==america),"they went over");Check(clients.All(c=>FarNote(c)==""),"somebody was told that they would");
        });
        Reach("a room that keeps the party's own seats is never passed over",()=>
        {
            ulong room=Waits(2,GameModes.KingRush);SteamSession a=clients[0],x=clients[1];Lives(x,"fra 400");Pause(a);As(x,()=>x.FindMatch());Step(30);Check(Joins(x)==0,"setup: it went in");CallOff(x);Step(4);
            FakeSteam.Lobbies[room].Data["resv"]="{\"groups\":[{\"leader\":"+x.Self+",\"party\":"+x.Party+",\"ticket\":\"t\",\"members\":["+x.Self+"],\"team\":0,\"committed\":false}]}";
            As(x,()=>x.FindMatch());Step(8);Check(Joins(x)==1&&x.Match==room,"it is passed over for its distance");
        });
        Reach("a room somebody made, one come to by its number and the way back into a match take no notice of the distance",()=>
        {
            Players(GameModes.KingRush,2,null,"fra 400");SteamSession a=clients[0],x=clients[1];As(a,()=>a.FindMatch(true));Step(10);As(x,()=>x.JoinPrivateMatch(a.Match));Step(20);
            Check(x.Match==a.Match&&x.Roster.Count==2&&DataOf(a.Match,"near")==null,"the made room did not take it in, or says where it is");
            ulong room=Waits(2,GameModes.KingRush,null,"fra 400");x=clients[1];As(x,()=>x.JoinPrivateMatch(room));Step(20);Check(x.Match==room&&x.Roster.ContainsKey(x.Self),"by its number it did not get in");
            Players(GameModes.KingRush,10);foreach(var c in clients.ToArray()){var p=c;As(p,()=>p.SetSize(5));}foreach(var c in clients.ToArray())Press(c,8);
            for(int i=0;i<100&&!clients.All(c=>c.Started);i++)Step(1);Check(clients.All(c=>c.Started),"setup: no match");
            var gone=clients.First(c=>!c.IsHost);ulong match=gone.Match;As(gone,()=>gone.Cancel());Step(20);Check(gone.Match==0&&gone.CanRejoin,"setup: no way back");
            Lives(gone,"fra 400");As(gone,()=>gone.Pretend(400));As(gone,gone.Rejoin);Step(40);Check(gone.Match==match&&gone.Started,"it did not get back");
        });
        Reach("a room whose host's role moves says where its new host is",()=>
        {
            Players(GameModes.KingRush,2,null,"ams 14,fra 21");SteamSession a=clients[0],x=clients[1];a.LocalFitness=300;x.LocalFitness=900;
            Press(a,20);ulong room=a.Match;Check(DataOf(room,"near")=="fra 10","at first: "+DataOf(room,"near"));Press(x,60);
            Check(x.Match==room&&x.IsHost,"setup: the role did not move");Check(DataOf(room,"near")=="ams 10","then: "+DataOf(room,"near"));
        });

        // ---- Friends: never kept apart, only told ----
        Reach("friends far from each other are told so, each once, and matched all the same",()=>
        {
            Players(GameModes.KingRush,4,null,"iad 9,fra 95","fra 12","");SteamSession a=clients[0],b=clients[1],c=clients[2],d=clients[3];JoinParty(1,0);Step(4);
            Check(FarNote(a).StartsWith(a.Name(b.Self)+"님이 멀리 있습니다.")&&FarNote(a)=="","not on the screen, or twice");JoinParty(2,0);JoinParty(3,0);Step(20);
            Func<SteamSession,string> said=x=>string.Join(" ",FarLines(x,ChatChannel.Party).Select(l=>l.Contains("아주")?"very":clients.First(y=>l.StartsWith(x.Name(y.Self))).Self.ToString()).OrderBy(l=>l));
            Check(said(a)=="2"&&said(b)=="1 3"&&said(c)=="2"&&said(d)=="","told: "+string.Join(" / ",clients.Select(said)));
            Step(300);
            Check(said(a)=="2"&&said(b)=="1 3"&&FarNote(a)==""&&FarNote(b)=="","told again");
            As(c,()=>c.Pretend(250));Step(20);Check(said(a)=="2 very"&&said(b)=="1 3 very","one is somewhere else now, and they hear: "+said(a)+" / "+said(b));
            Press(a,20);Check(a.Match!=0&&clients.All(x=>x.Match==a.Match&&x.Error==""),"they are kept apart");
            // (60 ms from the nearest city: twice that from itself)
            Players(GameModes.KingRush,2,"fra 60","fra 35");JoinParty(1,0);Step(20);Check(clients.All(x=>FarLines(x,ChatChannel.Party).Count==0),"told about itself, or of one 95 ms away");
        });
        Reach("very far friends hear that, and more once Sword Fight makes it worse",()=>
        {
            Players(GameModes.KingRush,2,null,"iad 40,fra 126");SteamSession a=clients[0],b=clients[1];JoinParty(1,0);Step(20);
            Check(FarLines(a,ChatChannel.Party).Count==1&&!FarLines(a,ChatChannel.Party)[0].Contains("아주"),"Pawn Rush at 135: "+string.Join(" | ",FarLines(a,ChatChannel.Party)));
            As(a,()=>a.SetMode(GameModes.SwordFight.Key));Step(20);foreach(var x in clients)Check(FarLines(x,ChatChannel.Party).Count==2&&FarLines(x,ChatChannel.Party)[1].Contains("아주"),"Sword Fight at 135: "+string.Join(" | ",FarLines(x,ChatChannel.Party)));
            Players(GameModes.KingRush,2,null,"syd 9,fra 290");JoinParty(1,0);Step(20);foreach(var x in clients)Check(FarLines(x,ChatChannel.Party).Count==1&&FarLines(x,ChatChannel.Party)[0].Contains("아주"),"Sydney");
        });
        Reach("in a room somebody made, who is far from its host is told, and the host",()=>
        {
            foreach(bool very in new[]{false,true})
            {
                Players(GameModes.KingRush,3,null,very?"syd 9,fra 290":"iad 9,fra 95",null);SteamSession a=clients[0],b=clients[1],c=clients[2];As(a,()=>a.FindMatch(true));Step(10);
                foreach(var x in new[]{c,b}){var p=x;As(p,()=>p.JoinPrivateMatch(a.Match));Step(14);}
                Check(a.IsHost&&a.Roster.Count==3,"setup: the room");string word=very?"아주 멀리":"멀리";
                Check(a.Note.Contains(word)&&a.NoteShowing&&b.Note.Contains(word)&&b.NoteShowing&&!c.Note.Contains("멀리"),"notes: "+a.Note+" / "+b.Note+" / "+c.Note);Step(200);
                Check(FarLines(a,ChatChannel.All).Count==1&&FarLines(b,ChatChannel.All).Count==1&&FarLines(c,ChatChannel.All).Count==0,"lines: "+string.Join(" ",clients.Select(x=>FarLines(x,ChatChannel.All).Count)));
                Check(clients.All(x=>!x.NoteShowing),"the note stays");foreach(var x in clients.ToArray())As(x,x.Dispose);
            }
        });
        Reach("the leader asks for its party: its friends hear when the matching looks farther, and see when it was asked to",()=>
        {
            Players(GameModes.KingRush,2);SteamSession a=clients[0],b=clients[1];JoinParty(1,0);float t=Moment;As(a,()=>a.FindMatch());var told=new List<string>();
            while(Moment-t<88){Step(1);told.AddRange(Notes(a));told.AddRange(Notes(b));}Check(told.Count==0&&!a.CanLookFar&&!b.CanLookFar,"too early: "+string.Join(" | ",told));
            var mine=new List<string>();while(Moment-t<130){Step(1);mine.AddRange(Notes(a));told.AddRange(Notes(b));}
            Check(mine.Count==1&&told.Count==1&&mine[0].StartsWith(FarWord)&&told[0]==mine[0],"the leader heard "+mine.Count+", its friend "+told.Count);
            Check(a.CanLookFar&&!b.CanLookFar&&!a.LooksFar&&!b.LooksFar,"offered to the friend, or not to the leader");As(b,b.LookFar);Check(!b.LooksFar,"the friend could ask");
            As(a,a.LookFar);Step(12);Check(a.LooksFar&&b.LooksFar&&!a.CanLookFar&&FarNote(a)==""&&FarNote(b)=="","asked for, and it does not show");
            CallOff(a);Step(6);Check(!a.LooksFar&&!b.LooksFar,"it shows after the matching");As(a,()=>a.FindMatch());Step(20);Check(!a.LooksFar&&!b.LooksFar&&!a.CanLookFar,"the next matching begins with it");
        });

        // ---- Two PCs in one house (the lobby's F11) ----
        Reach("a PC that plays at being far away is as far from everybody as it says",()=>
        {
            foreach(bool host in new[]{false,true})
            {
                ulong room=Waits(2,GameModes.KingRush);SteamSession a=clients[0],x=clients[1];
                if(host){CallOff(a);Step(4);As(a,()=>a.Pretend(120));Press(a,30);room=a.Match;Check(DataOf(room,"near")=="zzz 120","the room says "+DataOf(room,"near"));}else As(x,()=>x.Pretend(120));
                float came=Comes(x,room,60);Check(came>=20&&came<31,"Pawn Rush, 120 ms: after "+came);foreach(var c in clients.ToArray())As(c,c.Dispose);
            }
            ulong sword=Waits(2,GameModes.SwordFight);var y=clients[1];As(y,()=>y.Pretend(120));float late=Comes(y,sword,140);Check(late>=90&&late<101,"Sword Fight, 120 ms: after "+late);
            CallOff(y);Step(4);As(y,()=>y.Pretend(250));Check(Comes(y,sword,30)<0,"250 ms: it came");CallOff(y);Step(4);As(y,()=>y.Pretend(0));late=Comes(y,sword,10);Check(late>=0&&late<4,"0 ms: after "+late);
        });
    }
}
