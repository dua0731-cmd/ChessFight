using System;
using System.Collections.Generic;
using ChessFight.Game;
using ChessFight.Gameplay;
using ChessFight.Network;
using UnityEngine;

namespace ChessFight.RagdollLab
{
    /// <summary>What carries the online yard's packets and says who is in it (Steam: SteamPracticeYardLink; the
    /// automatic check: a carrier that hands the packets back).</summary>
    public interface IYardCarrier
    {
        ulong Self { get; }
        /// <summary>The room's number (0: none - the yard is offline).</summary>
        ulong Match { get; }
        /// <summary>The player whose PC simulates the yard (0: nobody yet).</summary>
        ulong Owner { get; }
        /// <summary>The room's players who are in the yard, this one included.</summary>
        IReadOnlyList<ulong> Members { get; }
        string Name(ulong id);
        void Send(ulong to, byte[] bytes, bool reliable);
        /// <summary>Everything that arrived since the last call. The array is the carrier's own: read it before returning.</summary>
        void Receive(Action<ulong, byte[]> deliver);
    }

    /// <summary>
    /// The practice yard online (R895, Docs/Player/PRACTICE_YARD_DESIGN_v0.2.md step 5; user 11-28: "설계대로 완전한
    /// 방식"): the players of one waiting room who chose the yard see each other, the way a match does it - one PC
    /// simulates (the carrier's Owner: the room's host if it is in the yard, else the next in the host election's
    /// order), every other PC sends its player's keys 60 times a second and draws what comes back.
    ///   The simulating PC: every other player's pawn is a real ragdoll here, played by that player's keys (the move keys
    ///   turned by that player's camera); the eagles read their rider's keys from its seat (YardSeat), so anybody rides
    ///   and takes anybody; the practice bots think here. 30 times a second it sends the players' poses (the matches'
    ///   snapshot), the bots' poses (a second snapshot) and the eagles (YardWire.State), all with one time stamp.
    ///   Every other PC: its own pawn, the others', the bots and the eagles are drawn a jitter buffer behind the newest
    ///   packet (PlaybackDelay, as in a match), all at the same moment so a rider sits on its eagle and a pawn hangs in
    ///   the talons. Its pawn's own keys are off (PracticeYardCourse turns the spawner off); R (back to the start) and
    ///   the use key travel with the rest.
    ///   Who simulates changes when that player leaves the yard or the room's host comes into it: the PC that stops
    ///   sends one last set of packets to the new one (reliably), which puts everything where they say and carries on;
    ///   failing that it carries on from what it last drew. Whoever hung in an eagle's talons at that moment falls.
    ///   Alone (no room yet, or nobody else of the room here) nothing is sent and the yard is the offline one.
    ///   R967, the emotes (Ctrl+1 ..): another PC asks the simulating one (YardWire.TypeEmote), whose pawn decides
    ///   (RagdollPawn.PlayEmote) and which tells everybody the emote that started, where and facing which way.
    ///   R1043, the skills (the match's own since then, CourseSkills.MatchKit): with every snapshot the simulating PC sends
    ///   each other PC the match's skills packet (RagdollNetProtocol.Skills - the busy pieces' states, so a skill's pose,
    ///   cooldown and skill bar show, and the skill moments that PC has not confirmed in its input, so its effects and
    ///   sounds play), exactly as SteamPawnRushLink does; the moments are played when the bodies drawn reach their time.
    ///   A piece goes by one byte: a player by its place in the room's member list, a practice bot by BotRefBase + its
    ///   number.
    ///   R1159, the pieces and the two sides to try (YardPieces) and the snow (YardSnow): what a player wants to be, its snow
    ///   key and the point it aims at travel with its keys; the simulating PC tells everybody's side and hands with its
    ///   snapshots (YardWire.People) and each ball thrown and landed as it happens (YardWire.Snow), shown when the bodies
    ///   drawn reach that moment. The big balls and the snowmen (R1159 ②, YardWire.Big) are the simulating PC's bodies, drawn by
    ///   the others where it says; whoever simulates next goes on with them.
    /// Not shared: a chess game against the computer, the keyboard's tunes and the clones are each PC's own (a chess game
    /// between two players is shared, R896 - YardChess.Duel.cs, over SendChess here; a clone is not solid while
    /// others are here). The keyboard sounds wherever a pawn drawn here steps on it, so everybody hears everybody.
    /// </summary>
    [DefaultExecutionOrder(-950)]   // before the course (-900) reads the seats and the eagles (-300) fly by them
    public sealed class YardNet : MonoBehaviour
    {
        const float SnapshotInterval = 1f / 30f, InputInterval = 1f / 60f, InputTimeout = 0.35f, AdoptFor = 5f;
        /// <summary>The practice bots' numbers in the packets: 1, 2, 3 … (no player's number is that small).</summary>
        public const ulong BotIdBase = 1;

        sealed class Runner
        {
            public ulong Id;
            public RagdollPawn Pawn;
            public RagdollDriver Driver;
            public YardSeat Seat;
            public YardInput Input;
            public uint Sequence;
            public float InputAt = -1f, RespawnAt = -1f;
            // R1138 (Y5): how old the picture was that its player pressed these keys on (s, YardPicture).
            public float ViewLag;
            public bool Synced;
            public byte Jumps, Shoves, Skills, Abilities, Homes;
            public AskBudget EmoteAsks;   // R1183
            public int Jump, Shove, Skill, Ability, Home;
            public byte Wheels;   // R1227: the wheel's count taken, and the notches waiting
            public float Wheel;
            // R1043: the newest skill moment this player has all of up to (its input's eventAck).
            public ushort EventAck;
            public bool AckSet;
        }

        sealed class EagleFrame
        {
            public uint tick, hostMs;
            public int count;
            public readonly EagleNet[] eagles = new EagleNet[YardWire.MaxEagles];
        }

        public IYardCarrier Carrier { get; set; }
        /// <summary>Other players are here and packets travel.</summary>
        public bool Online { get; private set; }
        /// <summary>This PC simulates the yard (always true offline).</summary>
        public bool Authority { get; private set; } = true;
        public int Others => runners.Count;
        /// <summary>R899: the players in this yard, this one too (1 offline) - from the room's member data, so every PC of
        /// the yard counts the same (PracticeYardBots keeps that many fewer bots).</summary>
        public int People { get; private set; } = 1;
        public int SnapshotsSent { get; private set; }
        public int SnapshotsHeard { get; private set; }
        public int InputsHeard { get; private set; }
        public int InputsSent { get; private set; }
        public double DelayMs => delay.Milliseconds;
        /// <summary>This player's number, and who else is in the yard (R896: the yard's chess game for two).</summary>
        public ulong SelfId => Carrier != null ? Carrier.Self : 0;
        public bool Here(ulong id) => Online && Carrier != null && id != 0 && Has(Carrier.Members, id);
        public string NameOf(ulong id) => Carrier != null ? Carrier.Name(id) : "";
        /// <summary>A chess word from another player in the yard (YardChess.Duel.cs).</summary>
        public Action<ulong, ChessNote> ChessHeard;

        /// <summary>A chess word to one player in the yard, or to everybody else here (to == 0).</summary>
        public void SendChess(ulong to, in ChessNote note, bool reliable)
        {
            var c = Carrier;
            if (!Online || c == null) return;
            if (to != 0) { if (to != c.Self && Has(c.Members, to)) c.Send(to, YardWire.Chess(matchId, note), reliable); return; }
            byte[] bytes = YardWire.Chess(matchId, note);
            var members = c.Members;
            for (int i = 0; i < members.Count; i++) if (members[i] != c.Self) c.Send(members[i], bytes, reliable);
        }
        /// <summary>The pawn that stands for another player here (null: not in the yard).</summary>
        public RagdollPawn PawnOfPlayer(ulong id) => runners.TryGetValue(id, out var r) ? r.Pawn : null;

