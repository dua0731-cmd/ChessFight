using System.Collections.Generic;
using ChessFight.Network;
using UnityEngine;
using UnityEngine.Rendering;
#if CF_URP
using UnityEngine.Rendering.Universal;
#endif

namespace ChessFight.Game
{
    // R1135 (the user, 2026-12-23: "지금 뭔가 로비 화면이 마음에 안들어 직접 디자인 해서 너가 얼마나 대단한지 보여줘 전체 적인 배치는
    // JY 배치를 참고해주면 돼"): the kingdom hall's lobby view made anew round the player.
    //   view   the board stands near the camera and the camera is low, so my pawn is a third of the screen tall, left of the
    //          middle (JY's layout), with the whole stair end behind it (two fifths and more at first; the user 2026-12-23: "기물이랑
    //          카메라랑 좀 가까워서 부담스럽고"); the whole board stays in view (QA 20). With three or
    //          more on the board the camera draws back a little to the right. It gives way a little to the pointer and glides
    //          in when the lobby opens; both rest with 화면 흔들림 줄이기.
    //   light  the beam through the rose window comes down on my pawn from behind (LobbyStage.Hall.Sunset.cs). The pieces have
    //          lights of their own (a rendering layer): the hall's fills, there for the walls, lit them evenly from all sides
    //          and they looked cut out of paper.
    //   floor  a soft shade under every piece and, from 중간 quality up, the pieces mirrored in the polished board.
    //   life   the pieces breathe, shift their weight and look about; mine looks at the pointer; now and then one waves, hops
    //          or cheers. A newcomer drops in, and everybody hops when 매칭 시작 is pointed at (Excite).
    public sealed partial class LobbyStage
    {
        // ---------- where things stand (metres) ----------
        static readonly Vector3 FrontBoard = new Vector3(0f, 0f, -4.45f);   // the board's middle in the hall
        // From the board's middle: me, then to the right of me as far as the mode card; the back row in the gaps of the front
        // one, from the right; the last to my left. Nobody stands behind another's head, and the crown on the left pedestal of
        // the stairs stays clear of mine.
        static readonly Vector2[] FrontPlaces =
        {
            new Vector2(-1.3f, -.65f), new Vector2(-.1f, -.25f), new Vector2(.99f, -.25f),
            new Vector2(.62f, 1.55f), new Vector2(-.89f, 1.55f), new Vector2(-2.28f, .2f)
        };
        const float FigureTall = 1.774f;   // a pawn of scale 1, feet to top

        // The camera: with one or two on the board, and with more; looking up by FrontTilt degrees. Farther back than z -13.2 the
        // hall's front lanterns come into the picture, cut by its sides, and lower down the stage's bare front edge: to have the
        // pieces smaller, move them back on the board (FrontPlaces).
        public static Vector3 FrontEye = new Vector3(-.28f, 1.85f, -12.9f), FrontEyeWide = new Vector3(-.12f, 1.90f, -13.1f);
        public static float FrontTilt = 3f;
        static readonly Vector2 FrontGive = new Vector2(.17f, .06f);         // how far it gives way to the pointer
        static readonly Vector3 FrontFrom = new Vector3(.5f, .45f, -1.7f);   // where it glides in from
        const float FrontArrive = 1.5f;

        float frontWide, frontWideTo, frontSince = -1f;
        Vector2 give, pointerAt;
        bool pointerIn;
        /// <summary>Where the pointer is, -1..1 each way, for pictures taken without a mouse; null: the mouse's own place.</summary>
        public static Vector2? PointerTest;

        void FrontAim(float t, ref Vector3 at, ref Vector3 look)
        {
            var eye = Vector3.Lerp(FrontEye, FrontEyeWide, Smooth(frontWide));
            float depth = FrontBoard.z + FrontPlaces[0].y - eye.z;   // to my pawn
            look = eye + new Vector3(0f, Mathf.Tan(FrontTilt * Mathf.Deg2Rad) * depth, depth);
            at = eye + new Vector3(give.x * FrontGive.x, give.y * FrontGive.y, 0f);
            if (GameSettings.ReduceShake || frontSince < 0f) return;
            float far = 1f - Mathf.Clamp01((t - frontSince) / FrontArrive);
            at += FrontFrom * (far * far * far);
        }

