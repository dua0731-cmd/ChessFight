using System.Collections.Generic;
using ChessFight.Gameplay;
using UnityEngine;
using UnityEngine.Rendering;
using B = ChessFight.PawnRush.KnightStablesBuilder;

namespace ChessFight.PawnRush
{
    // R1072 12-18 · the stalls' hay heaps under the loft hatches (Z1_A10_hay_heap, the landing judgment's box 6.0 x 3.2 x
    // 2.4 m). The user, a picture of one seen from above: "모델링을 실사로 바꿔주고 떨어졌을 때 입자로 해서 건초실이 팍 튀게
    // 해줘".
    //
    // The heap's own smooth loaf (one flat hay colour) is dressed as loose hay:
    //   - its surface wears the stall straw bed's picture (z3_straw_bed), a little darker: the litter under the strands;
    //   - over its top, loose strands as GPU particles (KnightStablesStraw.MakeOn, the bucking stalls' straw): they lie
    //     along the crown's slope, spill over its shoulders, and are pressed down where a piece lies;
    //   - over its sides (too steep for the strands' height grid), loose straws baked into one mesh per heap, lying along
    //     the surface, some sticking out;
    //   - and a piece falling onto it (faster than 2.5 m/s downwards) throws straw up and out of it: a burst of strands
    //     and tufts, the bigger the faster it came, and a puff of chaff.
    // Pictures only: the judgment stays the grey box ("KS stall hay heap n"); nothing on the network - each machine throws
    // the straw for the bodies it sees.
    public sealed class KnightStablesHayHeap : MonoBehaviour
    {
        public static bool On = true;

        const string BedPicture = "KnightStables/Models/Z3/Z3_A19_stall_straw/z3_straw_bed";
        const float StrandDensity = 520f;   // loose strands per square metre of the crown
        const float SideStraws = 22f;       // baked straws per square metre of the sides
        const float Fast = 2.5f;            // m/s downwards: a landing that throws straw
        const float Again = .7f;            // seconds before the same spot throws straw again (a ragdoll lands limb by limb)
        const float Apart = 1.3f;           // metres apart two landings throw straw on their own
        const int MostHits = 128;

        sealed class Heap
        {
            public Vector3 centre;          // the top's middle, in the content's space (y the judgment's top)
            public Vector2 half;            // half its footprint (x, z)
            public readonly List<Vector4> recent = new List<Vector4>();   // the last throws: where (content xyz), when
        }

        readonly List<Heap> heaps = new List<Heap>();
        readonly Collider[] hits = new Collider[MostHits];
        ParticleSystem wisps, chaff;
        Material bed;
        readonly List<Object> made = new List<Object>();

        public int Strands { get; private set; }
        public int Throws { get; private set; }

        // `roots`: the placed Z1_A10 models (one per hatch).
        public static KnightStablesHayHeap Make(Transform content, List<Transform> roots)
        {
            if (!On || content == null || roots == null || roots.Count == 0) return null;
            var go = new GameObject("KS stall hay heaps (straw)");
            go.transform.SetParent(content, false);
            var h = go.AddComponent<KnightStablesHayHeap>();
            go.AddComponent<IcePondSpeeds>();   // R1194: how fast a participant's pieces go (nothing on the host or offline)
            h.Set(content, roots);
            return h;
        }

