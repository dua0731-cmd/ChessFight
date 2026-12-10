using System.Collections.Generic;
using ChessFight.Game;
using UnityEngine;
using UnityEngine.Rendering;
using L = ChessFight.RagdollLab.PracticeYardLayout;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// How the yard's chess game looks while it is played (R894, user 11-28, with a picture of the flat yellow and
    /// green squares: "여기 체스게임 할 때 그래픽좋게 만들어주고 효과 추가해줘"). The squares keep their stone and
    /// walnut; what is going on is drawn over them in modelled marks (YardMark*, ArtSource/PracticeYard/
    /// yard_props_model.py) that glow and breathe: the picked square a gold frame on a glow plate, an empty square it
    /// may go to a gold gem, a piece it may take red corner brackets, the last move a soft blue plate, a king in check
    /// a red plate that pulses and gives off red sparks. And what happens: a piece picked up throws gold sparks and a
    /// ring, floats turning slowly over the pawn with a warm light under it; set down it lands with a squash and a puff
    /// and a ring; a piece taken is knocked off the board spinning, shrinks away in sparks; a pawn promoted bursts in
    /// gold; Black's sliding piece leaves a gold trail; a won game ends in fireworks over the board, a lost one in a
    /// dark red burst at the player's king.
    /// Materials are the kinds kept in a build (Resources/URPVariants): Lit with emission for the marks, additive Lit
    /// (black, its emission added, as PawnRushResultStage's lights) for the plates and the ring, additive particles.
    /// </summary>
    public sealed partial class YardChess
    {
        Material markGold, markGem, markRed, plateGold, plateBlue, plateRed, ringLook, sparkLook;
        Texture2D sparkDot;
        ParticleSystem sparks;
        Light carryLight;
        readonly Transform[] plates = new Transform[64], gems = new Transform[64], claws = new Transform[64];
        Transform frame;
        MaterialPropertyBlock block;

        struct Ring { public Transform t; public Renderer r; public float since, life, from, to; public Color color; }
        struct Flyer { public Transform t; public Vector3 v, spin; public float since; }
        struct Bounce { public Transform t; public float since; }
        readonly List<Ring> rings = new List<Ring>();
        readonly List<Flyer> flyers = new List<Flyer>();
        readonly List<Bounce> bounces = new List<Bounce>();
        readonly List<Transform> ringPool = new List<Transform>();
        readonly List<float> fireworksAt = new List<float>();
        float checkSparkAt;

        static readonly Color Gold = new Color(1f, .72f, .22f), Red = new Color(1f, .22f, .14f), Blue = new Color(.35f, .6f, 1f);

        void SetUpFx()
        {
            block = new MaterialPropertyBlock();
            markGold = Glowing(new Color(.95f, .7f, .25f), new Color(.9f, .55f, .1f));
            markGem = Glowing(new Color(1f, .85f, .4f), new Color(1.2f, .8f, .2f));
            markRed = Glowing(new Color(.9f, .2f, .12f), new Color(1f, .12f, .05f));
            plateGold = Additive(Gold * .5f);
            plateBlue = Additive(Blue * .38f);
            plateRed = Additive(Red * .6f);
            ringLook = Additive(Color.white);
            BuildSparks();
            var lightGo = new GameObject("Carried piece light");
            lightGo.transform.SetParent(transform, false);
            carryLight = lightGo.AddComponent<Light>();
            carryLight.type = LightType.Point;
            carryLight.color = new Color(1f, .78f, .45f);
            carryLight.range = 3.2f;
            carryLight.intensity = 0f;
            carryLight.shadows = LightShadows.None;
            carryLight.enabled = false;
            SetUpSound();
        }

        // ------------------------------------------------------------------ sounds (R899, the design's step 6)
        // The board had none. All from sounds the game already has: picking up and setting down a piece the menu's own
        // piece knock (UiSound/MenuPiece, the title screen's chess pieces), a piece taken, a check, a mate, a draw and a
        // promotion the mini-games' chess sounds (Resources/PawnRushMiniGameSfx), the player's win the mini-game done, a
        // loss the falling piece. Half in space from the board's middle: the player on it hears them full, the others
        // round it hear a game going on.

        AudioSource chessVoice;
        readonly Dictionary<string, AudioClip> chessClips = new Dictionary<string, AudioClip>();
        float winSoundAt = -1f;
        /// <summary>For the check: the sounds the board has played (counted in batch mode too, where nothing sounds).</summary>
        public int SoundsMade { get; private set; }

        void SetUpSound()
        {
            if (Application.isBatchMode) return;
            var go = new GameObject("Chess sound");
            go.transform.SetParent(transform, false);
            go.transform.position = L.ChessCentre + Vector3.up;
            chessVoice = go.AddComponent<AudioSource>();
            chessVoice.playOnAwake = false;
            chessVoice.spatialBlend = .5f;
            chessVoice.rolloffMode = AudioRolloffMode.Linear;
            chessVoice.minDistance = 8f;
            chessVoice.maxDistance = 50f;
        }

        void Cue(string path, float volume, float pitch = 1f)
        {
            SoundsMade++;
            if (chessVoice == null) return;
            if (!chessClips.TryGetValue(path, out var clip)) chessClips[path] = clip = Resources.Load<AudioClip>(path);
            if (clip == null) return;
            chessVoice.pitch = pitch * Random.Range(.97f, 1.03f);
            chessVoice.PlayOneShot(clip, volume * GameSettings.Effects);
        }

        const string MiniSfx = "PawnRushMiniGameSfx/", PieceKnock = "UiSound/MenuPiece";

        // After a move: the piece's knock, then what the move did.
        void CueMoved(bool took, bool promoted)
        {
            Cue(PieceKnock, .8f, .9f);
            if (took) Cue(MiniSfx + "sfx_ep_capture", .7f);
            if (promoted) Cue(MiniSfx + "sfx_promo_change", .7f);
            if (position != null && position.InCheck && position.Over() == ChessPosition.End.None) Cue(MiniSfx + "sfx_check", .6f);
        }

        void CueEnded(ChessPosition.End how)
        {
            if (how == ChessPosition.End.Checkmate)
            {
                Cue(MiniSfx + "sfx_mate", .85f);
                if (Watching) return;   // two others' game: nobody here won or lost
                if (position.White != PlaysWhite) winSoundAt = Time.time + .5f;   // the side to move is mated: the other won
                else Cue(MiniSfx + "sfx_piece_fall", .7f);
            }
            else Cue(MiniSfx + "sfx_stalemate", .75f);
        }

        // Every frame (FxStep): the win's fanfare a moment after the mate.
        void CueStep(float now)
        {
            if (winSoundAt >= 0f && now >= winSoundAt) { winSoundAt = -1f; Cue(MiniSfx + "sfx_mg_complete", .85f); }
        }

        void TearDownFx()
        {
            if (sparkDot != null) Destroy(sparkDot);
        }

        // Lit, its own light on (the marks: they read in the shade too).
        Material Glowing(Color color, Color glow)
        {
            var m = Made(color, .75f);
            LitMaterials.SetMetallic(m, .6f);
            LitMaterials.SetEmission(m, glow);
            return m;
        }

        // Light added over what is under it (a black Lit whose emission is blended One + One).
        Material Additive(Color glow)
        {
            var shader = LitMaterials.Lit;
            if (shader == null) return Made(glow, 0f);
            var m = new Material(shader) { name = "Chess glow", color = Color.black };
            made.Add(m);
            LitMaterials.SetSmoothness(m, 0f);
            LitMaterials.SetMetallic(m, 0f);
            LitMaterials.Matte(m);
            LitMaterials.MakeTransparent(m, additive: true, (int)RenderQueue.Transparent + 5);
            LitMaterials.SetEmission(m, glow);
            return m;
        }

        Transform Mark(string model, int square, Material look)
        {
            var t = YardModels.Make(YardModels.Props + model, transform, SquareCentre(square), 0f, 1f, (r, key) => look);
            if (t == null)
            {
                // No model: a thin disc stands in.
                var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                Destroy(go.GetComponent<Collider>());
                go.transform.SetParent(transform, false);
                go.transform.position = SquareCentre(square) + Vector3.up * .04f;
                go.transform.localScale = model == "YardMarkMove" ? new Vector3(.3f, .01f, .3f) : new Vector3(1.1f, .004f, 1.1f);
                go.GetComponent<Renderer>().sharedMaterial = look;
                t = go.transform;
            }
            foreach (var r in t.GetComponentsInChildren<Renderer>()) { r.shadowCastingMode = ShadowCastingMode.Off; }
            t.gameObject.SetActive(false);
            return t;
        }

        /// <summary>The check: how many gems (empty squares to go to) and red brackets (pieces to take) are showing, and
        /// how many taken pieces are in the air.</summary>
        public int GemsShown => CountShown(gems);
        public int ClawsShown => CountShown(claws);
        public int TakenFlying => flyers.Count;
        static int CountShown(Transform[] marks) { int n = 0; foreach (var t in marks) if (t != null && t.gameObject.activeSelf) n++; return n; }

        static void Show(Transform t, bool on) { if (t != null && t.gameObject.activeSelf != on) t.gameObject.SetActive(on); }

        // ------------------------------------------------------------------ the marks over the squares

        void ShowMarks()
        {
            int check = position != null && position.InCheck && ended == ChessPosition.End.None ? position.KingSquare(position.White) : -1;
            for (int i = 0; i < 64; i++)
            {
                bool target = selected >= 0 && targets.ContainsKey(i);
                bool take = target && position.Sq[i] != 0;
                bool gem = target && !take;
                Material plate = i == check ? plateRed : i == selected ? plateGold : take ? plateRed : (i == lastFrom || i == lastTo) ? plateBlue : null;
                if (plate != null)
                {
                    if (plates[i] == null) plates[i] = Mark("YardMarkPlate", i, plateGold);
                    foreach (var r in plates[i].GetComponentsInChildren<Renderer>()) r.sharedMaterial = plate;
                }
                Show(plates[i], plate != null);
                if (gem && gems[i] == null) gems[i] = Mark("YardMarkMove", i, markGem);
                Show(gems[i], gem);
                if (take && claws[i] == null) claws[i] = Mark("YardMarkCapture", i, markRed);
                Show(claws[i], take);
            }
            if (selected >= 0)
            {
                if (frame == null) frame = Mark("YardMarkSelect", 0, markGold);
                frame.position = SquareCentre(selected);
            }
            Show(frame, selected >= 0);
        }

        // Every frame: the marks breathe, the rings spread, the taken pieces fly, the landed ones settle.
        void TickFx(float now, float dt)
        {
            CueStep(now);
            float breathe = .5f + .5f * Mathf.Sin(now * 4.2f);
            if (markGem != null) markGem.SetColor("_EmissionColor", new Color(1.2f, .8f, .2f) * (.55f + .8f * breathe));
            if (markRed != null) markRed.SetColor("_EmissionColor", new Color(1f, .12f, .05f) * (.6f + .9f * breathe));
            if (markGold != null) markGold.SetColor("_EmissionColor", new Color(.9f, .55f, .1f) * (.7f + .6f * breathe));
            if (plateRed != null) plateRed.SetColor("_EmissionColor", Red * (.35f + .55f * (.5f + .5f * Mathf.Sin(now * 6f))));
            if (plateGold != null) plateGold.SetColor("_EmissionColor", Gold * (.35f + .25f * breathe));
            for (int i = 0; i < 64; i++)
                if (gems[i] != null && gems[i].gameObject.activeSelf)
                    gems[i].position = SquareCentre(i) + Vector3.up * (.012f * Mathf.Sin(now * 3f + i));

            // The king in check gives off red sparks now and then.
            if (position != null && position.InCheck && ended == ChessPosition.End.None && now > checkSparkAt)
            {
                checkSparkAt = now + .35f;
                Burst(SquareCentre(position.KingSquare(position.White)) + Vector3.up * .1f, 5, Red, .8f, 1.6f, .12f, .9f, .45f);
            }

            for (int i = rings.Count - 1; i >= 0; i--)
            {
                var ring = rings[i];
                float t = (now - ring.since) / ring.life;
                if (t >= 1f || ring.t == null) { if (ring.t != null) ring.t.gameObject.SetActive(false); rings.RemoveAt(i); continue; }
                float e = 1f - (1f - t) * (1f - t);
                ring.t.localScale = Vector3.one * Mathf.Lerp(ring.from, ring.to, e);
                block.SetColor("_EmissionColor", ring.color * (1f - t) * 1.6f);
                if (ring.r != null) ring.r.SetPropertyBlock(block);
            }

            for (int i = flyers.Count - 1; i >= 0; i--)
            {
                var f = flyers[i];
                if (f.t == null) { flyers.RemoveAt(i); continue; }
                float age = now - f.since;
                f.v += Physics.gravity * dt;
                f.t.position += f.v * dt;
                f.t.Rotate(f.spin * dt, Space.World);
                float shrink = Mathf.Clamp01((age - .45f) / .45f);
                f.t.localScale = Vector3.one * (1f - shrink * shrink);
                flyers[i] = f;
                if (age > .9f)
                {
                    Burst(f.t.position, 26, Red, 2.2f, 1.2f, .16f, .7f, .5f);
                    Burst(f.t.position, 14, Gold, 1.6f, 1.5f, .12f, .6f, .5f);
                    Destroy(f.t.gameObject);
                    flyers.RemoveAt(i);
                }
            }

            for (int i = bounces.Count - 1; i >= 0; i--)
            {
                var b = bounces[i];
                if (b.t == null) { bounces.RemoveAt(i); continue; }
                float t = (now - b.since) / .38f;
                if (t >= 1f) { b.t.localScale = Vector3.one; bounces.RemoveAt(i); continue; }
                // Squashed as it lands, a little too tall coming back, then still.
                float y = 1f - .2f * Mathf.Exp(-6f * t) * Mathf.Cos(t * 11f);
                b.t.localScale = new Vector3(1f / Mathf.Sqrt(y), y, 1f / Mathf.Sqrt(y));
            }

            for (int i = fireworksAt.Count - 1; i >= 0; i--)
            {
                if (now < fireworksAt[i]) continue;
                fireworksAt.RemoveAt(i);
                var at = L.ChessCentre + new Vector3(Random.Range(-3f, 3f), Random.Range(3.5f, 5.5f), Random.Range(-3f, 3f));
                var color = Color.HSVToRGB(Random.value, .7f, 1f);
                Burst(at, 60, color, 4.5f, 0f, .2f, 1.3f, .25f);
                Burst(at, 20, Gold, 2.5f, 0f, .14f, 1.6f, .25f);
            }
        }

        // ------------------------------------------------------------------ the moments

        // A piece is picked up: gold sparks and a ring at its square, the warm light comes on.
        void FxPicked(int square)
        {
            var at = SquareCentre(square) + Vector3.up * .1f;
            Burst(at, 22, Gold, 2.2f, 2f, .14f, .7f, .6f);
            RingAt(square, Gold, .5f, 1.6f, .5f);
            if (carryLight != null) carryLight.enabled = true;
            Cue(PieceKnock, .6f, 1.15f);
        }

        // The piece floats over the pawn turning slowly, bobbing; the light under it.
        void FxCarry(Transform piece, Vector3 over, float now)
        {
            var want = over + Vector3.up * (1.15f + .08f * Mathf.Sin(now * 3.1f));
            piece.position = Vector3.Lerp(piece.position, want, 1f - Mathf.Exp(-14f * Time.deltaTime));
            piece.rotation = Quaternion.Euler(0f, now * 45f, 0f);
            if (carryLight != null)
            {
                carryLight.enabled = true;
                carryLight.transform.position = piece.position + Vector3.up * .2f;
                carryLight.intensity = Mathf.MoveTowards(carryLight.intensity, 2.2f, Time.deltaTime * 8f);
            }
        }

        void FxPutBack()
        {
            if (carryLight != null) { carryLight.intensity = 0f; carryLight.enabled = false; }
        }

        // A move made: the piece lands with a bounce and a puff, a piece taken is knocked away, a promotion bursts.
        void FxMoved(int to, Transform taken, Vector3 takenFrom, bool promoted)
        {
            FxPutBack();
            var at = SquareCentre(to);
            if (pieces.TryGetValue(to, out var landed) && landed != null)
                bounces.Add(new Bounce { t = landed, since = Time.time });
            Burst(at + Vector3.up * .05f, 16, new Color(1f, .9f, .7f), 1.4f, .5f, .18f, .5f, .2f);
            RingAt(to, taken != null ? Red : Gold, .6f, 1.7f, .45f);
            if (taken != null)
            {
                taken.SetParent(transform, true);
                var away = takenFrom - at;
                away.y = 0f;
                if (away.sqrMagnitude < .01f) away = Random.insideUnitCircle.normalized;
                var side = Vector3.Cross(Vector3.up, away).normalized * Random.Range(-1.5f, 1.5f);
                flyers.Add(new Flyer
                {
                    t = taken,
                    v = (away.normalized * 2.6f + side + Vector3.up * 5.2f),
                    spin = new Vector3(Random.Range(-500f, 500f), Random.Range(-200f, 200f), Random.Range(-500f, 500f)),
                    since = Time.time,
                });
                Burst(takenFrom + Vector3.up * .6f, 30, Red, 3f, 1.5f, .16f, .6f, .6f);
            }
            if (promoted)
            {
                Burst(at + Vector3.up * .4f, 50, Gold, 3.2f, 3f, .2f, 1f, .5f);
                RingAt(to, Gold, .6f, 2.6f, .8f);
            }
            CueMoved(taken != null, promoted);
        }

        // Black's piece on its way: a short gold trail.
        void FxTrail(Vector3 at)
        {
            if (sparks == null || Random.value > .6f) return;
            Burst(at + Vector3.up * .3f, 1, Gold, .3f, .4f, .1f, .5f, .1f);
        }

        void FxEnded(ChessPosition.End how)
        {
            FxPutBack();
            CueEnded(how);
            if (how == ChessPosition.End.Checkmate && !position.White)
            {
                // The player won: fireworks over the board.
                for (int i = 0; i < 9; i++) fireworksAt.Add(Time.time + .2f + i * .28f);
            }
            else if (how == ChessPosition.End.Checkmate)
            {
                var king = SquareCentre(position.KingSquare(true));
                Burst(king + Vector3.up * .5f, 60, new Color(.6f, .05f, .05f), 2.4f, 2f, .2f, 1.2f, .5f);
                RingAt(position.KingSquare(true), Red, .6f, 3f, 1f);
            }
            else
            {
                Burst(L.ChessCentre + Vector3.up * 1.5f, 50, new Color(.85f, .9f, 1f), 3f, 1f, .16f, 1.2f, .3f);
            }
        }

        // ------------------------------------------------------------------ rings and sparks

        void RingAt(int square, Color color, float from, float to, float life)
        {
            Transform t = null;
            foreach (var r in ringPool) if (!r.gameObject.activeSelf) { t = r; break; }
            if (t == null)
            {
                t = YardModels.Make(YardModels.Props + "YardMarkRing", transform, Vector3.zero, 0f, 1f, (r, key) => ringLook);
                if (t == null) return;
                foreach (var r in t.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = ShadowCastingMode.Off;
                ringPool.Add(t);
            }
            t.position = SquareCentre(square) + Vector3.up * .005f;
            t.gameObject.SetActive(true);
            rings.Add(new Ring { t = t, r = t.GetComponentInChildren<Renderer>(), since = Time.time, life = life, from = from, to = to, color = color });
        }

        // count sparks at a point: out at `speed`, up by `up`, `size` metres, living `life` seconds; `flat` 0 throws
        // them every way, 1 only along the floor.
        void Burst(Vector3 at, int count, Color color, float speed, float up, float size, float life, float flat)
        {
            if (sparks == null) return;
            var p = new ParticleSystem.EmitParams();
            for (int i = 0; i < count; i++)
            {
                var dir = Random.onUnitSphere;
                dir.y *= 1f - flat;
                p.position = at;
                p.velocity = dir * speed * Random.Range(.4f, 1f) + Vector3.up * up * Random.Range(.5f, 1f);
                p.startSize = size * Random.Range(.6f, 1.2f);
                p.startLifetime = life * Random.Range(.6f, 1.1f);
                p.startColor = Color.Lerp(color, Color.white, Random.Range(0f, .3f));
                sparks.Emit(p, 1);
            }
        }

        void BuildSparks()
        {
            sparkDot = new Texture2D(32, 32, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
            var px = new Color32[32 * 32];
            for (int y = 0; y < 32; y++)
                for (int x = 0; x < 32; x++)
                {
                    float r = new Vector2((x + 0.5f) / 16f - 1f, (y + 0.5f) / 16f - 1f).magnitude;
                    byte v = (byte)(Mathf.Pow(Mathf.Clamp01(1f - r), 2f) * 255f);
                    px[y * 32 + x] = new Color32(v, v, v, v);
                }
            sparkDot.SetPixels32(px);
            sparkDot.Apply(false, true);
            sparkLook = LitMaterials.NewAdditiveParticles(sparkDot, Color.white);
            if (sparkLook == null) return;
            made.Add(sparkLook);
            if (sparkLook.HasProperty("_BaseMap")) sparkLook.SetTexture("_BaseMap", sparkDot);
            var go = new GameObject("Chess sparks");
            go.transform.SetParent(transform, false);
            sparks = go.AddComponent<ParticleSystem>();
            sparks.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = sparks.main;
            main.loop = false;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 1200;
            main.gravityModifier = 0.45f;
            var emission = sparks.emission;
            emission.enabled = false;
            var shape = sparks.shape;
            shape.enabled = false;
            var drag = sparks.limitVelocityOverLifetime;
            drag.enabled = true;
            drag.drag = 1.2f;
            var fade = sparks.colorOverLifetime;
            fade.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(.8f, .5f), new GradientAlphaKey(0f, 1f) });
            fade.color = g;
            var size = sparks.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, .3f));
            var draw = go.GetComponent<ParticleSystemRenderer>();
            draw.sharedMaterial = sparkLook;
            draw.shadowCastingMode = ShadowCastingMode.Off;
            draw.receiveShadows = false;
            sparks.Play();
        }
    }
}