        PracticeYardCourse course;
        readonly Dictionary<ulong, Runner> runners = new Dictionary<ulong, Runner>();
        readonly Dictionary<ICharacterDriver, Runner> byDriver = new Dictionary<ICharacterDriver, Runner>();
        readonly List<ulong> gone = new List<ulong>();
        ulong ownerId, matchId;
        Action<ulong, byte[]> deliver;
        Func<ulong, RagdollPawn> pawnOf;
        Func<RagdollPawn, ulong> idOf;

        // The simulating PC: what it sends.
        uint tick;
        float nextSnapshot, tookOverAt = -100f;
        // The last word of this PC when it stopped simulating, sent again until the new one is heard.
        readonly List<byte[]> lastWord = new List<byte[]>();
        List<byte[]> keeping;
        ulong lastWordTo;
        float lastWordUntil, lastWordNext;
        bool adoptedPlayers, adoptedBots, adoptedEagles;
        // R1138 (Y1): whether the yard here had been this room's for a while (YardRun), up to the last frame.
        readonly YardRun run = new YardRun();
        bool settled;
        readonly List<RagdollPose> outgoing = new List<RagdollPose>();
        readonly Dictionary<ulong, RagdollPose> poses = new Dictionary<ulong, RagdollPose>();
        readonly Dictionary<ulong, int> snaps = new Dictionary<ulong, int>();
        readonly EagleNet[] eaglesOut = new EagleNet[YardWire.MaxEagles];

        // Every other PC: what it has heard, and its own keys on their way.
        readonly List<RagdollSnapshot> players = new List<RagdollSnapshot>(), bots = new List<RagdollSnapshot>();
        readonly Stack<RagdollSnapshot> spare = new Stack<RagdollSnapshot>();
        readonly List<EagleFrame> eagleFrames = new List<EagleFrame>();
        readonly Stack<EagleFrame> spareFrames = new Stack<EagleFrame>();
        readonly EagleNet[] eaglesIn = new EagleNet[YardWire.MaxEagles];
        readonly RagdollPose blend = new RagdollPose();
        readonly PlaybackDelay delay = new PlaybackDelay();
        double playback;
        // R1138 (Y2): the yard's time (YardTime): what the snapshots drawn here say of it, this PC's own offset from its scene
        // time, and the yard's time of the picture on this screen (0: none yet).
        readonly HostObstacleClock heardTime = new HostObstacleClock();
        double timeOffset, drawnTime;
        uint lastPlayers, lastBots, lastEagles, inputSequence;
        float nextInput;
        byte myJumps, myShoves, mySkills, myAbilities, myHomes;
        WheelCount myWheel;

        // R1043: the pieces' skills, as a match sends them (SteamPawnRushLink): the simulating PC's moments and what it
        // sends; every other PC's moments heard, waiting for their time, and the states applied.
        /// <summary>A practice bot's skill reference: this plus its number (a player's is its place in the member list).</summary>
        const int BotRefBase = 64;
        readonly SkillEventLog eventLog = new SkillEventLog();
        readonly SkillEventInbox inbox = new SkillEventInbox();
        readonly SkillWirePacket skillOut = new SkillWirePacket(), skillIn = new SkillWirePacket();
        readonly List<SkillWireEvent> eventBatch = new List<SkillWireEvent>(), eventQueue = new List<SkillWireEvent>();
        readonly HashSet<RagdollPawn> seenStates = new HashSet<RagdollPawn>();
        readonly List<RagdollPawn> everyPawn = new List<RagdollPawn>();
        Func<RagdollPawn, byte> refOf;
        Func<byte, RagdollPawn> pawnOfRef;
        uint lastSkillsTime;
        bool skillsApplied, replaying;

        // R1159: everybody's side and hands, and the snowballs: what the simulating PC sends, and on every other PC what waits
        // for its time.
        sealed class PeopleFrame
        {
            public uint hostMs;
            public readonly List<PersonNet> people = new List<PersonNet>();
        }

        /// <summary>With nobody's hands in the snow the sides are told every so many snapshots (whoever comes in hears them then).</summary>
        const int PeopleEvery = 15;
        /// <summary>A ball's word that comes later than this (ms) is not shown any more.</summary>
        const double SnowLate = 1500d;
        readonly List<PersonNet> peopleOut = new List<PersonNet>(), peopleIn = new List<PersonNet>();
        readonly List<PeopleFrame> peopleFrames = new List<PeopleFrame>();
        readonly Stack<PeopleFrame> sparePeople = new Stack<PeopleFrame>();
        readonly List<SnowNote> snowNotes = new List<SnowNote>(), snowDue = new List<SnowNote>();
        float peopleBusyUntil;
        ulong peopleTold;

        // R1159 2: the big snowballs and the snowmen: every snapshot while one of them moves, a couple of times a second else.
        sealed class BigFrame
        {
            public uint hostMs;
            public readonly List<BigNet> bigs = new List<BigNet>();
        }

        /// <summary>Between two words further apart than this (ms) they lay still until so long before the second one.</summary>
        const double BigMoves = 60d;
        readonly List<BigNet> bigOut = new List<BigNet>(), bigIn = new List<BigNet>();
        readonly List<BigFrame> bigFrames = new List<BigFrame>();
        readonly Stack<BigFrame> spareBigs = new Stack<BigFrame>();
        bool bigsShown, adoptedBigs;
        public int SkillPacketsSent { get; private set; }
        public int SkillMomentsPlayed { get; private set; }

        public void Setup(PracticeYardCourse owner)
        {
            course = owner;
            deliver = Deliver;
            pawnOf = PawnOf;
            idOf = IdOf;
            refOf = RefOf;
            pawnOfRef = PawnOfRef;
            course.Tell = TellPlayer;
            WaterZone.Entered += OnWater;
            KillVolume.Entered += OnKill;
            RagdollPawn.SkillFx += OnFx;
            foreach (var bar in FindObjectsByType<SpinningBar>(FindObjectsSortMode.None)) bar.Clock = YardTime;
        }

        void OnDestroy()
        {
            WaterZone.Entered -= OnWater;
            KillVolume.Entered -= OnKill;
            RagdollPawn.SkillFx -= OnFx;
            if (course != null && course.Tell == TellPlayer) course.Tell = null;
            foreach (var r in runners.Values) if (r.Pawn != null) Destroy(r.Pawn.gameObject);
            runners.Clear();
        }

        static uint NowMs() => (uint)(Time.realtimeSinceStartupAsDouble * 1000d);

        // R1138 (Y2): the time the sweeping bar turns by, on every PC of the yard the same (SpinningBar.Clock): the physics clock
        // of the PC that simulates it, and on the others what its snapshots carry for the moment drawn, as a match's obstacles
        // (SteamPawnRushLink.MatchObstacleTime). Each PC turned the bar by its own seconds in the yard, and a player was hit by a
        // bar its screen had somewhere else. A yard of one's own goes by the scene's time, as ever.
        double YardTime() => !Authority && heardTime.HasSample ? heardTime.Now(Time.timeAsDouble) : Time.fixedTimeAsDouble + timeOffset;

        // ------------------------------------------------------------------ who is who

        RagdollPawn PawnOf(ulong id)
        {
            if (id == 0 || course == null) return null;
            if (id < BotIdBase + 64) return course.Bots != null ? course.Bots[(int)(id - BotIdBase)] : null;
            if (Carrier != null && id == Carrier.Self) return course.Pawn;
            return runners.TryGetValue(id, out var r) ? r.Pawn : null;
        }

        ulong IdOf(RagdollPawn pawn)
        {
            if (pawn == null || course == null || Carrier == null) return 0;
            if (pawn == course.Pawn) return Carrier.Self;
            foreach (var r in runners.Values) if (r.Pawn == pawn) return r.Id;
            var practice = course.Bots;
            if (practice != null)
                for (int i = 0; i < practice.Count; i++) if (practice[i] == pawn) return BotIdBase + (ulong)i;
            return 0;   // a clone: nobody else has it
        }

