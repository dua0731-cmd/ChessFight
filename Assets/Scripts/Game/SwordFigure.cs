using System.Collections.Generic;
using ChessFight.Network;
using UnityEngine;
using UnityEngine.Rendering;

namespace ChessFight.Game
{
    // R1185: a Sword Fight piece holding its sword, standing as a SwordStance says: what PickStage moves and SwordStills draws. The match's
    // own model (LastSceneFigure) with the sword its player wears (SwordSkins), the sword larger than it is fought with, as in the film the
    // user chose the screen by.
    public sealed class SwordFigure
    {
        // From this lean on it turns about its middle, not its feet (a somersault).
        const float RollFrom = 12f, RollBy = 50f, MiddleShare = .45f;

        public readonly LastSceneFigure Piece;
        public readonly PieceKind Kind;
        readonly Transform sword;
        readonly float held, reach;

        SwordFigure(LastSceneFigure piece, Transform sword)
        {
            Piece = piece;
            Kind = piece.Kind;
            this.sword = sword;
            held = Held(Kind);
            reach = sword != null ? Reach(sword) : 0f;
        }

        /// <summary>`model`: the sword's (SwordSkins.Source, or the piece's own); null: bare-handed. `shadows`: it stands among other things
        /// under a scene's own light (the result's board), not before a stage's camera.</summary>
        public static SwordFigure Build(PieceKind kind, int team, int skin, GameObject model, Transform parent, bool shadows = false)
        {
            var piece = LastSceneFigure.Build(kind, team == 1 ? 1 : 0, parent);
            if (piece == null) return null;
            Transform sword = null;
            if (model != null && piece.Hand(1) != null)
            {
                sword = LastSceneArt.Group(parent, "Sword", Vector3.zero).transform;
                var made = SwordSkins.Stand(model, sword, kind, skin);
                var steel = skin < 0 ? Resources.Load<Material>(SwordModels.Own + "Team/" + kind + (team == 1 ? "_Black" : "_White")) : null;
                if (steel != null) foreach (var r in made.GetComponentsInChildren<Renderer>(true)) r.sharedMaterial = steel;
            }
            var figure = new SwordFigure(piece, sword);
            if (!shadows) figure.Dress();
            return figure;
        }

        void Dress()
        {
            foreach (var root in new[] { Piece.Root.transform, sword })
                if (root != null)
                    foreach (var r in root.GetComponentsInChildren<Renderer>(true))
                    {
                        r.shadowCastingMode = ShadowCastingMode.Off;
                        r.receiveShadows = false;
                    }
        }

        // How much larger than its model a sword is against a figure of the menus' size.
        static float Held(PieceKind kind) =>
            kind == PieceKind.King ? 1.68f : kind == PieceKind.Queen ? 2.23f : kind == PieceKind.Rook ? 2.23f : kind == PieceKind.Bishop ? 1.75f : 1.96f;

        // How far the point is over the hand.
        static float Reach(Transform sword)
        {
            var shape = sword.GetComponentInChildren<MeshFilter>();
            return shape == null || shape.sharedMesh == null ? 1f
                : sword.InverseTransformPoint(shape.transform.TransformPoint(new Vector3(0f, shape.sharedMesh.bounds.max.y, 0f))).y;
        }

        public bool Shown
        {
            get => Piece.Root.activeSelf;
            set
            {
                if (Piece.Root.activeSelf != value) Piece.Root.SetActive(value);
                if (sword != null && sword.gameObject.activeSelf != value) sword.gameObject.SetActive(value);
            }
        }

        /// <summary>Stands it so, `size` times its own, its spot the stage's middle; the camera looks along the stage's +Z.</summary>
        public void Stand(in SwordStance s, float size)
        {
            var turn = Quaternion.Euler(0f, 180f - s.Yaw, 0f) * Quaternion.Euler(s.Lean, 0f, 0f);
            float share = Mathf.Clamp01((Mathf.Abs(s.Lean) - RollFrom) / RollBy), middle = LobbyStage.MenuTall(Kind) * MiddleShare * share * share * (3f - 2f * share);
            var up = Vector3.up * middle;
            var root = Piece.Root.transform;
            root.localRotation = turn;
            root.localPosition = (new Vector3(s.X, s.Y, s.Z) + up - turn * up) * size;
            root.localScale = Vector3.one * size;
            Piece.Limbs(s.Tall, Quaternion.Euler(0f, 0f, s.Down), Quaternion.Euler(0f, -s.Fore, 0f) * Quaternion.Euler(0f, 0f, s.Up), s.LegLeft, s.LegRight);
            if (sword == null) return;
            sword.SetPositionAndRotation(Piece.Mitten, Piece.Facing * Quaternion.Euler(0f, 0f, -s.Blade) * Quaternion.Euler(s.BladeFore, 0f, 0f));
            sword.localScale = Vector3.one * (held * size);
        }

