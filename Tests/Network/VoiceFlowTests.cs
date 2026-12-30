// R1168 (user 12-24: "마이크도 확인해줘"): simulated voice sessions. The real SteamSession and SteamVoice of every player over
// the made-up microphones and network of FakeVoice.cs; what each PC would play is known frame by frame (20 ms): who said
// it, when, and whether it came. No microphone is opened, no Steam is used.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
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
        // R1193: the readings (10 ms each) that would be spoken as somebody's piece, and the words that came for the bubbles.
        public readonly List<(ulong who, TalkReading talk, double at)> Pieces = new List<(ulong, TalkReading, double)>();
        public int PiecesLost;
        // The gain the last sound of each came with.
        public readonly Dictionary<ulong, float> Gains = new Dictionary<ulong, float>();
        public readonly List<(ulong who, ushort number, bool last, bool shout, string text)> Words = new List<(ulong, ushort, bool, bool, string)>();
        public List<TalkReading> AsPiece(SteamSession who, double since = 0) => Pieces.Where(h => h.who == who.Self && h.at >= since).Select(h => h.talk).ToList();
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
            phone.Gains[id] = gain;
        };
        phone.Voice.Missed = (id, bytes) => { if (phone.Streams.TryGetValue(id, out var stream)) stream.Missing(bytes); };
        phone.Voice.PieceSink = (id, talk, count) => { for (int i = 0; i < count; i++) phone.Pieces.Add((id, talk[i], Clock)); };
        phone.Voice.PieceMissed = (id, count) => phone.PiecesLost += count;
        phone.Voice.Said = (id, number, last, shout, text) => phone.Words.Add((id, number, last, shout, text));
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
                    // The key let go: only the end of the last syllable comes.
                    Check(got.Max()<=last+21,"still sent long after the key: "+(got.Max()-last)+" frames");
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
            Key(false,a,b,c);Talk(1);int sent=0;FakeVoice.Sent=(from,to,data)=>{if(FakeVoice.SentChannel==VoiceWire.SteamChannel)sent++;};Talk(1);Check(sent==0,"the keys are up and "+sent+" pieces went out");
            FakeVoice.Sent=null;Talk(95,10);Check(phones.All(p=>!p.Mic.On),"a microphone still runs");InOrder(phones);Done();});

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
            a.Voice.EchoPiece=false;a.Voice.Echo=true;Talk(1);Check(a.From(a.Who).Count>40&&phones.Where(p=>p!=a).All(p=>p.Heard.Count==0),"the player hears itself, nobody else does");
            a.Voice.Testing=a.Voice.Echo=false;Talk(.1);int n=a.Heard.Count;Talk(1);Check(!a.Mic.On&&a.Heard.Count==n&&a.Voice.MicLevel==0,"the page is shut and the microphone runs");
            // Alone, with nobody to talk to, it works too.
            As(a.Who,a.Who.LeaveParty);a.Voice.Testing=true;Talk(1);Check(a.Mic.On&&a.Voice.MicLevel>.3f,"alone in the lobby the meter does not move");
            // Steam allows this account no voice: said while the page is open.
            a.Mic.Restricted=true;Talk(.2);Check(a.Voice.Problem!="","a restricted account is not told");a.Mic.Restricted=false;Talk(.2);Check(a.Voice.Problem=="","the note stays");
            a.Voice.Testing=false;Talk(.2);
            // Off with the page open.
            a.Voice.Testing=true;Talk(.2);a.Voice.Enabled=false;Talk(.1);Check(!a.Mic.On,"voice chat off, the page open: the microphone runs");
            Done();});

        Test("R1193 mock voice: the whole match - my party or team has my real voice; everybody else's PC never gets it, only what it was like, each reading once and in order",()=>{
            foreach(bool bad in new[]{false,true})
            {
                Crowd();Phones();foreach(var p in phones)p.Voice.Stage=true;
                // Every reading put on its way, by who to whom; and nobody but a friend is ever sent the sound.
                var sent=new Dictionary<(ulong,ulong),List<TalkReading>>();var buffer=new TalkReading[TalkWire.MaxReadings];bool toParty=true;
                bool Friend(ulong a,ulong b){var x=clients.First(c=>c.Self==a);var y=clients.First(c=>c.Self==b);return Team(x)==Team(y)&&(!toParty||x.Party==y.Party);}
                FakeVoice.Sent=(from,to,data)=>{
                    if(FakeVoice.SentChannel!=VoiceWire.SteamChannel)return;
                    if(VoiceWire.TryDecode(data,data.Length,out var on,out _,out _,out _,out _)){Check(on!=VoiceChannel.All&&Friend(from,to),from+"'s real voice went to the PC of "+to);return;}
                    Check(TalkWire.TryDecode(data,data.Length,out _,buffer,out int n),"something else was sent");Check(!Friend(from,to),"a friend got readings");
                    Check(data.Length<=6+2*n,"readings of "+data.Length+" bytes");
                    if(!sent.TryGetValue((from,to),out var list))sent[(from,to)]=list=new List<TalkReading>();list.AddRange(buffer.Take(n));};
                foreach(bool started in new[]{false,true})
                foreach(var pick in new[]{(VoiceChannel?)null,VoiceChannel.Team})
                {
                    if(started&&!clients[0].Started){As(clients[0],clients[0].StartGame);Step(5);Check(clients.All(c=>c.Started),"setup: started");}
                    toParty=pick==null;foreach(var p in phones)p.Voice.Picked=pick;
                    FakeVoice.Jitter=FakeVoice.Loss=0;Talk(1);foreach(var p in phones){p.Heard.Clear();p.Pieces.Clear();p.PiecesLost=0;}sent.Clear();
                    if(bad){FakeVoice.Jitter=.08;FakeVoice.Loss=.05;}
                    int first=FrameNow+1;Key(true,phones.ToArray());Talk(3);int last=FrameNow-1;Key(false,phones.ToArray());Talk(1);
                    int put=0,came=0,lost=phones.Sum(p=>p.PiecesLost);
                    foreach(var ear in phones)foreach(var mouth in phones)
                    {
                        var real=ear.From(mouth.Who);var piece=ear.AsPiece(mouth.Who);
                        if(ear==mouth){Check(real.Count==0&&piece.Count==0,"heard itself");continue;}
                        string who=ear.Who.Self+" of "+mouth.Who.Self+(started?" in the match":" in the room")+(pick==null?", to the party":", to the team");
                        bool mate=Friend(mouth.Who.Self,ear.Who.Self);
                        Check((mate?piece.Count:real.Count)==0,who+": heard the "+(mate?"piece of a friend":"real voice of a stranger"));
                        if(mate){if(!bad){var gone=Enumerable.Range(first,last-first).Except(real).ToList();Check(gone.Count==0,who+": missed "+gone.Count+" frames: "+Few(gone));}continue;}
                        var all=sent[(mouth.Who.Self,ear.Who.Self)];put+=all.Count;came+=piece.Count;
                        // Every 20 ms are two readings.
                        Check(all.Count>=2*(last-first)-2&&all.Count<=2*(last-first+24),who+": "+all.Count+" readings of "+(last-first)+" frames");
                        Check(all.Count(r=>r.Voiced&&Math.Abs(r.Pitch-200)<6&&Math.Abs(r.Level-.1)<.03)>all.Count*.9,who+": the readings are not what was said");
                        if(!bad){Check(piece.SequenceEqual(all),who+": "+piece.Count+" of "+all.Count+" readings came, or in another order");continue;}
                        Check(piece.Count>all.Count*.4&&piece.Count<=all.Count,who+": "+piece.Count+" of "+all.Count+" readings came");
                    }
                    if(bad)Console.WriteLine("  80 ms of jitter, 5 % lost: "+came+" of "+put+" readings came, a place kept for "+lost+" of the others");
                    InOrder(phones);
                }
                FakeVoice.Sent=null;Done();foreach(var c in clients.ToArray())As(c,c.Dispose);
            }
            Crowd();Phones();Done();});

        Test("R1193 mock voice: the switch - off, nobody else hears me and I hear nobody else; the party still talks; on again it is back",()=>{
            Crowd();As(clients[0],clients[0].StartGame);Step(5);Phones();foreach(var p in phones)p.Voice.Stage=true;Talk(1);
            var a=phones[0];var foe=phones.First(p=>Team(p.Who)!=Team(a.Who));var friend=phones.First(p=>p!=a&&p.Who.Party==a.Who.Party&&Team(p.Who)==Team(a.Who));
            void Heard(Phone ear,Phone mouth,bool should,string when){double t=Clock;Talk(1);int n=ear.AsPiece(mouth.Who,t+.1).Count;Check(should?n>80:n==0,when+": "+ear.Who.Self+" heard "+n+" readings of "+mouth.Who.Self);}
            Key(true,a,foe);Heard(foe,a,true,"on");Heard(a,foe,true,"on");
            a.Voice.AllOn=false;Heard(foe,a,false,"the speaker's switch is off");Heard(a,foe,false,"the listener's switch is off");
            double t=Clock;Talk(1);Check(friend.From(a.Who,t+.1).Count>40,"the party lost the voice with it");
            a.Voice.AllOn=true;Heard(foe,a,true,"on again");Heard(a,foe,true,"on again");
            // Outside the match's scene (the lobby, the results): nobody but the party and the team.
            foreach(var p in phones)p.Voice.Stage=false;Heard(foe,a,false,"no pieces stand anywhere");foreach(var p in phones)p.Voice.Stage=true;Talk(1);
            // Muted: neither sound nor words.
            foe.Mutes.Add(a.Who.Self);foe.Words.Clear();Heard(foe,a,false,"muted");As(a.Who,()=>a.Voice.Say(3,true,false,"안녕"));Talk(.5);Check(foe.Words.Count==0,"a muted player's words came");
            foe.Mutes.Clear();
            // Friends as pieces too, for one who wants it so.
            t=Clock;friend.Voice.MatesAsPieces=true;Talk(1);Check(friend.AsPiece(a.Who,t+.1).Count(r=>r.Level>0)>80&&friend.From(a.Who,t+.1).Count==0,"a friend's piece is not heard");
            Key(false,a,foe);Talk(95,10);Check(phones.All(p=>!p.Mic.On),"a microphone still runs");Done();});

        Test("R1193 mock voice: the microphone stays open a while after a talk - the next one is there from its first moment, nothing of what lies between goes anywhere, and it is shut in the end",()=>{
            Crowd();As(clients[0],clients[0].StartGame);Step(5);Phones();foreach(var p in phones){p.Voice.Stage=true;p.Mic.Opens=.24;}Talk(.5);
            var a=phones[0];var friend=phones.First(p=>p!=a&&p.Who.Party==a.Who.Party&&Team(p.Who)==Team(a.Who));
            int sent=0,handed=0;FakeVoice.Sent=(from,to,data)=>{if(from==a.Who.Self&&FakeVoice.SentChannel==VoiceWire.SteamChannel)sent++;};a.Voice.Mine=(pcm,bytes,gain,talking)=>handed+=bytes;
            int Lost(){int first=FrameNow+1;Key(true,a);Talk(1);int last=FrameNow-1;Key(false,a);Talk(.5);return Enumerable.Range(first,last-first).Except(friend.From(a.Who)).Count();}
            int lost=Lost();Check(lost>=11&&lost<=13,"setup: a microphone opened anew loses its first moment: "+lost+" frames");
            Check(sent>0&&handed>0,"setup: it is sent and read");sent=handed=0;
            Talk(20);Check(a.Mic.On&&sent==0&&handed==0&&!a.Voice.Sending,"with the key up "+sent+" pieces went out, "+handed+" bytes were read");
            for(int i=0;i<3;i++){lost=Lost();Check(lost==0,"the start of a talk is missing: "+lost+" frames");Talk(3);}
            Check(a.Mic.Starts==1,"the microphone was opened "+a.Mic.Starts+" times");
            Talk(95,10);Check(!a.Mic.On,"a minute and a half after the last word the microphone still runs");
            Lost();Check(a.Mic.On,"setup: open again");a.Voice.Enabled=false;Talk(.1);Check(!a.Mic.On,"voice chat off and the microphone runs");a.Voice.Enabled=true;Talk(1);
            // Nobody left to talk to: shut at once too.
            Lost();Check(a.Mic.On,"setup: open");a.Voice.Stage=false;a.Voice.ListenParty=a.Voice.ListenTeam=false;Talk(.1);Check(!a.Mic.On,"nobody to talk to and the microphone runs");
            FakeVoice.Sent=null;Done();});

        Test("R1193 mock voice: a quiet microphone and a loud one are heard alike, by friends and as a piece; it opens the voice-activated gate too; the switch leaves both as they are",()=>{
            foreach(double loud in new[]{.004,.01,.13,.5})
            {
                Crowd();As(clients[0],clients[0].StartGame);Step(5);Phones();foreach(var p in phones)p.Voice.Stage=true;
                var a=phones[0];var foe=phones.First(p=>Team(p.Who)!=Team(a.Who));var friend=phones.First(p=>p!=a&&p.Who.Party==a.Who.Party&&Team(p.Who)==Team(a.Who));
                a.Mic.Loud=f=>f%25<18?loud:0;Key(true,a);Talk(.5);foe.Pieces.Clear();Talk(3);
                // Of its real voice, what a friend's PC multiplies it with; of the readings, how loud they are.
                double here=20*Math.Log10(loud*friend.Gains[a.Who.Self]),there=20*Math.Log10(foe.AsPiece(a.Who).Where(r=>r.Voiced).Select(r=>r.Level).OrderBy(v=>v).ElementAt(20));
                double want=Math.Max(20*Math.Log10(loud)+MicLevel.Least,Math.Min(20*Math.Log10(loud)+MicLevel.Most,MicLevel.Target));
                Console.WriteLine("  a voice of "+(20*Math.Log10(loud)).ToString("0")+" dB: a friend hears "+here.ToString("0.0")+" dB, the piece gets "+there.ToString("0.0")+" dB, "+foe.AsPiece(a.Who).Count(r=>r.Level>0)+" readings with sound");
                Check(Math.Abs(here-want)<2.5&&Math.Abs(there-want)<3.5,"a voice of "+20*Math.Log10(loud)+" dB: "+here+" and "+there+" instead of "+want);
                Check(foe.AsPiece(a.Who).Count(r=>r.Level>0)>190,"the piece breaks up: "+foe.AsPiece(a.Who).Count(r=>r.Level>0)+" readings of 3 s");
                a.Voice.AutoLevel=false;Talk(1);Check(Math.Abs(friend.Gains[a.Who.Self]-1)<1e-6,"the switch is off and the gain is "+friend.Gains[a.Who.Self]);
                a.Voice.GainPercent=200;Talk(1);Check(Math.Abs(friend.Gains[a.Who.Self]-2)<1e-6,"the player's own volume: "+friend.Gains[a.Who.Self]);
                Key(false,a);Talk(.5);InOrder(phones);
                // Another player with the same microphone, voice activated, never heard before.
                var b=phones.First(p=>p!=a&&p!=friend&&p!=foe&&Team(p.Who)!=Team(foe.Who));b.Mic.Loud=a.Mic.Loud;b.Voice.PushToTalk=false;b.Voice.Threshold=.35f;Talk(2);foe.Pieces.Clear();Talk(3);
                Check(foe.AsPiece(b.Who).Count(r=>r.Level>0)>190,"voice activated, "+20*Math.Log10(loud)+" dB: "+foe.AsPiece(b.Who).Count(r=>r.Level>0)+" readings of 3 s");
                Done();foreach(var c in clients.ToArray())As(c,c.Dispose);
            }
            Crowd();Phones();Done();});

        Test("R1193 mock voice: words for the bubbles reach everybody who hears me, in order, and nobody when the voice is off",()=>{
            Crowd();As(clients[0],clients[0].StartGame);Step(5);Phones();foreach(var p in phones)p.Voice.Stage=true;Talk(1);
            var a=phones[0];FakeVoice.Jitter=0;
            As(a.Who,()=>a.Voice.Say(1,false,false,"내 신발"));Talk(.2);As(a.Who,()=>a.Voice.Say(1,true,true,"내 신발 ♟♛ 어디 갔어"));Talk(.5);
            foreach(var p in phones)
            {
                if(p==a){Check(p.Words.Count==0,"its own words came back");continue;}
                Check(p.Words.Count==2&&p.Words.All(w=>w.who==a.Who.Self&&w.number==1)&&p.Words[0].text=="내 신발"&&!p.Words[0].last&&p.Words[1].last&&p.Words[1].shout&&p.Words[1].text=="내 신발 ♟♛ 어디 갔어",p.Who.Self+" read "+p.Words.Count+": "+string.Join(" | ",p.Words.Select(w=>w.text)));
                p.Words.Clear();
            }
            // The whole match switched off by the speaker: the words go where the voice goes.
            a.Voice.AllOn=false;Talk(.2);As(a.Who,()=>a.Voice.Say(2,true,false,"우리끼리"));Talk(.5);
            foreach(var p in phones)if(p!=a)Check(p.Words.Count==(p.Who.Party==a.Who.Party&&Team(p.Who)==Team(a.Who)?1:0),p.Who.Self+" (party "+(p.Who.Party==a.Who.Party)+", side "+Team(p.Who)+") read "+p.Words.Count);
            a.Voice.AllOn=true;foreach(var p in phones)p.Words.Clear();phones[5].Voice.Enabled=false;Talk(.2);
            As(a.Who,()=>a.Voice.Say(3,true,false,"다들 안녕"));Talk(.5);Check(phones[5].Words.Count==0&&phones[4].Words.Count==1,"voice chat off, and words came");
            // Switched off by a listener: the words of those it does not hear do not come either, a friend's still do.
            var foe=phones.First(p=>p!=phones[5]&&Team(p.Who)!=Team(a.Who));var friend=phones.First(p=>p!=a&&p!=phones[5]&&p.Who.Party==a.Who.Party&&Team(p.Who)==Team(a.Who));
            foreach(var p in phones)p.Words.Clear();foe.Voice.AllOn=friend.Voice.AllOn=false;Talk(.2);
            As(a.Who,()=>a.Voice.Say(4,true,false,"들려?"));Talk(.5);Check(foe.Words.Count==0,"an opponent's words came with the whole match switched off");Check(friend.Words.Count==1,"a friend's words went with it");
            // Ten seconds of talk without a break loses none of them; a changed game that sends them without end has a dozen read.
            foe.Voice.AllOn=true;Talk(3);foe.Words.Clear();
            for(ushort i=0;i<40;i++){As(a.Who,()=>a.Voice.Say((ushort)(10+i),false,false,"말"));Talk(.25);}Check(foe.Words.Count==40,"talk without a break: "+foe.Words.Count+" of 40");
            Talk(3);foe.Words.Clear();As(a.Who,()=>{for(ushort i=0;i<300;i++)a.Voice.Say((ushort)(100+i),false,false,"말");});Talk(1);Check(foe.Words.Count>=12&&foe.Words.Count<20,"a flood: "+foe.Words.Count+" of 300");
            Talk(3);foe.Words.Clear();As(a.Who,()=>a.Voice.Say(500,true,false,"그만"));Talk(.5);Check(foe.Words.Count==1,"nothing more came after the flood");
            Done();});

        Test("R1193 mock voice: my own voice for the words, whether it goes out or not, and the settings page's try as a piece",()=>{
            Crowd();As(clients[0],clients[0].StartGame);Step(5);Phones();foreach(var p in phones)p.Voice.Stage=true;
            var a=phones[0];int talk=0,quiet=0;a.Voice.Mine=(pcm,bytes,gain,talking)=>{if(talking)talk+=bytes;else quiet+=bytes;};
            Talk(1);Check(talk==0,"nothing is said");Key(true,a);Talk(1);Key(false,a);Talk(1);Check(talk>48000*2*.8,"my own talk is not handed on: "+talk);
            a.Voice.PushToTalk=false;a.Voice.Threshold=.9f;quiet=talk=0;Talk(1);Check(quiet>48000*2*.7&&talk==0,"what is under the threshold is not marked so: "+talk+" "+quiet);
            a.Voice.PushToTalk=true;Talk(1);a.Pieces.Clear();a.Heard.Clear();
            a.Voice.Testing=a.Voice.Echo=true;Talk(1);Check(a.AsPiece(a.Who).Count(r=>r.Level>0)>80&&a.From(a.Who).Count==0,"the try as a piece");
            a.Voice.EchoPiece=false;Talk(.2);a.Pieces.Clear();Talk(1);Check(a.AsPiece(a.Who).Count==0&&a.From(a.Who).Count>40,"the try as it is");
            a.Voice.Testing=a.Voice.Echo=false;Talk(1);Done();});

        RelayTests();
    }

    // ---------- R1183 (user 12-25: "중계로 바꿔줘"): with whom a straight connection may be tried ----------

    // One message and its answer, through the door every stream of the game uses. The one written to takes the session in as the
    // game's own callbacks do, or by writing back before Steam asked it (`atOnce`).
    static void Post(SteamSession from,SteamSession to)=>As(from,()=>{var pin=GCHandle.Alloc(new byte[8],GCHandleType.Pinned);
        try{SteamPeer.Send(from,to.Self,pin.AddrOfPinnedObject(),8,SteamSend.Unreliable,77);}finally{pin.Free();}});
    static void Meet(SteamSession a,SteamSession b,bool atOnce=false)
    {
        Post(a,b);
        if(!atOnce)As(b,()=>{var who=new SteamNetworkingIdentity();who.SetSteamID64(a.Self);SteamPeer.Accept(b,ref who);});
        Post(b,a);
    }
    static void Part(){foreach(var a in clients)foreach(var b in clients)if(a!=b)FakeVoice.Close(a.Self,b.Self);}
    // Everybody meets everybody: the lower number first, the higher first, both at once. Each PC gives its address to exactly
    // those `friends` says.
    static void Lines(string where,Func<SteamSession,SteamSession,bool> friends)
    {
        for(int round=0;round<3;round++)
        {
            Part();
            foreach(var a in clients)foreach(var b in clients)if(round==1?a.Self>b.Self:a.Self<b.Self)Meet(a,b,round==2);
            foreach(var a in clients)foreach(var b in clients)if(a!=b)
                Check(FakeVoice.Offers[(a.Self,b.Self)]==(friends(a,b)?-1:0),where+", round "+round+": "+a.Self+(friends(a,b)?" offers "+b.Self+", a friend, relays only":" shows "+b.Self+", a stranger, its address"));
        }
    }
    static void RelayTests()
    {
        Test("R1183 relays: in a random match a PC gives its address to its own party and nobody else, whoever writes first",()=>{
            Setup(6);JoinParty(1,0);JoinParty(3,2);
            foreach(int i in new[]{0,2,4,5}){var x=clients[i];As(x,()=>x.FindMatch());Step(20);}
            Check(clients.All(c=>c.Match==clients[0].Match&&c.Match!=0&&c.Roster.Count==6&&!c.PrivateRoom),"setup: one random room");
            Lines("the waiting room",(a,b)=>a.Party==b.Party);
            Check(clients.All(c=>FakeSteam.Ice(c.Self)==0),"a door left open between two messages");
            As(clients[0],clients[0].StartGame);Step(6);Check(clients.All(c=>c.Started),"setup: started");
            Lines("the match",(a,b)=>a.Party==b.Party);
            Check(clients.All(c=>FakeSteam.Ice(c.Self)==0),"a door left open in the match");
            // A message to a friend and a friend's session taken in: the door is shut behind each.
            Post(clients[0],clients[1]);Check(FakeSteam.Ice(1)==0,"left open by a message to a friend");Part();
            As(clients[0],()=>{var who=new SteamNetworkingIdentity();who.SetSteamID64(2);SteamPeer.Accept(clients[0],ref who);});
            Check(FakeVoice.Offers[(1,2)]==-1&&FakeSteam.Ice(1)==0,"left open by a friend's session taken in");
            // Out of the party in the middle of it: a session opened from then on is a stranger's.
            As(clients[1],clients[1].LeaveParty);Step(2);Check(clients[0].Match==clients[1].Match||clients[1].Match==0,"setup");
            Lines("one left the party",(a,b)=>a.Party==b.Party);});

        Test("R1183 relays: a room a player made is as it was, those who came by its number too",()=>{
            Crowd();Lines("the room",(a,b)=>true);Check(clients.All(c=>FakeSteam.Ice(c.Self)==-1),"shut between two messages");
            As(clients[0],clients[0].StartGame);Step(5);Check(clients.All(c=>c.Started),"setup: started");Lines("its match",(a,b)=>true);
            // One message after another in it: Steam is told once, not with each.
            Part();int told=FakeSteam.IceSets;for(int i=0;i<50;i++)foreach(var b in clients.Skip(1))Post(clients[0],b);
            Check(FakeSteam.IceSets-told<=1,"Steam was told "+(FakeSteam.IceSets-told)+" times for 550 messages");});

        Test("R1183 relays: so are the spectators of a room a player made",()=>{
            Room(new[]{500,400,300});var maker=clients[0];var c=clients[2];As(c,()=>c.TakeSeat(2));Step(20);
            Check(maker.IsSpectator(c.Self)&&!maker.Roster.ContainsKey(c.Self)&&maker.CanStartGame,"setup: a spectator in its seat");
            Lines("the room",(a,b)=>true);As(maker,maker.StartGame);Step(40);
            Check(clients.All(x=>x.Started&&x.IsSpectator(c.Self)),"setup: started");Lines("its match",(a,b)=>true);});

        Test("R1183 relays: out of a room of one's own and into the practice yard, everybody there is met on relays",()=>{
            Setup(4);var a=clients[0];As(a,()=>a.FindMatch(true));Step(10);As(clients[1],()=>clients[1].JoinPrivateMatch(a.Match));Step(20);
            Check(a.Roster.Count==2,"setup: a room of two");foreach(int i in new[]{1,0}){var x=clients[i];As(x,x.Cancel);Step(5);}
            foreach(var c in clients.ToArray()){Check(Go(c),"setup: "+c.Self+" into the yard");YStep(20);}
            Check(clients.All(c=>c.Yard!=0&&c.Yard==a.Yard&&c.Match==0)&&a.PrivateRoom,"setup: one yard, and the last room was one's own: "+State(clients));
            Lines("the yard",(x,y)=>false);Check(clients.All(c=>FakeSteam.Ice(c.Self)==0),"a door left open in the yard");});

        Test("R1183 relays: the practice yard's strangers are met on relays, whether they wait for a match or not; the party there is not",()=>{
            Setup(6);JoinParty(1,0);
            // Clients 2 and 3 wait in a random match's room, the others in none; everybody in one yard.
            foreach(int i in new[]{2,3}){var x=clients[i];As(x,()=>x.FindMatch());Step(20);}
            foreach(int i in new[]{0,2,3,4,5}){Check(Go(clients[i]),"setup: "+(i+1)+" into the yard");YStep(20);}
            Check(clients.All(c=>c.Yard!=0&&c.Yard==clients[0].Yard)&&clients[2].Match!=0&&clients[2].Match==clients[3].Match&&clients[0].Match==0,"setup: one yard: "+State(clients));
            Lines("the yard",(a,b)=>a.Party==b.Party);Check(clients.All(c=>FakeSteam.Ice(c.Self)==0),"a door left open in the yard");
            // Out of it again, with the party alone: as before the yard.
            foreach(var c in clients.ToArray())Out(c);YStep(10);Check(clients.All(c=>c.Yard==0),"setup: out");
            Post(clients[0],clients[1]);Check(FakeSteam.Ice(clients[0].Self)==-1,"still shut in the lobby");});

        Test("R1183 relays: one who has just joined the party is no stranger, and a stranger who joins it later is met anew as a friend",()=>{
            Setup(4);var a=clients[0];var b=clients[1];
            Meet(a,b);Check(FakeVoice.Offers[(1,2)]==0&&FakeVoice.Offers[(2,1)]==0,"nobody known is a stranger");
            // The party's lobby lists b, and a's own look at it is still the last frame's.
            As(b,()=>b.JoinParty(a.Party));for(int t=0;t<20&&b.Party!=a.Party;t++){UnityEngine.Time.realtimeSinceStartup+=.3f;As(b,b.Tick);}
            Check(b.Party==a.Party&&!a.MayGoStraight(b.Self),"setup: a has not looked yet");
            Part();Meet(b,a);Check(FakeVoice.Offers[(1,2)]==-1&&FakeVoice.Offers[(2,1)]==-1,"its first message was met as a stranger's");
            // The other way round: c met as a stranger; what is open stays as it is, the next one is a friend's.
            var c=clients[2];Meet(a,c);JoinParty(2,0);Meet(a,c);Check(FakeVoice.Offers[(1,3)]==0,"an open session changed its way");
            Part();Meet(a,c);Check(FakeVoice.Offers[(1,3)]==-1&&FakeVoice.Offers[(3,1)]==-1,"a member of the party met as a stranger");});

        Test("R1183 relays: a random match's room that calls itself private is a stranger's all the same, to a member following its leader into it and to a player coming back to it",()=>{
            // The room's owner writes that word. Turned once the leader is in, the member after it reads it so.
            Setup(3);JoinParty(2,1);var evil=clients[0];var lead=clients[1];var mate=clients[2];
            As(evil,()=>evil.FindMatch());Step(20);var room=FakeSteam.Lobbies[evil.Match];
            As(lead,()=>lead.FindMatch());for(int t=0;t<60&&lead.Match==0;t++)Step(1);
            Check(lead.Match==evil.Match&&mate.Match==0&&!lead.PrivateRoom,"setup: the leader alone in first");
            room.Data["private"]="1";for(int t=0;t<60&&mate.Match==0;t++)Step(1);Step(10);
            Check(mate.Match==evil.Match&&mate.PrivateRoom&&mate.Roster.Count==3,"setup: the member read it as private");
            Lines("a false private room",(a,b)=>a.Party==b.Party);Check(FakeSteam.Ice(mate.Self)==0,"a door left open in it");
            // And on the way back into a match one has left.
            Setup(6);foreach(var c in clients.ToArray()){var x=c;As(x,()=>x.FindMatch());Step(20);}
            As(clients[0],clients[0].StartGame);Step(6);Check(clients.All(c=>c.Started),"setup: started");
            var back=clients.Last(c=>!c.IsHost);ulong match=back.Match;As(back,back.Cancel);Step(3);Check(back.Match==0,"setup: out");
            FakeSteam.Lobbies[match].Data["private"]="1";Step(20);As(back,back.Rejoin);Step(20);
            Check(back.Match==match&&back.Started&&back.PrivateRoom,"setup: back, and it reads private: "+back.Error);
            Lines("back in a false private room",(a,b)=>false);Check(FakeSteam.Ice(back.Self)==0,"a door left open on the way back");});

        Test("R1183 relays: a room that was the party's own is a stranger's once the search brings the party back into it, whoever leads it by then",()=>{
            foreach(bool newcomer in new[]{false,true})
            {
                Setup(5);JoinParty(1,0);var lead=clients[0];var mate=clients[1];var evil=clients[2];var other=clients[3];
                // The party makes a room, a guest comes by its number, the party goes: the room is the guest's.
                As(lead,()=>lead.FindMatch(true));Step(20);ulong own=lead.Match;As(evil,()=>evil.JoinPrivateMatch(own));Step(20);
                Check(clients.Take(3).All(c=>c.Match==own&&c.PrivateRoom&&c.MayGoStraight(evil.Self==c.Self?1:evil.Self)),"setup: a room of its own");
                As(lead,lead.Cancel);Step(20);Check(lead.Match==0&&mate.Match==0&&evil.Match==own&&!lead.Busy,"setup: the party is out");
                if(newcomer)
                {
                    // One who never saw that room leads the party by now.
                    As(mate,mate.LeaveParty);Step();JoinParty(4,0);JoinParty(1,0);As(lead,lead.LeaveParty);Step();lead=clients[4];
                    Check(lead.IsLeader&&mate.Party==lead.Party&&clients[0].Party!=lead.Party,"setup: another leader");
                }
                // The guest opens it to random matching, and turns it back once the leader is in.
                var room=FakeSteam.Lobbies[own];room.Type=ELobbyType.k_ELobbyTypePublic;room.Joinable=true;room.Data["private"]="0";room.Data["open"]="1";room.Data["size"]="6";
                As(other,()=>other.FindMatch());Step(20);Check(other.Match==own,"setup: a stranger found it");
                As(lead,()=>lead.FindMatch());for(int t=0;t<4000&&lead.Match==0;t++){UnityEngine.Time.realtimeSinceStartup+=.05f;foreach(var c in clients.ToArray())As(c,c.Tick);}
                Check(lead.Match==own&&!lead.PrivateRoom&&mate.Match==0,"setup: the leader alone in first");
                room.Data["private"]="1";Step(20);Check(mate.Match==own&&mate.PrivateRoom,"setup: the member read it as private");
                // (The guest itself has never left its room, and what it shows of itself is its own business.)
                Lines(newcomer?"another leader":"the same leader",(a,b)=>a==evil?b.Match==own:a.Party==b.Party);
                Check(FakeSteam.Ice(mate.Self)==0&&FakeSteam.Ice(lead.Self)==0,"a door left open in it");
            }});

        Test("R1183 relays: a random match's room one came into by its number is a stranger's, and on the way back into its match",()=>{
            Setup(4);foreach(int i in new[]{0,1,2}){var x=clients[i];As(x,()=>x.FindMatch());Step(20);}
            var v=clients[3];ulong room=clients[0].Match;As(v,()=>v.JoinPrivateMatch(room));Step(30);
            Check(clients.All(c=>c.Match==room&&!c.PrivateRoom&&c.Roster.Count==4),"setup: one random room");Lines("by its number",(a,b)=>false);
            As(clients[0],clients[0].StartGame);Step(6);Check(clients.All(c=>c.Started),"setup: started");
            As(v,v.Cancel);Step(3);Check(v.Match==0,"setup: out");FakeSteam.Lobbies[room].Data["private"]="1";Step(20);As(v,v.Rejoin);Step(20);
            Check(v.Match==room&&v.Started&&v.PrivateRoom,"setup: back, and it reads private: "+v.Error);Lines("back in it",(a,b)=>false);});

        Test("R1183: a room the search found that turns private once somebody is in it is left at once and let be: those looking find each other",()=>{
            // Its owner stays in it (the game as it is would go to the fuller room).
            Setup(3);var evil=clients[0];As(evil,()=>evil.FindMatch());Step(20);var room=FakeSteam.Lobbies[evil.Match];PowerOff(evil);
            foreach(var c in clients.ToArray()){var x=c;As(x,()=>x.FindMatch());}
            var came=new HashSet<ulong>();int times=0;ulong[] before={};
            for(int t=0;t<100;t++)
            {
                var guests=room.Members.Where(m=>m!=evil.Self).ToArray();times+=guests.Except(before).Count();came.UnionWith(guests);before=guests;
                room.Data["private"]=guests.Length>0?"1":"0";Step(1);
                Check(clients.All(c=>c.Match!=room.Id&&!c.PrivateRoom&&c.Error==""),"played by its maker's rules");
            }
            Check(came.Count>0&&times==came.Count,"setup: "+came.Count+" came in, "+times+" times");
            Check(clients[0].Match!=0&&clients[0].Match==clients[1].Match&&clients[0].Roster.Count==2,"kept from each other by one room");});

        Test("R1183 relays: one who has just come into a room a player made, on nobody's roster yet, is met as its players are",()=>{
            Setup(4);var maker=clients[0];As(maker,()=>maker.FindMatch(true));Step(10);var second=clients[1];As(second,()=>second.JoinPrivateMatch(maker.Match));Step(20);
            var c=clients[2];As(c,()=>c.JoinPrivateMatch(maker.Match));
            for(int t=0;t<20&&c.Match==0;t++){UnityEngine.Time.realtimeSinceStartup+=.05f;foreach(var x in clients.ToArray())As(x,x.Tick);}
            Check(c.Match==maker.Match&&second.Roster.Count==2&&!maker.Roster.ContainsKey(c.Self)&&!second.Roster.ContainsKey(c.Self),"setup: seated already");
            Lines("just in",(a,b)=>a.Match!=0&&a.Match==b.Match);});

        Test("R1183 relays: back in a match of a room of one's own a PC meets the others as before; after its game was closed it keeps to relays, and plays on",()=>{
            // Steam brings what a leader writes to its party a moment later.
            Setup(4);FakeSteam.DataDelay=.4f;JoinParty(1,0);var maker=clients[0];As(maker,()=>maker.FindMatch(true));Step(20);
            foreach(int i in new[]{2,3}){var x=clients[i];As(x,()=>x.JoinPrivateMatch(maker.Match));Step(20);}
            Check(clients.All(c=>c.Match==maker.Match&&c.Match!=0&&c.PrivateRoom&&c.Roster.Count==4),"setup: one room of a player's own");
            Lines("the room",(a,b)=>true);As(maker,maker.StartGame);Step(20);Check(clients.All(c=>c.Started),"setup: started");
            var back=clients[3];ulong room=back.Match;As(back,back.Cancel);Step(5);Check(back.Match==0,"setup: out");As(back,back.Rejoin);Step(40);
            Check(back.Match==room&&back.Started,"setup: back: "+back.Error);Lines("back in it",(a,b)=>true);
            FakeSteam.Crash(back.Self);clients.Remove(back);Step(20);FakeSteam.User=back.Self;var again=new SteamSession();again.DefaultMatchSize=TeamReservations.TeamSize;
            again.LoadRejoin=()=>room.ToString();again.Initialize();clients.Add(again);Step(20);As(again,again.Rejoin);Step(40);
            Check(again.Match==room&&again.Started&&again.PrivateRoom&&clients.All(c=>c.Roster.Count==4),"setup: back after a crash: "+again.Error);
            Lines("after a crash",(a,b)=>a!=again);});

        Test("R1183 relays: Player.log says how each player is met: once in a room, again when it changes and in the next place",()=>{
            Setup(4);JoinParty(1,0);foreach(int i in new[]{0,2,3}){var x=clients[i];As(x,()=>x.FindMatch());Step(20);}
            var a=clients[0];Check(clients.All(c=>c.Match==a.Match&&c.Match!=0),"setup: one random room");Part();
            foreach(var b in clients.Skip(1))Meet(b,a);
            // (The four share one SteamPeer here, which starts over with each that uses it: from now on it is a's alone.)
            Post(clients[3],a);UnityEngine.Debug.Lines.Clear();
            Action<int> seconds=n=>{for(int i=0;i<n*4;i++){UnityEngine.Time.realtimeSinceStartup+=.25f;foreach(var b in clients.Skip(1))Post(a,b);}};
            // (R1226: as the build writes a player - name and ID, or the submission's number alone.)
            Func<int,string> met=i=>"Steam 연결: "+PlayerLog.Who((ulong)(i+1),a.Name((ulong)(i+1)),true)+" · ";
            Func<int,string> said=i=>string.Join(" / ",UnityEngine.Debug.Lines.Where(l=>l.Contains(met(i))).Select(l=>l.Substring(l.IndexOf(met(i))+met(i).Length)));
            string friend="직접 연결 · 핑 12 ms",stranger="중계 서버를 거침 · 핑 12 ms · 모르는 사람";
            seconds(5);Check(said(1)==friend&&said(2)==stranger&&said(3)==stranger,"the party's: "+said(1)+", the strangers': "+said(2)+", "+said(3));
            // Steam finds an open session another way.
            FakeVoice.Offers[(1,2)]=0;FakeVoice.Offers[(1,3)]=FakeVoice.Offers[(3,1)]=-1;seconds(3);
            Check(said(1)==friend+" / 중계 서버를 거침 · 핑 12 ms"&&said(2).StartsWith(stranger+" / 직접 연결 · 핑 12 ms · 모르는 사람인데 직접")&&said(3)==stranger,"changed: "+said(1)+", "+said(2)+", "+said(3));
            As(a,a.Cancel);Step(3);Check(a.Match==0,"setup: out");UnityEngine.Debug.Lines.Clear();seconds(3);Check(said(1)=="중계 서버를 거침 · 핑 12 ms"&&said(3)==stranger,"in the lobby after it: "+said(1)+", "+said(3));});

        Test("R1183 relays: a Steam that refuses the setting stops nobody: the messages go, and Player.log says so once",()=>{
            Setup(4);JoinParty(1,0);foreach(int i in new[]{0,2,3}){var x=clients[i];As(x,()=>x.FindMatch());Step(20);}
            var a=clients[0];Check(clients.All(c=>c.Roster.Count==4)&&a.MayGoStraight(2)&&!a.MayGoStraight(3)&&!a.MayGoStraight(4),"setup: a friend and two strangers");
            // To each in turn, so that it is set again and again.
            FakeSteam.IceRefused=true;UnityEngine.Debug.Lines.Clear();int sent=0;FakeVoice.Sent=(from,to,data)=>sent++;
            for(int i=0;i<20;i++)foreach(var b in clients.Skip(1))Post(a,b);
            Check(sent==60&&UnityEngine.Debug.Lines.Count(l=>l.Contains("Steam이 받지 않음"))==1,sent+" sent, "+UnityEngine.Debug.Lines.Count(l=>l.Contains("Steam이 받지 않음"))+" lines");});

        Test("R1183 relays: a message goes out as its stream sent it, reliable or not, and its stream hears what Steam answered",()=>{
            Setup(2);var a=clients[0];byte[] got=null;FakeVoice.Sent=(from,to,data)=>got=from==1&&to==2?data:null;
            foreach(int flags in new[]{SteamSend.Unreliable,SteamSend.Reliable,SteamSend.Held})foreach(var answer in new[]{EResult.k_EResultOK,EResult.k_EResultFail})As(a,()=>{
                FakeVoice.Answer=answer;var pin=GCHandle.Alloc(new byte[]{7,8,9,10,11,12},GCHandleType.Pinned);EResult said;
                try{said=SteamPeer.Send(a,2,pin.AddrOfPinnedObject(),5,flags,41);}finally{pin.Free();}
                Check(got!=null&&got.SequenceEqual(new byte[]{7,8,9,10,11})&&FakeVoice.SentFlags==flags&&FakeVoice.SentChannel==41&&said==answer,"flags "+FakeVoice.SentFlags+" for "+flags+", channel "+FakeVoice.SentChannel+", "+said+" for "+answer);});});

        Test("R1183 relays: the voice of a random match goes the same way: straight within the party, over relays to the rest of the team",()=>{
            Setup(6);JoinParty(1,0);foreach(int i in new[]{0,2,3,4,5}){var x=clients[i];As(x,()=>x.FindMatch());Step(20);}
            Check(clients.All(c=>c.Roster.Count==6&&!c.PrivateRoom),"setup");Phones();foreach(var p in phones)p.Voice.Picked=VoiceChannel.Team;
            Key(true,phones.ToArray());Talk(1);Key(false,phones.ToArray());Talk(.5);int lines=0;
            foreach(var a in clients)foreach(var b in clients)if(a!=b&&Team(a)==Team(b)){lines++;Check(FakeVoice.Offers[(a.Self,b.Self)]==(a.Party==b.Party?-1:0),a.Self+" to "+b.Self);
                Check(At(b).From(a).Count>20,b.Self+" does not hear "+a.Self);}
            Check(lines>=6,"setup: two teams of three");Done();});
    }
}