        // R1043: a piece's one-byte reference in the skills packet - the same on every PC of the yard.
        byte RefOf(RagdollPawn pawn)
        {
            ulong id = IdOf(pawn);
            if (id == 0) return SkillWire.None;
            if (id < BotIdBase + 64) return (byte)(BotRefBase + (int)(id - BotIdBase));
            var members = Carrier != null ? Carrier.Members : null;
            if (members == null) return SkillWire.None;
            for (int i = 0; i < members.Count && i < BotRefBase; i++) if (members[i] == id) return (byte)i;
            return SkillWire.None;
        }

        RagdollPawn PawnOfRef(byte reference)
        {
            if (reference == SkillWire.None) return null;
            if (reference >= BotRefBase)
            {
                var practice = course != null ? course.Bots : null;
                return practice != null && reference - BotRefBase < practice.Count ? practice[reference - BotRefBase] : null;
            }
            var members = Carrier != null ? Carrier.Members : null;
            return members != null && reference < members.Count ? PawnOf(members[reference]) : null;
        }

        // Every piece of the yard that travels: this PC's, the other players', the practice bots.
        List<RagdollPawn> EveryPawn()
        {
            everyPawn.Clear();
            if (course.Pawn != null) everyPawn.Add(course.Pawn);
            foreach (var r in runners.Values) if (r.Pawn != null) everyPawn.Add(r.Pawn);
            var practice = course.Bots;
            if (practice != null)
                for (int i = 0; i < practice.Count; i++) if (practice[i] != null) everyPawn.Add(practice[i]);
            return everyPawn;
        }

        static bool Has(IReadOnlyList<ulong> list, ulong id)
        {
            for (int i = 0; i < list.Count; i++) if (list[i] == id) return true;
            return false;
        }

        // ------------------------------------------------------------------ every frame

        void Update()
        {
            if (course == null) return;
            var mine = course.Pawn;
            var c = Carrier;
            var members = c != null ? c.Members : null;
            bool on = mine != null && c != null && c.Match != 0 && c.Owner != 0 && members != null && members.Count >= 2
                      && Has(members, c.Self) && Has(members, c.Owner);
            People = on ? members.Count : 1;
            settled = run.Step(c != null ? c.Match : 0, Online || (c != null && c.Owner != 0 && c.Owner == c.Self), Time.realtimeSinceStartupAsDouble);
            if (!on)
            {
                if (Online) GoOffline();
                c?.Receive(Nothing);   // nothing waits for a yard that is not there
                return;
            }
            if (!Online || c.Match != matchId)
            {
                if (Online) GoOffline();
                Online = true;
                course.Online = true;
                matchId = c.Match;
                ownerId = 0;
                // A PC that simulated this yard on its own until now may hand it over (Adopt). R1138: not to the one whose yard
                // is the room's already - that one goes on as it is, whatever somebody coming in had going alone.
                tookOverAt = settled ? -100f : Time.realtimeSinceStartup;
                adoptedPlayers = adoptedBots = adoptedEagles = adoptedBigs = false;
                Debug.Log("[PracticeYard] 연습장 온라인: 같은 대기방의 " + members.Count + "명이 연습장에 있습니다.");
            }
            bool owner = c.Owner == c.Self;
            if (owner != Authority || c.Owner != ownerId) SetAuthority(owner, c.Owner);
            SyncRoster(members);
            // R1043: a hit stop holds only the pictures while others are here (the simulating PC's physics must not stop);
            // a client's skill timers run on before this frame's packets set them.
            if (PawnRushCourseSkills.Current != null) PawnRushCourseSkills.Current.Online = true;
            if (!Authority)
                foreach (var pawn in EveryPawn())
                    if (pawn.NetworkPuppet) pawn.AdvanceSkillView(Time.unscaledDeltaTime);
            c.Receive(deliver);
            float now = Time.realtimeSinceStartup;
            if (Authority)
            {
                FillSeats(now);
                if (now >= nextSnapshot)
                {
                    nextSnapshot = Mathf.Max(nextSnapshot + SnapshotInterval, now - SnapshotInterval);
                    SendAll(0, false);
                }
            }
            else
            {
                SendInput(now);
                AskEmote();
                Playback();
                if (lastWord.Count > 0)
                {
                    // R1138 (Y1): and once more as the new one is first heard. One that had not yet read who is here dropped what
                    // came before (Nothing); one that has it already takes nothing twice (Adopt).
                    bool heard = players.Count > 0, over = now > lastWordUntil || lastWordTo != ownerId;
                    if (!over && (heard || now >= lastWordNext))
                    {
                        lastWordNext = now + 0.5f;
                        foreach (var word in lastWord) c.Send(lastWordTo, word, true);
                    }
                    if (over || heard) lastWord.Clear();
                }
            }
        }

        static readonly Action<ulong, byte[]> Nothing = (id, bytes) => { };

        void GoOffline()
        {
            SetAuthority(true, 0);
            gone.Clear();
            gone.AddRange(runners.Keys);
            foreach (var id in gone) Remove(id);
            Online = false;
            course.Online = false;
            matchId = 0;
            if (PawnRushCourseSkills.Current != null) PawnRushCourseSkills.Current.Online = false;
            Debug.Log("[PracticeYard] 연습장 온라인 끝: 이 PC 혼자입니다.");
        }

        // ------------------------------------------------------------------ the others' pawns

        void SyncRoster(IReadOnlyList<ulong> members)
        {
            gone.Clear();
            foreach (var id in runners.Keys) if (!Has(members, id)) gone.Add(id);
            foreach (var id in gone) Remove(id);
            ulong self = Carrier.Self;
            for (int i = 0; i < members.Count; i++)
            {
                ulong id = members[i];
                if (id != self && !runners.ContainsKey(id)) Spawn(id, i);
            }
        }

        void Spawn(ulong id, int place)
        {
            var spawner = course.Spawner;
            var prefab = spawner != null ? spawner.CharacterPrefab : null;
            if (prefab == null) return;
            // Beside the yard's start, a place each (by the order in the room, the same on every PC).
            var facing = spawner.StartRotation;
            Vector3 at = spawner.StartPosition + facing * new Vector3(1.4f * (place % 2 == 0 ? 1 : -1) * (1 + place / 2), 0f, -1.2f * (place / 4));
            var go = Instantiate(prefab, at, facing);
            var driver = go.GetComponentInChildren<RagdollDriver>();
            if (driver == null) { Destroy(go); return; }
            var pawn = driver.Pawn;
            string name = Carrier.Name(id);
            go.name = "Yard player " + name;
            pawn.DisplayName = name;
            pawn.Team = spawner.Team >= 0 ? spawner.Team : Teams.White;
            pawn.IsSelf = false;
            MatchNameplate.Attach(pawn);
            SpeakingPiece.Attach(pawn, id);
            driver.Teleport(at, facing);
            if (!Authority) pawn.SetNetworkPuppet(true);
            var r = new Runner { Id = id, Pawn = pawn, Driver = driver, Seat = course.AddSeat(id, pawn, at, facing) };
            runners[id] = r;
            byDriver[driver] = r;
        }

        void Remove(ulong id)
        {
            if (!runners.TryGetValue(id, out var r)) return;
            // R1134: its skills end first, as in a match (SteamPawnRushLink.Remove): whoever it held is let go, and nothing
            // solid of its stays. The other PCs are not told of it - it is off the list their numbers come from - so each takes
            // down what stood there of its by itself (R1159: since the pieces can be tried, that may be a rook's wall).
            foreach (var wall in PawnRushKitWall.All) if (wall != null && r.Pawn != null && wall.Owner == r.Pawn) wall.Break();
            if (Authority && r.Pawn != null && r.Pawn.PawnRushSkills != null)
            {
                try { r.Pawn.ResetSkill(); }
                catch (Exception e) { Debug.LogException(e); }
            }
            runners.Remove(id);
            if (r.Driver != null) byDriver.Remove(r.Driver);
            course.RemoveSeat(r.Seat);
            poses.Remove(id);
            snaps.Remove(id);
            if (r.Pawn != null) Destroy(r.Pawn.gameObject);
        }