        // The pointer's place on the screen, -1..1 from the middle; false when it is off the window.
        static bool Pointer(out Vector2 at)
        {
            at = Vector2.zero;
            if (PointerTest.HasValue) { at = PointerTest.Value; return true; }
            try
            {
                if (Screen.width <= 0 || Screen.height <= 0) return false;
                var p = Input.mousePosition;
                at = new Vector2(p.x / Screen.width * 2f - 1f, p.y / Screen.height * 2f - 1f);
                return Mathf.Abs(at.x) <= 1f && Mathf.Abs(at.y) <= 1f;
            }
            catch (System.InvalidOperationException) { return false; }
        }

        // ---------- light ----------

        const uint HallLayer = 1u, BoardLayer = 1u << 5, PartyLayer = 1u << 6;   // rendering layers
        static readonly int OwnLightsId = Shader.PropertyToID("_OwnLights");
        readonly Dictionary<Material, Material> ownLit = new Dictionary<Material, Material>();

        static void LightOnly(Light light, uint layers, bool shadowsOfParty = false)
        {
            light.renderingLayerMask = unchecked((int)layers);
#if CF_URP
            var data = light.GetUniversalAdditionalLightData();
            data.renderingLayers = layers;
            if (!shadowsOfParty) return;
            data.customShadowLayers = true;   // the hall's half a million corners stay out of this light's shadow map
            data.shadowRenderingLayers = PartyLayer;
#endif
        }

        // From the front left a warm key with the pieces' own shadows, from the right a little cool sky to draw the shaded side,
        // and from behind the right a gold edge; the sunbeam gives the other one. While the party runs to the gate the three
        // go along and turn with the camera, so the pieces do not run out of their own light.
        static readonly Vector3 PartyMiddle = FrontBoard + new Vector3(-.3f, 1.3f, -.45f);
        Transform partyRig;

        void HallPartyLight(Transform root)
        {
            partyRig = LastSceneArt.Group(root, "Party Lights", PartyMiddle).transform;
            FrontSpot(partyRig, "Party Key", new Vector3(-3.4f, 3.2f, -4.4f), 0xFFEBD0, 1.15f, 62f, PartyLayer | BoardLayer, true);
            FrontSpot(partyRig, "Party Fill", new Vector3(4.6f, .8f, -4.2f), 0xC6C4EA, .24f, 70f, PartyLayer, false);
            FrontSpot(partyRig, "Party Edge", new Vector3(3.4f, 2.8f, 4.2f), 0xFFBE70, 1.5f, 70f, PartyLayer, false);
        }

        // The gold crown on the stage's front face (HallCrown) is seen whole on a walk. From the front row's camera only its top would
        // stick up over the lower edge of the screen, so it is away until that camera is left.
        Transform stageCrown;
        bool crownSought;

        void TickStageCrown()
        {
            if (!hall) return;
            if (!crownSought)
            {
                crownSought = true;
                foreach (var t in GetComponentsInChildren<Transform>(true)) if (t.name == "Stage Crown") { stageCrown = t; break; }
            }
            if (stageCrown == null) return;
            bool shown = cameraBlend > 0f;
            if (stageCrown.gameObject.activeSelf != shown) stageCrown.gameObject.SetActive(shown);
        }

        // After the camera is where it is this frame (Aim).
        void TickPartyRig()
        {
            TickStageCrown();
            if (partyRig == null || view == null) return;
            if (partyAway && !walking && standAt != null)
            {
                // over a page's stand, wherever on the screen it is
                partyRig.localPosition = standSpot + Vector3.up * (1.05f * standSize);
                partyRig.localRotation = Quaternion.identity;
                return;
            }
            if (cameraBlend <= 0f)
            {
                partyRig.localPosition = PartyMiddle;
                partyRig.localRotation = Quaternion.identity;
                return;
            }
            var ahead = view.transform.forward;
            float along = Smooth(Mathf.Clamp01(cameraBlend / .2f));
            partyRig.localPosition = Vector3.Lerp(PartyMiddle, lastParty + Vector3.up * .3f, along);
            partyRig.localRotation = Quaternion.Euler(0f, Mathf.Atan2(ahead.x, ahead.z) * Mathf.Rad2Deg, 0f);
        }

