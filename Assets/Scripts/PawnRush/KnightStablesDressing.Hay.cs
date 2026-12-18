using System;
using System.Collections.Generic;
using UnityEngine;
using B = ChessFight.PawnRush.KnightStablesBuilder;
using T = ChessFight.PawnRush.KnightStablesTimes;

namespace ChessFight.PawnRush
{
    // R1072 (12-16), the user's fixes to the stables ("나이트 마구간 수정 사항"):
    //   1. "초반에 입구쪽 모델 제거": the aisle's gateway (Z1_A15) on the south wall is not laid, nor the arch and leaves in it
    //      (Z2_A05, the forge's old kit doorway, left at the section's origin); the wall's opening is the clock tower stone
    //      of KnightStablesDressing.Walls.cs.
    //   2. "말을 내다 보는 말을 제거", then (2nd, with a picture of the long-necked horse) "아니 나는 목이 긴 말을 지워 달라는
    //      거였어" and, asked, "보통 말이 통째로 돌진": the six Z1_A05 long necks are not laid; the Z1_A04 horse behind each
    //      stays and lunges out through its half-door's notch and back with the neck's mover (Lunger, AttachLungers,
    //      StallNeck.UseHorse); the grey neck and stall knight stop drawing. The calm knights stay as they were.
    //   3. "계단 쪽 계속 블록 아웃이 생성 됨 건초가 생성 되야 함 또 녹색 바닥 블록 아웃이 아직 남아 있음 연출을 자연스럽게": the
    //      bale thrown back onto the hay stair is the column's own top row of bale models (HayPiles.UseModels: heaved up in
    //      front of the hand, tossed onto the spot, its shadow there the warning, a puff of straw as it lands), and the
    //      landing's green rest mark ("KS hay landing top") is not drawn over the landing's bales.
    //   4. "계단 옆에 삐져나온 모델이 있음": the rack across from the last stretching knight sat on the stair's mouth, past the
    //      stone's corner and into the roof post - neither the grey picture (KnightStablesBuilder.NeckRackHung) nor its
    //      Z1_A02 model is laid.
    // Only what draws changes: colliders, the devices' timings and the knocks stay the builder's.
    public sealed partial class KnightStablesDressing
    {
        // Off: lay every model in ks_dressing.json as before (a switch for comparing).
        public static bool UserFixes1216 = true;

        int dropped;

        // A place in ks_dressing.json that is not laid (its section-frame position: x[3], x[7], x[11]).
        static bool Dropped(PlaceData p)
        {
            if (!UserFixes1216 || p?.m == null || p.x == null || p.x.Length < 12) return false;
            float x = p.x[3], z = p.x[11];
            if (p.m.EndsWith("Z1_A15_aisle_gateway", StringComparison.Ordinal)) return true;
            // The kit's forge doorway: its place in ks_dressing.json is the section's origin (no matrix of its own), which is
            // the aisle's door - the arch and leaves left there once the gateway went. The forge's own door is
            // Z2_R19_forge_door (z2_r1095_models.forge_door, at the forge).
            if (p.m.EndsWith("Z2_A05_forge_doorway", StringComparison.Ordinal)) return true;
            // 12-16 2nd (the user, a picture of it: "아니 나는 목이 긴 말을 지워 달라는 거였어"): the long neck goes, the horse
            // behind it stays and lunges out itself (Lunger, StallNeck.UseHorse).
            if (p.m.EndsWith("Z1_A05_stretching_neck", StringComparison.Ordinal)) return true;
            for (int i = 0; i < T.NeckX.Length; i++)
            {
                int side = T.NeckSide[i];
                if (p.m.EndsWith("Z1_A02_hay_rack", StringComparison.Ordinal) && !B.NeckRackHung(i))
                {
                    float far = side > 0 ? B.AisleZ0 - .1f : B.AisleZ1 + .1f;
                    if (Mathf.Abs(x - T.NeckX[i]) < .3f && Mathf.Abs(z - far) < .3f) return true;
                }
            }
            return false;
        }

        // The horse standing behind stretching knight i's neck (z1_rules r11_props: door + side * 2.6, facing the aisle):
        // with the neck model gone it is the device's picture - it lunges out through its half-door's notch and back.
        static bool Lunger(PlaceData p, out int neck)
        {
            neck = -1;
            if (!UserFixes1216 || p?.m == null || !p.m.EndsWith("Z1_A04_calm_horse", StringComparison.Ordinal)) return false;
            for (int i = 0; i < T.NeckX.Length; i++)
            {
                int side = T.NeckSide[i];
                float door = side > 0 ? B.AisleZ1 : B.AisleZ0;
                if (Mathf.Abs(p.x[3] - T.NeckX[i]) < .3f && Mathf.Abs(p.x[11] - (door + side * 2.6f)) < .3f) { neck = i; return true; }
            }
            return false;
        }