        // ------------------------------------------------------------------ who simulates

        void SetAuthority(bool mine, ulong owner)
        {
            bool was = Authority;
            double shownTime = YardTime();
            // The last word of a PC that stops simulating, to the one that starts. R1138 (Y1): only of this room's yard - run with
            // the others here (ownerId), or alone for a while (settled); one that has just come in has only had its own.
            lastWord.Clear();
            if (was && !mine && Online && owner != 0 && Carrier != null && (ownerId != 0 || settled))
            {
                keeping = lastWord;
                SendAll(owner, true);
                keeping = null;
                lastWordTo = owner;
                lastWordUntil = Time.realtimeSinceStartup + 6f;
                lastWordNext = Time.realtimeSinceStartup + 0.5f;
            }
            bool handsOver = was && !mine && (ownerId != 0 || settled);
            Authority = mine;
            ownerId = owner;
            // R1138 (Y2): the bar goes on from where this screen had it: a jump here would sweep it through whoever is near. On the
            // PC that hands the yard over (not one just come in) it stands with everything else until the new one's pictures come
            // up to it, as a match's obstacles do (HostObstacleClock.Hold): run on meanwhile, it leapt back an eighth of a turn.
            if (mine != was)
            {
                if (mine) timeOffset = shownTime - Time.timeAsDouble;
                if (handsOver) heardTime.Hold(shownTime, Time.timeAsDouble); else heardTime.Clear();
            }
            drawnTime = 0d;
            // R1134: the walls standing in the yard go with the PC that ran it, on every one: only its were solid, and whoever
            // comes in now is not told of those already up. (One left alone, who ran it, keeps its own.)
            if (!was || !mine || owner != 0)
                foreach (var wall in PawnRushKitWall.All) if (wall != null) wall.Break();
            if (!mine) RagdollPawn.ResetSetThree();
            // R1159: the snowballs in the air and in the hands were the old one's, and nobody turns into what it is already.
            while (peopleFrames.Count > 0) { sparePeople.Push(peopleFrames[0]); peopleFrames.RemoveAt(0); }
            snowNotes.Clear();
            if (mine != was)
            {
                course.Snow?.Clear();
                course.Pieces?.Hush();
            }
            var own = course.Pawn;
            var practice = course.Bots;
            if (mine && !was)
            {
                // From the newest packets, not the ones drawn (a jitter buffer behind).
                ApplyNewest(players);
                ApplyNewest(bots);
                if (eagleFrames.Count > 0) ApplyEagles(eagleFrames[eagleFrames.Count - 1], eagleFrames[eagleFrames.Count - 1], 1f);
                if (bigFrames.Count > 0) ShowBigs(bigFrames[bigFrames.Count - 1].bigs);
                tick = Math.Max(tick, Math.Max(lastPlayers, lastEagles));
                tookOverAt = Time.realtimeSinceStartup;
                adoptedPlayers = players.Count > 0;
                adoptedBots = bots.Count > 0;
                adoptedEagles = eagleFrames.Count > 0;
                adoptedBigs = bigFrames.Count > 0;
            }
            course.SetRemote(!mine);
            if (mine != was) course.Snow?.BigsChangeHands();   // the balls that lie about are the new one's bodies now
            while (bigFrames.Count > 0) { spareBigs.Push(bigFrames[0]); bigFrames.RemoveAt(0); }
            bigsShown = false;
            if (own != null) own.SetNetworkPuppet(!mine || course.Local.Vehicle.Active);
            foreach (var r in runners.Values) if (r.Pawn != null) r.Pawn.SetNetworkPuppet(!mine || r.Seat.Vehicle.Active);
            if (practice != null)
                for (int i = 0; i < practice.Count; i++) if (practice[i] != null) practice[i].SetNetworkPuppet(!mine);
            // R1043: the skills from where they were drawn (as a match's new host), and both skill streams start over.
            if (mine && !was)
                foreach (var pawn in EveryPawn()) pawn.AdoptSkillNet();
            // R1250: the bishops' tied ropes lie on with the new one, or are drawn from its packets.
            if (mine && !was) SkillRope.TakeOver();
            else if (!mine && was) SkillRope.HandOver();
            eventLog.Clear();
            inbox.Clear();
            eventQueue.Clear();
            skillsApplied = false;
            while (players.Count > 0) { spare.Push(players[0]); players.RemoveAt(0); }
            while (bots.Count > 0) { spare.Push(bots[0]); bots.RemoveAt(0); }
            while (eagleFrames.Count > 0) { spareFrames.Push(eagleFrames[0]); eagleFrames.RemoveAt(0); }
            foreach (var r in runners.Values)
            {
                r.InputAt = r.RespawnAt = -1f;
                r.Sequence = 0;
                r.Synced = r.AckSet = false;
                r.Jump = r.Shove = r.Skill = r.Ability = r.Home = 0;
                r.Wheel = 0f;
            }
            lastPlayers = lastBots = lastEagles = 0;
            playback = 0d;
            delay.Reset();
            nextSnapshot = nextInput = 0f;
            if (Online) Debug.Log(mine ? "[PracticeYard] 이 PC가 연습장의 물리 계산을 맡습니다." : "[PracticeYard] 다른 PC가 연습장의 물리 계산을 맡습니다: " + (Carrier != null ? PlayerLog.Who(owner, Carrier.Name(owner)) : ""));
        }

        void ApplyNewest(List<RagdollSnapshot> stream)
        {
            if (stream.Count == 0) return;
            var newest = stream[stream.Count - 1];
            for (int i = 0; i < newest.count; i++)
            {
                var pose = newest.At(i);
                var pawn = PawnOf(pose.id);
                if (pawn != null)
                {
                    pawn.ApplyNetworkPose(pose);
                    PresentRide(pawn, pose.ack);
                }
            }
        }

        // ------------------------------------------------------------------ the simulating PC

        // The others' keys onto their seats (the eagles read them this frame); their pawns' own keys in FixedUpdate.
        void FillSeats(float now)
        {
            foreach (var r in runners.Values)
            {
                var s = r.Seat;
                bool heard = r.InputAt >= 0f && now - r.InputAt <= InputTimeout;
                var i = heard ? r.Input : default;
                s.Move = i.move;
                s.Sprint = i.sprint;
                s.Talons = i.shoveHeld;
                s.Cry = i.grab;
                s.Use = i.use;
                s.Snow = i.snow;
                if (heard)
                {
                    s.Piece = i.piece;   // R1159
                    s.Black = i.black;
                    s.AimPoint = i.aimPoint;
                    s.Safe = i.chess;
                    s.RideRequest = i.ride;
                    s.CamYaw = i.camYaw;
                    s.Aim = Quaternion.Euler(i.camPitch, i.camYaw, 0f) * Vector3.forward;
                }
                bool riding = s.Mounted;
                if (s.Vehicle.Active) r.RespawnAt = -1f;
                s.Jump = riding && Take(ref r.Jump);
                bool home = Take(ref r.Home);
                s.Home = riding && home;
                if (!riding && home && r.RespawnAt < 0f) r.RespawnAt = Time.time;
                // Falling out of the map, whatever caught it or not.
                if (!riding && r.Pawn != null && r.Pawn.Hips != null && r.Pawn.Hips.position.y < -40f && r.RespawnAt < 0f) r.RespawnAt = Time.time;
                if (r.RespawnAt >= 0f && Time.time >= r.RespawnAt)
                {
                    r.RespawnAt = -1f;
                    if (!riding && r.Driver != null) r.Driver.Teleport(s.Start, s.StartRotation);
                }
            }
        }

        static bool Take(ref int presses)
        {
            if (presses <= 0) return false;
            presses--;
            return true;
        }

