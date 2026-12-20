using System;
using System.Collections.Generic;
using ChessFight.RagdollLab;
using UnityEngine;

namespace ChessFight.BotPlay
{
    // R1124 (user 12-20 "규칙 기반 봇으로 연결 해" · "함께 돌려서 쓰게 해"): a real Sword Fight match's bot fighters on its
    // host, as the offline runs JY played and measured (SwordBotRunner): JY's SwordBrain a fighter, stepped every physics
    // step. The two brains run together inside it: the game's own dummy brain (SwordReworkBot: target, walk, click cut,
    // charge, F/E/Q by piece) decides at each of the bot's looks, and SwordBrain's people layer over it (a look every
    // 0.2 - 0.3 s, lapses, dodges, whiffs, play types by level). No second SwordReworkBot beside it: one stepped every step
    // would give an input every step and undo the looks (the locked version has no Bots, so offline none ran either).
    // Both play only through a player's door: SetInput and the skill keys. The game's rules are the locked ones
    // (SwordVariant.Final, HANDOFF section 4 rule 16) and nothing here changes them. The pieces are the room's picks (the
    // entrance screen): the bots ask for none. No log, no file.
    // The room's picks (its settings window's bot page, BotSeatPicks.Current; user 12-20 "방 생성에서 방 설정 누르면 봇 성격
    // 고르는 걸로 해서 만들어") or -botSwordTypes (BotSeatTypes; user 12-20 "스위치 만들어"): a bot seat's play type and level, in
    // place of the draw - 돌격형 rusher, 받아치기형 counter, 치고빠지기형 kiter, 기회주의자 opportunist, 팀플레이어 team, 생존형
    // survivor, 과시형 showoff (SwordPersona.Types; "형" may be left off); levels 초보 / 보통 / 잘함.
    [DefaultExecutionOrder(-80)]   // as SwordBotRunner: after SwordFightGame (-90), before the skills (-75) and the swords (-60)
    public sealed class SwordHostBots : MonoBehaviour, IDisposable
    {
        sealed class Brains
        {
            public SwordFightPawn Me;
            public SwordBrain Mind;
            public bool Failed;
        }

        SwordFightGame game;
        Func<bool> live;
        readonly Dictionary<ulong, Brains> brains = new Dictionary<ulong, Brains>();
        readonly System.Random random = new System.Random();
        string[] deck;

        static readonly string[][] TypeNames =
        {
            new[] { "rusher", "돌격형", "돌격" }, new[] { "counter", "받아치기형", "받아치기" },
            new[] { "kiter", "치고빠지기형", "치고빠지기" }, new[] { "opportunist", "기회주의자" },
            new[] { "team", "팀플레이어" }, new[] { "survivor", "생존형", "생존" }, new[] { "showoff", "과시형", "과시" },
        };
        static BotSeatTypes seatTypes;
        // R1125: each bot's level and play type as dealt on this host (the play record's bot_info: MatchBotBrains.SwordPlayOf)
        static readonly Dictionary<ulong, string> played = new Dictionary<ulong, string>();

        /// <summary>MatchBotBrains.SwordPlayOf: "level/type" of a bot this host dealt, or null.</summary>
        public static string PlayOf(ulong id) => played.TryGetValue(id, out var s) ? s : null;

        static BotSeatTypes SeatTypes
        {
            get
            {
                if (seatTypes != null) return seatTypes;
                var names = new List<KeyValuePair<string, string>>();
                foreach (var row in TypeNames)
                    if (Array.IndexOf(SwordPersona.Types, row[0]) >= 0)
                        foreach (var n in row) names.Add(new KeyValuePair<string, string>(n, row[0]));
                var unknown = new List<string>();
                seatTypes = BotSeatTypes.Read(BotPlayConfig.Args, "-botSwordTypes", BotSeatTypes.Names(names), unknown);
                if (seatTypes.Any) Debug.Log("[BotPlay] host sword: -botSwordTypes " + seatTypes);
                if (unknown.Count > 0)
                    Debug.LogWarning("[BotPlay] host sword: -botSwordTypes words not understood, left to the usual draw: " + string.Join(" ", unknown)
                                     + " (types: 돌격형 받아치기형 치고빠지기형 기회주의자 팀플레이어 생존형 과시형; levels: 초보 보통 잘함)");
                return seatTypes;
            }
        }

