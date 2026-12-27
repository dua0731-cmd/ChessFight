using System;
using System.Collections.Generic;
using ChessFight.Game;
using ChessFight.Network;
using UnityEngine;
using UnityEngine.Rendering;
using L = ChessFight.RagdollLab.PracticeYardLayout;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// What this screen shows and sounds of the snow (R1159, YardSnow): the drifts, the ball in a pair of hands and in flight,
    /// the stone that drops out of a ball, and what this PC's own player is told (the snow a ball leaves behind: YardSnow.Marks.cs;
    /// its player's aim: YardSnow.Aim.cs; the big balls and the snowmen: YardSnow.BigLook.cs; under the feet: YardSnow.Steps.cs;
    /// what falls from the sky: YardSnow.Weather.cs). Everything is made in code - the shapes, the snow's colour, the sounds - so the yard needs no new
    /// files for it.
    /// </summary>
    public sealed partial class YardSnow
    {
        const int Voices = 12, Lessons = 3, Rolls = 4;
        const float StoneRadius = 0.05f, StoneLies = 5f, SlipSeconds = 0.09f;
        /// <summary>How low the middle of its head is of somebody who lies in the snow (m), how soon again one raises a cloud (s), and
        /// from how fast it ploughs through it (m/s).</summary>
        const float LiesUnder = 0.36f, CloudAgain = 0.8f, PloughsFrom = 1.2f;

        // Something that falls and lies there for a while: a stone, a lump of a snowman, its hat. It comes to lie as it fell, on
        // its brim (a hat), or along (a twig, a carrot).
        enum Rest : byte { Anyhow, Upright, Along }

        sealed class Fallen
        {
            public Transform model;
            public Vector3 speed, spin, size;
            public float floor, born, lies;
            public bool ground, down;              // ground: the yard's own, where the snow lies; down: it has come down on it
            public Rest rest;
        }

        // Where a drawn pawn's two mittens are: the middle of what each hand's bone carries, in the bone's space.
        sealed class Mittens { public Vector3 left, right; public int leftBone = -1, rightBone = -1; }

        readonly List<UnityEngine.Object> made = new List<UnityEngine.Object>();
        readonly Stack<Transform> shelf = new Stack<Transform>();
        readonly List<Fallen> fallen = new List<Fallen>();
        readonly Dictionary<Mesh, Mittens> mittens = new Dictionary<Mesh, Mittens>();
        Material snowLook, ballLook, stoneLook;
        Mesh ballMesh, stoneMesh;
        ParticleSystem mist, powder, crumbs, clods, flakes;   // (mist: breath, white and thin; crumbs: off a ball; clods: up from the ground)
        readonly List<AudioSource> voices = new List<AudioSource>();
        int nextVoice, packed, thrown, rolled;
        AudioClip crunch, pat, whoosh, thud, clack, crumble, chime;
        float flakeDebt, hitAt = -10f;
        bool barOn;
        Texture2D dot, ring;
        Func<Transform, float> view, viewBefore;

        T Own<T>(T thing) where T : UnityEngine.Object
        {
            if (thing != null) made.Add(thing);
            return thing;
        }

        void BuildLook()
        {
            snowLook = Own(Snowy(.22f));
            snowLook.mainTexture = Own(YardSnowField.Tones());
            // Where it is pressed down it gives off less of its own light too, and is blue in the shade as in the sun. (And white as a
            // ball's where it is not: the picture's white is a little under that.)
            snowLook.SetTexture("_EmissionMap", snowLook.mainTexture);
            LitMaterials.SetEmission(snowLook, SnowGlow * 1.1f);
            ballLook = Own(Snowy(.3f));
            stoneLook = Own(LitMaterials.NewLit(new Color(.33f, .31f, .31f), .35f));
            ballMesh = Own(Lump("Yard snowball", L.SnowballRadius, .07f, 1f, 3));
            stoneMesh = Own(Lump("Yard stone", StoneRadius, .22f, .72f, 11));
            var ground = new GameObject("Snow on the ground").transform;
            ground.SetParent(transform, false);
            foreach (var box in YardSnowField.Groups())
            {
                var sheet = YardSnowField.Sheet("Yard snow", new Vector2(box.x, box.y), new Vector2(box.z, box.w));
                sheets.Add(sheet);
                LastSceneArt.Part(ground, "Drift", Own(sheet.Mesh), snowLook, Vector3.zero, null, null, false);
            }
            BuildBigLook();
            mist = YardEffects.Particles(transform, "Breath", Own(YardEffects.PuffLook(new Color(.95f, .97f, 1f))), 200, .12f, 2.4f, 3.2f);
            powder = YardSnowPuffs.Particles(transform, "Snow powder", 700, out var puffLook);
            Own(puffLook);
            flakes = YardEffects.Particles(transform, "Snowfall", Own(YardEffects.PuffLook(new Color(1f, 1f, 1f, .85f))), 600, 0f, 1f);
            crumbs = Solid(YardEffects.Particles(transform, "Snow crumbs", ballLook, 400, 1f, .15f), ballMesh);
            clods = Solid(YardEffects.Particles(transform, "Snow clods", snowLook, 500, 1.1f, .7f), Own(Lump("Yard clod", 1f, .17f, .85f, 17, 10, 6, ClodBlue)));
            for (int i = 0; i < Voices; i++)
            {
                var voice = YardEffects.Voice(transform, "Snow sound", 3.5f, 30f);
                if (voice != null) voices.Add(voice);
            }
            if (voices.Count > 0 || HeardForFilm != null) BuildSounds();
            BuildSight();
            BuildSteps();
            BuildWeather();
            view = ViewShare;
            steady = SteadyIn;
        }

        // Particles that are pieces of snow, not clouds of it.
        static ParticleSystem Solid(ParticleSystem system, Mesh piece)
        {
            if (system == null) return null;
            var draw = system.GetComponent<ParticleSystemRenderer>();
            draw.renderMode = ParticleSystemRenderMode.Mesh;
            draw.mesh = piece;
            draw.receiveShadows = true;
            return system;
        }

        void OnDestroy()
        {
            foreach (var t in throwers) if (t.pawn != null && t.pawn.Snow == t.play) t.pawn.Snow = null;
            if (ReferenceEquals(PawnRushStepSfx.Soft, this)) PawnRushStepSfx.Soft = null;
            if (OrbitCamera.AimShare == view)
                OrbitCamera.AimShare = viewBefore?.Target is UnityEngine.Object still && still == null ? null : viewBefore;
            if (OrbitCamera.SteadyPoint == steady) OrbitCamera.SteadyPoint = steadyBefore;
            foreach (var thing in made) if (thing != null) Destroy(thing);
        }

        // The yard's light is a low orange sun under a violet sky (TutorialSunset): plain white in it comes out salmon pink. The
        // snow gives off the green and the blue that light has too little of, so that it is white in the sun and blue in the
        // shade, as snow is seen at that hour (reckoned for the player's camera, with the yard's grade on: TutorialClearAir).
        static readonly Color SnowGlow = new Color(.02f, .24f, .38f);

        static Material Snowy(float smoothness)
        {
            var look = LitMaterials.NewLit(Color.white, smoothness);
            LitMaterials.SetEmission(look, SnowGlow);
            return look;
        }

        // ------------------------------------------------------------------ shapes

        // How far out the skin of such a ball is, that way from its middle (a share of its radius).
        static float Skin(Vector3 d, float rough, int seed)
        {
            float bump = Mathf.PerlinNoise(d.x * 1.7f + seed + 10f, d.y * 1.7f + 10f) + Mathf.PerlinNoise(d.z * 1.7f + seed + 30f, d.x * 1.7f + 20f)
                       + Mathf.PerlinNoise(d.y * 1.7f + seed + 50f, d.z * 1.7f + 40f) - 1.5f;
            return 1f + rough * 1.4f * bump;
        }

        // A ball with an uneven skin (rough: a share of its radius), pressed flat by `flat`; blue: how blue it is all over.
        static Mesh Lump(string title, float radius, float rough, float flat, int seed, int around = 20, int rings = 12, float blue = 0f)
        {
            var points = new Vector3[(rings + 1) * (around + 1)];
            var spots = new Vector2[points.Length];
            for (int j = 0; j <= rings; j++)
                for (int i = 0; i <= around; i++)
                {
                    float down = Mathf.PI * j / rings, round = 2f * Mathf.PI * (i % around) / around, skin;
                    var d = new Vector3(Mathf.Sin(down) * Mathf.Cos(round), Mathf.Cos(down), Mathf.Sin(down) * Mathf.Sin(round));
                    var p = d * (radius * (skin = Skin(d, rough, seed)));
                    p.y *= flat;
                    points[j * (around + 1) + i] = p;
                    // On the snow's picture (YardSnowField.Tones): white with faint clouds, a little bluer in its hollows. It hangs on
                    // the place alone, so that no seam runs down the ball.
                    float cloud = Mathf.PerlinNoise(d.x * 1.6f + 12f, d.y * 1.6f + d.z + 8f) + Mathf.PerlinNoise(d.z * 2.7f + 41f, d.y * 2.7f - d.x + 23f);
                    spots[j * (around + 1) + i] = new Vector2(YardSnowField.OnTones(Mathf.Clamp01(blue + .13f * cloud + 2.5f * (1f - skin))), .4f * d.x + .9f * d.y + .3f * d.z);
                }
            var tris = new List<int>();
            for (int j = 0; j < rings; j++)
                for (int i = 0; i < around; i++)
                {
                    int a = j * (around + 1) + i, b = a + 1, c = a + around + 1, d = c + 1;
                    if (j > 0) { tris.Add(a); tris.Add(b); tris.Add(c); }
                    if (j < rings - 1) { tris.Add(b); tris.Add(d); tris.Add(c); }
                }
            var mesh = new Mesh { name = title, vertices = points, uv = spots };
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            // The seam and the two ends are several points at one place: one normal each.
            var normals = mesh.normals;
            for (int j = 0; j <= rings; j++)
            {
                int first = j * (around + 1), last = first + around;
                if (j == 0 || j == rings) for (int i = first; i <= last; i++) normals[i] = j == 0 ? Vector3.up : Vector3.down;
                else normals[first] = normals[last] = (normals[first] + normals[last]).normalized;
            }
            mesh.normals = normals;
            mesh.RecalculateBounds();
            return mesh;
        }

        Transform BallModel()
        {
            while (shelf.Count > 0)
            {
                var kept = shelf.Pop();
                if (kept == null) continue;
                kept.gameObject.SetActive(true);
                kept.localScale = Vector3.one;
                return kept;
            }
            return LastSceneArt.Part(transform, "Snowball", ballMesh, ballLook, Vector3.zero).transform;
        }

        void Shelve(Transform model)
        {
            model.gameObject.SetActive(false);
            shelf.Push(model);
        }

        // ------------------------------------------------------------------ after the skeletons are drawn

        void LateUpdate()
        {
            if (course == null) return;
            using var cost = LookCost.Auto();
            float now = Time.time, dt = Time.deltaTime;
            foreach (var t in throwers) if (t.pawn != null && t.pawn.Hips != null) DrawHands(t, now, dt);
            foreach (var b in balls) DrawFlight(b, now, dt);
            DrawMarks(now);
            DrawFallen(now, dt);
            Steps(now, dt);
            Flops(now);
            DrawBigs(now, dt);
            DrawRolled(now);
            foreach (var t in throwers) DrawCoat(t, now);
            Snowfall(now, dt);
            if (OrbitCamera.AimShare != view) { viewBefore = OrbitCamera.AimShare; OrbitCamera.AimShare = view; }
            if (OrbitCamera.SteadyPoint != steady) { steadyBefore = OrbitCamera.SteadyPoint; OrbitCamera.SteadyPoint = steady; }
        }

        void DrawHands(Thrower t, float now, float dt)
        {
            var pawn = t.pawn;
            var hands = t.play.Hands;
            bool mine = t.seat != null && t.seat == course.Local;
            bool seen = pawn.isActiveAndEnabled && (pawn.skin == null || pawn.skin.enabled);   // an emote draws its own body, without a ball
            bool had = t.grown > 0f;
            float grown = !hands.HasBall && hands.Phase != SnowPhase.Packing ? 0f
                        : hands.Phase == SnowPhase.Packing ? Mathf.Clamp01((hands.Since - .22f) / (SnowRules.PackSeconds - .22f)) * .9f : 1f;
            if (hands.Phase != t.was) Turned(t, hands, had, mine, now);
            // The handful comes out of the snow before its feet.
            if (hands.Phase != SnowPhase.Packing) t.scooped = false;
            else if (!t.scooped && hands.Since > .17f)
            {
                t.scooped = true;
                Scoops++;
                Vector3 front = Front(pawn), out_ = pawn.Hips.position + front * .3f;
                if (Hole(out_, front, .085f, .07f, .2f, .45f)) Clods(new Vector3(out_.x, SnowTop(out_) + .03f, out_.z), Vector3.up * 1.7f - front * .3f, 4, .6f, .018f);
            }
            // Patting: a crumb falls now and then.
            if (hands.Kneading && had && seen && UnityEngine.Random.value < dt * 26f) Crumbs(t.ballAt, Vector3.down * .3f, 1, .5f, .16f);
            t.was = hands.Phase;
            t.stoneWas = hands.Stone;
            t.grown = grown;
            // A piece's own arms follow what they do (RagdollVisualSync calms them otherwise); a pawn's always do.
            bool rolled = t.play.Rolled, busy = hands.Phase != SnowPhase.Empty || rolled;
            pawn.RightArmFree = busy;
            t.armShare = Mathf.MoveTowards(t.armShare, busy && hands.Phase != SnowPhase.Ball ? 1f : 0f, dt / .1f);
            pawn.LeftArmShare = t.armShare;
            if (grown <= 0f || !seen)
            {
                if (t.ball != null) { Shelve(t.ball); t.ball = null; }
                if (grown <= 0f) return;
            }
            HandsAt(t, out Vector3 left, out Vector3 right, out Vector3 along);
            // Between the two mittens while it is kneaded, in the right one else.
            Vector3 want = hands.Kneading ? (left + right) * .5f + pawn.Hips.rotation * Vector3.forward * (L.SnowballRadius * .5f) : right + along * (L.SnowballRadius * .95f);
            if (hands.Phase == SnowPhase.Heaping)
            {
                // Down onto the snow before it, and larger there, up to the big ball that takes its place.
                float down = Smoothed(hands.Share);
                Vector3 there = pawn.Hips.position + Front(pawn) * (SnowRules.HeapRadius + Apart);
                there.y += SnowRules.HeapRadius - pawn.standHeight;
                want = Vector3.Lerp(want, there, Mathf.Clamp01(down * 2f));
                grown = Mathf.Lerp(1f, SnowRules.HeapRadius / L.SnowballRadius, down);
                if (UnityEngine.Random.value < dt * 16f) Powder(there, Vector3.up * .5f, 1, .6f, .22f);
                if (UnityEngine.Random.value < dt * 20f) Clods(there - Vector3.up * (SnowRules.HeapRadius - .05f), Vector3.up * 1.7f, 1, .8f, .021f);
            }
            bool fresh = !had;
            Vector3 body = pawn.Hips.position;
            // Eased from one hold to the other, in the pawn's own frame (it runs meanwhile).
            Vector3 local = Quaternion.Inverse(pawn.Hips.rotation) * (want - body);
            t.hold = fresh ? local : Vector3.Lerp(t.hold, local, 1f - Mathf.Exp(-22f * dt));
            t.ballAt = body + pawn.Hips.rotation * t.hold;
            if (!seen) return;
            if (t.ball == null) t.ball = BallModel();
            t.ball.SetPositionAndRotation(t.ballAt, pawn.Hips.rotation * Quaternion.Euler(hands.Kneading ? hands.Since * 300f : 40f, 30f, 0f));
            t.ball.localScale = Vector3.one * Mathf.Max(.05f, grown);
        }

        // A pair of hands has gone on to something else: what is heard and seen of it.
        void Turned(Thrower t, in SnowHands hands, bool had, bool mine, float now)
        {
            Vector3 at = t.grown > 0f ? t.ballAt : t.pawn.bodies[(int)BodyId.HandR].position;
            // Round and ready, whatever its owner goes on to with it.
            if (t.was == SnowPhase.Packing && hands.HasBall)
            {
                Sound(pat, at, .6f, 1f);
                Crumbs(at, Vector3.zero, 5, .7f, .3f);
                if (mine) packed++;
            }
            switch (hands.Phase)
            {
                case SnowPhase.Packing:
                    Sound(crunch, t.pawn.Hips.position, .55f, 1f);
                    Powder(t.pawn.Hips.position + t.pawn.Facing * .3f - Vector3.up * (t.pawn.standHeight - .08f), Vector3.up * .5f, 5, .3f, .2f);
                    break;
                case SnowPhase.Hiding:
                    Sound(crunch, t.pawn.Hips.position, .5f, .92f);
                    break;
                case SnowPhase.Heaping:
                    Sound(crunch, t.pawn.Hips.position, .6f, .8f);
                    break;
                case SnowPhase.Rolling:
                    // What it heaped up came from all round there.
                    if (t.was == SnowPhase.Heaping)
                        foreach (var s in sheets) s.Tread(t.pawn.Hips.position + Front(t.pawn) * (SnowRules.HeapRadius + Apart), .5f, .55f);
                    if (mine) rolled++;
                    break;
                case SnowPhase.Ball:
                    // Another's stone, or a hold let go of too soon: there is nothing to hear of it.
                    if (t.was != SnowPhase.Hiding || !hands.Stone || t.stoneWas) break;
                    Sound(pat, at, .6f, 1f);
                    if (!mine) break;
                    Sound(clack, at, .35f, 1.25f);
                    PracticeYardHud.Current?.Notice(Loc.T("돌을 숨겼습니다. 맞으면 넘어집니다."), 3.5f);
                    break;
                case SnowPhase.Empty:
                    if (t.was == SnowPhase.Rolling) Sound(pat, t.pawn.Hips.position + t.pawn.Facing * .4f, .5f, .7f);
                    // It fell apart in the hands (a hit, a grab, a skill): not when it was thrown.
                    if (!had || t.was == SnowPhase.Packing) break;
                    Sound(crumble, at, .5f, 1f);
                    Powder(at, Vector3.down * .4f, 6, .5f, .3f);
                    Crumbs(at, Vector3.zero, 9, 1f, .5f);
                    break;
            }
        }

        // The drawn mittens, and which way the right one points from its wrist.
        void HandsAt(Thrower t, out Vector3 left, out Vector3 right, out Vector3 along)
        {
            var pawn = t.pawn;
            var skin = pawn.skin;
            if (skin != null && skin.sharedMesh != t.worn) Wearing(t, skin);
            if (t.mittens != null && t.leftBone != null && t.rightBone != null)
            {
                left = t.leftBone.TransformPoint(t.mittens.left);
                right = t.rightBone.TransformPoint(t.mittens.right);
                along = right - pawn.bodies[(int)BodyId.Chest].position;
                along = Vector3.Lerp(along.normalized, (right - t.rightBone.position).normalized, .6f);
            }
            else
            {
                left = pawn.bodies[(int)BodyId.HandL].position;
                right = pawn.bodies[(int)BodyId.HandR].position;
                along = right - pawn.bodies[(int)BodyId.ArmR].position;
            }
            along = along.sqrMagnitude > 1e-6f ? along.normalized : pawn.Facing;
        }

        // It wears another model than a moment ago: the two bones its mittens hang on, and where on them.
        void Wearing(Thrower t, SkinnedMeshRenderer skin)
        {
            t.worn = skin.sharedMesh;
            t.mittens = null;
            t.leftBone = t.rightBone = null;
            if (t.worn == null) return;
            var bones = skin.bones;
            var found = MittensOf(t, t.worn, bones);
            if (found.leftBone < 0 || found.rightBone < 0) return;
            t.mittens = found;
            t.leftBone = bones[found.leftBone];
            t.rightBone = bones[found.rightBone];
        }

        // The middle of the part of the drawn mesh that each hand's bone carries whole, once for every mesh.
        Mittens MittensOf(Thrower t, Mesh mesh, Transform[] bones)
        {
            if (mittens.TryGetValue(mesh, out var known)) return known;
            var found = mittens[mesh] = new Mittens();
            if (t.sync == null || !mesh.isReadable) return found;
            Transform leftBone = null, rightBone = null;
            foreach (var e in t.sync.entries)
            {
                if (!e.setPosition) continue;
                if (e.driverA == (int)BodyId.HandL) leftBone = e.bone;
                if (e.driverA == (int)BodyId.HandR) rightBone = e.bone;
            }
            int l = Array.IndexOf(bones, leftBone), r = Array.IndexOf(bones, rightBone);
            var binds = mesh.bindposes;
            if (leftBone == null || rightBone == null || l < 0 || r < 0 || l >= binds.Length || r >= binds.Length) return found;
            var points = mesh.vertices;
            var weights = mesh.boneWeights;
            if (weights.Length != points.Length) return found;
            Vector3 sumL = Vector3.zero, sumR = Vector3.zero;
            int countL = 0, countR = 0;
            for (int i = 0; i < points.Length; i++)
            {
                if (weights[i].weight0 < .6f) continue;
                if (weights[i].boneIndex0 == l) { sumL += points[i]; countL++; }
                else if (weights[i].boneIndex0 == r) { sumR += points[i]; countR++; }
            }
            if (countL == 0 || countR == 0) return found;
            found.left = binds[l].MultiplyPoint3x4(sumL / countL);
            found.right = binds[r].MultiplyPoint3x4(sumR / countR);
            found.leftBone = l;
            found.rightBone = r;
            return found;
        }

        void DrawFlight(Ball b, float now, float dt)
        {
            if (course.Remote)
            {
                b.age += dt;
                b.at = At(b, b.age);
            }
            // Where it is between two physics steps.
            Vector3 at = course.Remote ? b.at : At(b, b.age + Mathf.Clamp(Time.time - Time.fixedTime, 0f, Time.fixedDeltaTime));
            // Out of the drawn hand, onto its way: the arm may be a little before or behind.
            float hand = 1f - Mathf.Clamp01(b.age / SlipSeconds);
            at += b.slip * (hand * hand);
            b.model.SetPositionAndRotation(at, Quaternion.Euler(b.spin * b.age));
            b.trail += dt;
            while (b.trail > .022f)
            {
                b.trail -= .022f;
                Powder(at + UnityEngine.Random.insideUnitSphere * .04f, b.speed * .04f, 1, .12f, .09f);
            }
        }

        void ShowThrow(Ball b)
        {
            if (b.by != null && byPawn.TryGetValue(b.by, out var t))
            {
                if (t.grown > 0f) b.slip = Vector3.ClampMagnitude(t.ballAt - b.from, .7f);
                if (t.seat == course.Local && t.seat != null) thrown++;
            }
            else if (b.by == null) ShowManThrow(b.from);
            Sound(whoosh, b.from, .6f, UnityEngine.Random.Range(.94f, 1.08f));
            Powder(b.from, b.speed * .08f, 5, .5f, .16f);
        }

        // ------------------------------------------------------------------ where it ends

        void ShowEnd(in SnowNote note, RagdollPawn who, RagdollPawn by, Vector3 speed)
        {
            Landed++;
            LastEnd = note.at;
            Vector3 normal = note.way.sqrMagnitude > .01f ? note.way.normalized : Vector3.up;
            bool soft = who == null && normal.y > .6f && YardSnowField.Cover(note.at.x, note.at.z) > .3f && Mathf.Abs(note.at.y) < .4f;
            Vector3 bounce = Vector3.Reflect(speed, normal) * .12f + normal * 1.1f;
            Powder(note.at + normal * .06f, bounce, who != null ? 16 : 11, 1.5f, .34f);
            Crumbs(note.at + normal * .05f, bounce, who != null ? 16 : 11, 1.9f, 1f);
            Sound(thud, note.at, who != null ? .95f : .7f, UnityEngine.Random.Range(.92f, 1.1f));
            var mine = course.Pawn;
            if (who != null)
            {
                HitsShown++;
                LastHit = who;
                if (byPawn.TryGetValue(who, out var hit)) ShakeOff(hit, Time.time);
                Stick(who.skin, note.at, speed);
                if (by != null && by == mine) hitAt = Time.unscaledTime;
                if (who == mine) PawnRushCourseSkills.Current?.ShakeView(note.stone ? .16f : .07f, note.stone ? .3f : .16f);
            }
            else if (note.body == 1) Startle(note.at);
            else if (soft) Sink(note.at, speed);
            else if (course.Piano != null && course.Piano.Struck(note.at, Mathf.Clamp(speed.magnitude * .05f, .5f, 1f), by != null && by == mine)) { }   // it plays
            else
            {
                var figure = course.Pieces != null ? course.Pieces.FigureAt(note.at) : null;
                if (figure != null) Stick(figure, note.at, speed, 1.15f); else Lay(note.at, normal);
            }
            if (!note.stone) return;
            StonesShown++;
            Sound(clack, note.at, .9f, UnityEngine.Random.Range(.95f, 1.05f));
            Drop(note.at + normal * .08f, bounce * 1.1f + Vector3.up * 1.4f);
            if (who != null && who == mine) PracticeYardHud.Current?.Notice(Loc.T("누군가 눈 속에 돌을 숨겼어요!"), 3.5f);
        }

        // A ball that hit something moving: an eagle there takes fright at it.
        void Startle(Vector3 at)
        {
            foreach (var e in course.Eagles)
                if (e != null && (at - e.Position).sqrMagnitude < 4f) { e.HitBySnow(!course.Remote); return; }
        }

        // The stone out of a ball: it hops off what it hit, lies there a moment, and is gone.
        void Drop(Vector3 from, Vector3 speed) =>
            Fall(LastSceneArt.Part(transform, "Stone", stoneMesh, stoneLook, from).transform, Vector3.ClampMagnitude(speed, 4f), 700f, StoneLies, StoneRadius * .7f);

        // The snow's top at a point of the yard's ground, as it is drawn now.
        float SnowTop(Vector3 at)
        {
            float top = 0f;
            foreach (var s in sheets) top = Mathf.Max(top, s.At(at.x, at.z));
            return top;
        }

        // And how it looks there: which way it faces, as it is lit, and how blue it is.
        float SnowThere(float x, float z, out Vector3 faces, out float tone)
        {
            float top = 0f;
            faces = Vector3.up;
            tone = 0f;
            foreach (var s in sheets)
            {
                float high = s.At(x, z);
                if (high <= top) continue;
                top = high;
                s.Look(x, z, out faces, out tone);
            }
            return top;
        }

        // Down it goes from where it is, tumbling, and comes to lie so high over the floor, or the snow on it (m), for so long (s).
        void Fall(Transform model, Vector3 speed, float tumble, float lies, float high, Rest rest = Rest.Anyhow)
        {
            Vector3 from = model.position;
            // The map under it (not whoever it hit); over the moat's edge there is none, and it is gone in the water.
            float floor = from.y - 12f;
            int n = Physics.RaycastNonAlloc(from + Vector3.up * .1f, Vector3.down, hits, 12f, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++) if (hits[i].rigidbody == null) floor = Mathf.Max(floor, hits[i].point.y);
            fallen.Add(new Fallen
            {
                model = model, size = model.localScale, speed = Vector3.ClampMagnitude(speed, 7f), spin = UnityEngine.Random.onUnitSphere * tumble,
                floor = floor + high, ground = Mathf.Abs(floor) < .1f, born = Time.time, lies = lies, rest = rest,
            });
        }

        void DrawFallen(float now, float dt)
        {
            for (int i = fallen.Count - 1; i >= 0; i--)
            {
                var s = fallen[i];
                float age = now - s.born;
                if (age > s.lies || s.model == null)
                {
                    if (s.model != null) Destroy(s.model.gameObject);
                    fallen.RemoveAt(i);
                    continue;
                }
                s.speed += Physics.gravity * dt;
                Vector3 at = s.model.position + s.speed * dt;
                float floor = s.floor + (s.ground ? SnowTop(at) : 0f);
                if (at.y < floor)
                {
                    at.y = floor;
                    s.speed = new Vector3(s.speed.x * .5f, s.speed.y < -1.2f ? -s.speed.y * .32f : 0f, s.speed.z * .5f);
                    s.spin *= .45f;
                    s.down = true;
                }
                Quaternion turn = Quaternion.Euler(s.spin * dt) * s.model.rotation;
                if (s.down && s.rest != Rest.Anyhow)
                {
                    Vector3 up = turn * Vector3.up, way = s.rest == Rest.Upright ? new Vector3(.13f, 1f, -.08f) : Flat(up);
                    if (way.sqrMagnitude > .01f) turn = Quaternion.Slerp(turn, Quaternion.FromToRotation(up, way) * turn, 1f - Mathf.Exp(-9f * dt));
                }
                s.model.SetPositionAndRotation(at, turn);
                if (age > s.lies - .4f) s.model.localScale = s.size * Mathf.Max(.01f, (s.lies - age) / .4f);
            }
        }

        // ------------------------------------------------------------------ powder, crumbs and clods

        /// <summary>Clods are a little blue all over, as freshly turned snow is: on the snow a white one is not seen.</summary>
        const float ClodBlue = .3f;
        /// <summary>What flies is drawn larger the farther off the camera is: up to so many times, from there to there (m). True to
        /// size it is lost at the distance the player's camera stands. Large clouds stay as they are.</summary>
        const float FarLarger = 1.6f, FarFrom = 2.2f, FarAt = 6f;

        float Seen(Vector3 at, float size) => size * Mathf.Lerp(Mathf.Lerp(1f, FarLarger, Mathf.InverseLerp(FarFrom, FarAt, Away(at))), 1f, Mathf.InverseLerp(.35f, .8f, size));

        void Powder(Vector3 at, Vector3 way, int count, float burst, float size)
        {
            if (powder == null) return;
            size = Seen(at, size);
            at.y += size * .25f;   // (out of the snow it comes from)
            for (int i = 0; i < count; i++)
                powder.Emit(new ParticleSystem.EmitParams
                {
                    position = at + UnityEngine.Random.insideUnitSphere * (size * .25f), velocity = way + UnityEngine.Random.insideUnitSphere * burst,
                    startSize = size * UnityEngine.Random.Range(.6f, 1.15f), startLifetime = UnityEngine.Random.Range(.35f, .8f),
                    startColor = new Color(1f, 1f, 1f, .88f), rotation = UnityEngine.Random.Range(-28f, 28f),
                }, 1);
        }

        // Pieces of the ground's snow that a foot or a fall throws up, so large (their radius, m) that they show from where the
        // player's camera stands; they fall back into it.
        void Clods(Vector3 at, Vector3 way, int count, float burst, float size)
        {
            if (clods == null) return;
            size = Seen(at, size);
            for (int i = 0; i < count; i++)
                clods.Emit(new ParticleSystem.EmitParams
                {
                    position = at + UnityEngine.Random.insideUnitSphere * .05f, velocity = way * UnityEngine.Random.Range(.7f, 1.15f) + UnityEngine.Random.insideUnitSphere * burst,
                    startSize = size * Mathf.Lerp(.5f, 1.4f, UnityEngine.Random.value * UnityEngine.Random.value), startLifetime = UnityEngine.Random.Range(.6f, 1.1f),
                    startColor = Color.white, rotation3D = UnityEngine.Random.insideUnitSphere * 180f, angularVelocity3D = UnityEngine.Random.insideUnitSphere * 420f,
                }, 1);
        }

        void Crumbs(Vector3 at, Vector3 way, int count, float burst, float size)
        {
            if (crumbs == null) return;
            for (int i = 0; i < count; i++)
                crumbs.Emit(new ParticleSystem.EmitParams
                {
                    position = at + UnityEngine.Random.insideUnitSphere * .05f, velocity = way + UnityEngine.Random.insideUnitSphere * burst + Vector3.up * (burst * .35f),
                    startSize = Mathf.Lerp(.12f, .36f, UnityEngine.Random.value * UnityEngine.Random.value) * Mathf.Max(.45f, size), startLifetime = UnityEngine.Random.Range(.45f, .95f),
                    startColor = Color.white, rotation3D = UnityEngine.Random.insideUnitSphere * 180f,
                }, 1);
        }

        /// <summary>For the check: how often somebody has gone down in the snow, as this screen saw it.</summary>
        public int Flopped { get; private set; }

        // Whoever goes down in a drift, knocked over or diving, goes into it: a cloud, some of the snow on whatever of its head came
        // down first, and a hollow where the body lay, which the snow that falls fills again. One that slides on ploughs through it.
        void Flops(float now)
        {
            foreach (var t in throwers)
            {
                var pawn = t.pawn;
                bool down = pawn != null && pawn.Hips != null && pawn.isActiveAndEnabled && (pawn.State == PawnState.Ragdoll || pawn.Diving) && !t.play.Rolled;
                if (!down) { t.flat = false; continue; }
                Vector3 chest = Of(pawn, BodyId.Chest, .14f), head = Of(pawn, BodyId.Head, .18f);
                float since = now - t.chestAt;
                Vector3 way = since > 0f && since < .1f ? Vector3.ClampMagnitude(Flat(chest - t.chestWas) / since, 8f) : Vector3.zero;
                t.chestWas = chest;
                t.chestAt = now;
                if (head.y > LiesUnder || !YardSnowField.Enough(chest)) { t.flat = false; continue; }
                foreach (var s in sheets) { s.Press(head, .19f); s.Press(chest, .16f); s.Press(Of(pawn, BodyId.Hips, -.06f), .2f); }
                if (!t.flat || Flat(chest - t.lainAt).sqrMagnitude > .01f)
                {
                    // Over the footprints it lies on.
                    t.lainAt = chest;
                    prints.Smudge(chest, .3f, now);
                    prints.Smudge(head, .2f, now);
                }
                if (!t.flat && now - t.flopAt > CloudAgain)
                {
                    t.flopAt = now;
                    t.slid = 0f;
                    Flopped++;
                    ShowFlop(pawn, chest, head, way);
                }
                t.flat = true;
                float fast = way.magnitude;
                if (fast < PloughsFrom || (t.slid += fast * since) < .16f) continue;
                t.slid = 0f;
                Vector3 before = (Vector3.Dot(head - chest, way) > 0f ? head : chest) + way / fast * .2f;
                before.y = .08f;
                Powder(before, way * .35f + Vector3.up * 1.1f, 3, .7f, .32f);
                Clods(before, way * .45f + Vector3.up * 2f, 3, .9f, .026f);
            }
        }

        // The middle of what hangs on a joint of the body: so far up from it, as it lies now.
        static Vector3 Of(RagdollPawn pawn, BodyId part, float up)
        {
            var body = pawn.bodies[(int)part];
            return body.position + body.rotation * Vector3.up * up;
        }

        void ShowFlop(RagdollPawn pawn, Vector3 chest, Vector3 head, Vector3 way)
        {
            Vector3 at = new Vector3(chest.x, .1f, chest.z);
            for (int i = 0; i < 10; i++)
            {
                // Out from under it all round, and on the way it came.
                Vector3 side = Quaternion.Euler(0f, 36f * i + UnityEngine.Random.Range(-12f, 12f), 0f) * Vector3.forward;
                Powder(at + side * .32f, side * 1.3f + way * .25f + Vector3.up * .9f, 2, .4f, .42f);
                Clods(at + side * .28f, side * 1.4f + way * .3f + Vector3.up * 2.1f, 2, .7f, .03f);
            }
            Sound(thud, at, .6f, UnityEngine.Random.Range(.58f, .66f));
            Sound(crunch, at, .5f, .8f);
            // The snow comes from under it: a dive ends with a white face.
            Stick(pawn.skin, head + Vector3.down * .17f, Vector3.up, 1.15f);
        }

        // ------------------------------------------------------------------ this PC's player

        static string Cap(GameKey key) => "[" + GameSettings.KeyCap(key) + "]";

        void Tell()
        {
            var hud = PracticeYardHud.Current;
            var pawn = course.Pawn;
            var play = PlayOf(pawn);
            if (hud == null || play == null || pawn.Hips == null) return;
            var hands = play.Hands;
            if (play.Rolled)
            {
                hud.Hold(byPawn[pawn].trap.Loose, Loc.T("눈에서 빠져나오는 중..."));
                barOn = true;
            }
            else if (hands.Kneading)
            {
                hud.Hold(hands.Share, hands.Phase == SnowPhase.Packing ? Loc.T("눈 뭉치는 중...") : hands.Phase == SnowPhase.Heaping ? Loc.T("큰 눈덩이 만드는 중...") : Loc.T("돌 숨기는 중..."));
                barOn = true;
            }
            else if (barOn)
            {
                barOn = false;
                hud.Hold(-1f, "");
            }
            hud.Keys(course.Local.Mounted ? null : Lesson(pawn, play));
        }

        // What the two buttons do now, under the middle of the screen, until this player has done it a few times.
        string Lesson(RagdollPawn pawn, SnowPlay play)
        {
            if (play.Buried) return Loc.F("{0} 연타해서 눈 털어 내기", Cap(GameKey.Jump));
            if (play.Rolled) return Loc.F("{0} 연타해서 눈덩이에서 빠져나오기", Cap(GameKey.Jump));
            var hands = play.Hands;
            string right = Cap(GameKey.Grab), left = Cap(GameKey.Shove);
            switch (hands.Phase)
            {
                case SnowPhase.Empty:
                    if (rolled < Rolls && InReach(pawn) != null) return Loc.F("{0} 누르고 있으면 눈덩이 굴리기", right);
                    if ((packed >= Lessons && rolled >= Rolls) || !CanTake(pawn)) return null;
                    return Both(packed < Lessons ? Loc.F("{0} 눈 뭉치기", right) : null, packed > 0 && rolled < Rolls ? Loc.F("{0} 계속 누르면 눈사람 만들 큰 눈덩이", right) : null);
                case SnowPhase.Ball:
                    return thrown < Lessons ? Both(Loc.F("{0} 누르면 조준, 떼면 던지기", left), hands.Stone ? null : Loc.F("{0} 길게 누르면 돌 숨기기", right)) : null;
                case SnowPhase.Aiming:
                    return thrown < Lessons ? Loc.F("떼면 던지기, {0} 그만두기", right) : null;
                case SnowPhase.Rolling:
                    if (rolled > Rolls) return null;
                    return Both(bigs.Count > 1 ? Loc.T("다른 눈덩이에 밀어붙이면 눈사람") : Loc.T("눈 위에서 굴리면 커집니다"), Loc.F("{0} 밀어 보내기", left));
            }
            return null;
        }

        static string Both(string one, string other) => one == null ? other : other == null ? one : one + "     " + other;

        // The middle of the screen, while there is a ball in the hand: a small dot, larger while it is aimed (warm with a stone in
        // the ball: only its owner sees that), and a ring round it for a moment when a ball of this player's hits somebody.
        void OnGUI()
        {
            if (Event.current == null || Event.current.type != EventType.Repaint || course == null) return;
            if (SettingsWindow.IsOpen || GameMenu.IsOpen || LoadingScreenView.Showing || course.Local.Mounted) return;
            var play = PlayOf(course.Pawn);
            float since = Time.unscaledTime - hitAt;
            bool ball = play != null && (play.Hands.HasBall || play.Hands.Phase == SnowPhase.Rolling);   // (a big one goes off that way too)
            if (!ball && since > .35f) return;
            if (dot == null) { dot = Own(Disc(false)); ring = Own(Disc(true)); }
            float unit = Screen.height / 1080f;
            var middle = new Vector2(Screen.width * .5f, Screen.height * .5f);
            var before = GUI.color;
            if (ball)
            {
                float size = Mathf.Lerp(8f, 13f, Mathf.Clamp01(aimFor / .12f)) * unit;
                GUI.color = play.Hands.Stone ? new Color(1f, .55f, .16f) : new Color(1f, 1f, 1f, Aims ? 1f : .8f);
                GUI.DrawTexture(new Rect(middle.x - size * .5f, middle.y - size * .5f, size, size), dot);
            }
            if (since >= 0f && since <= .35f)
            {
                float share = since / .35f, size = Mathf.Lerp(20f, 46f, 1f - (1f - share) * (1f - share)) * unit;
                GUI.color = new Color(1f, 1f, 1f, 1f - share);
                GUI.DrawTexture(new Rect(middle.x - size * .5f, middle.y - size * .5f, size, size), ring);
            }
            GUI.color = before;
        }

        // A white disc in a dark rim, or a white ring.
        static Texture2D Disc(bool hollow)
        {
            const int n = 64;
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float r = new Vector2(x + .5f - n * .5f, y + .5f - n * .5f).magnitude / (n * .5f);
                    float white = hollow ? Mathf.Clamp01((.09f - Mathf.Abs(r - .84f)) * 14f) : Mathf.Clamp01((.7f - r) * 12f);
                    float all = hollow ? white : Mathf.Clamp01((.98f - r) * 12f) * .8f;
                    byte light = (byte)(white * 255f);
                    px[y * n + x] = new Color32(light, light, light, (byte)(Mathf.Max(all, white) * 255f));
                }
            var t = new Texture2D(n, n, TextureFormat.RGBA32, false) { name = "Yard aim", wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
            t.SetPixels32(px);
            t.Apply();
            return t;
        }

        // ------------------------------------------------------------------ sounds

        /// <summary>For the film (YardSnowFilm): which sound of the snow began where, how loud and how high, and from how near to how
        /// far it is heard (m). Its pictures are taken without any sound, and this is mixed to them afterwards.</summary>
        public static Action<string, Vector3, float, float, Vector2> HeardForFilm;

        void Sound(AudioClip clip, Vector3 at, float loud, float pitch)
        {
            if (clip != null) HeardForFilm?.Invoke(clip.name, at, loud, pitch, new Vector2(3.5f, 30f));
            if (clip == null || voices.Count == 0) return;
            var voice = voices[nextVoice++ % voices.Count];
            voice.transform.position = at;
            voice.pitch = pitch;
            voice.PlayOneShot(clip, loud * GameSettings.Effects);
        }

        void BuildSounds()
        {
            const int rate = 32000;
            var dice = new System.Random(1159);
            crunch = Own(YardEffects.Clip("Snow packed", YardSnowSounds.Crunch(rate, .46f, 3, dice), rate));
            pat = Own(YardEffects.Clip("Snow patted", YardSnowSounds.Pat(rate, dice), rate));
            whoosh = Own(YardEffects.Clip("Snowball thrown", YardSnowSounds.Whoosh(rate, dice), rate));
            thud = Own(YardEffects.Clip("Snowball lands", YardSnowSounds.Thud(rate, dice), rate));
            clack = Own(YardEffects.Clip("Stone", YardSnowSounds.Clack(rate, dice), rate));
            crumble = Own(YardEffects.Clip("Snowball falls apart", YardSnowSounds.Crunch(rate, .3f, 1, dice), rate));
            chime = Own(YardEffects.Clip("Snowman done", YardSnowSounds.Chime(rate), rate));
        }
    }
}
