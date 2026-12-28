using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// R1155 (12-24): the two ways out of a grab (RagdollTuning.struggleByForce) under the physics itself, one after the other: by
    /// repulsion and by count. What the lab before September got wrong is what is looked for: free after a click or two, never
    /// free however hard one mashes, flung across the room on getting out, the grip snapping by itself.
    /// The struggle alone: that the captor runs out of breath meanwhile (12-28) is switched off here and looked at in LabAutoTest.HoldTires.cs.
    ///
    ///   RagdollLab.exe -batchmode -nographics -ragdollAutoTest &lt;file&gt; -ragdollOnly StruggleTwoWays
    /// </summary>
    public partial class LabAutoTest
    {
        sealed class Mashed
        {
            public bool caught, snapped;        // every captor had hold; the grip was gone without an escape
            public float free = -1f;            // s from the first click, -1 never
            public float lostAt;                // s from the first click, when the grip went by itself
            public int clicks;
            public float flung, highest, back;  // m: the escaped one's way on the flat in the 1.5 s after, its hips' height, the captors' way
            public string Line(string what) => string.Format(CultureInfo.InvariantCulture, "{0} {1}", what,
                !caught ? "잡히지 않음" : snapped ? string.Format(CultureInfo.InvariantCulture, "손이 저절로 풀림({0:0.0}초)", lostAt) : free < 0f ? $"못 빠져나감({clicks}번)" :
                string.Format(CultureInfo.InvariantCulture, "{0:0.0}초/{1}번(튕김 {2:0.0} m)", free, clicks, flung));
        }

        IEnumerator StruggleTwoWays()
        {
            var p = game.tuning.values;
            float way = p.struggleByForce, drain = p.holdDrain;
            p.holdDrain = 0f;
            foreach (bool byForce in new[] { true, false })
            {
                p.struggleByForce = byForce ? 1f : 0f;
                var alone = new List<Mashed>();
                var lines = new List<string>();
                foreach (float rate in new[] { 5f, 6f, 8f, 10f, 12f })
                    foreach (bool all in new[] { false, true })
                    {
                        var run = new Mashed();
                        yield return Mash(run, 1, rate, all, 9f);
                        alone.Add(run);
                        lines.Add(run.Line($"초당 {rate:0}번{(all ? " 당기며 점프" : "")}"));
                    }
                Mashed idle = new Mashed(), slow = new Mashed(), two = new Mashed(), three = new Mashed(), left = new Mashed();
                yield return Mash(idle, 1, .001f, false, 1.5f);           // one click, then nothing
                yield return Mash(slow, 1, 1f / .6f, true, 12f);
                yield return Mash(two, 2, 6f, false, 12f);
                yield return Mash(three, 3, 6f, false, 14f);
                yield return Mash(left, 2, 6f, false, 12f, letGoAt: 2f);   // the second captor lets go after 2 s of it
                lines.Add(idle.Line("한 번만 누름"));
                lines.Add(slow.Line("0.6초에 한 번"));
                lines.Add(two.Line("둘에게 잡힘"));
                lines.Add(three.Line("셋에게 잡힘"));
                lines.Add(left.Line("둘 중 한 명이 2초 뒤 놓음"));
                var everyone = alone.Concat(new[] { two, three, left }).ToArray();
                float soonest = alone.Min(r => r.free), latest = alone.Max(r => r.free);
                string sum = $"한 명에게서 {soonest:0.0}~{latest:0.0}초, 가장 멀리 튕김 {everyone.Max(r => r.flung):0.0} m, 골반 최고 {everyone.Max(r => r.highest):0.00} m, "
                             + $"잡은 쪽 밀려남 {everyone.Max(r => r.back):0.0} m. " + string.Join(", ", lines);
                if (!byForce) { Info("붙잡기 탈출, 연타 수 방식 (비교용)", sum); continue; }
                bool held = idle.caught && !idle.snapped && idle.free < 0f && slow.caught && !slow.snapped && slow.free < 0f;
                Report("붙잡기 탈출, 반발력 방식: 한 명에게서 고르게 2~3초, 한 번에 풀리거나 영영 안 풀리지 않음",
                    held && everyone.All(r => r.caught && !r.snapped) && soonest >= 1.7f && latest <= 3.3f, sum);
                Report("붙잡기 탈출, 반발력 방식: 여럿이면 더 오래, 한 명이 놓으면 그만큼 빨리",
                    two.free > 3.7f && three.free > two.free + .8f && left.free > 2.2f && left.free < two.free - .8f, sum);
                Report("붙잡기 탈출, 반발력 방식: 풀릴 때 날아가지 않음",
                    everyone.All(r => r.flung < 4f && r.highest < 1.7f && r.back < 3f), sum);
            }
            p.struggleByForce = way;
            p.holdDrain = drain;
        }

        /// <summary>One pawn held by <paramref name="captors"/> around it, clicking <paramref name="rate"/> times a second until it is
        /// free or <paramref name="limit"/> s are over. <paramref name="all"/>: pulling away and jumping with every click; the captors
        /// haul the other way then, as people do, or the two would run off together and over the floor's edge.</summary>
        IEnumerator Mash(Mashed run, int captors, float rate, bool all, float limit, float letGoAt = -1f)
        {
            yield return Clear();
            Vector3 middle = new Vector3(6f, 0f, 2f);
            var victim = Spawn(middle, Vector3.forward, "잡힌쪽");
            var holders = new RagdollPawn[captors];
            var from = new Vector3[captors];
            for (int i = 0; i < captors; i++)
            {
                from[i] = Quaternion.Euler(0f, i * 120f, 0f) * Vector3.forward;
                holders[i] = Spawn(middle + from[i] * 1.05f, -from[i], "잡는쪽");
            }
            int before = victim.Escapes;
            // take hold first: all of them, and for a moment
            float t = 0f, held = 0f;
            yield return Steps(5f, () => held >= .3f, () =>
            {
                t += Dt;
                for (int i = 0; i < captors; i++) Drive(holders[i], -from[i] * (t < .8f ? .3f : .12f), grab: t > .3f);
                Drive(victim, Vector3.zero);
                held = victim.BeingHeld && holders.All(h => h.HoldingPawn(out _)) ? held + Dt : 0f;
            });
            run.caught = held >= .3f;
            if (!run.caught) yield break;
            float since = 0f, next = 0f;
            Vector3 outAt = victim.Hips.position;
            var stood = holders.Select(h => h.Hips.position).ToArray();
            int gone = 0;
            yield return Steps(limit, () => run.free >= 0f || run.snapped, () =>
            {
                bool click = since >= next;
                if (click) { next += 1f / rate; run.clicks++; }
                for (int i = 0; i < captors; i++)
                    Drive(holders[i], from[i] * (all ? .5f : -.12f), grab: !(letGoAt >= 0f && i == captors - 1 && since >= letGoAt));
                Drive(victim, all ? -from[0] : Vector3.zero, shove: click, jump: click && all);
                run.highest = Mathf.Max(run.highest, victim.Hips.position.y);
                outAt = victim.Hips.position;
                for (int i = 0; i < captors; i++) stood[i] = holders[i].Hips.position;
                if (victim.Escapes > before) run.free = since;
                else if (!victim.BeingHeld && ++gone > 30) { run.snapped = true; run.lostAt = since; }
                else if (victim.BeingHeld) gone = 0;
                since += Dt;
            });
            if (run.free < 0f) yield break;
            // (everybody's hands off the keys from here on: what is measured is the throw, not a run)
            yield return Sim(1.5f, () =>
            {
                for (int i = 0; i < captors; i++) Drive(holders[i], Vector3.zero);
                Drive(victim, Vector3.zero);
                run.flung = Mathf.Max(run.flung, Flat(victim.Hips.position - outAt).magnitude);
                run.highest = Mathf.Max(run.highest, victim.Hips.position.y);
                for (int i = 0; i < captors; i++) run.back = Mathf.Max(run.back, Flat(holders[i].Hips.position - stood[i]).magnitude);
            });
            yield return Clear();
        }

        /// <summary>Sim, over as soon as <paramref name="done"/> says so.</summary>
        IEnumerator Steps(float seconds, Func<bool> done, Action perStep)
        {
            for (int i = Mathf.CeilToInt(seconds / Dt); i > 0 && !done(); i--)
            {
                perStep();
                yield return new WaitForFixedUpdate();
                foreach (var pawn in RagdollPawn.All)
                    if (!pawn.IsFinite()) allFinite = false;
            }
        }
    }
}
