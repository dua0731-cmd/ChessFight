using System.Collections.Generic;
using ChessFight.Game;
using ChessFight.Network;
using UnityEngine;
using Kit = ChessFight.RagdollLab.SkillInkKit;
using Random = UnityEngine.Random;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// R1227: the bishop's 성수병 for real (PawnRushSkillFx.RealKit.cs): a clear glass flask half full of water turning over
    /// through the air, dripping; it bursts in shards, a crown of drops and spray; the pool lies wet on the floor (Skill Water),
    /// rings running out from drops and feet, its team's own water (TeamLooks: the white team's dawn blue, the black's
    /// night blue with its gold line), a red line round it on the screens of the side it catches, and dries. The same
    /// flight, places, sizes and times as CmFlaskThrow and HolyPuddle. The bishop's other skill, the cross rope, is not
    /// touched.
    /// </summary>
    public partial class PawnRushSkillFx
    {
        Material realInsideMat;

        void RealFlaskThrow(SkillFxEvent e)
        {
            SkSay("BpFlaskThrow", S3Heard(e.at));
            Vector3 from = e.at, to = e.normal;
            float time = Mathf.Max(0.1f, e.size);
            var holy = HolyOf(e.by) ?? HolyDawn;
            var glass = new Kit.Prop(kit, CmFlaskMesh(), RealPalette(Kit.A(Color.Lerp(holy.flask.main, Color.white, 0.35f), 0.4f)), "Holy flask", null, RealGlassMaterial()) { inkWidth = 0f };
            if (realInsideMat == null)
            {
                realInsideMat = LitMaterials.NewLit(Color.white, 0.9f);
                realInsideMat.hideFlags = HideFlags.HideAndDontSave;
                realInsideMat.name = "Holy water inside";
            }
            var water = new Kit.Prop(kit, CmFlaskMesh(), RealPalette(Color.Lerp(holy.flask.main, holy.flask.deep, 0.7f)), "Holy water", null, realInsideMat) { inkWidth = 0f };
            var cork = new Kit.Prop(kit, CmCorkMesh(), RealPalette(holy.cork.main), "Holy flask cork", null, RealMetalMaterial()) { inkWidth = 0f };
            Vector3 axis = Vector3.Cross(Vector3.up, FlatDir(to - from));
            float nextDrop = 0.04f;
            var f = kit.Run(time, (fx, d) =>
            {
                float t = Mathf.Clamp01(fx.age / time);
                Vector3 p = Vector3.Lerp(from, to, t) + Vector3.up * (4f * 1.4f * t * (1f - t));
                Quaternion rot = Quaternion.AngleAxis(fx.age * 760f, axis);
                const float S = 1.4f;
                Vector3 mid = Vector3.up * (0.24f * S), foot = p - rot * mid;
                glass.t.SetPositionAndRotation(foot, rot);
                glass.t.localScale = Vector3.one * S;
                glass.Apply();
                // The water: the belly of the flask, a little inside the glass.
                water.t.SetPositionAndRotation(foot + rot * (Vector3.up * (0.018f * S)), rot);
                water.t.localScale = new Vector3(0.88f, 0.6f, 0.88f) * S;
                water.Apply();
                cork.t.SetPositionAndRotation(foot, rot);
                cork.t.localScale = Vector3.one * S;
                cork.Apply();
                if (fx.age >= nextDrop)
                {
                    nextDrop = fx.age + 0.07f;
                    RealDrops(p + rot * mid, rot * Vector3.up, 1, 1.2f, 0.035f, Kit.A(holy.pool.light, 0.75f));
                }
                return true;
            });
            f.props.Add(glass);
            f.props.Add(water);
            f.props.Add(cork);
        }

        Material RealWaterMaterial()
        {
            if (realWaterMat != null) return realWaterMat;
            var shader = Shader.Find("ChessFight/Skill Water") ?? Resources.Load<Shader>("PawnRushSkillFx/SkillWater");
            if (shader == null) return null;
            return realWaterMat = new Material(shader) { hideFlags = HideFlags.HideAndDontSave, name = "Holy water pool" };
        }

        void RealPuddle(RagdollPawn by, Vector3 at, float radius, float seconds)
        {
            var holy = HolyOf(by) ?? HolyDawn;
            bool night = holy.edge != null, foe = kit.Threat(by);
            Color drop = Kit.A(Color.Lerp(holy.pool.main, holy.pool.light, 0.5f), 0.75f);
            if (!hush)
            {
                // The glass bursts: shards and drops up and out, the spray hanging a moment over the wet floor.
                RealChips(at + Vector3.up * 0.2f, Vector3.up, new Color(0.85f, 0.95f, 1f, 0.55f), 14, 4.4f, 1.7f, RealGlassMaterial(), 0.9f);
                RealDrops(at + Vector3.up * 0.15f, Vector3.up, 12, 5f, 0.065f, drop, 0.55f);
                for (int i = 0; i < 14; i++)
                {
                    Vector3 way = Quaternion.Euler(0f, i * 360f / 14f, 0f) * Vector3.forward;
                    RealDrops(at + way * 0.25f + Vector3.up * 0.08f, way + Vector3.up * 1.1f, 1, 3.8f, 0.07f, drop, 0.12f);
                }
                RealPuff(at + Vector3.up * 0.15f, holy.pool, 5, radius * 0.7f, 0.42f, 0.42f, 0.7f, default, 0.85f, 0.42f);
            }
            var mat = RealWaterMaterial();
            if (mat == null) return;
            var pool = PawnRushSkillPool.Lay(by, at, radius);
            var (quad, r) = RealQuad("Holy water pool", mat);
            var block = new MaterialPropertyBlock();
            float side = radius * 2f * 1.5f, seed = Random.Range(0f, 50f);
            // Along the floor under it (its u along the world's x, its v along z).
            var sheet = pool.Sheet(side, 0.012f);
            quad.GetComponent<MeshFilter>().sharedMesh = sheet;
            quad.SetPositionAndRotation(pool.At, Quaternion.identity);
            quad.localScale = Vector3.one;
            var drops = new[] { new Vector4(0f, 0f, 9f, 0f), new Vector4(0f, 0f, 9f, 0f), new Vector4(0f, 0f, 9f, 0f) };
            int slot = 0;
            float nextDrop = 0.12f, nextStep = 0f;
            var f = kit.Run(seconds + 0.4f, (fx, d) =>
            {
                float grow = Kit.EaseOut(Mathf.Clamp01(fx.age / 0.22f)), dry = Mathf.Clamp01((fx.age - seconds) / 0.4f);
                for (int i = 0; i < drops.Length; i++) drops[i].z += d;
                if (fx.age >= nextDrop)
                {
                    nextDrop = fx.age + Random.Range(0.5f, 0.8f);
                    Vector2 q = Random.insideUnitCircle * radius * 0.7f;
                    drops[slot] = new Vector4(q.x, q.y, 0f, 0f);
                    slot = (slot + 1) % drops.Length;
                }
                // Feet in it push rings out and throw drops.
                if (fx.age >= nextStep)
                {
                    nextStep = fx.age + 0.16f;
                    foreach (var p in RagdollPawn.All)
                    {
                        if (p == null || p.HorizontalSpeed < 0.6f) continue;
                        Vector3 off = p.FeetPoint - at;
                        if (!pool.Holds(p.FeetPoint, 0.4f)) continue;
                        SkSay("BpStep", S3Heard(p.FeetPoint));
                        drops[slot] = new Vector4(off.x, off.z, 0f, 0f);
                        slot = (slot + 1) % drops.Length;
                        RealDrops(p.FeetPoint + Vector3.up * 0.05f, FlatDir(p.Facing) + Vector3.up * 1.4f, 2, 2.2f, 0.04f, drop);
                        break;
                    }
                }
                float beat = foe ? 0.8f + 0.2f * Mathf.Sin(fx.age * 7f) : 1f;
                // Its own blue, deeper where the water is: what lies there reads as the pool it was on a pale floor and a dark one.
                block.SetColor("_Deep", Kit.A(night ? holy.pool.main : Color.Lerp(holy.pool.main, holy.pool.deep, 0.55f), night ? 0.86f : 0.8f));
                block.SetColor("_Sky", night ? holy.sheen : Color.Lerp(holy.pool.light, Color.white, 0.5f));
                // Round it: the red line of a warning, the night water's own gold; the dawn water only its wet edge.
                Color edge = foe ? ToneWarn : night ? holy.edge.Value.main * 0.85f : holy.halo;
                edge.a = foe ? 0.92f * beat : night ? 0.75f : 0.16f;
                block.SetColor("_Edge", edge);
                block.SetFloat("_Size", side);
                block.SetFloat("_Radius", Mathf.Max(0.05f, radius * grow * (1f - 0.35f * dry)));
                block.SetFloat("_Fade", 1f - dry);
                block.SetFloat("_Seed", seed);
                block.SetVector("_Drop0", drops[0]);
                block.SetVector("_Drop1", drops[1]);
                block.SetVector("_Drop2", drops[2]);
                r.SetPropertyBlock(block);
                r.enabled = true;
                return true;
            });
            f.end = () =>
            {
                if (quad != null) Destroy(quad.gameObject);
                if (sheet != null) Destroy(sheet);
            };
        }

        /// <summary>CmSlip: its feet gone from under it on the wet floor: water thrown up, a wet streak behind it.</summary>
        void RealSlip(SkillFxEvent e)
        {
            var holy = HolyOf(e.by) ?? HolyDawn;
            RealDrops(e.at + Vector3.up * 0.12f, Vector3.up + FlatDir(e.dir) * 0.5f, 9, 4f, 0.06f, Kit.A(Color.Lerp(holy.pool.main, holy.pool.light, 0.5f), 0.75f));
            RealPuff(e.at + Vector3.up * 0.1f, holy.pool, 3, 0.5f, 0.26f, 0.35f, 0.4f, default, 0.85f, 0.4f);
            RealStreak(e.target, holy.halo, holy.pool.light, 0.5f, 0.14f, 0.15f, 0.5f);
        }
    }
}