        void FixedUpdate()
        {
            if (!Online || !Authority) return;
            float now = Time.realtimeSinceStartup;
            foreach (var r in runners.Values)
            {
                if (r.Pawn == null) continue;
                r.Pawn.SkillViewLag = 0f;
                if (r.Seat.Mounted)
                {
                    // On an eagle: the keys are the eagle's (a press that got it on is not the pawn's skill too).
                    r.Shove = r.Skill = r.Ability = 0;
                    r.Wheel = 0f;
                    r.Pawn.SetInput(default);
                    continue;
                }
                if (r.InputAt < 0f || now - r.InputAt > InputTimeout) { r.Pawn.SetInput(default); continue; }
                var i = r.Input;
                // R1138 (Y5): its skills go by the picture it pressed them on too, as in a match (R819, R1137): by where the
                // others were by now alone, they missed whoever ran.
                r.Pawn.SkillViewLag = r.ViewLag;
                Vector3 move = Quaternion.Euler(0f, i.camYaw, 0f) * new Vector3(i.move.x, 0f, i.move.y);
                r.Pawn.SetInput(new PawnInput
                {
                    move = Vector3.ClampMagnitude(move, 1f),
                    aim = Quaternion.Euler(i.camPitch, i.camYaw, 0f) * Vector3.forward,
                    jump = Take(ref r.Jump), shove = Take(ref r.Shove), shoveHeld = i.shoveHeld, grab = i.grab, sprint = i.sprint,
                    ability = Take(ref r.Ability), skill = Take(ref r.Skill), skillHeld = i.use, reel = r.Wheel,
                });
                r.Wheel = 0f;
            }
        }

        // The water and the fall under the map put another player's pawn back at its start, as the spawner does this PC's.
        void OnWater(ICharacterDriver driver, WaterZone zone)
        {
            if (Authority && Online && byDriver.TryGetValue(driver, out var r) && r.RespawnAt < 0f && !r.Seat.Vehicle.Afloat)
                r.RespawnAt = Time.time + zone.RespawnDelay;
        }

        void OnKill(ICharacterDriver driver, KillVolume zone)
        {
            if (Authority && Online && byDriver.TryGetValue(driver, out var r) && r.RespawnAt < 0f) r.RespawnAt = Time.time + 0.4f;
        }

        // A snapshot of the players, one of the bots, the eagles - to everybody (to == 0), or once to one PC (the
        // hand-over, reliably). Each packet is sent before the next is made: they come from one pool.
        void SendAll(ulong to, bool reliable)
        {
            var c = Carrier;
            if (c == null) return;
            uint stamp = NowMs();
            ++tick;
            outgoing.Clear();
            AddPose(c.Self, course.Pawn);
            foreach (var r in runners.Values) AddPose(r.Id, r.Pawn);
            Broadcast(RagdollNetProtocol.Snapshot(matchId, tick, stamp, outgoing, YardTime()), to, reliable);
            var practice = course.Bots;
            if (practice != null && practice.Count > 0)
            {
                outgoing.Clear();
                for (int i = 0; i < practice.Count; i++) AddPose(BotIdBase + (ulong)i, practice[i]);
                Broadcast(RagdollNetProtocol.Snapshot(matchId ^ YardWire.BotSalt, tick, stamp, outgoing), to, reliable);
            }
            var eagles = course.Eagles;
            int n = Mathf.Min(eagles.Count, YardWire.MaxEagles);
            for (int i = 0; i < n; i++) eaglesOut[i] = eagles[i].CaptureNet(idOf);
            Broadcast(YardWire.State(matchId, tick, stamp, eaglesOut, n), to, reliable);
            if (course.Snow != null && (to != 0 || course.Snow.BigsBusy || tick % PeopleEvery == 0))
            {
                course.Snow.CaptureBigs(bigOut);
                Broadcast(YardWire.Big(matchId, stamp, bigOut), to, reliable);
            }
            if (to == 0)
            {
                SnapshotsSent++;
                SendSkills(stamp);
                SendPeople(stamp);
            }
        }

        // R1159: everybody's side and what their hands do with snow: with every snapshot while a pair of hands is in the snow or
        // something has changed a moment ago, a couple of times a second else.
        void SendPeople(uint stamp)
        {
            peopleOut.Clear();
            ulong told = 17;
            foreach (var pawn in EveryPawn())
            {
                if (!pawn.isActiveAndEnabled || peopleOut.Count >= YardWire.MaxPeople) continue;
                var hands = pawn.Snow != null ? pawn.Snow.Hands : default;
                var person = new PersonNet { id = IdOf(pawn), black = pawn.Team == Teams.Black, snow = hands.Phase, stone = hands.Stone, buried = pawn.Snow != null && pawn.Snow.Buried, rolled = pawn.Snow != null && pawn.Snow.Rolled };
                peopleOut.Add(person);
                told = unchecked(told * 31 + person.id * 128 + (ulong)((person.black ? 1 : 0) | (person.stone ? 2 : 0) | ((int)person.snow << 2) | (person.buried ? 32 : 0) | (person.rolled ? 64 : 0)));
                if (person.snow != SnowPhase.Empty || person.buried || person.rolled) peopleBusyUntil = Time.realtimeSinceStartup + 1f;
            }
            if (told != peopleTold) peopleBusyUntil = Time.realtimeSinceStartup + 1f;
            peopleTold = told;
            if (Time.realtimeSinceStartup > peopleBusyUntil && tick % PeopleEvery != 0) return;
            foreach (var r in runners.Values) Carrier.Send(r.Id, YardWire.People(matchId, stamp, peopleOut, r.Id), false);
        }

        /// <summary>A moment of the snowball fight on the PC that simulates it (YardSnow), to everybody else here.</summary>
        public void SendSnow(SnowNote note)
        {
            if (!Online || !Authority || Carrier == null) return;
            note.stamp = NowMs();
            byte[] bytes = YardWire.Snow(matchId, note);
            foreach (var id in runners.Keys) Carrier.Send(id, bytes, true);
        }

        /// <summary>A pawn's number in the packets, and whose a number is (0, null: nobody's; YardSnow).</summary>
        public ulong NumberOf(RagdollPawn pawn) => IdOf(pawn);
        public RagdollPawn Numbered(ulong id) => PawnOf(id);

        // R1043: the skills packet to each other PC with every snapshot (SteamPawnRushLink.SendSkills): the pieces that are
        // not idle and the moments that PC has not confirmed yet, as many as fit (the rest go in the next one).
        void SendSkills(uint stamp)
        {
            eventLog.Expire(stamp);
            skillOut.Clear();
            skillOut.HostTimeMs = stamp;
            foreach (var pawn in EveryPawn())
            {
                if (pawn.SkillNetIdle || skillOut.States.Count >= SkillWire.MaxStates) continue;
                var state = new SkillWireState { Pawn = RefOf(pawn) };
                if (state.Pawn == SkillWire.None) continue;
                pawn.CaptureSkillNet(ref state, refOf);
                skillOut.States.Add(state);
            }
            int budget = RagdollNetProtocol.MaxBytes - RagdollNetProtocol.HeaderBytes;
            SkillRope.Capture(skillOut, budget, refOf);
            int fit = SkillWire.EventsThatFit(budget, skillOut.States.Count, 0, 0, 255, SkillWire.RopesSize(skillOut));
            foreach (var r in runners.Values)
            {
                ushort acked = r.AckSet ? r.EventAck : unchecked((ushort)(eventLog.First - 1));
                eventLog.After(acked, fit, eventBatch);
                skillOut.FirstSeq = eventLog.FirstAfter(acked);   // R1134: what stands on the course is kept longer
                skillOut.Events.Clear();
                skillOut.Events.AddRange(eventBatch);
                Carrier.Send(r.Id, RagdollNetProtocol.Skills(matchId, skillOut), false);
                SkillPacketsSent++;
            }
        }

