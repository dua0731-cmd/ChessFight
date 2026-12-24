// R1168 (user 12-24: "마이크도 확인해줘"): simulated voice sessions. The real SteamSession and SteamVoice of every player over
// the made-up microphones and network of FakeVoice.cs; what each PC would play is known frame by frame (20 ms): who said
// it, when, and whether it came. No microphone is opened, no Steam is used.
using System;
using System.Collections.Generic;
using System.Linq;
using ChessFight.Network;
using Steamworks;

public static partial class SessionFlowTests
{
    sealed class Phone
    {
        public SteamSession Who;
        public SteamVoice Voice;
        public FakeMic Mic;
        // Every frame that would be played here: who said it, its number, when.
        public readonly List<(ulong who, int frame, double at)> Heard = new List<(ulong, int, double)>();
        // The speakers: one stream a person, read as the sound card reads it.
        public readonly Dictionary<ulong, VoiceStream> Streams = new Dictionary<ulong, VoiceStream>();
        public readonly Dictionary<ulong, List<int>> Sound = new Dictionary<ulong, List<int>>();   // silent samples in each block of 1024
        public readonly HashSet<ulong> Mutes = new HashSet<ulong>();
        public List<int> From(SteamSession who, double since = 0) => Heard.Where(h => h.who == who.Self && h.at >= since).Select(h => h.frame).ToList();
    }
    static List<Phone> phones;
    static double soundAt;
    static double Clock => UnityEngine.Time.realtimeSinceStartup;

    static void Phones()
    {
        phones = new List<Phone>();
        soundAt = Clock;
        foreach (var client in clients) phones.Add(Plug(client));
    }
    static Phone Plug(SteamSession client)
    {
        var phone = new Phone { Who = client, Mic = FakeVoice.Mic(client.Self) };
        As(client, () => phone.Voice = new SteamVoice(client) { Muted = phone.Mutes.Contains });
        phone.Voice.Sink = (id, pcm, bytes, gain) =>
        {
            foreach (var (who, frame) in FakeVoice.Decoded) { Check(id == who, "the sound of " + who + " came as " + id); phone.Heard.Add((id, frame, Clock)); }
            if (!phone.Streams.TryGetValue(id, out var stream)) { phone.Streams[id] = stream = new VoiceStream(48000); phone.Sound[id] = new List<int>(); }
            stream.Write(pcm, bytes, gain, Clock);
        };
        phone.Voice.Missed = (id, bytes) => { if (phone.Streams.TryGetValue(id, out var stream)) stream.Missing(bytes); };
        return phone;
    }
    static readonly float[] card = new float[1024];
    // The game's frames for `seconds` at `fps`, every PC's session and voice in each, and the sound card between them.
    static void Talk(double seconds, double fps = 60, Action each = null)
    {
        for (int i = 0, n = (int)Math.Round(seconds * fps); i < n; i++) VoiceFrame(1 / fps, each);
    }
    static void VoiceFrame(double dt, Action each = null)
    {
        // The clock is a float here (Unity's own): added up in doubles, so that it does not drift.
        frameClock = Math.Abs(frameClock - Clock) < .001 ? frameClock + dt : Clock + dt;
        UnityEngine.Time.realtimeSinceStartup = (float)frameClock;
        UnityEngine.Time.unscaledDeltaTime = (float)dt;
        each?.Invoke();
        foreach (var p in phones.ToArray()) if (clients.Contains(p.Who)) As(p.Who, () => { p.Who.Tick(); p.Voice.Tick(); });
        for (; soundAt + 1024 / 48000.0 <= frameClock; soundAt += 1024 / 48000.0)
            foreach (var p in phones) foreach (var s in p.Streams) p.Sound[s.Key].Add(1024 - s.Value.Read(card, 1024, 1, 1, 1f));
    }
    static double frameClock;
    static Phone At(SteamSession c) => phones.First(p => p.Who == c);
    static void Key(bool down, params Phone[] who) { foreach (var p in who) p.Voice.TalkHeld = down; }
    static int FrameNow => (int)Math.Ceiling(Clock / FakeMic.Frame - 1e-4);
    // Rising, none twice.
    static void InOrder(IEnumerable<Phone> who)
    {
        foreach (var p in who) foreach (var g in p.Heard.GroupBy(h => h.who))
        {
            var f = g.Select(h => h.frame).ToList();
            for (int i = 1; i < f.Count; i++) Check(f[i] > f[i - 1], p.Who.Self + " heard frame " + f[i] + " of " + g.Key + " after " + f[i - 1]);
        }
    }
    static void Done() { foreach (var p in phones) As(p.Who, p.Voice.Dispose); Check(FakeVoice.Open.Count == 0, "messages never released: " + FakeVoice.Open.Count); }
    static int Team(SteamSession c) => c.Roster[c.Self].Team;
    static string Few(IEnumerable<int> frames) => string.Join(" ", frames.Take(12)) + (frames.Count() > 12 ? " ... (" + frames.Count() + ")" : "");