        /// <summary>MatchBotBrains.Sword (HostedBots.Register).</summary>
        public static IDisposable Attach(SwordFightGame game, Func<bool> live)
        {
            if (game == null) return null;
            var host = game.gameObject.AddComponent<SwordHostBots>();
            played.Clear();   // a new match's bots
            host.game = game;
            host.live = live;
            // The levels: one deck a match, shuffled, the same for both sides (slot k of white and of black alike), as
            // SwordBotRunner deals them.
            host.deck = (string[])SwordPersona.Deck.Clone();
            for (int i = host.deck.Length - 1; i > 0; i--) { int j = host.random.Next(i + 1); var t = host.deck[i]; host.deck[i] = host.deck[j]; host.deck[j] = t; }
            return host;
        }

        public void Dispose()
        {
            if (this != null) Destroy(this);
        }

        bool Live()
        {
            try { return live != null && live(); }
            catch (Exception) { return false; }
        }

        // R1128: what the brains cost the host's frames, a line every 10 s in the Player.log (HostBotCost.cs).
        static readonly string[] CostParts = { "brains" };
        HostBotCost cost;

        void Update()
        {
            if (cost != null && game != null && Live()) cost.Frame();
        }

        void FixedUpdate()
        {
            if (game == null || !Live()) return;   // (not this PC's to drive: another PC hosts)
            if (cost == null) cost = new HostBotCost("swordfight", CostParts, lapsInFixed: true);
            cost.Step();
            float dt = Time.fixedDeltaTime;
            long t = HostBotCost.Now;
            int n = 0, people = 0;
            foreach (var f in game.Fighters.Values)
            {
                if (f == null) continue;
                if (!f.Bot) { people++; continue; }
                if (f.Scripted) continue;
                n++;
                if (!brains.TryGetValue(f.Id, out var b) || b.Me != f) brains[f.Id] = b = Make(f);
                if (b.Failed) continue;
                try { b.Mind.Step(game, dt); }
                catch (Exception e)
                {
                    // One bot failing stands that bot, not the match.
                    b.Failed = true;
                    Debug.LogWarning($"[BotPlay] host sword: bot {f.Id} stopped - {e.GetType().Name}: {e.Message}\n{e.StackTrace}");
                    try { f.StopCombat(); } catch (Exception) { }
                }
            }
            cost.Lap(0, t);
            cost.Seats(n, people);
        }

        Brains Make(SwordFightPawn f)
        {
            string skill = deck[Mathf.Max(0, f.Slot) % deck.Length];
            var kinds = SwordPersona.Types;   // (round 6's play types: the default since sw15 / sw16)
            string style = kinds[random.Next(kinds.Length)];
            bool white = f.Pawn == null || f.Pawn.Team == ChessFight.Gameplay.Teams.White;
            // (the room's picks first - its settings window, BotSeatPicks.Current - then -botSwordTypes)
            if (SeatTypes.TryGetWithRoom(white, f.Slot, ChessFight.Network.BotSeatPicks.Current, true, out var pick))
            {
                if (pick.Type != null) style = pick.Type;
                if (pick.Level != null) skill = pick.Level;
            }
            var persona = SwordPersona.Of(skill, style, random);
            Debug.Log($"[BotPlay] host sword: bot {BotSeatTypes.SeatName(white, f.Slot)} - {persona.Skill} / {persona.Style}");
            played[f.Id] = persona.Skill + "/" + persona.Style;
            return new Brains
            {
                Me = f,
                Mind = new SwordBrain(f, persona, random.Next()),
            };
        }
    }
}
