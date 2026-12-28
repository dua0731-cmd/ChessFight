using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// R1155 (dy 12-28): holding somebody takes stamina, under the physics itself (RagdollPawn.GrabHold.cs, HoldTires).
    ///   how long        one that does nothing is held for 6 s with a full bar, one that struggles hard for 2 to 3 s; one that runs or leaps away is in between
    ///                   (its legs and clicks cost the captor holdDrainResist of what they did on the morning of 12-28)
    ///   nothing left    the hand opens by itself, and takes hold of nobody until the bar is back at sprintResume
    ///   again and again a captor that lets go and takes hold again gets no breath back between: the whole of it is over with the bar. So is a hold
    ///                   that comes right after somebody has struggled free
    ///   the one held    pays nothing for its clicks, and is as strong in them when it is out of breath itself
    /// Not in Sword Fight (PoseOverride). Run alone: RagdollLab.exe -batchmode -nographics -ragdollAutoTest r.txt -ragdollOnly HoldTires
    /// </summary>
    public partial class LabAutoTest
    {
        /// <summary>What the one held does.</summary>
        sealed class Resists
        {
            public string name;
            public float clicks;            // a second
            public bool away, sprint, leaps;
        }

        /// <summary>One hold, or several of the same two one after another.</summary>
        sealed class Tired
        {
            public bool caught;
            public float first = -1f;       // s until the first hold was over
            public bool struggled;          // by its own struggle (BreakFree)
            public float held;              // s held in all, until the captor was out of breath and its hands had been empty for a while
            public float gap;               // s of the longest time out of its hands after that
            public int holds;
            public float leftFirst = -1f;   // of the captor's bar when the first hold ended
            public float barAtAgain = -1f;  // of the bar when it took hold again after it had run dry
            public float own;               // of its own bar that the one held used up
            public float barDips;           // the way-out bar went back by, at the most, while it struggled
            public float barFull;           // how full that bar was at the last
            public float flung;             // m
            public string Line => string.Format(CultureInfo.InvariantCulture, "{0:0.0}초{1}", first, !caught ? "(잡히지 않음)" : first < 0f ? "(안 풀림)" : struggled ? "(버둥대서)" : "(지쳐서)");
        }

        static readonly Vector3 TiresAt = new Vector3(6f, 0f, 2f);
        const float TiresPassive = 6f, TiresPassiveOff = 0.6f, TiresStruggleLeast = 1.8f, TiresStruggleMost = 3.2f;   // s

        IEnumerator HoldTires()
        {
            var p = game.tuning.values;
            float rest = p.staminaRecoverDelay + p.sprintResume * p.climbStaminaMax / Mathf.Max(0.1f, p.climbRecover);   // s until it can take hold again
            var nothing = new Resists { name = "가만히" };
            var ways = new[]
            {
                nothing,
                new Resists { name = "반대로 걸음", away = true },
                new Resists { name = "반대로 달리며 뜀", away = true, sprint = true, leaps = true },
                new Resists { name = "초당 2번", clicks = 2f },
                new Resists { name = "초당 5번", clicks = 5f },
                new Resists { name = "초당 6번", clicks = 6f },
                new Resists { name = "초당 8번", clicks = 8f },
                new Resists { name = "초당 6번, 반대로 걸으며", clicks = 6f, away = true },
                new Resists { name = "초당 6번, 달리고 뛰며", clicks = 6f, away = true, sprint = true, leaps = true },
            };
            var runs = new List<Tired>();
            foreach (var way in ways)
            {
                var run = new Tired();
                yield return TiredOut(run, way, 1f, 9f);
                runs.Add(run);
            }
            string all = string.Join(", ", ways.Select((w, i) => $"{w.name} {runs[i].Line}"));
            Report("붙잡기 스태미나: 가만히 있으면 6초, 버둥대면 2~3초, 반대로 걷거나 뛰면 그 사이",
                runs.All(r => r.caught && r.first > 0f) && Mathf.Abs(runs[0].first - TiresPassive) < TiresPassiveOff && !runs[0].struggled
                && runs[1].first < runs[0].first - 0.3f && runs[2].first < runs[1].first - 0.3f && runs[2].first > TiresStruggleMost + 0.4f
                && runs.Skip(4).All(r => r.struggled && r.first >= TiresStruggleLeast && r.first <= TiresStruggleMost), all);
            Report("붙잡기 스태미나: 버둥대는 쪽은 스태미나가 들지 않음", new[] { 3, 4, 5, 6 }.All(i => runs[i].own < 0.005f),
                string.Join(", ", new[] { 3, 4, 5, 6 }.Select(i => $"{ways[i].name} -{runs[i].own * 100f:0.0}%")));
            Report("붙잡기 스태미나: 탈출 막대는 버둥대는 동안 뒤로 가지 않고 다 차면 풀림", runs.Skip(4).All(r => r.barDips < 0.02f && r.barFull > 0.85f) && runs[0].barFull > 0.95f,
                string.Join(", ", ways.Select((w, i) => $"{w.name} 끝에 {runs[i].barFull * 100f:0}%, 뒤로 {runs[i].barDips * 100f:0.0}%")));

            // The bar half full, and one that has just run: that much sooner.
            Tired half = new Tired(), low = new Tired(), halfMash = new Tired();
            yield return TiredOut(half, nothing, 0.5f, 9f);
            yield return TiredOut(low, nothing, 0.15f, 9f);
            yield return TiredOut(halfMash, ways[5], 0.5f, 9f);
            Report("붙잡기 스태미나: 스태미나가 적은 채로 잡으면 그만큼 일찍 놓침",
                Mathf.Abs(half.first - runs[0].first * 0.5f) < 0.4f && Mathf.Abs(low.first - runs[0].first * 0.15f) < 0.4f && halfMash.first < runs[5].first,
                $"절반에서 가만히 {half.Line}, 버둥대면 {halfMash.Line}, 15%에서 가만히 {low.Line}");

            // The same captor after the same one, over and over: it holds the key, or lets go and presses again (the meeting's trick).
            Tired key = new Tired(), taps = new Tired(), taunts = new Tired(), after = new Tired(), afterCalm = new Tired();
            yield return TiredAgain(key, nothing, _ => true, 14f);
            yield return TiredAgain(taps, nothing, t => Mathf.Repeat(t, 1.25f) < 1f, 16f);                       // lets go for a quarter of a second, every second
            yield return TiredAgain(taunts, ways[5], t => Mathf.Repeat(t, 1.45f) < 1.2f, 16f);                   // the same with one that struggles, before it is out
            yield return TiredAgain(after, ways[5], _ => true, 16f);                                             // goes on after one that has struggled free
            yield return TiredAgain(afterCalm, new Resists { name = "", clicks = 6f }, _ => true, 16f, true);     // and that one does nothing any more
            string again = $"키를 누르고 있으면 {key.held:0.0}초 잡고 {key.gap:0.0}초 못 잡음, 1초마다 뗐다 누르면 모두 {taps.held:0.0}초({taps.holds}번)와 {taps.gap:0.0}초, "
                           + $"버둥대는 상대를 뗐다 누르면 모두 {taunts.held:0.0}초({taunts.holds}번)와 {taunts.gap:0.0}초, 버둥대서 풀려난 상대를 바로 다시 잡으면 모두 {after.held:0.0}초({after.holds}번)와 {after.gap:0.0}초, "
                           + $"그 상대가 두 번째에는 가만히 있으면 {afterCalm.held:0.0}초({afterCalm.holds}번)와 {afterCalm.gap:0.0}초, 풀려났을 때 남은 스태미나 {after.leftFirst * 100f:0}%";
            var chain = new[] { key, taps, taunts, after, afterCalm };
            Report("붙잡기 스태미나: 바닥나면 손이 풀리고 30%까지 차야 다시 잡음",
                chain.All(r => r.caught && r.gap > rest - 0.15f) && key.gap < rest + 0.6f && Mathf.Abs(key.barAtAgain - p.sprintResume) < 0.05f,
                again + $", 다시 잡을 때의 스태미나 {key.barAtAgain * 100f:0}%");
            Report("붙잡기 스태미나: 뗐다 누르거나 풀려난 상대를 다시 잡아도 계속 붙잡아 둘 수 없음",
                taps.held < TiresPassive + 0.6f && taunts.held < TiresPassive && after.held < TiresPassive && afterCalm.held < TiresPassive + 0.6f && taps.holds > 2 && taunts.holds > 1 && after.holds > 1, again);

            // Out of breath itself, the one held struggles as hard as ever.
            var dry = new Tired();
            yield return TiredOut(dry, ways[5], 1f, 9f, heldBar: 0f);
            Report("붙잡기 스태미나: 숨이 찬 채 잡혀도 버둥대는 힘은 같음", dry.struggled && Mathf.Abs(dry.first - runs[5].first) < 0.5f, $"스태미나 0%로 잡히면 {dry.Line}, 100%면 {runs[5].Line}");

            // Sword Fight is locked: there a hold takes nothing.
            var captor = Spawn(TiresAt, Vector3.forward, "검술-잡는쪽");
            var other = Spawn(TiresAt + Vector3.forward * 1.05f, Vector3.back, "검술-잡힌쪽");
            captor.PoseOverride = other.PoseOverride = _ => null;
            yield return Sim(0.8f);
            float bar = -1f, least = 1f;
            yield return Sim(9f, () =>
            {
                Drive(captor, Vector3.forward * 0.15f, grab: true);
                Drive(other, Vector3.zero);
                if (captor.GripAgeOn(other) < 0f) return;
                if (bar < 0f) bar = captor.Stamina;
                least = Mathf.Min(least, captor.Stamina);
            });
            Report("붙잡기 스태미나: 검술 대결은 전과 같음", bar > 0.99f && least > 0.99f && captor.GripAgeOn(other) > 6f, $"{captor.GripAgeOn(other):0.0}초 붙잡고 스태미나 {least * 100f:0}%");
            yield return Clear();
        }

        /// <summary>One hold: the captor stands and hauls the other way when the one held goes away from it. <paramref name="bar"/>: of the captor's stamina as it begins.</summary>
        IEnumerator TiredOut(Tired run, Resists way, float bar, float limit, float heldBar = 1f)
        {
            yield return Clear();
            var captor = Spawn(TiresAt, Vector3.forward, "잡는쪽");
            var held = Spawn(TiresAt + Vector3.forward * 1.05f, Vector3.back, "잡힌쪽");
            yield return TiresTakes(run, captor, held, bar, heldBar);
            if (!run.caught) yield break;
            float t = 0f, next = 0f, leap = 0.3f, shown = 0f, own = held.Stamina;
            int escapes = held.Escapes, gone = 0;
            Vector3 outAt = held.Hips.position;
            yield return Steps(limit, () => run.first >= 0f, () =>
            {
                bool click = way.clicks > 0f && t >= next, jump = way.leaps && t >= leap;
                if (click) next += 1f / way.clicks;
                if (jump) leap += 0.7f;
                Drive(captor, way.away ? Vector3.back * 0.5f : Vector3.forward * 0.12f, grab: true);
                Drive(held, way.away ? Vector3.forward : Vector3.zero, shove: click, jump: jump, sprint: way.sprint);
                float now = held.EscapeProgress;
                if (captor.GripAgeOn(held) >= 0f)
                {
                    if (way.clicks > 3f) run.barDips = Mathf.Max(run.barDips, shown - now);
                    shown = now;
                    run.leftFirst = captor.Stamina;
                    outAt = held.Hips.position;
                    gone = 0;
                }
                else if (held.Escapes > escapes || ++gone > 6)
                {
                    run.first = t;
                    run.struggled = held.Escapes > escapes;
                }
                t += Dt;
            });
            run.barFull = shown;
            run.own = own - held.Stamina;
            yield return Sim(1.2f, () =>
            {
                Drive(captor, Vector3.zero);
                Drive(held, Vector3.zero);
                run.flung = Mathf.Max(run.flung, Flat(held.Hips.position - outAt).magnitude);
            });
            yield return Clear();
        }

        /// <summary>The captor stands before the other one, hand out, until it has it; its bar is then set.</summary>
        IEnumerator TiresTakes(Tired run, RagdollPawn captor, RagdollPawn held, float bar, float heldBar = 1f)
        {
            yield return Sim(0.8f);
            float has = 0f;
            yield return Steps(4f, () => has >= 0.1f, () =>
            {
                Drive(captor, Vector3.forward * 0.25f, grab: true);
                Drive(held, Vector3.zero);
                has = captor.GripAgeOn(held) >= 0f ? has + Dt : 0f;
            });
            run.caught = has >= 0.1f;
            float most = game.tuning.values.climbStaminaMax;
            if (heldBar < 0.999f) held.SpendStamina((held.Stamina - heldBar) * most);
            if (bar < 0.999f) captor.SpendStamina((captor.Stamina - bar) * most);
        }

        /// <summary>
        /// The captor goes after the same one again and again; <paramref name="key"/> says when it has the grab key down (s since it first had it). How long it has it in all
        /// until it is out of breath, and how long it then has nobody. The one held walks nowhere: only what it does in the hand counts here.
        /// </summary>
        IEnumerator TiredAgain(Tired run, Resists way, Func<float, bool> key, float limit, bool calmLater = false)
        {
            yield return Clear();
            var captor = Spawn(TiresAt, Vector3.forward, "잡는쪽");
            var held = Spawn(TiresAt + Vector3.forward * 1.05f, Vector3.back, "잡힌쪽");
            yield return TiresTakes(run, captor, held, 1f);
            if (!run.caught) yield break;
            float t = 0f, next = 0f, since = 0f, out0 = 0f;
            bool had = true, dry = false, over = false;
            int escapes = held.Escapes;
            run.holds = 1;
            yield return Steps(limit, () => over, () =>
            {
                bool has = captor.GripAgeOn(held) >= 0f;
                Vector3 to = Flat(held.Hips.position - captor.Hips.position);
                bool click = has && way.clicks > 0f && since >= next && !(calmLater && held.Escapes > escapes);
                if (click) next = since + 1f / way.clicks;
                Drive(captor, to.magnitude > 0.75f ? to.normalized * Mathf.Clamp(to.magnitude, 0.4f, 1f) : to.normalized * 0.12f, grab: key(t));
                Drive(held, Vector3.zero, shove: click);
                since += Dt;
                if (has)
                {
                    if (!dry) run.held += Dt;
                    if (!had)
                    {
                        if (dry) { run.gap = out0; run.barAtAgain = captor.Stamina; over = true; }
                        else run.holds++;
                        since = next = 0f;
                    }
                }
                else
                {
                    if (had)
                    {
                        out0 = 0f;
                        if (run.first < 0f) { run.first = t; run.leftFirst = captor.Stamina; run.struggled = held.Escapes > escapes; }
                    }
                    out0 += Dt;
                    if (captor.Exhausted) dry = true;
                }
                had = has;
                t += Dt;
            });
            if (!over) run.gap = out0;
            yield return Clear();
        }
    }
}