        void Set(Transform content, List<Transform> roots)
        {
            bed = Bed();
            var straws = KnightStablesDressing.WispMeshes();
            var strawLook = KnightStablesDressing.WispLook();
            int baked = 0;
            for (int n = 0; n < roots.Count; n++)
            {
                var root = roots[n];
                if (root == null) continue;
                MeshFilter main = null;
                foreach (var r in root.GetComponentsInChildren<MeshRenderer>(true))
                {
                    if (bed != null)
                    {
                        var mats = r.sharedMaterials;
                        for (int i = 0; i < mats.Length; i++) mats[i] = bed;
                        r.sharedMaterials = mats;
                    }
                    // the model itself, not its far copy (LOD1): the one with the most vertices
                    var f = r.GetComponent<MeshFilter>();
                    if (f != null && f.sharedMesh != null && (main == null || f.sharedMesh.vertexCount > main.sharedMesh.vertexCount)) main = f;
                }
                if (main == null) continue;

                var box = ContentBox(content, main);
                heaps.Add(new Heap
                {
                    centre = new Vector3(box.center.x, B.StallHay, box.center.z),
                    half = new Vector2(box.extents.x, box.extents.z),
                });
                var strands = KnightStablesStraw.MakeOn(content, main, B.StallHay, 12180 + n, StrandDensity, "KS stall hay heap " + (n + 1) + " straw particles");
                if (strands != null) Strands += strands.Count;
                Floor(content, box.center.z, n);
                if (straws.Length > 0 && strawLook != null) baked += Sides(content, main, box.center.z, straws, strawLook, n);
            }
            wisps = Wisps(strawLook, straws);
            chaff = Chaff();
            Debug.Log("[나이트 마구간 건초 더미] 더미 " + heaps.Count + "개 · 짚 입자 " + Strands + "가닥 · 옆면 지푸라기 " + baked + "개");
        }

        // the model's box in the content's space
        static Bounds ContentBox(Transform content, MeshFilter f)
        {
            var b = f.sharedMesh.bounds;
            var m = content.worldToLocalMatrix * f.transform.localToWorldMatrix;
            var box = new Bounds(m.MultiplyPoint3x4(b.center), Vector3.zero);
            for (int i = 0; i < 8; i++)
                box.Encapsulate(m.MultiplyPoint3x4(b.center + Vector3.Scale(b.extents, new Vector3((i & 1) * 2 - 1, (i >> 1 & 1) * 2 - 1, (i >> 2) * 2 - 1))));
            return box;
        }

        // The straw bed's picture over the loaf: its UVs run 1 per 2 m, the picture ~1.4 m across.
        Material Bed()
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            var tex = Resources.Load<Texture2D>(BedPicture);
            if (shader == null || tex == null) return null;
            var m = new Material(shader) { name = "KS_stall_hay_heap_straw", enableInstancing = true };
            m.SetTexture("_BaseMap", tex);
            m.SetTextureScale("_BaseMap", new Vector2(1.4f, 1.4f));
            m.SetColor("_BaseColor", new Color(.92f, .85f, .72f, 1f));   // the litter under the loose strands: in their shade
            m.SetFloat("_Smoothness", .05f);
            m.SetFloat("_Metallic", 0f);
            made.Add(m);
            return m;
        }