        void AddPose(ulong id, RagdollPawn pawn)
        {
            if (pawn == null || pawn.Hips == null || !pawn.isActiveAndEnabled) return;   // R899: a bot stood down is not sent
            if (!poses.TryGetValue(id, out var pose)) poses[id] = pose = new RagdollPose();
            pawn.CaptureNetworkPose(pose);
            pose.id = id;
            var seat = course.SeatOf(pawn);
            pose.ack = seat != null ? seat.Vehicle.State : (ushort)0;
            // A teleport is sent as one a few times over (a lost packet must not draw the pawn sliding there).
            if (pawn.NetworkSnap) { snaps[id] = 4; pawn.NetworkSnap = false; }
            snaps.TryGetValue(id, out int left);
            pose.snap = left > 0;
            snaps[id] = Mathf.Max(0, left - 1);
            outgoing.Add(pose);
        }

        void Broadcast(byte[] bytes, ulong to, bool reliable)
        {
            if (keeping != null) keeping.Add((byte[])bytes.Clone());
            if (to != 0) { Carrier.Send(to, bytes, reliable); return; }
            foreach (var id in runners.Keys) Carrier.Send(id, bytes, reliable);
        }

        void TellPlayer(YardSeat seat, int code)
        {
            if (!Online || !Authority || seat == null || seat.Local || Carrier == null || code <= 0 || code > 255) return;
            Carrier.Send(seat.Id, YardWire.Tell(matchId, (byte)code), true);
        }

        // ------------------------------------------------------------------ emotes (R967)

        // The PC that runs the yard: an emote started here (this player's Ctrl+n through the spawner, or another player's
        // ask, HearEmote) goes to everybody else, reliably, with where it stands and which way it faces; each plays it at
        // once (GameEmotes), and it ends on each screen as the pawn drawn there moves.
        void OnFx(SkillFxEvent e)
        {
            // R1043: every other moment of a piece here is a skill's (or a move's) - sent to the others with the snapshots,
            // as a match sends it (SteamPawnRushLink.OnPawnRushFx). The emotes go their own way, below.
            if (e.kind != SkillFxKind.Emote)
            {
                if (!Online || !Authority || replaying || Carrier == null) return;
                byte by = RefOf(e.by);
                if (e.by != null && by == SkillWire.None) return;   // a clone's: nobody else has it
                eventLog.Add(new SkillWireEvent
                {
                    Mode = SkillWire.ModePawnRush, Kind = (byte)e.kind, By = by, Target = RefOf(e.target),
                    X = e.at.x, Y = e.at.y, Z = e.at.z, Dx = e.dir.x, Dy = e.dir.y, Dz = e.dir.z,
                    Ux = e.normal.x, Uy = e.normal.y, Uz = e.normal.z,
                    Count = (byte)Mathf.Clamp(e.count, 0, 255), Size = e.size,
                    KeepMs = SkillFxEvent.KeepMs(e.kind),
                }, NowMs());
                return;
            }
            if (!Online || !Authority || Carrier == null || e.by == null) return;
            ulong id = IdOf(e.by);
            if (id == 0) return;
            byte[] bytes = YardWire.Emote(matchId, YardWire.EmoteShown, id, (byte)Mathf.Clamp(e.count, 0, 255), e.at, e.dir);
            foreach (var other in runners.Keys) Carrier.Send(other, bytes, true);
        }

        // Every other PC: this player's Ctrl+n, as the course read it last frame, asked of the PC that runs the yard.
        void AskEmote()
        {
            int slot = course.Local.Emote;
            if (slot == 0 || course.Local.Mounted || ownerId == 0) return;
            Carrier.Send(ownerId, YardWire.Emote(matchId, YardWire.EmoteAsk, Carrier.Self, (byte)slot, Vector3.zero, Vector3.forward), true);
        }

        void HearEmote(ulong from, byte[] bytes)
        {
            if (!YardWire.ReadEmote(bytes, matchId, out byte kind, out ulong who, out byte value, out var ground, out var facing)) return;
            if (Authority)
            {
                // Another player's ask: its pawn here plays it if it can (RagdollPawn.PlayEmote), and OnFx tells everybody.
                if (kind == YardWire.EmoteAsk && runners.TryGetValue(from, out var r) && r.Pawn != null && !r.Seat.Mounted
                    && r.EmoteAsks.Take(Time.realtimeSinceStartup, 10, 10))   // R1183: a changed game's flood is told to nobody
                    r.Pawn.PlayEmote(value);
                return;
            }
            if (kind != YardWire.EmoteShown || !EmoteSlots.Unpack(value, out var piece, out int emote)) return;
            var pawn = PawnOf(who);
            if (pawn != null) GameEmotes.Show(pawn, piece, emote, ground, facing);
        }

        // ------------------------------------------------------------------ what arrives

        void Deliver(ulong from, byte[] bytes)
        {
            var c = Carrier;
            if (c == null || bytes == null || from == c.Self || !Has(c.Members, from)) return;
            byte type = YardWire.TypeOf(bytes);
            // The chess game is between the players themselves, whoever simulates the yard.
            if (type == YardWire.TypeChess)
            {
                if (YardWire.ReadChess(bytes, matchId, out var note)) ChessHeard?.Invoke(from, note);
                return;
            }
            // R967: an emote - asked of this PC if it runs the yard, or started by the one that does.
            if (type == YardWire.TypeEmote)
            {
                if (Authority || from == ownerId) HearEmote(from, bytes);
                return;
            }
            if (Authority)
            {
                if (type == YardWire.TypeInput) HearInput(from, bytes);
                // A PC that just stopped simulating: its last word, taken once for each kind.
                else if (Time.realtimeSinceStartup - tookOverAt <= AdoptFor) Adopt(type, bytes);
                return;
            }
            if (from != ownerId) return;
            if (type == YardWire.TypeState)
            {
                if (!YardWire.ReadState(bytes, matchId, out uint at, out uint hostMs, eaglesIn, out int n)) return;
                if (lastEagles != 0 && !RagdollNetProtocol.Newer(at, lastEagles)) return;
                lastEagles = at;
                var frame = spareFrames.Count > 0 ? spareFrames.Pop() : new EagleFrame();
                frame.tick = at; frame.hostMs = hostMs; frame.count = n;
                Array.Copy(eaglesIn, frame.eagles, n);
                eagleFrames.Add(frame);
                return;
            }
            if (type == YardWire.TypeTell)
            {
                if (YardWire.ReadTell(bytes, matchId, out byte code))
                    PracticeYardHud.Current?.Notice(YardEagle.Line(code), YardEagle.LineSeconds(code));
                return;
            }
            // R1159: everybody's side and hands, and the snowballs: both wait for the bodies drawn to reach their moment.
            if (type == YardWire.TypePeople)
            {
                if (!YardWire.ReadPeople(bytes, matchId, out uint peopleMs, peopleIn)) return;
                if (peopleFrames.Count > 0 && unchecked((int)(peopleMs - peopleFrames[peopleFrames.Count - 1].hostMs)) <= 0) return;
                if (peopleFrames.Count >= 64) { sparePeople.Push(peopleFrames[0]); peopleFrames.RemoveAt(0); }
                var people = sparePeople.Count > 0 ? sparePeople.Pop() : new PeopleFrame();
                people.hostMs = peopleMs;
                people.people.Clear();
                people.people.AddRange(peopleIn);
                peopleFrames.Add(people);
                return;
            }
            if (type == YardWire.TypeSnow)
            {
                if (YardWire.ReadSnow(bytes, matchId, out var note) && snowNotes.Count < 128) snowNotes.Add(note);
                return;
            }
            if (type == YardWire.TypeBig)
            {
                if (!YardWire.ReadBig(bytes, matchId, out uint bigMs, bigIn)) return;
                if (bigFrames.Count > 0 && unchecked((int)(bigMs - bigFrames[bigFrames.Count - 1].hostMs)) <= 0) return;
                if (bigFrames.Count >= 64) { spareBigs.Push(bigFrames[0]); bigFrames.RemoveAt(0); }
                var frame = spareBigs.Count > 0 ? spareBigs.Pop() : new BigFrame();
                frame.hostMs = bigMs;
                frame.bigs.Clear();
                frame.bigs.AddRange(bigIn);
                bigFrames.Add(frame);
                return;
            }
            if (type != 0) return;
            // R1043: the skills packet (the matches' own, not a yard packet).
            if (RagdollNetProtocol.TypeOf(bytes) == RagdollNetProtocol.TypeSkills)
            {
                ReceiveSkills(bytes);
                return;
            }
            var snap = spare.Count > 0 ? spare.Pop() : new RagdollSnapshot();
            if (RagdollNetProtocol.ReadSnapshot(bytes, matchId, snap))
            {
                if (lastPlayers != 0 && !RagdollNetProtocol.Newer(snap.tick, lastPlayers)) { spare.Push(snap); return; }
                int lost = lastPlayers != 0 ? Math.Max(0, (int)(snap.tick - lastPlayers) - 1) : 0;
                lastPlayers = snap.tick;
                players.Add(snap);
                SnapshotsHeard++;
                delay.Arrived(Time.realtimeSinceStartupAsDouble * 1000d, snap.hostTimeMs, lost);
            }
            else if (RagdollNetProtocol.ReadSnapshot(bytes, matchId ^ YardWire.BotSalt, snap))
            {
                if (lastBots != 0 && !RagdollNetProtocol.Newer(snap.tick, lastBots)) { spare.Push(snap); return; }
                lastBots = snap.tick;
                bots.Add(snap);
            }
            else spare.Push(snap);
        }

