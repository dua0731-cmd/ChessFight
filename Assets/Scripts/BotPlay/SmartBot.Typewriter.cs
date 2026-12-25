using System.Collections.Generic;
using ChessFight.Network;
using ChessFight.ProtectKing;
using ChessFight.RagdollLab;
using UnityEngine;

namespace ChessFight.BotPlay
{
    // The royal library's memory typewriter (TypewriterStairs, the study's 4th beat): five rows of round keys (1.4 m round,
    // 2.8 m a row on, each row 0.32 m over the one before) from the approach floor up to the typewriter's inner sill. A row
    // is crossed on the one key its clue names - the five clues stand along the route before it; any other key, or the
    // keyboard's bed between them, throws the pawn back at 12 m/s. A person reads the clues on the way and steps on those
    // keys; the bot is told the same answer (TypewriterStairs.IsSafe: as one who read the clues) and walks at the named key
    // of the first row ahead of it, hopping up when that key's rim is near. Named keys of two rows in a row always sit side
    // by side, half a key over (TypewriterMemory.Generate). At a walk, not a sprint: a sprint reaches its own key's rim
    // before the next hop is ready. Without this every bot walked into the keys and was thrown back until the net moved it
    // on (m3002, 12-18: 12 rescues a match).
    public sealed partial class SmartBot
    {
        sealed class Typewriter
        {
            public TypewriterStairs Stairs;
            public readonly Transform[] Keys = new Transform[TypewriterMemory.KeyCount];
            public readonly int[] Named = new int[TypewriterMemory.RowCount];
        }

        const float KeyRound = 1.4f, KeyHalf = .15f, KeyHopAt = .75f, KeyBefore = 8f, KeyPast = 1.8f;
        static readonly List<Typewriter> typewriters = new List<Typewriter>();
        static float typewritersAt = -999f;
        // The shared clock is in Unix seconds. Narrowing it to float can put the next jump 64 s away.
        double keyJumpReady, keyMovedAt, keyBackUntil;
        Vector3 keyFrom, keyBack;
        public int KeyHops, KeyFrames;

        static void FindTypewriters()
        {
            if (Time.time - typewritersAt < 2f && Time.time >= typewritersAt) return;
            typewritersAt = Time.time;
            typewriters.Clear();
            var all = Object.FindObjectsByType<TypewriterStairs>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            if (all.Length == 0) return;
            var keys = Object.FindObjectsByType<TypewriterKey>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            foreach (var stairs in all)
            {
                var tw = new Typewriter { Stairs = stairs };
                foreach (var key in keys)
                {
                    // ("Key r-c": row r, column c; its index in the typewriter's own order: RowStart(r) + c)
                    string n = key.name;
                    if (n.Length != 7 || !n.StartsWith("Key ") || n[5] != '-') continue;
                    int r = n[4] - '0', c = n[6] - '0';
                    if (r < 0 || r >= TypewriterMemory.RowCount || c < 0 || c >= TypewriterMemory.RowLength(r)) continue;
                    var owner = key.GetComponentInParent<TypewriterStairs>();
                    if (owner != null && owner != stairs) continue;
                    int i = TypewriterMemory.RowStart(r) + c;
                    if (tw.Keys[i] == null || (owner == stairs)) tw.Keys[i] = key.transform;
                }
                bool whole = true;
                for (int r = 0; r < TypewriterMemory.RowCount && whole; r++)
                {
                    tw.Named[r] = -1;
                    for (int c = 0; c < TypewriterMemory.RowLength(r); c++)
                    {
                        int i = TypewriterMemory.RowStart(r) + c;
                        if (tw.Keys[i] == null) { whole = false; break; }
                        if (stairs.IsSafe(i)) tw.Named[r] = i;
                    }
                    if (tw.Named[r] < 0) whole = false;
                }
                if (whole) typewriters.Add(tw);
            }
        }