        // A spot light at `from` in the rig, aimed at the rig's middle.
        internal static void FrontSpot(Transform rig, string name, Vector3 from, int color, float power, float angle, uint layers, bool shadows)
        {
            var light = new GameObject(name).AddComponent<Light>();
            light.transform.SetParent(rig, false);
            light.transform.localPosition = from;
            light.transform.localRotation = Quaternion.LookRotation(-from);
            float d = from.magnitude;
            light.type = LightType.Spot;
            light.color = MenuArt.Hex(color);
            light.range = d * 3f;
            light.intensity = power * d * d;   // `power` where it is aimed
            light.spotAngle = angle;
            light.innerSpotAngle = angle * .5f;
            light.shadows = shadows ? LightShadows.Soft : LightShadows.None;
            light.shadowStrength = .7f;
            light.shadowNearPlane = .3f;
            LightOnly(light, layers, shadows);
        }

        // A piece, or anything else shown with the party's light: lit by that light alone, and seen by the board's mirror.
        void PartyLook(GameObject body)
        {
            if (!hall || body == null) return;
            foreach (var r in body.GetComponentsInChildren<Renderer>(true))
            {
                r.renderingLayerMask = PartyLayer;
                r.gameObject.layer = MirrorLayer;
                var mats = r.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < mats.Length; i++)
                {
                    var m = mats[i];
                    if (m == null || !m.HasProperty(OwnLightsId) || ownLit.ContainsValue(m)) continue;
                    if (!ownLit.TryGetValue(m, out var own) || own == null)
                    {
                        own = new Material(m) { name = m.name + " (lobby)" };
                        own.SetFloat(OwnLightsId, 1f);
                        ownLit[m] = own;
                    }
                    mats[i] = own;
                    changed = true;
                }
                if (changed) r.sharedMaterials = mats;
            }
        }

        // ---------- the shade under the feet ----------

        readonly Transform[] shades = new Transform[Spots];
        readonly Material[] shadeMaterials = new Material[Spots];
        static readonly Color ShadeColor = new Color(.10f, .045f, .02f, .8f);

        void TickShade(int i)
        {
            bool on = hall && bodies[i] != null && bodies[i].activeSelf && figures[i] != null;
            if (!on) { if (shades[i] != null) shades[i].gameObject.SetActive(false); return; }
            if (shades[i] == null)
            {
                shadeMaterials[i] = LastSceneArt.Blended("party shade", MenuArt.RadialTexture(), ShadeColor, false);
                shades[i] = LastSceneArt.Part(transform, "Party Shade", LastSceneArt.Panel(1f, 1f), shadeMaterials[i], Vector3.zero, Quaternion.Euler(90f, 0f, 0f), null, false).transform;
            }
            // Follows the piece over the floor; smaller and fainter the higher it hops.
            var at = bodies[i].transform.localPosition;
            float floor = walking ? Mathf.Min(at.y, Top) : Top, up = Mathf.Max(0f, at.y - floor);
            float k = 1f / (1f + 2.6f * up), size = bodies[i].transform.localScale.x;
            shades[i].gameObject.SetActive(true);
            shades[i].localPosition = new Vector3(at.x, floor + .014f, at.z);
            shades[i].localScale = new Vector3(1.42f, 1.12f, 1f) * (size * (.75f + .25f * k));
            var c = ShadeColor;
            c.a *= k;
            shadeMaterials[i].color = c;
        }

        // ---------- the pieces mirrored in the board ----------

        const int MirrorLayer = 4;   // "Water" in the tag manager: unused elsewhere (IntroStage.Gloss keeps its floor there)
        Camera mirror;
        RenderTexture mirrorPicture;
        Material mirrorMaterial;
        GameObject mirrorSheet;

        // How much of the lobby's finery this PC draws: 0 for 낮음, 1 for 중간, 2 for 높음 (사용자 지정: by its 세부 묘사).
        static int Finery
        {
            get { int p = GameSettings.PresetShown; return p >= 0 && p < 3 ? p : Mathf.Clamp(GameSettings.DetailShown, 0, 2); }
        }