        void Adopt(byte type, byte[] bytes)
        {
            if (type == YardWire.TypeState)
            {
                if (adoptedEagles || !YardWire.ReadState(bytes, matchId, out _, out _, eaglesIn, out int n)) return;
                adoptedEagles = true;
                var eagles = course.Eagles;
                for (int i = 0; i < n && i < eagles.Count; i++)
                {
                    eagles[i].ApplyNet(eaglesIn[i], eaglesIn[i], 1f, pawnOf);
                    eagles[i].NetTakeOver();
                }
                return;
            }
            if (type == YardWire.TypeBig)
            {
                if (adoptedBigs || !YardWire.ReadBig(bytes, matchId, out _, bigIn)) return;
                adoptedBigs = true;
                ShowBigs(bigIn);
                course.Snow?.BigsChangeHands();
                return;
            }
            if (type != 0) return;
            var snap = spare.Count > 0 ? spare.Pop() : new RagdollSnapshot();
            bool mine = !adoptedPlayers && RagdollNetProtocol.ReadSnapshot(bytes, matchId, snap);
            bool theirs = !mine && !adoptedBots && RagdollNetProtocol.ReadSnapshot(bytes, matchId ^ YardWire.BotSalt, snap);
            if (mine) adoptedPlayers = true;
            if (theirs) adoptedBots = true;
            if (mine || theirs)
                for (int i = 0; i < snap.count; i++)
                {
                    var pose = snap.At(i);
                    var pawn = PawnOf(pose.id);
                    // Not this PC's own pawn: it stands where it is here.
                    if (pawn == null || pawn == course.Pawn) continue;
                    pawn.ApplyNetworkPose(pose);
                    PresentRide(pawn, pose.ack);
                    pawn.NetworkSnap = true;
                }
            spare.Push(snap);
        }

        // A player's keys. The presses are counts: what is new since the last one heard waits for the physics (or, on
        // an eagle, for the next frame).
        void HearInput(ulong from, byte[] bytes)
        {
            if (!runners.TryGetValue(from, out var r)) return;
            if (!YardWire.ReadInput(bytes, matchId, out uint sequence, out uint picture, out var fresh)) return;
            if (r.Sequence != 0 && !RagdollNetProtocol.Newer(sequence, r.Sequence)) return;
            if (!r.Synced)
            {
                r.Synced = true;
                r.Jumps = fresh.jumps; r.Shoves = fresh.shoves; r.Skills = fresh.skills; r.Abilities = fresh.abilities; r.Homes = fresh.homes;
                r.Wheels = fresh.wheel;
            }
            r.Jump = Mathf.Min(4, r.Jump + PressCount.Take(fresh.jumps, ref r.Jumps));
            r.Shove = Mathf.Min(4, r.Shove + PressCount.Take(fresh.shoves, ref r.Shoves));
            r.Skill = Mathf.Min(4, r.Skill + PressCount.Take(fresh.skills, ref r.Skills));
            r.Ability = Mathf.Min(4, r.Ability + PressCount.Take(fresh.abilities, ref r.Abilities));
            r.Home = Mathf.Min(2, r.Home + PressCount.Take(fresh.homes, ref r.Homes));
            r.Wheel = Mathf.Clamp(r.Wheel + WheelCount.Take(fresh.wheel, ref r.Wheels), -32f, 32f);
            SkillWire.TakeAck(fresh.eventAck, ref r.EventAck, ref r.AckSet);
            r.Input = fresh;
            r.ViewLag = YardPicture.Lag(YardTime(), picture);
            r.Sequence = sequence;
            r.InputAt = Time.realtimeSinceStartup;
            InputsHeard++;
        }

        // ------------------------------------------------------------------ every other PC

        // This PC's keys, as the course read them last frame (each press seen once), 60 times a second.
        void SendInput(float now)
        {
            var s = course.Local;
            if (s.Jump) myJumps = PressCount.Add(myJumps);
            if (s.Dive) myShoves = PressCount.Add(myShoves);
            if (s.UsePressed) mySkills = PressCount.Add(mySkills);
            if (s.Ability) myAbilities = PressCount.Add(myAbilities);
            if (s.Home) myHomes = PressCount.Add(myHomes);
            if (s.Pawn != null && s.Pawn.WheelOnSkill) myWheel.Add(s.Reel);
            if (now < nextInput) return;
            nextInput = Mathf.Max(nextInput + InputInterval, now - InputInterval);
            var i = new YardInput
            {
                move = s.Move, camYaw = s.CamYaw, camPitch = Mathf.Asin(Mathf.Clamp(-s.Aim.y, -1f, 1f)) * Mathf.Rad2Deg,
                grab = s.Cry, sprint = s.Sprint, shoveHeld = s.Talons, use = s.Use, chess = s.Safe, ride = s.RideRequest,
                jumps = myJumps, shoves = myShoves, skills = mySkills, abilities = myAbilities, homes = myHomes, wheel = myWheel.Count,
                eventAck = inbox.Started ? inbox.Acked : (ushort)0,   // R1043
                piece = s.Piece, black = s.Black, snow = s.Snow, aimPoint = s.AimPoint,   // R1159
            };
            // Unreliable: a lost packet only delays a press (the counts carry it), never drops it.
            Carrier.Send(ownerId, YardWire.Input(matchId, ++inputSequence, YardPicture.Stamp(drawnTime), i), false);
            InputsSent++;
        }

        // Everything drawn the measured delay behind the newest snapshot, between two of them.
        void Playback()
        {
            if (players.Count == 0) return;
            var newest = players[players.Count - 1];
            double target = newest.hostTimeMs - delay.Milliseconds;
            if (playback <= 0d) playback = target;
            playback = PlaybackDelay.Advance(playback, target, newest.hostTimeMs, Time.unscaledDeltaTime * 1000d, out double rate, out _);
            Draw(players, rate);
            if (bots.Count > 0) Draw(bots);
            DispatchEvents();
            ShowPeople();
            ShowSnow();
            ShowBigs();
            if (eagleFrames.Count > 0)
            {
                EagleFrame from = eagleFrames[0], to = from;
                foreach (var frame in eagleFrames)
                {
                    to = frame;
                    if (frame.hostMs >= playback) break;
                    from = frame;
                }
                float t = Mathf.Clamp01((float)((playback - from.hostMs) / Math.Max(1d, (double)to.hostMs - from.hostMs)));
                ApplyEagles(from, to, t);
                while (eagleFrames.Count > 2 && (eagleFrames[1].hostMs < playback || eagleFrames.Count > 32))
                {
                    spareFrames.Push(eagleFrames[0]);
                    eagleFrames.RemoveAt(0);
                }
            }
        }