        // The stall's floor in the same straw (its corners showed bare round the heap's rounded foot).
        void Floor(Transform content, float zc, int n)
        {
            if (bed == null) return;
            float x0 = B.PitX0, x1 = B.PitX1, z0 = zc - B.PitHalf, z1 = zc + B.PitHalf, y = .012f, u = .5f;
            var mesh = new Mesh { name = "KS stall hay heap " + (n + 1) + " floor straw" };
            mesh.vertices = new[] { new Vector3(x0, y, z0), new Vector3(x0, y, z1), new Vector3(x1, y, z1), new Vector3(x1, y, z0) };
            mesh.uv = new[] { new Vector2(x0 * u, z0 * u), new Vector2(x0 * u, z1 * u), new Vector2(x1 * u, z1 * u), new Vector2(x1 * u, z0 * u) };
            mesh.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            made.Add(mesh);
            var go = new GameObject("KS stall hay heap " + (n + 1) + " floor straw (model)");
            go.transform.SetParent(content, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = bed;
            r.shadowCastingMode = ShadowCastingMode.Off;
        }

        // Loose straws over the sides (faces steeper than the strands' grid takes), lying along the surface, a few sticking
        // out; one mesh per heap in the content's space.
        int Sides(Transform content, MeshFilter f, float zc, Mesh[] straws, Material look, int n)
        {
            var src = f.sharedMesh;
            var m = content.worldToLocalMatrix * f.transform.localToWorldMatrix;
            var verts = src.vertices;
            for (int i = 0; i < verts.Length; i++) verts[i] = m.MultiplyPoint3x4(verts[i]);
            var tris = src.triangles;
            var faces = new List<int>();
            var areas = new List<float>();
            float total = 0f;
            for (int t = 0; t + 2 < tris.Length; t += 3)
            {
                Vector3 a = verts[tris[t]], b = verts[tris[t + 1]], c = verts[tris[t + 2]];
                var nrm = Vector3.Cross(b - a, c - a);
                float area = nrm.magnitude * .5f;
                if (area < 1e-6f) continue;
                if (nrm.y / (2f * area) > .72f) continue;      // the crown: the strands' (KnightStablesStraw)
                if (a.y < .05f && b.y < .05f && c.y < .05f) continue;
                total += area;
                faces.Add(t);
                areas.Add(total);
            }
            if (faces.Count == 0) return 0;
            var rnd = new System.Random(1218 + n * 7);
            float F(float lo, float hi) => lo + (hi - lo) * (float)rnd.NextDouble();
            int count = Mathf.RoundToInt(total * SideStraws);
            var parts = new List<CombineInstance>(count);
            for (int s = 0; s < count; s++)
            {
                float pick = F(0f, total);
                int lo = 0, hi = areas.Count - 1;
                while (lo < hi) { int mid = (lo + hi) / 2; if (areas[mid] < pick) lo = mid + 1; else hi = mid; }
                int t = faces[lo];
                Vector3 a = verts[tris[t]], b = verts[tris[t + 1]], c = verts[tris[t + 2]];
                float u = F(0f, 1f), v = F(0f, 1f);
                if (u + v > 1f) { u = 1f - u; v = 1f - v; }
                var at = a + (b - a) * u + (c - a) * v;
                var nrm = Vector3.Cross(b - a, c - a).normalized;
                if (nrm.y < -.2f) nrm = -nrm;
                bool poke = rnd.NextDouble() < .16;
                var lay = Quaternion.FromToRotation(Vector3.up, nrm);
                var turn = lay * Quaternion.Euler(poke ? F(-35f, 35f) : F(-8f, 8f), F(0f, 360f), poke ? F(-35f, 35f) : F(-8f, 8f));
                float size = F(.8f, 1.35f);
                parts.Add(new CombineInstance
                {
                    mesh = straws[rnd.Next(straws.Length)],
                    transform = Matrix4x4.TRS(at + nrm * F(.004f, .03f), turn, Vector3.one * size),
                });
            }
            // and loose straws over the stall's floor round its foot (those under the heap unseen)
            int floor = Mathf.RoundToInt((B.PitX1 - B.PitX0) * 2f * B.PitHalf * 26f);
            for (int s = 0; s < floor; s++)
            {
                var at = new Vector3(F(B.PitX0 + .05f, B.PitX1 - .05f), F(.008f, .03f), F(zc - B.PitHalf + .05f, zc + B.PitHalf - .05f));
                var turn = Quaternion.Euler(F(-6f, 6f) + (rnd.NextDouble() < .1 ? F(-16f, 16f) : 0f), F(0f, 360f), F(-8f, 8f));
                parts.Add(new CombineInstance { mesh = straws[rnd.Next(straws.Length)], transform = Matrix4x4.TRS(at, turn, Vector3.one * F(.8f, 1.35f)) });
            }
            count += floor;
            var mesh = new Mesh { name = "KS stall hay heap " + (n + 1) + " side straws", indexFormat = IndexFormat.UInt32 };
            mesh.CombineMeshes(parts.ToArray(), true, true);
            mesh.RecalculateBounds();
            made.Add(mesh);
            var go = new GameObject("KS stall hay heap " + (n + 1) + " side straws (model)");
            go.transform.SetParent(content, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = look;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            return count;
        }

        // ------------------------------------------------------------------ the landings (Play)

        // R1194: how a puppet's limb is seen to go, over the last 0.03 s and more it was over a heap; the whole piece's way until
        // then. (On the host a limb coming down after the rest throws straw by its own speed.)
        sealed class Limb { public Vector3 from, velocity; public float at, seen; }
        readonly Dictionary<Rigidbody, Limb> limbs = new Dictionary<Rigidbody, Limb>();

        Vector3 Seen(Rigidbody part, ICharacterDriver puppet, float now)
        {
            if (limbs.Count > 200) limbs.Clear();
            var p = part.position;
            if (!limbs.TryGetValue(part, out var k)) limbs[part] = k = new Limb { seen = -1f };
            if (now - k.seen > .1f) { k.from = p; k.at = now; k.velocity = IcePondSpeeds.Of(puppet); }
            else if (now - k.at >= .03f)
            {
                k.velocity = (p - k.from) / (now - k.at);
                if (k.velocity.sqrMagnitude > 1600f) k.velocity = Vector3.zero;   // put somewhere else, not falling
                k.from = p;
                k.at = now;
            }
            k.seen = now;
            return k.velocity;
        }

        void Update()
        {
            if (!Application.isPlaying || heaps.Count == 0) return;
            var t = transform.parent != null ? transform.parent : transform;
            var eye = Camera.main != null ? Camera.main.transform.position : t.position;
            float now = Time.time;
            foreach (var h in heaps)
            {
                var centre = t.TransformPoint(h.centre + new Vector3(0f, .55f, 0f));
                if ((centre - eye).sqrMagnitude > 60f * 60f) continue;
                int n = Physics.OverlapBoxNonAlloc(centre, new Vector3(h.half.x + .2f, .7f, h.half.y + .2f), hits, t.rotation, ~0, QueryTriggerInteraction.Ignore);
                for (int i = 0; i < n; i++)
                {
                    var c = hits[i];
                    if (c == null) continue;
                    Vector3 velocity;
                    if (c.attachedRigidbody != null && !c.attachedRigidbody.isKinematic) velocity = c.attachedRigidbody.linearVelocity;
                    else if (c is CharacterController cc) velocity = cc.velocity;
                    // R1194: a participant's pieces are put where the host has them (no velocity of their own): as they are seen to go
                    else if (!ObstacleClock.Authority && c.attachedRigidbody != null && c.GetComponentInParent<ICharacterDriver>() is ICharacterDriver puppet) velocity = Seen(c.attachedRigidbody, puppet, now);
                    else continue;
                    if (velocity.y > -Fast) continue;
                    var b = c.bounds;
                    if (b.extents.x > 1.2f || b.extents.z > 1.2f) continue;      // a block, a horse: not a piece
                    var low = t.InverseTransformPoint(b.center - new Vector3(0f, b.extents.y, 0f));
                    if (low.y - B.StallHay > .4f) continue;                      // not down to the straw yet
                    var at = t.InverseTransformPoint(b.center);
                    if (Recent(h, at, now)) continue;
                    at.x = Mathf.Clamp(at.x, h.centre.x - h.half.x + .3f, h.centre.x + h.half.x - .3f);
                    at.z = Mathf.Clamp(at.z, h.centre.z - h.half.y + .3f, h.centre.z + h.half.y - .3f);
                    at.y = B.StallHay;
                    h.recent.Add(new Vector4(at.x, at.y, at.z, now));
                    Throw(t.TransformPoint(at), -velocity.y);
                    Fell?.Invoke(t.TransformPoint(at), -velocity.y);
                }
            }
        }

        static bool Recent(Heap h, Vector3 at, float now)
        {
            h.recent.RemoveAll(r => now - r.w > Again);
            foreach (var r in h.recent)
                if (new Vector2(r.x - at.x, r.z - at.z).sqrMagnitude < Apart * Apart) return true;
            return false;
        }

        // R1072 12-19: a piece came down into a heap at `speed` m/s (each PC as it sees it; KnightStablesSound's thump).
        public static event System.Action<Vector3, float> Fell;

        // Straw thrown up and out where a piece came down at `speed` m/s: strands, a few tufts, a puff of chaff.
        public void Throw(Vector3 at, float speed)
        {
            if (wisps == null) return;
            Throws++;
            float k = Mathf.Clamp01((speed - Fast) / 7f);
            // a fountain of strands, up and out of the dent
            int strands = Mathf.RoundToInt(130f + 170f * k);
            for (int i = 0; i < strands; i++)
            {
                float yaw = R(0f, Mathf.PI * 2f), r = R(0f, .5f);
                var out_ = new Vector3(Mathf.Cos(yaw), 0f, Mathf.Sin(yaw));
                var v = out_ * R(1f, 3.6f) * (.7f + .5f * k) + Vector3.up * R(2.2f, 6.2f) * (.65f + .45f * k);
                Emit(wisps, at + out_ * r + Vector3.up * R(-.05f, .15f), v, R(1.05f, 1.8f), R(1.5f, 2.5f), Color.white);
            }
            // a low ring skimming out over the heap
            int skim = Mathf.RoundToInt(30f + 40f * k);
            for (int i = 0; i < skim; i++)
            {
                float yaw = R(0f, Mathf.PI * 2f);
                var out_ = new Vector3(Mathf.Cos(yaw), 0f, Mathf.Sin(yaw));
                Emit(wisps, at + out_ * R(.2f, .5f) + Vector3.up * .05f, out_ * R(2.6f, 4.8f) * (.75f + .35f * k) + Vector3.up * R(.4f, 1.3f),
                     R(1f, 1.6f), R(1f, 1.6f), Color.white);
            }
            // tufts: a few straws thrown together (bigger, slower)
            int tufts = Mathf.RoundToInt(8f + 10f * k);
            for (int i = 0; i < tufts; i++)
            {
                float yaw = R(0f, Mathf.PI * 2f);
                var out_ = new Vector3(Mathf.Cos(yaw), 0f, Mathf.Sin(yaw));
                Emit(wisps, at + out_ * R(.1f, .4f), out_ * R(.5f, 1.8f) + Vector3.up * R(1.6f, 3.6f) * (.7f + .4f * k), R(2.4f, 3.4f), R(1.3f, 1.9f), Color.white);
            }
            // a thin haze of chaff, under the straw
            if (chaff == null) return;
            var tint = new Color(.9f, .82f, .6f, .2f);
            int puffs = Mathf.RoundToInt(6f + 6f * k);
            for (int i = 0; i < puffs; i++)
            {
                float yaw = R(0f, Mathf.PI * 2f);
                var out_ = new Vector3(Mathf.Cos(yaw), 0f, Mathf.Sin(yaw));
                Emit(chaff, at + out_ * R(.15f, .6f) + Vector3.up * R(0f, .25f), out_ * R(.6f, 1.6f) + Vector3.up * R(.2f, .8f),
                     R(.35f, .7f), R(.7f, 1.1f), tint);
            }
        }

        static void Emit(ParticleSystem ps, Vector3 at, Vector3 velocity, float size, float life, Color colour)
        {
            ps.Emit(new ParticleSystem.EmitParams
            {
                position = at,
                velocity = velocity,
                startSize = size,
                startLifetime = life,
                startColor = colour,
                rotation3D = new Vector3(R(0f, 360f), R(0f, 360f), R(0f, 360f)),
            }, 1);
        }

        static float R(float a, float b) => Random.Range(a, b);

        // A picture (Edit): heap `n` thrown up by a piece landing at its middle + `offset` at `speed`, `after` seconds on.
        public void PictureThrow(int n, Vector2 offset, float speed, float after)
        {
            if (n < 0 || n >= heaps.Count || wisps == null) return;
            var t = transform.parent != null ? transform.parent : transform;
            wisps.Clear(true);
            if (chaff != null) chaff.Clear(true);
            var state = Random.state;
            Random.InitState(1218 + n);
            var h = heaps[n];
            Throw(t.TransformPoint(h.centre + new Vector3(offset.x, 0f, offset.y)), speed);
            Random.state = state;
            wisps.Simulate(after, true, false, false);
            if (chaff != null) chaff.Simulate(after, true, false, false);
        }

        public void PictureClear()
        {
            if (wisps != null) wisps.Clear(true);
            if (chaff != null) chaff.Clear(true);
        }

        // ------------------------------------------------------------------ the particle systems

        ParticleSystem Wisps(Material look, Mesh[] meshes)
        {
            if (look == null || meshes.Length == 0) return null;
            var ps = System("KS stall hay heap thrown straw", 2400, out var r);
            var main = ps.main;
            main.gravityModifier = .55f;                       // up fast, then drifting down under their own drag
            main.startRotation3D = true;
            var spin = ps.rotationOverLifetime;
            spin.enabled = true;
            spin.separateAxes = true;
            spin.x = new ParticleSystem.MinMaxCurve(-7f, 7f);
            spin.y = new ParticleSystem.MinMaxCurve(-4f, 4f);
            spin.z = new ParticleSystem.MinMaxCurve(-7f, 7f);
            var drag = ps.limitVelocityOverLifetime;
            drag.enabled = true;
            drag.drag = 1.3f;
            // plain drag (by default it grows with the size and the square of the speed, and a thrown straw stopped dead
            // within a few centimetres of the heap)
            drag.multiplyDragByParticleSize = false;
            drag.multiplyDragByParticleVelocity = false;
            var flutter = ps.noise;
            flutter.enabled = true;
            flutter.strength = .4f;
            flutter.frequency = .8f;
            flutter.scrollSpeed = .4f;
            var shrink = ps.sizeOverLifetime;                  // back into the heap's straw at the end
            shrink.enabled = true;
            shrink.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(.82f, 1f), new Keyframe(1f, 0f)));
            r.renderMode = ParticleSystemRenderMode.Mesh;
            r.alignment = ParticleSystemRenderSpace.World;
            r.SetMeshes(meshes);
            r.sharedMaterial = look;
            r.shadowCastingMode = ShadowCastingMode.Off;
            return ps;
        }