        void HallMirror(Transform board)
        {
            var shader = Resources.Load<Shader>("Lobby/KingdomHall/PartyMirror");
            if (shader == null) return;
            mirrorMaterial = new Material(shader) { name = "Party mirror" };
            float size = 10.4f * BoardScale;
            mirrorSheet = LastSceneArt.Part(board, "Party Mirror", LastSceneArt.Panel(size, size), mirrorMaterial, new Vector3(0f, Top + .009f, 0f), Quaternion.Euler(90f, 0f, 0f), null, false);
            mirror = new GameObject("Party Mirror Eye").AddComponent<Camera>();
            mirror.transform.SetParent(transform, false);
            mirror.clearFlags = CameraClearFlags.SolidColor;
            mirror.backgroundColor = Color.clear;
            mirror.cullingMask = 1 << MirrorLayer;
            mirror.allowHDR = false;
            mirror.allowMSAA = false;
#if CF_URP
            var data = mirror.GetUniversalAdditionalCameraData();
            data.renderShadows = false;
            data.renderPostProcessing = false;
            data.requiresDepthOption = CameraOverrideOption.Off;
            data.requiresColorOption = CameraOverrideOption.Off;
#endif
        }

        void TickMirror()
        {
            if (mirror == null) return;
            bool on = Finery > 0 && !walking && cameraBlend <= 0f && !softUp && !covered;
            if (mirror.enabled != on) { mirror.enabled = on; mirrorSheet.SetActive(on); }
            if (!on) return;
            int w = Mathf.Max(64, view.pixelWidth / 2), h = Mathf.Max(64, view.pixelHeight / 2);
            if (mirrorPicture == null || mirrorPicture.width != w || mirrorPicture.height != h)
            {
                mirror.targetTexture = null;
                if (mirrorPicture != null) { mirrorPicture.Release(); Destroy(mirrorPicture); }
                mirrorPicture = new RenderTexture(w, h, 16, RenderTextureFormat.ARGB32) { name = "Party mirror", wrapMode = TextureWrapMode.Clamp };
                mirror.targetTexture = mirrorPicture;
                mirrorMaterial.SetTexture("_ReflTex", mirrorPicture);
            }
            mirror.depth = view.depth - 1f;
            mirror.fieldOfView = view.fieldOfView;
            mirror.aspect = view.aspect;
            mirror.nearClipPlane = view.nearClipPlane;
            mirror.farClipPlane = 40f;
            var at = view.transform.position;
            var forward = view.transform.forward;
            float top = transform.TransformPoint(new Vector3(0f, Top, 0f)).y;
            mirror.transform.SetPositionAndRotation(new Vector3(at.x, 2f * top - at.y, at.z), Quaternion.LookRotation(new Vector3(forward.x, -forward.y, forward.z), Vector3.up));
        }

        // ---------- motes in the sunbeam ----------

        Material dustMaterial;
        GameObject dust;

        void HallDust(Transform root, Vector3 window, Vector3 travel)
        {
            var shader = Resources.Load<Shader>("Lobby/KingdomHall/BeamDust");
            if (shader == null) return;
            const int count = 260;
            var seeds = new Vector3[count * 4];
            var corners = new Vector2[count * 4];
            var quads = new int[count * 6];
            var random = new System.Random(1135);
            for (int i = 0; i < count; i++)
            {
                var seed = new Vector3((float)random.NextDouble(), (float)random.NextDouble(), (float)random.NextDouble());
                int v = i * 4;
                for (int k = 0; k < 4; k++) seeds[v + k] = seed;
                corners[v] = new Vector2(-1, -1); corners[v + 1] = new Vector2(1, -1); corners[v + 2] = new Vector2(1, 1); corners[v + 3] = new Vector2(-1, 1);
                int q = i * 6;
                quads[q] = v; quads[q + 1] = v + 1; quads[q + 2] = v + 2; quads[q + 3] = v; quads[q + 4] = v + 2; quads[q + 5] = v + 3;
            }
            var mesh = new Mesh { name = "Beam dust", vertices = seeds, uv = corners, triangles = quads, bounds = new Bounds(Vector3.zero, Vector3.one * 1.2f) };
            dustMaterial = new Material(shader) { name = "Beam dust" };
            dustMaterial.SetVector("_WinCentre", window);
            dustMaterial.SetVector("_SunDir", travel);
            dustMaterial.SetFloat("_WinHalf", RosePatternHalf);
            // the air round the party and behind it
            dust = LastSceneArt.Part(root, "Beam Dust", mesh, dustMaterial, new Vector3(-1.2f, 2.6f, -4.6f), null, new Vector3(7f, 5f, 9f), false);
            dust.GetComponent<MeshRenderer>().receiveShadows = false;
        }

        // ---------- life ----------

