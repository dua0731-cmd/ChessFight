using System.Collections.Generic;
using UnityEngine;
using T = ChessFight.PawnRush.KnightStablesTimes;

namespace ChessFight.PawnRush
{
    // Zone 1's six hands as rigged people (12-13, R1072 Z1; the zone session: "구역 1 일꾼 여섯은 ... 가져와 자리에 놓고 동작을
    // 붙여라"). The portrait gallery's rigged bodies are used as they are, from their own Resources folder (not copied, not
    // changed): ArtSource/PawnRush/PortraitGalleryModels/pg_rig.py writes them, PortraitGalleryPerson plays their clips on the
    // obstacle clock (ObstacleClock.Now, the same on every PC), so a hand's motion is a function of the device's own time:
    //
    //   KS hand with a broom (4, the loft's hatches)  pg_rig_knight_worker: "push" through each broom stroke (the weight onto
    //                                                 the front leg, leaning into the pole, the rebound), "idle" between.
    //   KS hand (the lower / upper pile) (2)          pg_rig_rook_worker: "lift" (crouch and up) as a column is taken, "raise"
    //                                                 then "hold_up" while a bale is held up red over its spot (HayLift), the
    //                                                 next "raise" between bales, "set_down" as the last one falls.
    //
    // The builder's still figure (a cylinder and a ball, M_StablesFigure) stays where it is, its renderers off; the person
    // stands on its feet, facing its work. A picture only: no collider, the devices and the judgment are the builder's.
    public static class KnightStablesPeople
    {
        const string Folder = "PortraitGallery/Models/People/";
        const string MaterialFolder = "PortraitGallery/Materials/";

        // Off: the still figures (a switch for comparing).
        public static bool Enabled = true;

        public static int Made { get; private set; }

        // R1072 12-18 (the user, picture 2: "기물 지워 줄 것" · "아래 더미 일꾼만"): the lower pile's hand is not shown. True: as
        // before.
        public static bool LowerPileHand = false;

        // `pole`, `poleLook`: the long pole model the broom hands' handles are made of (the tack wall groom's shaft,
        // Z3_A24); null: a plain cylinder.
        public static void Make(Transform content, GameObject pole = null, Material poleLook = null)
        {
            Made = 0;
            if (!Enabled || content == null) return;
            var brooms = new List<Transform>();
            for (int i = 0; i < T.HatchZ.Length; i++) brooms.Add(Find(content, "KS hand's broom " + (i + 1)));
            var broomHands = FindAll(content, "KS hand with a broom");
            for (int i = 0; i < broomHands.Count && i < T.HatchZ.Length; i++)
            {
                var host = broomHands[i];
                var at = brooms[i] != null ? brooms[i].position : host.position + content.right;
                var p = Person(host, "knight_worker", at);
                if (p == null) return;
                int hatch = i;
                p.Hold("push");
                p.Drive = t => BroomHand(hatch, t);
                // R1072 12-18 (the user: "기물이랑 빗자루 애니메이션을 자연스럽게" · "손 위치를 다시 맞출 것"): his hands on the
                // handle, the handle from the broom's head to his hands, him stepping with the strokes
                if (brooms[i] != null) KnightStablesBroomHand.Make(content, hatch, brooms[i], p, pole, poleLook);
            }
            for (int pile = 0; pile < 2; pile++)
            {
                var host = Find(content, pile == 0 ? "KS hand (the lower pile)" : "KS hand (the upper pile)");
                if (host == null) continue;
                if (pile == 0 && !LowerPileHand)
                {
                    // R1072 12-18 (the user, with a picture of him: "기물 지워 줄 것" · "아래 더미 일꾼만"): nobody stands
                    // there; the bales are thrown back onto the lower pile as before (HayPiles), with no one seen throwing.
                    foreach (var r in host.GetComponentsInChildren<Renderer>(true)) r.forceRenderingOff = true;
                    continue;
                }
                // facing the loose columns of his pile (the builder's frame: x east, z north)
                float z = (pile == 0 ? KnightStablesBuilder.Pile1Z : KnightStablesBuilder.Pile2Z) + T.HayLoose * T.BaleD * .5f;
                var at = content.TransformPoint(new Vector3((KnightStablesBuilder.InX0 + KnightStablesBuilder.InX1) * .5f, 0f, z));
                var p = Person(host, "rook_worker", at);
                if (p == null) return;
                int which = pile;
                p.Hold("raise");
                p.Hold("set_down");
                p.Drive = t => PileHand(which, t);
            }
            Debug.Log("[나이트 마구간 입히기] 움직이는 일꾼 " + Made + "명 (구역 1: 빗자루 · 건초 더미)");
        }