        /// <summary>The sword in the hand of a piece posed by its owner, the blade leaning out by `blade` and forward by `fore` degrees.</summary>
        public void Hold(float blade, float fore)
        {
            if (sword == null) return;
            HeldAt(blade, fore, out var at, out var turn);
            Lay(at, turn);
        }

        public void HeldAt(float blade, float fore, out Vector3 at, out Quaternion turn)
        {
            at = Piece.Mitten;
            turn = Piece.Facing * Quaternion.Euler(0f, 0f, -blade) * Quaternion.Euler(fore, 0f, 0f);
        }

        /// <summary>The sword wherever it is wanted (dropped, on its way down).</summary>
        public void Lay(Vector3 at, Quaternion turn)
        {
            if (sword == null) return;
            sword.SetPositionAndRotation(at, turn);
            sword.localScale = Vector3.one * held;
        }

        /// <summary>Two points of the blade as it stands now (world): near the guard and at the tip. False without a sword.</summary>
        public bool Blade(out Vector3 low, out Vector3 tip)
        {
            low = tip = default;
            if (sword == null) return false;
            low = sword.TransformPoint(new Vector3(0f, reach * .24f, 0f));
            tip = sword.TransformPoint(new Vector3(0f, reach * .99f, 0f));
            return true;
        }

        public void Destroy()
        {
            if (Piece.Root != null) { Piece.Root.SetActive(false); Object.Destroy(Piece.Root); }
            if (sword != null) { sword.gameObject.SetActive(false); Object.Destroy(sword.gameObject); }
        }
    }

    // The swords' models, asked for in the background as soon as it is known whose they are (one held the picture for a tenth of a second).
    public sealed class SwordModels
    {
        public const string Own = "SwordFightSwords/";
        readonly Dictionary<string, ResourceRequest> asked = new Dictionary<string, ResourceRequest>();
        // R1236: behind a held scene (EntranceAhead) nothing comes in the background; one still missing after this long is loaded at once.
        const float Patience = .8f;
        readonly Dictionary<string, float> askedAt = new Dictionary<string, float>();
        readonly Dictionary<string, GameObject> atOnce = new Dictionary<string, GameObject>();

        public static string Path(PieceKind kind, int skin)
        {
            string source = skin >= 0 ? SwordSkins.Source(skin) : "";
            return source != "" ? source : Own + kind;
        }

        /// <summary>True once it has come in (`model` null: there is none); `wait`: at once, held up until it has.</summary>
        public bool Ready(PieceKind kind, int skin, out GameObject model, bool wait = false)
        {
            model = null;
            if (kind == PieceKind.Pawn) return true;
            string path = Path(kind, skin);
            if (atOnce.TryGetValue(path, out model)) return true;
            if (!asked.TryGetValue(path, out var request))
            {
                if (!EntranceAhead.TryGet(path, out request)) request = Resources.LoadAsync<GameObject>(path);
                asked[path] = request;
                askedAt[path] = Time.realtimeSinceStartup;
            }
            if (!request.isDone && !wait)
            {
                if (Time.realtimeSinceStartup - askedAt[path] < Patience) return false;
                atOnce[path] = model = Resources.Load<GameObject>(path);
                return true;
            }
            model = request.asset as GameObject;
            return true;
        }

        public void Clear() { asked.Clear(); askedAt.Clear(); atOnce.Clear(); }
    }

