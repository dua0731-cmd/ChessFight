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
    /// What this screen shows and sounds of the snow (R1159, YardSnow): the drifts and a light fall of flakes round the camera,
    /// the ball in a pair of hands and in flight, the snow left on the ground, on the walls and on whoever was hit, the stone
    /// that drops out of a ball, and what this PC's own player is told. Everything is made in code - the shapes, the snow's
    /// colour, the sounds - so the yard needs no new files for it.
    /// </summary>
    public sealed partial class YardSnow
    {
        const int MostMarks = 80, MostOnOne = 6, Voices = 8;
        const float Melts = 1.4f, StoneRadius = 0.05f, StoneLies = 5f, FlakesPerSecond = 46f, HintEvery = 16f, AimView = 0.5f;

        // Snow left somewhere: on the map where it stands, or on a pawn's drawn bone.
        sealed class Mark
        {
            public Transform model, bone;
            public RagdollPawn on;
            public Vector3 at, size;       // on a bone: in its space
            public Quaternion turn;
            public float born, stays;
        }

        sealed class Stone
        {
            public Transform model;
            public Vector3 speed, spin;
            public float floor, born;
        }

        // Where a drawn pawn's two mittens are: the middle of what each hand's bone carries, in the bone's space.
        sealed class Mittens { public Vector3 left, right; public int leftBone = -1, rightBone = -1; }

        readonly List<UnityEngine.Object> made = new List<UnityEngine.Object>();
        readonly Stack<Transform> shelf = new Stack<Transform>();
        readonly List<Mark> marks = new List<Mark>();
        readonly List<Stone> stones = new List<Stone>();
        readonly Dictionary<Mesh, Mittens> mittens = new Dictionary<Mesh, Mittens>();
        Material snowLook, ballLook, stoneLook;
        Mesh ballMesh, stoneMesh;
        readonly Mesh[] splats = new Mesh[3];
        ParticleSystem powder, crumbs, flakes;
        readonly List<AudioSource> voices = new List<AudioSource>();
        int nextVoice, packed;
        AudioClip crunch, pat, whoosh, thud, clack, crumble;
        float flakeDebt, hintAt = 1.5f, hitAt = -10f;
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
            var grain = Own(YardSnowField.Grain());
            snowLook = Own(Snowy(.22f));
            snowLook.mainTexture = grain;
            ballLook = Own(Snowy(.3f));
            stoneLook = Own(LitMaterials.NewLit(new Color(.33f, .31f, .31f), .35f));
            ballMesh = Own(Lump("Yard snowball", L.SnowballRadius, .07f, 1f, 3));
            stoneMesh = Own(Lump("Yard stone", StoneRadius, .22f, .72f, 11));
            for (int i = 0; i < splats.Length; i++) splats[i] = Own(Lump("Yard splat", 1f, .3f, .3f, 21 + i * 7));
            var ground = new GameObject("Snow on the ground").transform;
            ground.SetParent(transform, false);
            foreach (var box in YardSnowField.Groups())
            {
                var sheet = Own(YardSnowField.Sheet("Yard snow", new Vector2(box.x, box.y), new Vector2(box.z, box.w)));
                LastSceneArt.Part(ground, "Drift", sheet, snowLook, Vector3.zero, null, null, false);
            }
            powder = YardEffects.Particles(transform, "Snow powder", Own(YardEffects.PuffLook(new Color(.95f, .97f, 1f))), 700, .12f, 2.4f, 3.2f);
            flakes = YardEffects.Particles(transform, "Snowfall", Own(YardEffects.PuffLook(new Color(1f, 1f, 1f, .85f))), 600, 0f, 1f);
            crumbs = YardEffects.Particles(transform, "Snow crumbs", ballLook, 400, 1f, .15f);
            if (crumbs != null)
            {
                var draw = crumbs.GetComponent<ParticleSystemRenderer>();
                draw.renderMode = ParticleSystemRenderMode.Mesh;
                draw.mesh = ballMesh;
                draw.receiveShadows = true;
            }
            for (int i = 0; i < Voices; i++)
            {
                var voice = YardEffects.Voice(transform, "Snow sound", 3.5f, 30f);
                if (voice != null) voices.Add(voice);
            }
            if (voices.Count > 0) BuildSounds();
            view = ViewShare;
        }

        void OnDestroy()
        {
            foreach (var t in throwers) if (t.pawn != null && t.pawn.Snow == t.play) t.pawn.Snow = null;
            if (OrbitCamera.AimShare == view)
                OrbitCamera.AimShare = viewBefore?.Target is UnityEngine.Object still && still == null ? null : viewBefore;
            foreach (var thing in made) if (thing != null) Destroy(thing);
        }

        // The yard's light is a low orange sun under a violet sky (TutorialSunset): plain white in it comes out salmon pink. The
        // snow gives off the green and the blue that light has too little of, so that it is white in the sun and blue in the
        // shade, as snow is seen at that hour (reckoned for the player's camera, with the yard's grade on: TutorialClearAir).
        static Material Snowy(float smoothness)
        {
            var look = LitMaterials.NewLit(Color.white, smoothness);
            LitMaterials.SetEmission(look, new Color(.02f, .24f, .38f));
            return look;
        }

        // ------------------------------------------------------------------ shapes

        // A ball with an uneven skin (rough: a share of its radius), pressed flat by `flat`.
        static Mesh Lump(string title, float radius, float rough, float flat, int seed)
        {
            const int around = 20, rings = 12;
            var points = new Vector3[(rings + 1) * (around + 1)];
            var spots = new Vector2[points.Length];
            for (int j = 0; j <= rings; j++)
                for (int i = 0; i <= around; i++)
                {
                    float down = Mathf.PI * j / rings, round = 2f * Mathf.PI * (i % around) / around;
                    var d = new Vector3(Mathf.Sin(down) * Mathf.Cos(round), Mathf.Cos(down), Mathf.Sin(down) * Mathf.Sin(round));
                    float bump = Mathf.PerlinNoise(d.x * 1.7f + seed + 10f, d.y * 1.7f + 10f) + Mathf.PerlinNoise(d.z * 1.7f + seed + 30f, d.x * 1.7f + 20f)
                               + Mathf.PerlinNoise(d.y * 1.7f + seed + 50f, d.z * 1.7f + 40f) - 1.5f;
                    var p = d * (radius * (1f + rough * 1.4f * bump));
                    p.y *= flat;
                    points[j * (around + 1) + i] = p;
                    spots[j * (around + 1) + i] = new Vector2((float)i / around, (float)j / rings);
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
            float now = Time.time, dt = Time.deltaTime;
            foreach (var t in throwers) if (t.pawn != null && t.pawn.Hips != null) DrawHands(t, now, dt);
            foreach (var b in balls) DrawFlight(b, now, dt);
            DrawMarks(now);
            DrawStones(now, dt);
            Steps(now);
            Snowfall(dt);
            if (OrbitCamera.AimShare != view) { viewBefore = OrbitCamera.AimShare; OrbitCamera.AimShare = view; }
        }

        // With a ball in the hand the camera stands a little over the shoulder, so that the pawn is not in the way of the aim.
        float ViewShare(Transform followed)
        {
            float other = viewBefore != null ? viewBefore(followed) : 0f;
            var play = this != null && course != null && !course.Local.Mounted ? PlayOf(course.Pawn) : null;
            return Mathf.Max(other, play != null && play.Hands.TakesClick ? AimView : 0f);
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
            // Patting: a crumb falls now and then.
            if (hands.Kneading && had && seen && UnityEngine.Random.value < dt * 26f) Crumbs(t.ballAt, Vector3.down * .3f, 1, .5f, .16f);
            t.was = hands.Phase;
            t.stoneWas = hands.Stone;
            t.grown = grown;
            // A piece's own arms follow what they do (RagdollVisualSync calms them otherwise); a pawn's always do.
            bool busy = hands.Phase != SnowPhase.Empty;
            pawn.RightArmFree = busy;
            t.armShare = Mathf.MoveTowards(t.armShare, hands.Kneading || hands.Phase == SnowPhase.Throwing ? 1f : 0f, dt / .12f);
            pawn.LeftArmShare = t.armShare;
            if (grown <= 0f || !seen)
            {
                if (t.ball != null) { Shelve(t.ball); t.ball = null; }
                if (grown <= 0f) return;
            }
            HandsAt(t, out Vector3 left, out Vector3 right, out Vector3 along);
            // Between the two mittens while it is kneaded, in the right one else.
            Vector3 front = pawn.Hips.rotation * Vector3.forward;
            Vector3 want = hands.Kneading ? (left + right) * .5f + front * (L.SnowballRadius * .5f) : right + along * (L.SnowballRadius * .95f);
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
            switch (hands.Phase)
            {
                case SnowPhase.Packing:
                    Sound(crunch, t.pawn.Hips.position, .55f, 1f);
                    Powder(t.pawn.Hips.position + t.pawn.Facing * .3f - Vector3.up * (t.pawn.standHeight - .08f), Vector3.up * .5f, 5, .3f, .2f);
                    break;
                case SnowPhase.Hiding:
                    Sound(crunch, t.pawn.Hips.position, .5f, .92f);
                    break;
                case SnowPhase.Ball:
                    if (t.was != SnowPhase.Packing && t.was != SnowPhase.Hiding) break;
                    if (t.was == SnowPhase.Hiding && !(hands.Stone && !t.stoneWas)) break;   // let go of too soon, or another's: nothing to hear
                    Sound(pat, at, .6f, 1f);
                    Crumbs(at, Vector3.zero, 5, .7f, .3f);
                    if (!mine) break;
                    if (hands.Stone)
                    {
                        Sound(clack, at, .35f, 1.25f);
                        PracticeYardHud.Current?.Notice(Loc.T("돌을 숨겼습니다. 맞으면 넘어집니다."), 3.5f);
                    }
                    else if (++packed <= 3) PracticeYardHud.Current?.Notice(Loc.F("{0} 키를 누르면 던집니다. {1} 키를 한 번 더 길게 누르면 눈 속에 돌을 숨깁니다.", Cap(GameKey.Shove), Cap(GameKey.Snow)), 5f);
                    break;
                case SnowPhase.Empty:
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
            Sound(whoosh, b.from, .6f, UnityEngine.Random.Range(.94f, 1.08f));
            Powder(b.from, b.speed * .08f, 5, .5f, .16f);
        }

        // ------------------------------------------------------------------ where it ends

        void ShowEnd(in SnowNote note, RagdollPawn who, RagdollPawn by, Vector3 speed)
        {
            Landed++;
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
                Stick(who, note.body, note.at, normal);
                if (by != null && by == mine) hitAt = Time.unscaledTime;
                if (who == mine) PawnRushCourseSkills.Current?.ShakeView(note.stone ? .16f : .07f, note.stone ? .3f : .16f);
            }
            else if (note.body != 1 && !soft) Lay(note.at, normal);
            if (!note.stone) return;
            StonesShown++;
            Sound(clack, note.at, .9f, UnityEngine.Random.Range(.95f, 1.05f));
            Drop(note.at + normal * .08f, bounce * 1.1f + Vector3.up * 1.4f);
            if (who != null && who == mine) PracticeYardHud.Current?.Notice(Loc.T("누군가 눈 속에 돌을 숨겼어요!"), 3.5f);
        }

        Mark Another(string title)
        {
            Mark mark;
            if (marks.Count >= MostMarks) { mark = marks[0]; marks.RemoveAt(0); }
            else mark = new Mark { model = LastSceneArt.Part(transform, "Snow mark", splats[marks.Count % splats.Length], ballLook, Vector3.zero, null, null, false).transform };
            mark.model.name = title;
            mark.model.gameObject.SetActive(true);
            mark.born = Time.time;
            marks.Add(mark);
            return mark;
        }

        // On the map: a flat splash of snow lying on it.
        void Lay(Vector3 at, Vector3 normal)
        {
            var mark = Another("Snow on the map");
            mark.on = null;
            mark.bone = null;
            mark.at = at;
            mark.turn = Quaternion.FromToRotation(Vector3.up, normal) * Quaternion.Euler(0f, UnityEngine.Random.Range(0f, 360f), 0f);
            float wide = UnityEngine.Random.Range(.15f, .21f);
            mark.size = new Vector3(wide, wide * .42f, wide);
            mark.stays = L.SnowLies * UnityEngine.Random.Range(.85f, 1.15f);
        }

        // On whoever was hit: a clump on the drawn part it struck, that goes along with it.
        void Stick(RagdollPawn who, int part, Vector3 at, Vector3 normal)
        {
            if (!byPawn.TryGetValue(who, out var t) || t.sync == null) return;
            Transform bone = null;
            foreach (var e in t.sync.entries) if (e.driverA == part && e.driverB < 0 && e.setPosition) bone = e.bone;
            if (bone == null) return;
            int on = 0;
            for (int i = marks.Count - 1; i >= 0; i--)
                if (marks[i].on == who && ++on >= MostOnOne) { marks[i].stays = Mathf.Min(marks[i].stays, Time.time - marks[i].born); break; }   // the oldest goes now
            var mark = Another("Snow on a pawn");
            mark.on = who;
            mark.bone = bone;
            mark.at = bone.InverseTransformPoint(at - normal * .012f);
            mark.turn = Quaternion.Inverse(bone.rotation) * Quaternion.FromToRotation(Vector3.up, normal) * Quaternion.Euler(0f, UnityEngine.Random.Range(0f, 360f), 0f);
            float wide = UnityEngine.Random.Range(.085f, .12f);
            mark.size = new Vector3(wide, wide * .75f, wide);
            mark.stays = L.SnowSticks * UnityEngine.Random.Range(.8f, 1.2f);
        }

        void DrawMarks(float now)
        {
            for (int i = marks.Count - 1; i >= 0; i--)
            {
                var m = marks[i];
                if (!m.model.gameObject.activeSelf) continue;
                float age = now - m.born;
                bool lost = !ReferenceEquals(m.on, null) && (m.on == null || m.bone == null || !m.on.isActiveAndEnabled);
                if (age > m.stays + Melts || lost) { m.model.gameObject.SetActive(false); m.on = null; m.born = -1000f; continue; }
                // It sits down with a little spring, and at the end melts flat.
                float come = age < .16f ? Mathf.Lerp(.55f, 1.12f, age / .1f) : 1f;
                float left = 1f - Mathf.Clamp01((age - m.stays) / Melts);
                Vector3 size = m.size * come;
                size.y *= left;
                size.x *= Mathf.Lerp(.35f, 1f, left);
                size.z *= Mathf.Lerp(.35f, 1f, left);
                m.model.localScale = Vector3.Max(size, Vector3.one * .001f);
                if (m.on == null) { m.model.SetPositionAndRotation(m.at, m.turn); continue; }
                var draw = m.on.skin == null || m.on.skin.enabled;   // not while an emote draws another body there
                m.model.SetPositionAndRotation(draw ? m.bone.TransformPoint(m.at) : Vector3.down * 500f, m.bone.rotation * m.turn);
            }
        }

        // The stone out of a ball: it hops off what it hit, lies there a moment, and is gone.
        void Drop(Vector3 from, Vector3 speed)
        {
            // The map under it (not whoever it hit); over the moat's edge there is none, and it is gone in the water.
            float floor = from.y - 12f;
            int n = Physics.RaycastNonAlloc(from + Vector3.up * .1f, Vector3.down, hits, 12f, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++) if (hits[i].rigidbody == null) floor = Mathf.Max(floor, hits[i].point.y);
            var model = LastSceneArt.Part(transform, "Stone", stoneMesh, stoneLook, from).transform;
            stones.Add(new Stone { model = model, speed = Vector3.ClampMagnitude(speed, 4f), spin = UnityEngine.Random.onUnitSphere * 700f, floor = floor + StoneRadius * .7f, born = Time.time });
        }

        void DrawStones(float now, float dt)
        {
            for (int i = stones.Count - 1; i >= 0; i--)
            {
                var s = stones[i];
                float age = now - s.born;
                if (age > StoneLies || s.model == null)
                {
                    if (s.model != null) Destroy(s.model.gameObject);
                    stones.RemoveAt(i);
                    continue;
                }
                s.speed += Physics.gravity * dt;
                Vector3 at = s.model.position + s.speed * dt;
                if (at.y < s.floor)
                {
                    at.y = s.floor;
                    s.speed = new Vector3(s.speed.x * .5f, s.speed.y < -1.2f ? -s.speed.y * .32f : 0f, s.speed.z * .5f);
                    s.spin *= .45f;
                }
                s.model.SetPositionAndRotation(at, s.model.rotation * Quaternion.Euler(s.spin * dt));
                if (age > StoneLies - .4f) s.model.localScale = Vector3.one * Mathf.Max(.01f, (StoneLies - age) / .4f);
            }
        }

        // ------------------------------------------------------------------ powder, crumbs and flakes

        void Powder(Vector3 at, Vector3 way, int count, float burst, float size)
        {
            if (powder == null) return;
            for (int i = 0; i < count; i++)
                powder.Emit(new ParticleSystem.EmitParams
                {
                    position = at + UnityEngine.Random.insideUnitSphere * (size * .25f), velocity = way + UnityEngine.Random.insideUnitSphere * burst,
                    startSize = size * UnityEngine.Random.Range(.6f, 1.15f), startLifetime = UnityEngine.Random.Range(.3f, .75f),
                    startColor = new Color(1f, 1f, 1f, .75f), rotation = UnityEngine.Random.Range(0f, 360f),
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

        // Whoever runs through the drifts kicks up a little of them.
        void Steps(float now)
        {
            foreach (var t in throwers)
            {
                var pawn = t.pawn;
                if (pawn == null || pawn.Hips == null || !pawn.isActiveAndEnabled) continue;
                Vector3 hips = pawn.Hips.position, was = t.stood;
                float since = now - t.stepAt;
                if (since < .15f) continue;
                t.stepAt = now;
                t.stood = hips;
                float speed = Flat(hips - was).magnitude / since;
                if (speed < 1.2f || speed > 14f || !OnSnow(pawn)) continue;
                Powder(hips - Vector3.up * (pawn.standHeight - .06f), Flat(hips - was).normalized * (speed * .2f) + Vector3.up * .8f, speed > 4f ? 3 : 1, .5f, .2f);
            }
        }

        // A light fall of flakes round the camera, over the whole yard.
        void Snowfall(float dt)
        {
            var camera = Camera.main;
            if (flakes == null || camera == null) return;
            Vector3 eye = camera.transform.position + camera.transform.forward * 5f;
            flakeDebt = Mathf.Min(flakeDebt + dt * FlakesPerSecond, 20f);
            while (flakeDebt >= 1f)
            {
                flakeDebt -= 1f;
                flakes.Emit(new ParticleSystem.EmitParams
                {
                    position = eye + new Vector3(UnityEngine.Random.Range(-13f, 13f), UnityEngine.Random.Range(1.5f, 8f), UnityEngine.Random.Range(-13f, 13f)),
                    velocity = new Vector3(UnityEngine.Random.Range(-.1f, .7f), UnityEngine.Random.Range(-1.5f, -.85f), UnityEngine.Random.Range(-.3f, .4f)),
                    startSize = UnityEngine.Random.Range(.03f, .075f), startLifetime = UnityEngine.Random.Range(5f, 7.5f), startColor = Color.white,
                }, 1);
            }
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
            if (hands.Kneading)
            {
                hud.Hold(hands.Share, hands.Phase == SnowPhase.Packing ? Loc.T("눈 뭉치는 중...") : Loc.T("돌 숨기는 중..."));
                barOn = true;
            }
            else if (barOn)
            {
                barOn = false;
                hud.Hold(-1f, "");
            }
            // Standing in the snow without having packed any yet.
            if (packed > 0 || hands.Phase != SnowPhase.Empty || Time.time < hintAt || course.Local.Mounted || !pawn.Grounded || !OnSnow(pawn)) return;
            hintAt = Time.time + HintEvery;
            hud.Notice(Loc.F("{0} 키를 길게 누르면 눈을 뭉칩니다", Cap(GameKey.Snow)), 4f);
        }

        // The point aimed at, while there is a ball in the hand: a dot in the middle of the screen (warm with a stone in the ball),
        // and a ring round it for a moment when a ball of this player's hits somebody.
        void OnGUI()
        {
            if (Event.current == null || Event.current.type != EventType.Repaint || course == null) return;
            if (SettingsWindow.IsOpen || GameMenu.IsOpen || LoadingScreenView.Showing || course.Local.Mounted) return;
            var play = PlayOf(course.Pawn);
            float since = Time.unscaledTime - hitAt;
            bool aiming = play != null && play.Hands.TakesClick;
            if (!aiming && since > .35f) return;
            if (dot == null) { dot = Own(Disc(false)); ring = Own(Disc(true)); }
            float unit = Screen.height / 1080f;
            var middle = new Vector2(Screen.width * .5f, Screen.height * .5f);
            var before = GUI.color;
            if (aiming)
            {
                float size = (play.Hands.Kneading ? 9f : 13f) * unit;
                GUI.color = play.Hands.Stone ? new Color(1f, .55f, .16f) : Color.white;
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

        void Sound(AudioClip clip, Vector3 at, float loud, float pitch)
        {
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
        }
    }
}