    static void VoiceTests()
    {
        Test("R1168 mock voice: twelve people talk at once; the party hears the party, the team the team, the other side nothing, each piece once and in order",()=>{
            Crowd();Phones();
            foreach(bool started in new[]{false,true})
            foreach(var pick in new[]{(VoiceChannel?)null,VoiceChannel.Team})
            {
                if(started&&!clients[0].Started){As(clients[0],clients[0].StartGame);Step(5);Check(clients.All(c=>c.Started),"setup: started");}
                foreach(var p in phones){p.Voice.Picked=pick;p.Heard.Clear();}
                Talk(.5);foreach(var p in phones)p.Heard.Clear();
                int first=FrameNow+1;Key(true,phones.ToArray());Talk(3);int last=FrameNow-1;Key(false,phones.ToArray());Talk(1);
                foreach(var ear in phones)foreach(var mouth in phones)
                {
                    if(ear==mouth){Check(!ear.From(mouth.Who).Any(),"heard itself");continue;}
                    bool should=pick==null?ear.Who.Party==mouth.Who.Party:Team(ear.Who)==Team(mouth.Who);var got=ear.From(mouth.Who);
                    if(!should){Check(got.Count==0,ear.Who.Self+" heard "+mouth.Who.Self+" ("+(pick==null?"party":"team")+", another "+(pick==null?"party":"side")+")");continue;}
                    var gone=Enumerable.Range(first,last-first).Except(got).ToList();
                    Check(gone.Count==0,ear.Who.Self+" missed "+gone.Count+" frames of "+mouth.Who.Self+": "+Few(gone));
                    // The key let go: only the little Steam still records comes.
                    Check(got.Max()<=last+FakeMic.Frame*0+13,"still sent long after the key: "+(got.Max()-last)+" frames");
                }
                InOrder(phones);
            }
            Done();});

        Test("R1168 mock voice: late, swapped and lost packets - nothing twice or out of order, only what was lost is missing",()=>{
            Room(new[]{900,800,700,600});Phones();FakeVoice.Jitter=.08;FakeVoice.Loss=.05;
            var a=phones[0];var mate=phones.First(p=>p!=a&&Team(p.Who)==Team(a.Who));
            Key(true,a);Talk(20);Key(false,a);Talk(1);InOrder(phones);
            var got=mate.From(a.Who);int span=got.Max()-got.Min()+1;
            Check(got.Count>span*.5,"most of it is gone: "+got.Count+" of "+span);
            Console.WriteLine("  80 ms of jitter, 5 % lost: "+got.Count+" of "+span+" frames played");
            Done();});

        Test("R1168 mock voice: the packet number goes past 65535 in the middle of a sentence",()=>{
            Room(new[]{900,800,700,600});Phones();var a=phones[0];var mate=phones.First(p=>p!=a&&Team(p.Who)==Team(a.Who));
            typeof(SteamVoice).GetField("sequence",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).SetValue(a.Voice,(ushort)65500);
            int first=FrameNow+1;Key(true,a);Talk(3);int last=FrameNow-1;Key(false,a);Talk(1);InOrder(phones);
            var gone=Enumerable.Range(first,last-first).Except(mate.From(a.Who)).ToList();Check(gone.Count==0,"missed "+Few(gone));
            Done();});

        Test("R1168 mock voice: the talk goes on while the host leaves and another PC takes the match over",()=>{
            Crowd();As(clients[0],clients[0].StartGame);Step(5);Phones();Check(clients.All(c=>c.Started),"setup: started");
            var host=phones.First(p=>p.Who.IsHost);var stay=phones.Where(p=>p!=host).ToList();
            foreach(var p in phones)p.Voice.Picked=VoiceChannel.Team;
            Talk(.2);int first=FrameNow+1;Key(true,stay.ToArray());Talk(2);As(host.Who,host.Who.Cancel);Talk(6);int last=FrameNow-1;Key(false,stay.ToArray());Talk(1);
            Check(stay.Count(p=>p.Who.IsHost)==1,"setup: another PC hosts");InOrder(stay);
            foreach(var ear in stay)foreach(var mouth in stay)if(ear!=mouth&&Team(ear.Who)==Team(mouth.Who))
            {var gone=Enumerable.Range(first,last-first).Except(ear.From(mouth.Who)).ToList();Check(gone.Count==0,ear.Who.Self+" missed "+gone.Count+" frames of "+mouth.Who.Self+" while the host changed: "+Few(gone));}
            Done();});

        Test("R1168 mock voice: leaving the party, the match, and coming back: heard while in it, not a frame after",()=>{
            Crowd();As(clients[0],clients[0].StartGame);Step(5);Phones();
            var a=phones[3];var party=phones.Where(p=>p!=a&&p.Who.Party==a.Who.Party).ToList();
            foreach(var p in phones)p.Voice.Picked=p==a?(VoiceChannel?)null:VoiceChannel.Team;
            var mates=phones.Where(p=>p!=a&&Team(p.Who)==Team(a.Who)).ToList();
            Key(true,a);Talk(1);Check(party.All(p=>p.From(a.Who).Count>40),"setup: the party hears it");
            // Out of the party, which is out of the match too, with the key still down: nobody hears it from then on.
            double left=Clock;As(a.Who,a.Who.LeaveParty);Talk(3);
            Check(a.Who.Match==0&&!a.Mic.On&&a.Voice.Target==null,"the microphone still runs with nobody to talk to");
            foreach(var p in phones)Check(!p.From(a.Who,left+.2).Any(),p.Who.Self+" heard someone who left");
            Check(a.Who.CanRejoin,"setup: can go back");As(a.Who,a.Who.Rejoin);Talk(12);Check(a.Who.Match!=0&&a.Who.Started,"setup: back in the match: "+a.Who.Error);
            left=Clock;Talk(1);
            // Its party is another one now: its whole team hears it, its old party on the other side no more.
            foreach(var p in phones)if(p!=a){int n=p.From(a.Who,left).Count;Check(mates.Contains(p)?n>40:n==0,p.Who.Self+" (a team mate: "+mates.Contains(p)+") heard "+n+" frames of the player who came back");}
            Key(false,a);Talk(1);InOrder(phones);Done();});

        Test("R1168 mock voice: a player who changes sides is heard by the new side from then on and by the old one no more",()=>{
            Room(new[]{900,800,700,600});Phones();var a=phones[3];int from=Team(a.Who);
            Key(true,a);Talk(1);As(a.Who,()=>a.Who.TakeSeat(1-from));for(int i=0;i<300&&Team(a.Who)==from;i++)VoiceFrame(1/60.0);
            Check(Team(a.Who)==1-from,"setup: changed sides");Talk(.3);double moved=Clock;Talk(2);
            foreach(var p in phones)if(p!=a){int n=p.From(a.Who,moved).Count;Check(Team(p.Who)==1-from?n>90:n==0,p.Who.Self+" (side "+Team(p.Who)+") heard "+n+" frames of the player now on side "+(1-from));}
            Key(false,a);Talk(1);InOrder(phones);Done();});

        Test("R1168 mock voice: muting, the two switches and voice chat off: at once, and back again",()=>{
            Crowd();Phones();var a=phones[0];var b=phones[1];var c=phones[2];
            void Heard(Phone ear,Phone mouth,bool should,string when){double t=Clock;Talk(1);int n=ear.From(mouth.Who,t+.1).Count;Check(should?n>40:n==0,when+": "+ear.Who.Self+" heard "+n+" frames of "+mouth.Who.Self);}
            Key(true,a,b);Heard(c,a,true,"before");Heard(c,b,true,"before");
            c.Mutes.Add(a.Who.Self);Heard(c,a,false,"muted");Heard(c,b,true,"the other one is not muted");
            Check(!c.Voice.IsTalking(a.Who.Self,out _)&&c.Voice.IsTalking(b.Who.Self,out _),"who shows as talking");
            c.Mutes.Clear();Heard(c,a,true,"unmuted");
            c.Voice.ListenParty=false;Heard(c,a,false,"party voice off");c.Voice.ListenParty=true;Heard(c,a,true,"party voice on again");
            c.Voice.Enabled=false;Heard(c,a,false,"voice chat off");Key(true,c);Talk(1);Check(!c.Mic.On&&!a.From(c.Who).Any(),"voice chat off and the microphone runs");
            c.Voice.Enabled=true;Heard(c,a,true,"voice chat on again");Heard(a,c,true,"and is heard");
            Key(false,a,b,c);Talk(1);Check(phones.All(p=>!p.Mic.On),"a microphone still runs");InOrder(phones);Done();});

        Test("R1168 mock voice: voice activated - the quiet start of a word is heard too, and a voice about as loud as the threshold does not break up",()=>{
            Room(new[]{900,800,700,600});Phones();var a=phones[0];var mate=phones.First(p=>p!=a&&Team(p.Who)==Team(a.Who));
            a.Voice.PushToTalk=false;a.Voice.Threshold=.35f;Talk(.5);
            // "사과": 100 ms of a soft s (level .28, under the threshold), then 300 ms of voice, every 1.5 s.
            double Rms(double level)=>Math.Pow(10,(level*60-60)/20);
            int origin=FrameNow+5;a.Mic.Loud=f=>{int k=((f-origin)%75+75)%75;return f<origin?0:k<5?Rms(.28):k<20?Rms(.6):0;};
            Talk(15);var got=mate.From(a.Who);int soft=0,all=0;
            for(int f=origin;f<FrameNow-20;f++)if((f-origin)%75<5){all++;if(got.Contains(f))soft++;}
            Console.WriteLine("  the soft start of a word: "+soft+" of "+all+" frames sent");
            Check(soft==all,"the start of the words is cut: "+soft+" of "+all+" frames");
            Check(!got.Any(f=>f>=origin&&(f-origin)%75>=60&&(f-origin)%75<67),"the quiet between the words is sent");
            // About as loud as the threshold: levels of .29 to .37 by turns of 60 to 600 ms.
            var dice=new Random(4);var levels=new List<double>();while(levels.Count<1500){double v=.29+.08*dice.NextDouble();for(int n=dice.Next(3,30);n>0;n--)levels.Add(v);}
            int begin=FrameNow+5;a.Mic.Loud=f=>f>=begin&&f<begin+1500?Rms(levels[f-begin]):0;mate.Heard.Clear();
            Talk(30);got=mate.From(a.Who).Where(f=>f>=begin&&f<begin+1500).ToList();int holes=0;for(int i=1;i<got.Count;i++)if(got[i]>got[i-1]+1)holes++;
            Console.WriteLine("  30 s about as loud as the threshold: broken up "+holes+" times, "+got.Count+" of 1500 frames sent");
            Check(holes<=2,"broken up "+holes+" times");
            InOrder(phones);Done();});

        Test("R1168 mock voice: a PC that stands still for a while - the microphone works on after it, and the others are not left behind",()=>{
            Room(new[]{900,800,700,600});Phones();var a=phones[0];var mate=phones.First(p=>p!=a&&Team(p.Who)==Team(a.Who));
            a.Voice.PushToTalk=false;Talk(1);Check(mate.From(a.Who).Count>30,"setup: heard");
            // Seven seconds of loading on a's PC: more sound waits than one packet takes.
            clients.Remove(a.Who);Talk(7);clients.Insert(0,a.Who);double back=Clock;Talk(6);
            int n=mate.From(a.Who,back+1).Count;Check(n>200,"nothing comes after the loading: "+n+" frames in 5 s");
            // Two seconds on the listener's: the packets wait, and it comes back to the talk as it is now.
            clients.Remove(mate.Who);Talk(2);clients.Add(mate.Who);Talk(8);
            var stream=mate.Streams[a.Who.Self];Console.WriteLine("  8 s after a stall of 2 s: "+stream.Buffered/48+" ms behind");
            Check(stream.Buffered<48000*.2,"still "+stream.Buffered/48+" ms behind 8 s after a stall");
            InOrder(phones);Done();});

        Test("R1168 mock voice: one who talks without a stop sounds without a break at 144, 60 and 30 frames a second, whatever the length of Steam's pieces",()=>{
            int all=0;
            foreach(double piece in new[]{20.0,60,100,240})foreach(double fps in new[]{144.0,60,30})
            {
                Setup(2);JoinParty(1,0);Phones();FakeVoice.Jitter=.01;var a=phones[0];var b=phones[1];a.Mic.PieceMs=piece;
                Key(true,a);Talk(4,fps);var heard=b.Sound[a.Who.Self];int from=heard.Count;Talk(20,fps);
                int silent=heard.Skip(from).Sum()/48,breaks=heard.Skip(from).Count(x=>x>0);if(silent>0){all+=silent;Console.WriteLine("  "+piece+" ms pieces at "+fps+" fps: "+breaks+" breaks, "+silent+" ms");}
                Key(false,a);Talk(1);InOrder(phones);Done();foreach(var c in clients.ToArray())As(c,c.Dispose);
            }
            Setup(2);Phones();Check(all==0,all+" ms of silence in the middle of the talk (12 talks of 20 s)");});

        Test("R1168 mock voice: the settings page's microphone test stays on this PC, and shutting the page ends it",()=>{
            Crowd();Phones();var a=phones[0];
            a.Voice.Testing=true;Talk(1);Check(a.Mic.On&&a.Voice.MicLevel>.3f,"the meter does not move: "+a.Voice.MicLevel);
            Check(phones.All(p=>p.Heard.Count==0)&&!a.Voice.Sending,"the test was sent");
            a.Voice.Echo=true;Talk(1);Check(a.From(a.Who).Count>40&&phones.Where(p=>p!=a).All(p=>p.Heard.Count==0),"the player hears itself, nobody else does");
            a.Voice.Testing=a.Voice.Echo=false;Talk(.1);int n=a.Heard.Count;Talk(1);Check(!a.Mic.On&&a.Heard.Count==n&&a.Voice.MicLevel==0,"the page is shut and the microphone runs");
            // Alone, with nobody to talk to, it works too.
            As(a.Who,a.Who.LeaveParty);a.Voice.Testing=true;Talk(1);Check(a.Mic.On&&a.Voice.MicLevel>.3f,"alone in the lobby the meter does not move");
            // Steam allows this account no voice: said while the page is open.
            a.Mic.Restricted=true;Talk(.2);Check(a.Voice.Problem!="","a restricted account is not told");a.Mic.Restricted=false;Talk(.2);Check(a.Voice.Problem=="","the note stays");
            a.Voice.Testing=false;Talk(.2);
            // Off with the page open.
            a.Voice.Testing=true;Talk(.2);a.Voice.Enabled=false;Talk(.1);Check(!a.Mic.On,"voice chat off, the page open: the microphone runs");
            Done();});
    }
}