    // The light the pieces of Sword Fight's screens stand in, wherever their stage is: a warm key from the front, a soft fill, a warm rim
    // from behind on one side and a cool one on the other. Swapped in round one draw of a camera, the scene's own put back after.
    public sealed class SwordLight
    {
        static readonly Color KeyColor = new Color(1f, .95f, .88f), FillColor = new Color(1f, .91f, .82f), WarmRim = new Color(1f, .84f, .58f), CoolRim = new Color(.76f, .84f, 1f);
        // An ivory piece keeps its roundings only below full light (its picture has no more to give); black pieces, and above all their dark
        // steel, need more of it, and more to mirror.
        const float Pale = .62f, PaleRim = .8f, PaleSky = .74f, Dark = 1.35f, DarkRim = 1.5f, DarkSky = 1.25f;
        const float LookAgain = 1f;

        readonly Transform root;
        readonly Light[] own;
        readonly float[] full;
        readonly List<Light> others = new List<Light>(), off = new List<Light>();
        float lookedAt = -10f;

        public SwordLight(Transform root)
        {
            this.root = root;
            // (the camera looks along +Z)
            own = new[]
            {
                Lamp("Key", KeyColor, 1.25f, new Vector3(.52f, -.62f, .80f)), Lamp("Fill", FillColor, .42f, new Vector3(-.76f, -.36f, .66f)),
                Lamp("Warm rim", WarmRim, 1.5f, new Vector3(-.66f, -.52f, -.66f)), Lamp("Cool rim", CoolRim, .9f, new Vector3(.70f, -.42f, -.66f))
            };
            full = new float[own.Length];
            for (int i = 0; i < own.Length; i++) full[i] = own[i].intensity;
        }

        Light Lamp(string name, Color color, float intensity, Vector3 way)
        {
            var light = new GameObject(name).AddComponent<Light>();
            light.transform.SetParent(root, false);
            light.transform.localRotation = Quaternion.LookRotation(way);
            light.type = LightType.Directional;
            light.color = color;
            light.intensity = intensity;
            light.shadows = LightShadows.None;
            light.renderMode = LightRenderMode.ForcePixel;
            light.enabled = false;
            return light;
        }

        /// <summary>One draw of `camera`, what stands before it being of `team`'s colour.</summary>
        public void Draw(Camera camera, RenderTexture target, int team)
        {
            bool dark = team == 1;
            float sky = dark ? DarkSky : PaleSky;
            for (int i = 0; i < own.Length; i++) own[i].intensity = full[i] * (i < 2 ? dark ? Dark : Pale : dark ? DarkRim : PaleRim);
            float now = Time.realtimeSinceStartup;
            if (now - lookedAt > LookAgain)
            {
                lookedAt = now;
                others.Clear();
                foreach (var light in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
                    if (light.type == LightType.Directional && !light.transform.IsChildOf(root)) others.Add(light);
            }
            off.Clear();
            foreach (var light in others)
                if (light != null && light.enabled) { light.enabled = false; off.Add(light); }
            bool fog = RenderSettings.fog;
            var mode = RenderSettings.ambientMode;
            Color above = RenderSettings.ambientSkyColor, equator = RenderSettings.ambientEquatorColor, ground = RenderSettings.ambientGroundColor, flat = RenderSettings.ambientLight;
            var probe = RenderSettings.ambientProbe;   // R1118: the gradient makes the harmonics at once
            float reflection = RenderSettings.reflectionIntensity;
            RenderSettings.fog = false;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(.42f, .38f, .34f) * sky;
            RenderSettings.ambientEquatorColor = new Color(.31f, .27f, .23f) * sky;
            RenderSettings.ambientGroundColor = new Color(.20f, .14f, .09f) * sky;
            RenderSettings.reflectionIntensity = dark ? 1f : .5f;
            foreach (var light in own) light.enabled = true;
            camera.targetTexture = target;
            camera.Render();
            camera.targetTexture = null;
            foreach (var light in own) light.enabled = false;
            RenderSettings.fog = fog;
            RenderSettings.ambientMode = mode;
            RenderSettings.ambientSkyColor = above;
            RenderSettings.ambientEquatorColor = equator;
            RenderSettings.ambientGroundColor = ground;
            if (mode == AmbientMode.Flat) RenderSettings.ambientLight = flat;
            ZoneLight.PutBackAmbient(probe);   // last: the colours put back may have made them again
            RenderSettings.reflectionIntensity = reflection;
            foreach (var light in off) if (light != null) light.enabled = true;
        }
    }
}
