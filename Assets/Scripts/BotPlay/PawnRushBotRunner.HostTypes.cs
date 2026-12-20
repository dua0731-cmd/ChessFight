using System.Collections.Generic;
using UnityEngine;

namespace ChessFight.BotPlay
{
    // R1124 follow-up (user 12-20 "스위치 만들어", then "방 생성에서 방 설정 누르면 봇 성격 고르는 걸로 해서 만들어"): the room's
    // picks (its settings window's bot page, BotSeatPicks.Current) or -botTypes on a real match's host (BotSeatTypes) - a bot
    // seat's play type (the seven of .Mind.cs: 승부사 winner, 훼방꾼 troll, 안전주의자 safe, 뉴비 newcomer, 장난꾸러기 goof, 다혈질 hothead,
    // 따라쟁이 follower) and its level. A named type is set as the bot's mind at once (MindOf keeps it), and the persona under
    // it is made to match, as the usual draw leans it (play-types.md "Type": careful - safe, follower, newcomer; rusher -
    // winner, hothead; troublemaker - troll, goof), with the social kind that fits (a troll hunts, a hothead holds a grudge,
    // a newcomer keeps clear). A newcomer with no level given is a novice. A level alone keeps the drawn style and social.
    // Hosted only: the measured bot runs keep their own draw. Kept apart from .Mind.cs (bot-cloud's) so a sync merges clean.
    public sealed partial class PawnRushBotRunner
    {
        static BotSeatTypes hostTypes;

        static BotSeatTypes HostTypes
        {
            get
            {
                if (hostTypes != null) return hostTypes;
                var names = new List<KeyValuePair<string, string>>();
                foreach (var t in MindTypes)
                {
                    names.Add(new KeyValuePair<string, string>(t.Id, t.Id));
                    names.Add(new KeyValuePair<string, string>(t.Ko, t.Id));
                }
                var unknown = new List<string>();
                hostTypes = BotSeatTypes.Read(BotPlayConfig.Args, "-botTypes", BotSeatTypes.Names(names), unknown);
                if (hostTypes.Any) Debug.Log("[BotPlay] host: -botTypes " + hostTypes);
                if (unknown.Count > 0)
                    Debug.LogWarning("[BotPlay] host: -botTypes words not understood, left to the usual draw: " + string.Join(" ", unknown)
                                     + " (types: " + string.Join(" ", System.Array.ConvertAll(MindTypes, t => t.Ko)) + "; levels: 초보 보통 잘함)");
                return hostTypes;
            }
        }

        static MindType MindTypeById(string id)
        {
            foreach (var t in MindTypes) if (t.Id == id) return t;
            return null;
        }

        static string StyleForType(string id) =>
            id == "winner" || id == "hothead" ? "rusher" : id == "troll" || id == "goof" ? "troublemaker" : "careful";

        static string SocialForType(string id)
        {
            switch (id)
            {
                case "troll": return "hunter";
                case "hothead": return "returner";
                case "follower": return "answerer";
                case "goof": return "joker";
                case "newcomer": return "novice";
                default: return "racer";   // (winner, safe: they race and hardly touch anyone)
            }
        }

        // The host's pick for a bot seat, if any: the persona remade to fit, and the play type to set (or null).
        MindType HostTyped(ref BotPersona persona, int team, int slot)
        {
            // (the room's picks first - its settings window, BotSeatPicks.Current - then -botTypes)
            if (!HostTypes.TryGetWithRoom(team == ChessFight.Gameplay.Teams.White, slot, ChessFight.Network.BotSeatPicks.Current, false, out var pick)) return null;
            var type = pick.Type != null ? MindTypeById(pick.Type) : null;
            string skill = pick.Level ?? (type != null && type.Id == "newcomer" ? "novice" : persona.Skill);
            string style = type != null ? StyleForType(type.Id) : persona.Style;
            string social = type != null ? SocialForType(type.Id) : persona.Social;
            var p = BotPersona.Make(skill, style);
            // (the same draw ForSlot gives the seat's social numbers)
            BotPersona.WithSocial(ref p, social, new System.Random(seed * 101 + team * 7919 + slot * 13 + 1));
            persona = p;
            return type;
        }

        // As MindOf would make it, with the host's type.
        void HostSetMind(Bot b, MindType type)
        {
            if (type == null) return;
            minds[b] = new Mind { Type = type, R = new System.Random(seed * 977 + b.Index * 4099 + 17), WatchLeft = 2 };
        }
    }
}
