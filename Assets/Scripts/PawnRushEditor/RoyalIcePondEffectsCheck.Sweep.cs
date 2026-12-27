using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using ChessFight.Gameplay;
using UnityEditor;
using UnityEngine;
using T = ChessFight.PawnRush.RoyalIcePondTimes;
using Object = UnityEngine.Object;

namespace ChessFight.PawnRush.Editor
{
    // R1120 12-26 (the user, on a picture of a pawn standing on the pavilion's roof beside the sweep cart, in its snow: "여기
    // 있어도 똑같이 판정 되게 해줘"): real pawns left standing round the roof while the cart goes by - in its lane, beside it, at the
    // eave, on the crown and on checkpoint 6's outermost spot - offline and with the online clock's size. (The pawn's
    // assembly is not referenced here: its count of hits is read by name.)
    public static partial class RoyalIcePondEffectsCheck
    {
        sealed class Stander
        {
            public string where;
            public float r, deg, atR, meets = float.NaN, far, low = 99f;
            public GameObject pawn;
            public ICharacterDriver driver;
            public ILaunchable feet;
            public Component body;
            public int hitsBefore;
            public int Hits => (int)body.GetType().GetProperty("Hits").GetValue(body) - hitsBefore;
        }

        static IEnumerator Sweep()
        {
            var eave = placed.GetComponentInChildren<EaveSnow>();
            foreach (bool online in new[] { false, true })
            {
                ObstacleClock.UseOnlineSize(online);
                var round = SweepRound(eave, online ? "online clock" : "offline");
                while (round.MoveNext()) yield return null;
            }
            ObstacleClock.UseOnlineSize(false);
        }

        static IEnumerator SweepRound(EaveSnow eave, string clock)
        {
            Vector3 mid = V(T.C.x, 0f, T.C.y);
            Phase(T.SnowTurn * 20.0 / 360.0, T.SnowTurn);        // the cart at 340°: everyone stands away from the bridge's foot (14°), which would catch them
            float cart = T.SnowAngle(ObstacleClock.Now);
            var all = new List<Stander>();
            // the cart (its angle falls) meets the first after 1.7 s, then one every 0.37 s
            foreach (var (where, r) in new[] { ("beside the cart, where the user stood", 4.7f), ("in the lane, inside its rail", 3.6f), ("in the lane, outside its rail", 4.1f), ("at the eave", 5.05f),
                                               ("beside the cart, again", 4.6f), ("on the crown", 2.6f), ("checkpoint 6's outermost spot", 3.13f) })
            {
                var s = new Stander { where = where, r = r, deg = cart - 100f - 22f * all.Count };
                s.pawn = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(PawnPath), frame.TransformPoint(mid + T.Dir(s.deg) * r + Vector3.up * (T.PavRoofY(r) + 1f)),
                                            Quaternion.LookRotation(frame.TransformDirection(T.Dir(s.deg)), Vector3.up));
                s.driver = s.pawn.GetComponentInChildren<ICharacterDriver>();
                s.feet = s.driver as ILaunchable ?? s.pawn.GetComponentInChildren<ILaunchable>();
                s.body = s.pawn.GetComponentInChildren(Type.GetType("ChessFight.RagdollLab.RagdollPawn, ChessFight.RagdollLab") ?? AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType("ChessFight.RagdollLab.RagdollPawn")).First(t => t != null));
                s.driver.SetCommand(default);
                all.Add(s);
            }
            int knocked = eave.Knocked;
            float began = Time.time;
            bool shot = false;
            while (Time.time - began < 7.2f)
            {
                yield return null;
                float a = T.SnowAngle(ObstacleClock.Now);
                foreach (var s in all)
                {
                    var p = frame.InverseTransformPoint(s.feet.LaunchFrom) - mid;
                    float r = new Vector2(p.x, p.z).magnitude;
                    s.far = Mathf.Max(s.far, r);
                    s.low = Mathf.Min(s.low, p.y);
                    if (Time.time - began < 1.2f) { s.hitsBefore += s.Hits; s.atR = r; s.far = r; s.low = p.y; }
                    else if (float.IsNaN(s.meets) && s.Hits > 0) s.meets = Mathf.DeltaAngle(a, Mathf.Atan2(p.z, p.x) * Mathf.Rad2Deg);
                }
                if (!shot && !float.IsNaN(all[0].meets))
                {
                    shot = true;
                    Shot("sweep_roof_" + clock.Replace(' ', '_'), mid + T.Dir(all[0].deg + 8f) * 9f + Vector3.up * 5.6f, mid + T.Dir(all[0].deg) * 4.2f + Vector3.up * 3.6f, 50f);
                }
            }
            foreach (var s in all)
            {
                bool clear = s.r < T.RoofSnowR0;
                string was = "stood " + F(s.atR) + " m out, " + s.Hits + " hits" + (float.IsNaN(s.meets) ? "" : ", met " + F(-s.meets) + "° before the cart's middle") + "; went out to " + F(s.far) + " m, down to y " + F(s.low);
                Check("roof snow, " + clock + ", " + s.where, clear ? s.Hits == 0 : s.Hits == 1 && s.low < 1f, was);
            }
            Check("roof snow, " + clock + ": each once", eave.Knocked - knocked == all.Count(s => s.r >= T.RoofSnowR0), (eave.Knocked - knocked) + " knocked");
            foreach (var s in all) Object.Destroy(s.pawn);
            yield return null;
        }
    }
}