        readonly Dictionary<Transform, int> lungers = new Dictionary<Transform, int>();

        // The grey neck, head and ears and the grey stall knight behind them stop drawing (the neck's collider and switches
        // stay): the horse model is their picture now.
        void HideNecks()
        {
            if (!UserFixes1216) return;
            foreach (var r in GetComponentsInChildren<MeshRenderer>(true))
                if (r.name.StartsWith("KS stretching knight", StringComparison.Ordinal)) r.enabled = false;
        }

        // Each lunging horse goes under its neck's mover (it moves out and back with it) and StallNeck poses it (the snort:
        // it draws back and tosses its head). The camera looks through it (it moves): its own colliders say so (12-17 5th,
        // KnightStablesHorse.Solidify - a mark on the root, which has no collider, did nothing: the camera shook by it).
        int AttachLungers()
        {
            int n = 0;
            var necks = GetComponentsInChildren<StallNeck>(true);
            foreach (var kv in lungers)
            {
                if (kv.Key == null) continue;
                foreach (var neck in necks)
                {
                    if (neck.Index != kv.Value) continue;
                    var h = kv.Key;
                    riders.RemoveAll(r => r.part != null && r.part.IsChildOf(h));   // it moves itself now
                    kv.Key.SetParent(neck.transform, true);
                    neck.UseHorse(kv.Key);
                    n++;
                    break;
                }
            }
            return n;
        }

        // Grey pieces that stop drawing once the models are there (by name): marks the models now say themselves.
        static readonly string[] Unmarked = { "KS hay landing top" };

        void HideMarks()
        {
            if (!UserFixes1216) return;
            foreach (var r in GetComponentsInChildren<MeshRenderer>(true))
                if (Array.IndexOf(Unmarked, r.name) >= 0) r.enabled = false;
        }

        // Each loose column's top row of bales, copied for HayPiles to throw.
        int HayThrows(List<(string key, Transform root)> placed)
        {
            if (!UserFixes1216) return 0;
            var piles = GetComponentInChildren<HayPiles>(true);
            if (piles == null) return 0;
            var frame = piles.transform;
            int made = 0;
            for (int k = 0; k < piles.Columns; k++)
            {
                var c = piles.Centre(k);
                var s = piles.Size(k);
                float top = c.y + s.y * .5f;
                var land = new Vector3(c.x, top - T.BaleH * .5f, c.z);   // the top row's middle
                var row = new GameObject("KS thrown bales " + (k + 1) + " (model)").transform;
                row.SetParent(frame, false);
                row.localPosition = land;
                foreach (var (key, root) in placed)
                {
                    if (key != Bale || root == null) continue;
                    var box = ModelBox(root);
                    if (box.size == Vector3.zero) continue;
                    var at = frame.InverseTransformPoint(box.center);
                    // every row of the column (12-16 3rd, the user: "건초 계단이 갑자기 ... 생기는 과정이 있어 이 부분을 자연스럽게"):
                    // the whole column is carried off and thrown back, none of it pops in or out under the moving row
                    float below = (land.y - at.y) / T.BaleH;
                    if (below < -.3f || below > s.y / T.BaleH - .7f || Mathf.Abs(below - Mathf.Round(below)) > .3f) continue;
                    if (Mathf.Abs(at.z - land.z) > .25f || Mathf.Abs(at.x - c.x) > s.x * .5f) continue;
                    var copy = Instantiate(root.gameObject, row, true);
                    copy.name = root.name + " (thrown)";
                    foreach (var r in copy.GetComponentsInChildren<Renderer>(true)) r.enabled = true;
                    // R1072 12-18 (the camera shook on the stair): the column's own bales come and go with it - no
                    // camera-only shell for them (CameraShells passes over what carries CameraSeeThrough)
                    if (!root.TryGetComponent(out ChessFight.Game.CameraSeeThrough _)) root.gameObject.AddComponent<ChessFight.Game.CameraSeeThrough>();
                    made++;
                }
                if (row.childCount == 0)
                {
                    if (Application.isPlaying) Destroy(row.gameObject); else DestroyImmediate(row.gameObject);
                    continue;
                }
                // and the thrown row flies in its arc behind the pieces on the stair: no shell following it
                row.gameObject.AddComponent<ChessFight.Game.CameraSeeThrough>();
                piles.UseModels(k, row);
            }
            if (made > 0) { var straw = new Straw(frame); piles.Landed = straw.Landed; piles.Shed = straw.Shed; }
            return made;
        }