        // The broom hand of hatch i: "push" from a quarter second before each stroke to 0.95 s after it - the wind-up
        // (0 - 0.3 s of the clip), the slide while the broom sweeps (0.3 - 2.3 s squeezed into the 0.5 s stroke), the
        // rebound and standing (2.3 - 2.9 s); "idle" the rest of the cycle.
        static (string, float) BroomHand(int i, double t)
        {
            float u = (float)T.Mod(t - T.HatchAt[i], T.HatchCycle) - T.Creak;
            // R1072 (12-18 Steam test): the idle's time reduced in double first - online the clock is the Steam clock
            // (~1.8e9 s), which a float holds only in 128 s steps (the idle stood still); the same offline in the first hour
            (string, float) pose = ("idle", (float)T.Mod(t, 3600.0));
            foreach (float s in T.Sweeps)
            {
                float k = u - s;
                if (k < -.25f || k >= T.Stroke + .45f) continue;
                float clip = k < 0f ? .3f * (k + .25f) / .25f
                           : k < T.Stroke ? .3f + 2f * (k / T.Stroke)
                           : 2.3f + .6f * ((k - T.Stroke) / .45f);
                pose = ("push", clip);
            }
            return pose;
        }

        // The hand of pile p (KnightStablesTimes.HayColumn's clock): the crouch of "lift" (0.62 - 0.78 s into it) as each
        // column is taken, the bale held over the head through each throw.
        static (string, float) PileHand(int p, double t)
        {
            float u = (float)T.Mod(t - T.HayAt[p], T.HayCycle);
            foreach (float take in T.HayTake)
                if (u >= take - .6f && u < take + .76f) return ("lift", u - take + .6f);
            var backs = T.HayThrow;
            int last = backs.Length - 1;
            if (u >= backs[0] - .6f && u < backs[0]) return ("raise", u - backs[0] + .6f);
            for (int j = 0; j <= last; j++)
            {
                float b = backs[j];
                if (u >= b && u < b + T.HayLift) return ("hold_up", u - b);
                if (j < last && u >= b + T.HayLift && u < backs[j + 1])
                    return ("raise", .6f * (u - b - T.HayLift) / Mathf.Max(backs[j + 1] - b - T.HayLift, .01f));
                if (j == last && u >= b + T.HayLift && u < b + T.HayLift + T.HayFall + .6f) return ("set_down", u - b - T.HayLift);
            }
            return ("idle", (float)T.Mod(t, 3600.0));   // R1072 (12-18 Steam test): reduced in double first (BroomHand)
        }

        // A rigged body on the still figure `host` (its feet), facing `toward` (world, flattened); the figure stops drawing.
        // (internal: also the tack wall's groom, KnightStablesDressing.Groom.cs)
        internal static PortraitGalleryPerson Person(Transform host, string body, Vector3 toward)
        {
            string file = "pg_rig_" + body + "_rigged";
            var fbx = Resources.Load<GameObject>(Folder + file);
            if (fbx == null) { Debug.LogWarning("[나이트 마구간 입히기] 리깅된 사람 없음: " + file); return null; }
            var pivot = new GameObject(file + " (model)").transform;
            pivot.SetParent(host.parent, false);
            pivot.position = host.position;
            var face = toward - host.position;
            face.y = 0f;
            // pg_rig's export: the figure's front is the pivot's +z
            pivot.rotation = face.sqrMagnitude > 1e-4f ? Quaternion.LookRotation(face.normalized, Vector3.up) : host.rotation;
            var go = Object.Instantiate(fbx, pivot, false);
            go.name = fbx.name;
            foreach (var c in go.GetComponentsInChildren<Collider>(true))
                if (Application.isPlaying) Object.Destroy(c); else Object.DestroyImmediate(c);
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                Paint(r);
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;   // as the gallery's people (G9)
            }
            foreach (var r in host.GetComponentsInChildren<Renderer>(true)) r.forceRenderingOff = true;
            Made++;
            return go.AddComponent<PortraitGalleryPerson>();
        }

        // "PG _ people" / "PG _ people_rook" -> the gallery's PG_People / PG_PeopleRook.
        static readonly Dictionary<string, Material> materials = new Dictionary<string, Material>();

        static void Paint(Renderer r)
        {
            var mats = r.sharedMaterials;
            for (int i = 0; i < mats.Length; i++)
            {
                if (mats[i] == null) continue;
                string n = mats[i].name.Replace(" (Instance)", "").Trim();
                if (!n.StartsWith("PG", System.StringComparison.Ordinal)) continue;
                string key = n.Substring(2).TrimStart(' ', '_', '|').Trim().ToLowerInvariant();
                string asset = key == "people" ? "PG_People" : key == "people_rook" ? "PG_PeopleRook" : key == "people_dark" ? "PG_PeopleDark" : null;
                if (asset == null) continue;
                if (!materials.TryGetValue(asset, out var m)) materials[asset] = m = Resources.Load<Material>(MaterialFolder + asset);
                if (m != null) mats[i] = m;
            }
            r.sharedMaterials = mats;
        }

        static Transform Find(Transform t, string name)
        {
            if (t.name == name) return t;
            for (int i = 0; i < t.childCount; i++)
            {
                var f = Find(t.GetChild(i), name);
                if (f != null) return f;
            }
            return null;
        }

        static List<Transform> FindAll(Transform t, string name, List<Transform> into = null)
        {
            into = into ?? new List<Transform>();
            if (t.name == name) into.Add(t);
            for (int i = 0; i < t.childCount; i++) FindAll(t.GetChild(i), name, into);
            return into;
        }
    }
}