        enum Act { None, Wave, Hop, Look, Cheer }
        static readonly float[] ActSeconds = { 0f, 2.1f, 1.05f, 2.6f, 1.7f };
        readonly Act[] acts = new Act[Spots];
        readonly float[] actAt = new float[Spots], actNext = new float[Spots], born = new float[Spots], sizes = new float[Spots];
        float lookYaw, lookLean, excitedAt = -10f;
        const float ArmDown = -.62f, DropSeconds = .34f;

        void Do(int i, Act act, float delay = 0f)
        {
            acts[i] = act;
            actAt[i] = Time.unscaledTime + delay;
            actNext[i] = actAt[i] + ActSeconds[(int)act] + Random.Range(5f, 10f) + (i == 0 ? 0f : 3f);
        }

        /// <summary>The party looks forward to it: a hop each, one after another (매칭 시작 pointed at).</summary>
        public void Excite()
        {
            float now = Time.unscaledTime;
            if (now - excitedAt < 1.4f || partyAway || walking) return;
            excitedAt = now;
            for (int i = 0; i < Spots; i++) if (figures[i] != null && !shown[i].Invite) Do(i, Act.Hop, i * .07f);
        }

        /// <summary>The piece under a point of the screen (0..1 from the bottom left), or -1.</summary>
        public int PieceAt(Vector2 screen)
        {
            if (view == null || partyAway || walking) return -1;
            int best = -1;
            float near = float.MaxValue;
            for (int i = 0; i < Spots; i++)
            {
                if (figures[i] == null || shown[i].Invite) continue;
                var foot = view.WorldToViewportPoint(transform.TransformPoint(SpotPosition(i)));
                var head = view.WorldToViewportPoint(transform.TransformPoint(SpotPosition(i) + Vector3.up * TallOf(i)));
                if (foot.z <= 0f || foot.z >= near) continue;
                float half = (head.y - foot.y) * .33f / view.aspect;
                if (screen.y < foot.y || screen.y > head.y || Mathf.Abs(screen.x - foot.x) > half) continue;
                near = foot.z;
                best = i;
            }
            return best;
        }

        /// <summary>A click on a piece: it waves, cheers or hops, not the same twice running.</summary>
        public void Greet(int i)
        {
            if (i < 0 || i >= Spots || figures[i] == null || shown[i].Invite) return;
            var next = acts[i] == Act.Wave ? Act.Cheer : acts[i] == Act.Cheer ? Act.Hop : Act.Wave;
            Do(i, next);
        }

        static float TallOf(int i) => (i == 0 ? MeScale : MemberScale) * stageScale * FigureTall;

        FigurePose Alive(int i, float t)
        {
            float breath = Mathf.Sin(t * 1.9f + i * 1.7f);
            var p = new FigurePose
            {
                Squash = -.011f * breath,
                Tip = .02f * Mathf.Sin(t * .61f + i * 2.1f),
                Yaw = .06f * Mathf.Sin(t * .43f + i * 1.3f)
            };
            if (i == 0) { p.Yaw += lookYaw; p.Lean += lookLean; }
            float left = ArmDown + .05f * breath, right = left;
            float age = t - actAt[i], length = ActSeconds[(int)acts[i]];
            if (acts[i] != Act.None && age >= length) { acts[i] = Act.None; age = 0f; }
            else if (acts[i] == Act.None && t >= actNext[i])
            {
                if (actNext[i] > 0f) Do(i, i == 0 ? (Act)Random.Range(1, 5) : Random.value < .5f ? Act.Look : (Act)Random.Range(1, 4));
                else actNext[i] = t + Random.Range(2.5f, 6f) + i;   // just stood up
                age = t - actAt[i];
                length = ActSeconds[(int)acts[i]];
            }
            if (acts[i] != Act.None && age >= 0f)
            {
                float e = Smooth(Mathf.Clamp01(age / .22f)) * Smooth(Mathf.Clamp01((length - age) / .32f));   // into the act and out of it
                switch (acts[i])
                {
                    case Act.Wave:
                        right = Mathf.Lerp(right, 1.72f + .42f * Mathf.Sin(age * 12.5f), e);
                        p.Tip += .07f * e;
                        p.Yaw *= 1f - e;
                        Spring(ref p, age, 0f, .34f, .07f);
                        break;
                    case Act.Hop:
                        Spring(ref p, age, 0f, .44f, .2f);
                        Spring(ref p, age, .46f, .5f, .3f);
                        left = Mathf.Lerp(left, .55f, Mathf.Clamp01(p.Jump * 6f));
                        right = left;
                        break;
                    case Act.Look:
                        p.Yaw += .55f * Mathf.Sin(age / length * Mathf.PI * 2f) * e;
                        p.Lean += .05f * e;
                        break;
                    case Act.Cheer:
                        for (int k = 0; k < 3; k++) Spring(ref p, age, .08f + k * .46f, .42f, .22f);
                        left = Mathf.Lerp(left, 1.6f + .5f * Mathf.Clamp01(p.Jump * 5f), e);
                        right = left;
                        break;
                }
            }
            float since = t - born[i];
            if (since < DropSeconds + .3f)
            {
                // a newcomer drops onto its square
                float fall = Mathf.Clamp01(since / DropSeconds);
                p.Jump += 1.5f * (1f - fall * fall);
                float land = since - DropSeconds;
                if (land > 0f) p.Squash += .16f * Mathf.Sin(Mathf.Clamp01(land / .3f) * Mathf.PI) * (1f - land / .3f);
                else { left = Mathf.Lerp(1.1f, left, fall); right = left; }
            }
            p.ArmLeft = left;
            p.ArmRight = right;
            return p;
        }