        static Bounds ModelBox(Transform root)
        {
            var box = new Bounds();
            bool any = false;
            foreach (var r in root.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (!any) { box = r.bounds; any = true; }
                else box.Encapsulate(r.bounds);
            }
            return box;
        }

        // ------------------------------------------------------------------ the landing's straw (12-16 2nd)
        // The user, a picture of the landing from above (its bale tops lying apart over the flat yellow box): "건초 바닥 너무
        // 부자연스러워 ... 건초 바닥을 좀 더 짙게 해달라는 얘기였어". The landing's top is the aisle's straw floor
        // (PR_KS_Floor_AisleStraw, world-tiled) and a thick litter of Blender's straws (Z1_B16_straw_wisps) lies over it and
        // between the bales, one mesh, no collider. Only the look: the landing's box, collider and the way stay.
        void StrawLanding(List<Host> hosts)
        {
            if (!UserFixes1216) return;
            // the aisle's world-tiled straw floor, in the bales' own straw picture so the landing and its bales are one hay
            var aisle = Resources.Load<Material>("PR_KS_Floor_AisleStraw");
            var bale = Resources.Load<Texture2D>("KnightStables/Models/Z1/Z1_A01_hay_bale/z1_r1095_straw");
            Material straw = null;
            if (aisle != null)
            {
                straw = new Material(aisle) { name = "PR_KS_Floor_LandingHay" };   // PR_KS_Floor: never covered (Keep)
                if (bale != null) { straw.SetTexture("_BaseMap", bale); straw.SetVector("_TileSize", new Vector4(1.5f, 1.5f, 0f, 0f)); }
                straw.SetColor("_Tint", new Color(.9f, .86f, .8f, 1f));          // a little deeper than the bales: shade under them
            }
            foreach (var h in hosts)
            {
                if (h.renderer == null || h.renderer.name != "KS hay landing") continue;
                if (straw != null) { h.renderer.sharedMaterial = straw; h.material = straw; }
            }
            var meshes = Straw.Meshes();
            var tex = Straw.WispMaterial();
            if (meshes.Length == 0 || tex == null) return;
            var rng = new System.Random(1216);
            float F(double a, double b) => (float)(a + (b - a) * rng.NextDouble());
            var parts = new List<CombineInstance>();
            float x0 = B.InX0 + .1f, x1 = B.InX1 - .1f, z0 = B.LandingZ0 + .05f, z1 = B.Pile2Z - .05f;
            int count = (int)((x1 - x0) * (z1 - z0) * 55f);   // thick: the boards nowhere bare
            for (int i = 0; i < count; i++)
            {
                var at = new Vector3(F(x0, x1), B.LandingY + F(.005f, .03f), F(z0, z1));
                // lying down, any way round, a few propped up a little
                var turn = Quaternion.Euler(F(-5, 5) + (rng.NextDouble() < .08 ? F(-14, 14) : 0f), F(0, 360), F(-8, 8));
                float size = F(.8f, 1.35f);
                parts.Add(new CombineInstance { mesh = meshes[rng.Next(meshes.Length)], transform = Matrix4x4.TRS(at, turn, Vector3.one * size) });
            }
            var mesh = new Mesh { name = "KS landing straw", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            mesh.CombineMeshes(parts.ToArray(), true, true);
            mesh.RecalculateBounds();
            var go = new GameObject("KS landing straw (model)");
            go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = tex;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        // ------------------------------------------------------------------ the straw (12-16 2nd)
        // The user: "건초가 생성 되고 떨어지는 효과가 지금 실사가 아니야 그 얇고 건초실을 미리 블렌더로 만들어서 떨어질 때 건초
        // 부스러기 같은 느낌을 들게 해 ... 건초실 효과를 실제 건초 색으로": the loose straws are Blender's (Z1_B16_straw_wisps,
        // ArtSource/.../r1095/b16_straw_wisps.py: a stalk, a crossed pair, a tuft, broken bits), drawn as mesh particles in
        // real hay colours - shaken out as the hand heaves a row up, trailing off it as it flies, thrown up where it lands,
        // tumbling and drifting down slowly; a little pale chaff dust with the landing. Emitted by hand (the systems play with no emission of their own).
        const string WispModel = "KnightStables/Models/Z1/Z1_B16_straw_wisps/";

        sealed class Straw
        {
            readonly Transform frame;
            readonly ParticleSystem wisps, dust;
            float owed;

            public Straw(Transform frame)
            {
                this.frame = frame;
                wisps = System("KS hay wisps", frame, out var wr);
                var main = wisps.main;
                main.maxParticles = 900;
                main.startLifetime = new ParticleSystem.MinMaxCurve(1.4f, 2.4f);
                main.gravityModifier = .32f;                       // straw drifts: slow under its own drag
                main.startRotation3D = true;
                main.startRotationX = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
                main.startRotationY = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
                main.startRotationZ = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
                var spin = wisps.rotationOverLifetime;
                spin.enabled = true;
                spin.separateAxes = true;
                spin.x = new ParticleSystem.MinMaxCurve(-5f, 5f);
                spin.y = new ParticleSystem.MinMaxCurve(-3f, 3f);
                spin.z = new ParticleSystem.MinMaxCurve(-5f, 5f);
                var drag = wisps.limitVelocityOverLifetime;
                drag.enabled = true;
                drag.drag = 2.4f;
                var flutter = wisps.noise;                         // a little side to side as they fall
                flutter.enabled = true;
                flutter.strength = .35f;
                flutter.frequency = .8f;
                flutter.scrollSpeed = .4f;
                var shrink = wisps.sizeOverLifetime;               // gone into the floor's straw at the end
                shrink.enabled = true;
                shrink.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(.8f, 1f), new Keyframe(1f, 0f)));
                wr.renderMode = ParticleSystemRenderMode.Mesh;
                wr.alignment = ParticleSystemRenderSpace.World;
                wr.SetMeshes(Meshes());
                wr.sharedMaterial = WispMaterial();
                wr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

                dust = System("KS hay chaff", frame, out var dr);
                var dm = dust.main;
                dm.maxParticles = 120;
                dm.startLifetime = new ParticleSystem.MinMaxCurve(.6f, 1f);
                dm.gravityModifier = -.02f;
                dm.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
                var dd = dust.limitVelocityOverLifetime;
                dd.enabled = true;
                dd.drag = 3f;
                var fade = dust.colorOverLifetime;
                fade.enabled = true;
                var grad = new Gradient();
                grad.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                             new[] { new GradientAlphaKey(.0f, 0f), new GradientAlphaKey(1f, .15f), new GradientAlphaKey(0f, 1f) });
                fade.color = grad;
                var grow = dust.sizeOverLifetime;
                grow.enabled = true;
                grow.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, .6f), new Keyframe(1f, 1.5f)));
                dr.renderMode = ParticleSystemRenderMode.Billboard;
                var shader = Shader.Find("Sprites/Default");
                if (shader != null) dr.sharedMaterial = new Material(shader) { name = "KS hay chaff", mainTexture = Soft() };
                dr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }

            static ParticleSystem System(string name, Transform parent, out ParticleSystemRenderer r)
            {
                var go = new GameObject(name);
                go.transform.SetParent(parent, false);
                var ps = go.AddComponent<ParticleSystem>();
                ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                var main = ps.main;
                main.playOnAwake = false;
                main.loop = true;                                  // kept playing with no emission of its own: Emit adds to it
                main.duration = 1f;
                main.simulationSpace = ParticleSystemSimulationSpace.World;
                var emission = ps.emission;
                emission.enabled = false;
                var shape = ps.shape;
                shape.enabled = false;
                r = go.GetComponent<ParticleSystemRenderer>();
                ps.Play();
                return ps;
            }

            // The four Blender wisps (their meshes are readable: KnightStablesModelImport). Missing: one thin stalk made here.
            public static Mesh[] Meshes()
            {
                var model = Resources.Load<GameObject>(WispModel + "Z1_B16_straw_wisps");
                var list = new List<Mesh>();
                if (model != null)
                    foreach (var f in model.GetComponentsInChildren<MeshFilter>(true))
                        if (f.sharedMesh != null) list.Add(f.sharedMesh);
                if (list.Count == 0)
                {
                    var m = new Mesh { name = "KS wisp (stand-in)" };
                    m.vertices = new[] { new Vector3(-.1f, 0f, -.005f), new Vector3(-.1f, 0f, .005f), new Vector3(.1f, 0f, .002f), new Vector3(.1f, 0f, -.002f) };
                    m.uv = new[] { new Vector2(0f, 0f), new Vector2(.12f, 0f), new Vector2(.12f, 1f), new Vector2(0f, 1f) };
                    m.triangles = new[] { 0, 1, 2, 0, 2, 3 };
                    m.RecalculateNormals();
                    list.Add(m);
                }
                return list.ToArray();
            }

            // Lit like the bales (the stalks are built with both faces).
            public static Material WispMaterial()
            {
                var shader = Shader.Find("Universal Render Pipeline/Lit");
                if (shader == null) return null;
                var m = new Material(shader) { name = "KS hay wisp", enableInstancing = true };
                var tex = Resources.Load<Texture2D>(WispModel + "z1_r1095_wisp");
                if (tex != null) m.SetTexture("_BaseMap", tex);
                m.SetColor("_BaseColor", tex != null ? Color.white : new Color(.85f, .72f, .42f, 1f));
                m.SetFloat("_Smoothness", .28f);
                m.SetFloat("_Cull", 2f);   // back faces off: each stalk has its own back (b16), each face its own normal
                // Drawn after the opaque pass (solid all the same: One / Zero, depth written): the screen-space ambient occlusion
                // (PC_Renderer, radius 0.25 m) darkens a 1 cm stalk lying on the floor to a black line; it does not reach this queue.
                m.SetFloat("_Surface", 1f);
                m.SetOverrideTag("RenderType", "Transparent");
                m.SetFloat("_Blend", 0f);
                m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.One);
                m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.Zero);
                m.SetFloat("_ZWrite", 1f);
                m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent - 20;
                return m;
            }

            // A soft round puff for the chaff.
            static Texture2D Soft()
            {
                const int N = 32;
                var t = new Texture2D(N, N, TextureFormat.RGBA32, false) { name = "KS hay chaff", wrapMode = TextureWrapMode.Clamp };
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
                return t;
            }

            static float R(float a, float b) => UnityEngine.Random.Range(a, b);

            void Wisp(Vector3 at, Vector3 velocity, float size)
            {
                wisps.Emit(new ParticleSystem.EmitParams
                {
                    position = at,
                    velocity = velocity,
                    startSize = size,
                    startLifetime = R(1.3f, 2.4f),
                    rotation3D = new Vector3(R(0f, 360f), R(0f, 360f), R(0f, 360f)),
                }, 1);
            }

            // Where a thrown row lands (its middle `at`, `width` across): straws thrown up and out of the joins, chaff.
            public void Landed(int k, Vector3 at, float width)
            {
                if (wisps == null) return;
                var right = frame.right;
                var fwd = frame.forward;
                for (int i = 0; i < 70; i++)
                {
                    var p = at + right * ((UnityEngine.Random.value - .5f) * width) + fwd * ((UnityEngine.Random.value - .5f) * T.BaleD)
                            + Vector3.up * R(-.2f, .25f);
                    Wisp(p, Vector3.up * R(.6f, 2.2f) + fwd * R(-1.4f, 1.4f) + right * R(-.6f, .6f), R(.7f, 1.25f));
                }
                if (dust == null) return;
                var chaff = new Color(.92f, .84f, .62f, .38f);
                for (int i = 0; i < 12; i++)
                    dust.Emit(new ParticleSystem.EmitParams
                    {
                        position = at + right * ((UnityEngine.Random.value - .5f) * width) + Vector3.down * (T.BaleH * .3f),
                        velocity = Vector3.up * R(.2f, .6f) + fwd * R(-.6f, .6f),
                        startColor = chaff,
                        startSize = R(.35f, .7f),
                        startLifetime = R(.7f, 1.1f),
                    }, 1);
            }

            // While a row is up (s 2: heaved from behind the edge, u 0..1 of the hold; s 3: flying, u 0..1 of the fall):
            // straws shaken off it - a burst as it comes up over the edge, then a trickle, more while it flies.
            public void Shed(int k, int s, float u, Transform row)
            {
                if (wisps == null || row == null || row.childCount == 0) return;
                float rate = s == 2 ? (u < .35f ? 70f : 14f) : 55f;
                owed += rate * Time.deltaTime;
                int n = Mathf.Min((int)owed, 12);
                owed -= (int)owed;
                for (int i = 0; i < n; i++)
                {
                    var bale = row.GetChild(UnityEngine.Random.Range(0, row.childCount));
                    var p = bale.position + new Vector3(R(-.7f, .7f), R(-.3f, .2f), R(-.45f, .45f));
                    Wisp(p, new Vector3(R(-.4f, .4f), R(-.3f, .5f), R(-.4f, .4f)), R(.6f, 1.1f));
                }
            }
        }
    }
}