        // At a typewriter: the input to its named keys (true), else false (the route on).
        bool TypewriterStep(RagdollPawn pawn, out PawnInput input)
        {
            input = default;
            FindTypewriters();
            if (typewriters.Count == 0) return false;
            var hips = pawn.Hips.position;
            Typewriter tw = null;
            float best = float.MaxValue;
            foreach (var t in typewriters)
            {
                if (t.Keys[0] == null || t.Keys[18] == null) continue;
                float d = (t.Keys[0].position - hips).sqrMagnitude;
                if (d < best) { best = d; tw = t; }
            }
            if (tw == null) return false;
            // its rows' way on: row 0's first key to row 4's first key
            Vector3 a = tw.Keys[0].position, axis = Flat(tw.Keys[18].position - a);
            float len = axis.magnitude;
            if (len < 1f) return false;
            axis /= len;
            var side = Vector3.Cross(Vector3.up, axis);
            float along = Vector3.Dot(Flat(hips - a), axis), across = Vector3.Dot(Flat(hips - a), side);
            if (along < -KeyBefore || along > len + KeyPast || Mathf.Abs(across - Vector3.Dot(Flat(tw.Keys[2].position - a), side)) > 10f) return false;
            if (Mathf.Abs(hips.y - a.y) > 4f) return false;
            // the first row whose named key is still ahead of it; past the last, on over the sill
            Vector3 goal;
            float top = -1f;
            int row = -1;
            for (int r = 0; r < TypewriterMemory.RowCount; r++)
            {
                var k = tw.Keys[tw.Named[r]].position;
                if (Vector3.Dot(Flat(k - a), axis) > along + .6f) { row = r; goal = k; top = k.y + KeyHalf; break; }
            }
            if (row < 0) goal = tw.Keys[tw.Named[TypewriterMemory.RowCount - 1]].position + axis * (KeyRound + 1.4f);
            else goal = tw.Keys[tw.Named[row]].position;
            var to = Flat(goal - hips);
            float d2 = to.magnitude;
            var dir = d2 > .05f ? to / d2 : axis;
            input.move = dir;
            input.aim = dir;
            input.sprint = false;
            KeyFrames++;
            Intent = row < 0 ? "타자기 넘기" : "타자기 건반 밟기";
            // (up onto the named key when its rim is near: each row is 0.32 m over the one before; and off the last row onto
            // the sill by a hop too - walked, a foot found the bed between the round key and the sill's straight edge and the
            // typewriter threw the bot back: 58 of 60 throws at the last row, lib3)
            float rim = d2 - KeyRound;
            bool hop = row >= 0 ? rim < KeyHopAt && top - (hips.y - HipHeight) > .1f : false;
            if (row < 0)
            {
                float lastRim = Vector3.Dot(Flat(tw.Keys[tw.Named[TypewriterMemory.RowCount - 1]].position - a), axis) + KeyRound - along;
                hop = lastRim > .05f && lastRim < KeyHopAt;
            }
            // A foot caught between two keys may never report ground while pressed against the next rim.
            // Step back towards the key we came from, then line up and jump again with the normal input.
            if (T < keyMovedAt) keyJumpReady = keyBackUntil = T;
            if ((hips - keyFrom).sqrMagnitude > .0225f || T < keyMovedAt || T - keyMovedAt > 1.5)
            {
                keyFrom = hips;
                keyMovedAt = T;
            }
            if (T - keyMovedAt > .8)
            {
                keyMovedAt = T;
                if (!pawn.Grounded)
                {
                    int previous = row < 0 ? TypewriterMemory.RowCount - 1 : row - 1;
                    keyBack = previous < 0 ? -axis : Flat(tw.Keys[tw.Named[previous]].position - hips).normalized;
                    keyBackUntil = T + .28;
                }
                else if (rim < KeyHopAt) hop = true;
            }
            if (T < keyBackUntil)
            {
                input.move = keyBack;
                return true;
            }
            if (hop && pawn.Grounded && T >= keyJumpReady)
            {
                input.jump = true;
                // (R1149: a real match's clock is too big for a float - up to a minute without a hop, or no wait at all)
                keyJumpReady = T < 1e6 ? (double)(float)((float)T + .6f) : T + .6;
                KeyHops++;
            }
            return true;
        }
    }
}