        // One jump of `height` that starts at `from`: a crouch, the flight, a soft landing.
        internal static void Spring(ref FigurePose p, float age, float from, float seconds, float height)
        {
            float u = (age - from) / seconds;
            if (u <= 0f || u >= 1f) return;
            const float crouch = .2f, land = .78f;
            if (u < crouch) p.Squash += .10f * Mathf.Sin(u / crouch * Mathf.PI * .5f);
            else if (u < land)
            {
                float v = (u - crouch) / (land - crouch);
                p.Jump += height * 4f * v * (1f - v);
                p.Squash -= .05f * Mathf.Sin(v * Mathf.PI);
            }
            else p.Squash += .09f * Mathf.Sin((u - land) / (1f - land) * Mathf.PI);
        }

        // ---------- every frame ----------

        void TickFront(float t, float dt)
        {
            if (!hall) return;
            if (frontSince < 0f) frontSince = t;
            int count = 0;
            for (int i = 0; i < Spots; i++) if (bodies[i] != null) count++;
            frontWideTo = count > 2 ? 1f : 0f;
            frontWide = t - frontSince < .3f ? frontWideTo : Mathf.MoveTowards(frontWide, frontWideTo, dt / .9f);

            pointerIn = Pointer(out pointerAt);
            bool still = GameSettings.ReduceShake || walking;
            var to = pointerIn && !still ? Vector2.ClampMagnitude(pointerAt, 1f) : Vector2.zero;
            if (!softUp) give = Vector2.Lerp(give, to, 1f - Mathf.Exp(-dt * 3.2f));

            // my pawn looks at the pointer
            float yaw = 0f, lean = 0f;
            if (pointerIn && !partyAway && view != null)
            {
                var me = view.WorldToViewportPoint(transform.TransformPoint(SpotPosition(0) + Vector3.up * (TallOf(0) * .8f)));
                yaw = -Mathf.Clamp((pointerAt.x * .5f + .5f - me.x) * 1.15f, -.55f, .55f);
                lean = -Mathf.Clamp((pointerAt.y * .5f + .5f - me.y) * .22f, -.09f, .07f);
            }
            float ease = 1f - Mathf.Exp(-dt * 5f);
            lookYaw = Mathf.Lerp(lookYaw, yaw, ease);
            lookLean = Mathf.Lerp(lookLean, lean, ease);
            if (dust != null && dust.activeSelf != Finery > 0) dust.SetActive(Finery > 0);
            if (roseShafts != null) roseShafts.SetFloat("_Steps", ShaftSteps[Finery]);
        }

        void TickUnderParty()
        {
            if (!hall) return;
            for (int i = 0; i < Spots; i++) TickShade(i);
            TickMirror();
        }

        void DisposeFront()
        {
            EndGood();
            DisposeSoft();
            if (mirror != null) mirror.targetTexture = null;
            if (mirrorPicture != null) { mirrorPicture.Release(); Destroy(mirrorPicture); }
            if (mirrorMaterial != null) Destroy(mirrorMaterial);
            if (dustMaterial != null) Destroy(dustMaterial);
            foreach (var m in ownLit.Values) if (m != null) Destroy(m);
            ownLit.Clear();
            foreach (var m in shadeMaterials) if (m != null) Destroy(m);
        }
    }
}