        // ------------------------------------------------------------------ the skills (R1043)

        // The simulating PC's skills packet: the states at once, the moments queued to play with the bodies
        // (SteamPawnRushLink.ReceiveSkills).
        void ReceiveSkills(byte[] bytes)
        {
            if (!RagdollNetProtocol.ReadSkills(bytes, matchId, skillIn)) return;
            if (!skillsApplied || unchecked((int)(skillIn.HostTimeMs - lastSkillsTime)) > 0)
            {
                skillsApplied = true;
                lastSkillsTime = skillIn.HostTimeMs;
                seenStates.Clear();
                foreach (var state in skillIn.States)
                {
                    var pawn = PawnOfRef(state.Pawn);
                    if (pawn == null || !pawn.NetworkPuppet) continue;
                    pawn.ApplySkillNet(state, pawnOfRef);
                    seenStates.Add(pawn);
                }
                foreach (var pawn in EveryPawn())
                    if (pawn.NetworkPuppet && !seenStates.Contains(pawn)) pawn.ClearSkillNet();
                SkillRope.Apply(skillIn, pawnOfRef);
            }
            inbox.Window(skillIn.FirstSeq);
            foreach (var e in skillIn.Events)
            {
                if (!inbox.AcceptNext(e.Seq)) continue;
                int at = eventQueue.Count;
                while (at > 0 && unchecked((int)(eventQueue[at - 1].TimeMs - e.TimeMs)) > 0) at--;
                eventQueue.Insert(at, e);
            }
        }

        // The moments whose time the bodies drawn have reached (in step with the poses).
        void DispatchEvents()
        {
            if (eventQueue.Count == 0 || playback <= 0d) return;
            int n = 0;
            while (n < eventQueue.Count && eventQueue[n].TimeMs <= playback + 0.5d) n++;
            eventBatch.Clear();
            for (int i = 0; i < n; i++) eventBatch.Add(eventQueue[i]);
            eventQueue.RemoveRange(0, n);
            foreach (var w in eventBatch)
            {
                if (w.Mode != SkillWire.ModePawnRush) continue;
                double late = playback - w.TimeMs;
                replaying = true;
                try
                {
                    var fx = new SkillFxEvent
                    {
                        kind = (SkillFxKind)w.Kind, by = PawnOfRef(w.By), target = PawnOfRef(w.Target), at = new Vector3(w.X, w.Y, w.Z),
                        dir = new Vector3(w.Dx, w.Dy, w.Dz), normal = new Vector3(w.Ux, w.Uy, w.Uz), count = w.Count, size = w.Size,
                    };
                    if (!fx.Told(late)) continue;   // (over a second late - but something still standing, as far on as it is: R1134)
                    RagdollPawn.RaiseSkillFx(fx);
                    SkillMomentsPlayed++;
                }
                catch (Exception ex) { Debug.LogException(ex); }
                finally { replaying = false; }
            }
        }

        // R1159: everybody's side and hands as they were at the moment drawn (the newest word up to it).
        void ShowPeople()
        {
            int due = 0;
            while (due < peopleFrames.Count && peopleFrames[due].hostMs <= playback + 0.5d) due++;
            if (due == 0) return;
            foreach (var person in peopleFrames[due - 1].people)
            {
                var pawn = PawnOf(person.id);
                if (pawn == null) continue;
                if (person.id >= BotIdBase + 64) course.Pieces?.Dress(pawn, person.black);   // the bots are nobody's side
                if (pawn.Snow == null) continue;
                pawn.Snow.Hands.Show(person.snow, person.stone);
                pawn.Snow.Buried = person.buried;
                pawn.Snow.Rolled = person.rolled;
            }
            while (due-- > 0) { sparePeople.Push(peopleFrames[0]); peopleFrames.RemoveAt(0); }
        }

        // The snowballs' moments the bodies drawn have reached, in the order they happened.
        void ShowSnow()
        {
            if (snowNotes.Count == 0 || playback <= 0d) return;
            snowDue.Clear();
            for (int i = 0; i < snowNotes.Count;)
            {
                if (snowNotes[i].stamp > playback + 0.5d) { i++; continue; }
                snowDue.Add(snowNotes[i]);
                snowNotes.RemoveAt(i);
            }
            foreach (var note in snowDue)
            {
                double late = playback - note.stamp;
                if (late > SnowLate) continue;
                try { course.Snow?.Play(note, PawnOf(note.who), (float)(late / 1000d)); }
                catch (Exception e) { Debug.LogException(e); }
            }
        }

        // The big snowballs and the snowmen at the moment drawn, between the two words round it. The first word of a yard's PC is
        // shown as it is: what stands there already was not built this moment.
        void ShowBigs()
        {
            if (bigFrames.Count == 0 || course.Snow == null || bigFrames[0].hostMs > playback + 0.5d) return;
            BigFrame from = bigFrames[0], to = from;
            foreach (var frame in bigFrames)
            {
                to = frame;
                if (frame.hostMs > playback + 0.5d) break;
                from = frame;
            }
            double moves = Math.Max(1d, Math.Min(BigMoves, (double)to.hostMs - from.hostMs));
            course.Snow.ShowBigs(from.bigs, to.bigs, Mathf.Clamp01((float)((playback - (to.hostMs - moves)) / moves)), !bigsShown);
            bigsShown = true;
            while (bigFrames.Count > 1 && bigFrames[1].hostMs <= playback + 0.5d) { spareBigs.Push(bigFrames[0]); bigFrames.RemoveAt(0); }
        }

        // At once and without a word: this PC simulates them from now on.
        void ShowBigs(List<BigNet> newest) => course.Snow?.ShowBigs(newest, newest, 0f, true);

        void ApplyEagles(EagleFrame from, EagleFrame to, float t)
        {
            var eagles = course.Eagles;
            for (int i = 0; i < to.count && i < eagles.Count; i++)
                eagles[i].ApplyNet(i < from.count ? from.eagles[i] : to.eagles[i], to.eagles[i], t, pawnOf);
        }

        void PresentRide(RagdollPawn pawn, uint state)
        {
            var seat = course.SeatOf(pawn);
            if (seat == null) return;
            seat.Vehicle.Present(seat, state);
            if (Authority)
            {
                seat.RideRequest = seat.Vehicle.Type;
                pawn.SetNetworkPuppet(seat.Vehicle.Active);
            }
        }

        // rate: how fast the playback runs, for the stream the yard's time is taken from (the players').
        void Draw(List<RagdollSnapshot> stream, double rate = 0d)
        {
            RagdollSnapshot from = stream[0], to = from;
            foreach (var snapshot in stream)
            {
                to = snapshot;
                if (snapshot.hostTimeMs >= playback) break;
                from = snapshot;
            }
            float t = Mathf.Clamp01((float)((playback - from.hostTimeMs) / Math.Max(1d, (double)to.hostTimeMs - from.hostTimeMs)));
            if (rate > 0d && from.obstacleTime > 0d && to.obstacleTime > 0d)
            {
                drawnTime = HostObstacleClock.Interpolate(from.obstacleTime, to.obstacleTime, t);
                heardTime.Sample(drawnTime, Time.timeAsDouble, rate);
            }
            for (int i = 0; i < to.count; i++)
            {
                var b = to.At(i);
                var pawn = PawnOf(b.id);
                if (pawn == null) continue;
                RagdollPose a = b;
                for (int j = 0; j < from.count; j++) if (from.At(j).id == b.id) { a = from.At(j); break; }
                if (b.snap) pawn.ApplyNetworkPose(b);
                else
                {
                    RagdollPose.Blend(a, b, t, blend);
                    pawn.ApplyNetworkPose(blend);
                }
                PresentRide(pawn, b.ack);
            }
            while (stream.Count > 2 && (stream[1].hostTimeMs < playback || stream.Count > 32))
            {
                spare.Push(stream[0]);
                stream.RemoveAt(0);
            }
        }
    }
}
