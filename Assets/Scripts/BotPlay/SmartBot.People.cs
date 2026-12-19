using UnityEngine;

namespace ChessFight.BotPlay
{
    // The bots' results fitted to people's logs (2026-12-14, human_ref/PEOPLE_FIT_SPEC.md section 3): under -botPeople
    // (world.People set) the execution numbers come from the bot's experience of the kind of obstacle at hand
    // (BotPeople) instead of its persona's skill, and Caution adds nothing: a newcomer is bold and loose, not careful.
    // Off (world.People null) nothing here runs and P stays the persona.
    public sealed partial class SmartBot
    {
        BotPersona baseP;
        bool basePSet;
        int peopleKind = -2, peopleDepth;

        void PeopleTune(GardenStage stage)
        {
            var people = world.People;
            if (people == null) return;
            if (!basePSet) { basePSet = true; baseP = P; }
            int kind = BotPeople.KindOf(stage);
            float e = people.Start(baseP.Skill) + (kind >= 0 ? Memory.TriesOf(BotPeople.Kinds[kind]) : 0);
            float s = people.Skill(e);
            P = people.Blend(baseP, kind, s);
            peopleDepth = people.Depth(kind, s);
            if (kind == peopleKind) return;
            peopleKind = kind;
            if (kind >= 0)
                world.Line("people_skill")?.S("bot", Name).S("kind", BotPeople.Kinds[kind]).F("e", e, "0.#").F("s", s, "0.###")
                     .F("timing", P.TimingNoise, "0.###").F("fumble", P.Fumble, "0.###").F("margin", P.Margin, "0.###")
                     .F("height_margin", P.HeightMargin, "0.###").I("depth", peopleDepth).End();
        }

        float CautionAt(string key) => world.People != null ? 0f : Memory.Caution(key);

        // The boat plan's slack (m taken off the landing room each side of a deck's middle, 3 m less 1.2): twice the
        // margin, floored at -.3 (a landing at most 2.1 m from the middle). Under the switch no floor (PEOPLE_FIT_SPEC.md
        // section 7.3): a margin of -1.6 lets the plan take a landing up to 2 m past the deck's end - a jump at a window
        // that only just looks open, as people make. The emergency jump before the tunnel takes -.35 or the plan's, the wider.
        float PlanSlack(string key)
        {
            float s = Margin(key) * 2f;
            return world.People != null ? s : Mathf.Max(-.3f, s);
        }

        float EmergencySlack(string key) => world.People != null ? Mathf.Min(-.35f, Margin(key) * 2f) : -.35f;

        // The margin under the switch, which may be below zero: the longer it has waited, the less it keeps. A margin
        // above zero keeps today's shares (.55 past its patience, .2 past twice); one at or below zero loses at most
        // .04 s more (a share of .05 s), so the margin's own number, not the wait, says how bold a newcomer is.
        float PeopleMargin()
        {
            float m = P.Margin, w = Waited;
            float give = w > P.Patience * 2f ? .8f : w > P.Patience ? .45f : 0f;
            return m - give * Mathf.Max(m, .05f);
        }
    }
}
