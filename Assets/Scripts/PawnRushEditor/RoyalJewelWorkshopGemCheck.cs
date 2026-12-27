using System.Collections;
using System.IO;
using System.Linq;
using ChessFight.Gameplay;
using UnityEngine;
using UnityEngine.Rendering;
using B = ChessFight.PawnRush.RoyalJewelWorkshopBuilder;
using T = ChessFight.PawnRush.RoyalJewelWorkshopTimes;
using Object = UnityEngine.Object;

namespace ChessFight.PawnRush.Editor
{
    // R1123 12-25: the loose stones on the swinging sieves (JewelSieveGems) and the yard's bins, a part of the Fx check
    // (Tools/Run-RoyalJewelWorkshopFx.ps1 -Gems; only with that switch): do the stones move over their nets, stay on them, jump
    // when a pawn lands and make way for one that walks, on both sizes of the clock; does nothing of the game see them; what a
    // step costs; and pictures of a whole swing.
    public static partial class RoyalJewelWorkshopFxCheck
    {
        static IEnumerator Gems()
        {
            IEnumerator w;
            Put(V(0f, .1f, 3.5f));
            foreach (var (name, eyeAt, to, view) in new[]
            {
                ("bins_1_above", V(-9f, 17f, 34f), V(6f, 0f, 10f), 60f),
                ("bins_2_whole", V(-28f, 14f, 33f), V(-2f, 0f, 8f), 72f),
                ("bins_3_west", V(-24.4f, 4f, 9f), V(-14f, 1f, 24f), 66f),
                ("bins_4_rim", V(-1f, 3.4f, 4f), V(10f, 1f, 16f), 62f),
                ("bins_5_start", V(0f, 3.2f, -3f), V(-3f, 1.4f, 12f), 70f),
                ("bins_6_east", V(8f, 6f, 33f), V(24f, 0f, 14f), 62f),
                ("detail_1_sand_chips", V(9.5f, 2.6f, 9.4f), V(13f, .3f, 5f), 48f),
                ("detail_2_divider", V(3.2f, 2.9f, 17f), V(6.4f, .7f, 20f), 46f),
                ("detail_3_glass_front", V(4.2f, 1.7f, 4.6f), V(6.6f, 1.2f, 7.4f), 52f),
                ("detail_4_big_group", V(17f, 3f, 15.5f), V(24f, 1f, 14.8f), 45f),
                ("detail_5_small_group", V(-15.5f, 2.4f, 20.6f), V(-12f, .5f, 25f), 48f),
                ("detail_6_amber_bay", V(-23.6f, 2.8f, 18.6f), V(-20f, .6f, 20.5f), 60f),
            })
            {
                Aim(eyeAt, to, view);
                w = Wait(.5f); while (w.MoveNext()) yield return null;
                Shot(name);
            }

            var gems = placed.GetComponentInChildren<JewelSieveGems>();
            int each = gems != null && gems.Trays > 0 ? gems.StonesOn(0) : 0;
            Check("stones: taken apart", gems != null && gems.Trays == T.LineSieves[0] && gems.Stones >= 5 * 50, gems == null ? "none" : gems.Trays + " sieves, " + gems.Stones + " stones");
            if (gems == null || gems.Trays == 0) yield break;
            int stiff = placed.GetComponentsInChildren<MeshRenderer>(true).Count(r => r.enabled && r.gameObject.activeInHierarchy && r.transform.parent != null
                        && (r.name.Contains("JW_SieveStones") || r.transform.parent.name.Contains("JW_SieveStones")));
            Check("stones: the stiff ones are not drawn", stiff == 0, stiff + " drawn");
            int found = Object.FindObjectsByType<Rigidbody>(FindObjectsInactive.Include, FindObjectsSortMode.None).Count(b => b.name.StartsWith("jewel s"));
            Check("stones: a bot's eyes pass over them", found == 0, found + " found");

            var chains = placed.GetComponentInChildren<JewelSieveChains>();
            Check("chains: taken apart", chains != null && chains.Sieves == 5 && chains.Links > 5 * 4 * 20, chains == null ? "none" : chains.Sieves + " sieves, " + chains.Links + " pieces");
            // what the metal mirrors: the probes at work and their pictures
            var hall = placed.GetComponentInChildren<JewelHallProbes>();
            for (float t = 0f; t < 8f && hall != null && hall.Drawn < 4; t += Time.unscaledDeltaTime) yield return null;
            w = Wait(.6f); while (w.MoveNext()) yield return null;
            Check("the hall's own probes: drawn", hall != null && hall.Drawn == 4, hall == null ? "none" : hall.Drawn + " drawings");
            foreach (var probe in Object.FindObjectsByType<ReflectionProbe>(FindObjectsSortMode.None))
            {
                Log("      probe " + probe.name + " at " + frame.InverseTransformPoint(probe.transform.position).ToString("0.0") + ", size " + probe.size + ", importance " + probe.importance);
                Cube(probe.texture, "probe_" + probe.name.Replace(" ", "") + "_" + Mathf.RoundToInt(frame.InverseTransformPoint(probe.transform.position).z));
            }

            foreach (bool online in new[] { false, true })
            {
                ObstacleClock.UseOnlineSize(online);
                string at = online ? " (online clock)" : "";
                Vector2 mid = T.SieveAt(0, 2);
                Aim(V(mid.x + 6f, 2.6f, mid.y - 4f), V(mid.x, -.4f, mid.y), 60f);
                w = Wait(4f); while (w.MoveNext()) yield return null;
                int strays = gems.Strays;
                var low = new Vector3[gems.Trays, each];
                var high = new Vector3[gems.Trays, each];
                var path = new float[gems.Trays, each];
                var last = new Vector3[gems.Trays, each];
                for (int k = 0; k < gems.Trays; k++)
                    for (int i = 0; i < each; i++) low[k, i] = high[k, i] = last[k, i] = gems.StoneAt(k, i);
                double until = Time.timeAsDouble + T.SieveT * 2;
                var costs = new System.Collections.Generic.List<double>();
                float fastest = 0f, sway = 0f, ends = 0f;
                while (Time.timeAsDouble < until)
                {
                    yield return null;
                    costs.Add(gems.StepMs);
                    if (chains != null && chains.Sieves > 0)
                        for (int i = 0; i < chains.Links / chains.Sieves; i++)
                        {
                            float d = chains.LinkAt(2, i).magnitude, u = chains.LinkAlong(2, i);
                            if (u > .3f && u < .6f) sway = Mathf.Max(sway, d);
                            if (u < .012f || u > .99f) ends = Mathf.Max(ends, d);
                        }
                    for (int k = 0; k < gems.Trays; k++)
                        for (int i = 0; i < each; i++)
                        {
                            Vector3 p = gems.StoneAt(k, i);
                            low[k, i] = Vector3.Min(low[k, i], p);
                            high[k, i] = Vector3.Max(high[k, i], p);
                            float d = (p - last[k, i]).magnitude;
                            path[k, i] += d;
                            fastest = Mathf.Max(fastest, d * 60f);
                            last[k, i] = p;
                        }
                }
                int all = gems.Trays * each, moved = 0, gone = 0;
                float range = 0f, hop = 0f, far = 0f;
                for (int k = 0; k < gems.Trays; k++)
                    for (int i = 0; i < each; i++)
                    {
                        Vector3 r = high[k, i] - low[k, i];
                        float flat = Mathf.Max(r.x, r.z);
                        if (flat > .08f) moved++;
                        range += flat / all;
                        far += path[k, i] / all;
                        hop = Mathf.Max(hop, high[k, i].y);
                        if (float.IsNaN(last[k, i].x) || Mathf.Abs(last[k, i].x) > T.SieveL * .5f || Mathf.Abs(last[k, i].z) > T.SieveW * .5f || last[k, i].y < -.2f) gone++;
                    }
                Check("stones: move over the net" + at, moved > all * .8f, moved + " of " + all + " by more than 8 cm in two swings; on average " + F(range * 100f) + " cm to and fro, "
                      + F(far) + " m of way; fastest " + F(fastest) + " m/s, highest " + F(hop) + " m");
                Check("stones: stay on it" + at, gone == 0 && gems.Strays - strays <= 2 && hop < 1.2f, gone + " off, " + (gems.Strays - strays) + " put back");
                costs.Sort();       // (the middle one: other programs on this PC stretch the worst)
                Check("stones: cost" + at, costs[costs.Count / 2] < 1.5, F(costs[costs.Count / 2]) + " ms a step (40 a second), nine of ten under " + F(costs[costs.Count * 9 / 10]) + ", quickest " + F(costs[0]));
                Check("chains: the stiff ones are not drawn" + at, chains != null && chains.StiffDrawn == 0, (chains == null ? 0 : chains.StiffDrawn) + " drawn");
                Check("chains: their middles sway, their ends hold" + at, sway > .03f && sway < .16f && ends < .01f, F(sway * 100f) + " cm in the middle, " + F(ends * 100f) + " at the ends, " + (chains == null ? 0 : chains.Loose) + " loose near the camera");
                w = Until(0, T.SieveT); while (w.MoveNext()) yield return null;
                for (int i = 0; i < (online ? 2 : 8); i++)
                {
                    Shot("swing" + (online ? "_online" : "") + "_" + i);
                    w = Wait((float)T.SieveT / 8f); while (w.MoveNext()) yield return null;
                }
            }
            ObstacleClock.UseOnlineSize(false);

            // close, on one net: around a turn, a picture each tenth
            Vector2 sieve = T.SieveAt(0, 1);
            Aim(V(sieve.x + .5f, 1.55f, sieve.y - 3.3f), V(sieve.x, -.05f, sieve.y - .2f), 52f);
            w = Wait(1f); while (w.MoveNext()) yield return null;
            w = Until(T.SieveT * .25 - .1, T.SieveT * .5); while (w.MoveNext()) yield return null;
            for (int i = 0; i < 6; i++)
            {
                Shot("turn_" + i);
                w = Wait(.1f); while (w.MoveNext()) yield return null;
            }

            foreach (var (name, eyeAt, to, view) in new[]
            {
                ("chain_1_shackle", V(sieve.x + 2.15f, 1.1f, sieve.y - 3.3f), V(sieve.x + 1.3f, .62f, sieve.y - 2.2f), 42f),
                ("chain_2_up", V(sieve.x + 3.2f, 3.4f, sieve.y - 3.4f), V(sieve.x, 4.6f, sieve.y - .6f), 55f),
                ("chain_3_strip", V(sieve.x + .5f, .95f, sieve.y - 1f), V(sieve.x + 1.2f, -.1f, sieve.y - 2f), 50f),
                ("chain_4_play", V(sieve.x + 5.2f, 2.9f, sieve.y - 1.2f), V(sieve.x - 2f, .5f, sieve.y + .3f), 60f),
            })
            {
                Aim(eyeAt, to, view);
                w = Wait(.4f); while (w.MoveNext()) yield return null;
                Shot(name);
            }

            // what the new looks cost to draw, 1920 x 1080, against URP's Lit on the same things
            var lit = Shader.Find("Universal Render Pipeline/Lit");
            var own = placed.GetComponentsInChildren<Renderer>(true).SelectMany(r => r.sharedMaterials).Where(m => m != null && (m.shader.name == "ChessFight/Jewel Raw" || m.shader.name == "ChessFight/Jewel Sand")).Distinct().ToArray();
            Check("jewels: the look runs", own.Length == 6 && own.All(m => m.shader.isSupported), own.Length + " materials (5 raw crystals, the dust)");
            foreach (var (name, eyeAt, to) in new[] { ("the bins from the rim", V(-1f, 3.4f, 4f), V(10f, 1f, 16f)), ("the sieves", V(sieve.x + 1.9f, 1.5f, sieve.y - 2.7f), V(sieve.x - .1f, 0f, sieve.y)) })
            {
                Aim(eyeAt, to, 60f);
                yield return null;
                float mine = 1e9f, plain = 1e9f;
                var shaders = own.Select(m => m.shader).ToArray();
                for (int round = 0; round < 3; round++)
                {
                    mine = Mathf.Min(mine, DrawMs());
                    foreach (var m in own) m.shader = lit;
                    plain = Mathf.Min(plain, DrawMs());
                    for (int i = 0; i < own.Length; i++) own[i].shader = shaders[i];
                }
                Log("      drawing " + name + " at 1920x1080: " + F(mine) + " ms, with URP's Lit " + F(plain) + " (" + SystemInfo.graphicsDeviceName + ")");
            }
            Aim(V(sieve.x + .5f, 1.9f, sieve.y - 3.9f), V(sieve.x, .3f, sieve.y), 52f);

            // somebody comes down on it, then walks over it
            int lands = gems.Landings;
            var before = Enumerable.Range(0, each).Select(i => gems.StoneAt(1, i)).ToArray();
            Put(V(sieve.x, 1.9f, sieve.y));
            double end = Time.timeAsDouble + 2.5;
            float jumped = 0f;
            double hit = -1;
            bool shown = false;
            while (Time.timeAsDouble < end)
            {
                if (hit < 0 && gems.Landings > lands) { hit = Time.timeAsDouble; Shot("land_0"); }
                if (hit >= 0 && !shown && Time.timeAsDouble - hit > .14) { shown = true; Shot("land_1"); }
                if (hit >= 0 && Time.timeAsDouble - hit < .5) for (int i = 0; i < each; i++) jumped = Mathf.Max(jumped, gems.StoneAt(1, i).y - before[i].y);
                yield return null;
            }
            Check("stones: jump when a pawn lands", hit >= 0 && jumped > .05f, (gems.Landings - lands) + " landings, a stone up " + F(jumped * 100f) + " cm");
            Go(Vector3.right);
            w = Wait(.45f); while (w.MoveNext()) yield return null;
            Shot("walk_0");
            w = Wait(.4f); while (w.MoveNext()) yield return null;
            Shot("walk_1");
            Put(V(0f, .1f, 3.5f));

            // out of the way of it nothing is worked out
            Aim(V(0f, 12f, 90f), V(0f, 6f, 110f), 60f);
            w = Wait(.5f); while (w.MoveNext()) yield return null;
            int steps = gems.Steps;
            w = Wait(1f); while (w.MoveNext()) yield return null;
            Check("stones: rest when nobody is near", gems.Steps == steps, (gems.Steps - steps) + " steps in a second, far off");
        }

        // A cube's six sides in a row.
        static void Cube(Texture cube, string name)
        {
            if (!(cube is RenderTexture source) || source.dimension != TextureDimension.Cube) return;
            int n = source.width;
            var side = new RenderTexture(n, n, 0, source.graphicsFormat);
            var plain = new RenderTexture(n * 6, n, 0, RenderTextureFormat.ARGB32);
            side.Create();
            plain.Create();
            var before = RenderTexture.active;
            var picture = new Texture2D(n * 6, n, TextureFormat.RGB24, false);
            for (int i = 0; i < 6; i++)
            {
                Graphics.CopyTexture(source, i, 0, side, 0, 0);
                var one = RenderTexture.GetTemporary(n, n, 0, RenderTextureFormat.ARGB32);
                Graphics.Blit(side, one);
                RenderTexture.active = one;
                picture.ReadPixels(new Rect(0f, 0f, n, n), n * i, 0);
                RenderTexture.ReleaseTemporary(one);
            }
            picture.Apply();
            File.WriteAllBytes(Path.Combine(Folder, name + ".jpg"), picture.EncodeToJPG(92));
            RenderTexture.active = before;
            Object.DestroyImmediate(picture);
            side.Release();
            plain.Release();
        }
    }
}