        ParticleSystem Chaff()
        {
            var shader = Shader.Find("Sprites/Default");
            if (shader == null) return null;
            var ps = System("KS stall hay heap chaff", 240, out var r);
            var main = ps.main;
            main.gravityModifier = -.02f;
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            var drag = ps.limitVelocityOverLifetime;
            drag.enabled = true;
            drag.drag = 3f;
            var fade = ps.colorOverLifetime;
            fade.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                         new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, .12f), new GradientAlphaKey(0f, 1f) });
            fade.color = grad;
            var grow = ps.sizeOverLifetime;
            grow.enabled = true;
            grow.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, .6f), new Keyframe(1f, 1.7f)));
            r.renderMode = ParticleSystemRenderMode.Billboard;
            var m = new Material(shader) { name = "KS stall hay heap chaff", mainTexture = Soft() };
            made.Add(m);
            r.sharedMaterial = m;
            r.shadowCastingMode = ShadowCastingMode.Off;
            return ps;
        }

        ParticleSystem System(string name, int most, out ParticleSystemRenderer r)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = true;                                  // kept playing with no emission of its own: Emit adds to it
            main.duration = 1f;
            main.maxParticles = most;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var emission = ps.emission;
            emission.enabled = false;
            var shape = ps.shape;
            shape.enabled = false;
            r = go.GetComponent<ParticleSystemRenderer>();
            ps.Play();
            return ps;
        }

        Texture2D Soft()
        {
            const int N = 32;
            var t = new Texture2D(N, N, TextureFormat.RGBA32, false) { name = "KS stall hay heap chaff", wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[N * N];
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    float dx = (x + .5f) / N * 2f - 1f, dy = (y + .5f) / N * 2f - 1f;
                    float a = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy));
                    px[y * N + x] = new Color32(255, 255, 255, (byte)(a * a * 255f));
                }
            t.SetPixels32(px);
            t.Apply(false, true);
            made.Add(t);
            return t;
        }

        void OnDestroy()
        {
            foreach (var o in made)
            {
                if (o == null) continue;
                if (Application.isPlaying) Destroy(o); else DestroyImmediate(o);
            }
            made.Clear();
        }
    }
}
