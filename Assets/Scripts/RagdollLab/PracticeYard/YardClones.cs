using System.Collections.Generic;
using ChessFight.Game;
using ChessFight.Network;
using UnityEngine;
using L = ChessFight.RagdollLab.PracticeYardLayout;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// The practice yard's clone loop (R890, the design's §6-C ① "분신 루프"; user 11-28: "발로 치는 큰 건반이랑 분신루프
    /// 해서 플레이어들이 재미를 느끼고 … 구현해"): the player records what its pawn does for one loop (L.LoopSeconds -
    /// 16 s, eight bars at 120 to the minute), and a clone then does exactly that over and over: where it ran, how it
    /// fell, the keys it played on the big keyboard. Record again and there is another clone beside the first (up to
    /// L.MaxClones): a band of one player.
    ///   The red pad starts a recording (the grab key on it): four ticks to count in, then one whole loop is taken,
    ///   wherever in the loop the clock stands (as a loop pedal overdubs) - so a new layer is in time with the others.
    ///   The grey pad sends every clone away.
    ///   A clone is a pawn of the game's own (the character prefab) in puppet mode, shown the recorded pose thirty times a
    ///   second (RagdollPawn.ApplyNetworkPose - the way another player's pawn is shown in a match), in its own colour.
    ///   Its notes are not played by where it stands but from the recording, each at its exact moment (and drawn a
    ///   little toward the nearest sixteenth, L.LoopSnap: a body is clumsier than a hand).
    ///   An eagle can take a clone: it wakes into a real pawn while it is carried, and goes back into its loop a
    ///   moment after it is let go - "과거의 나를 낚아채기".
    /// Nothing is recorded while riding an eagle (a clone would sit in the air without one).
    /// </summary>
    public sealed class YardClones : MonoBehaviour
    {
        const int Rate = 30;
        const float BackAfter = 2.5f;
        // Strong colours: under the yard's orange evening light a pale blue pawn came out grey (the check's picture).
        static readonly Color[] Tints = { new Color(.08f, .4f, 1f), new Color(.12f, .85f, .22f), new Color(.6f, .18f, 1f), new Color(1f, .42f, .05f) };

        struct Note { public double at; public int key; public float hard; }

        sealed class Clone
        {
            public RagdollPawn pawn;
            public GameObject made;   // the whole pawn object this clone is (what is destroyed when it goes)
            public RagdollPose[] frames;
            public readonly List<Note> notes = new List<Note>();
            public Color tint;
            public Material look;
            // R1159: a piece's own look in this clone's colour, for a player who was another piece while it was recorded.
            public readonly Dictionary<PieceKind, Material> pieceLooks = new Dictionary<PieceKind, Material>();
            public bool awake;
            public float backAt = -1f;
        }

        enum Phase { Idle, CountIn, Recording }

        PracticeYardCourse course;
        YardPiano piano;
        readonly List<Clone> clones = new List<Clone>();
        readonly List<Material> made = new List<Material>();
        readonly RagdollPose scratch = new RagdollPose();
        Renderer recordPad, clearPad;
        Vector3 recordAt, clearAt;
        Material padRed, padRedOn, padGrey;
        Phase phase;
        Clone taking;
        double origin = double.NaN, startAt, heardTo, nextTickAt;
        int lastFrame, frames;
        float padToldAt = -100f;
        bool grabWas;

        public int Count => clones.Count;
        public bool Recording => phase == Phase.Recording;
        public bool CountingIn => phase == Phase.CountIn;
        public RagdollPawn this[int i] => i >= 0 && i < clones.Count ? clones[i].pawn : null;
        /// <summary>Notes a clone has played from its recording since the yard opened (for the check).</summary>
        public int NotesReplayed { get; private set; }
        /// <summary>Where in the loop the clock stands now (seconds, 0 .. L.LoopSeconds).</summary>
        public double LoopTime => double.IsNaN(origin) ? 0.0 : Mod(Time.timeAsDouble - origin);
        public int NotesRecorded(int i) => i >= 0 && i < clones.Count ? clones[i].notes.Count : 0;

        static double Mod(double t) { double m = t % L.LoopSeconds; return m < 0.0 ? m + L.LoopSeconds : m; }
        static double Beat => 60.0 / L.LoopBpm;

        public void Setup(PracticeYardCourse owner, YardPiano keys)
        {
            course = owner;
            piano = keys;
            frames = Mathf.RoundToInt(L.LoopSeconds * Rate);
            if (piano != null) piano.Played += OnPlayed;
            padRed = Made(new Color(.72f, .16f, .14f), Color.black);
            padRedOn = Made(new Color(1f, .25f, .2f), new Color(.9f, .1f, .06f));
            padGrey = Made(new Color(.5f, .5f, .52f), Color.black);
            recordAt = YardPiano.ToWorld(L.LoopRecordPad);   // the pads stand in the keyboard's row of pads
            clearAt = YardPiano.ToWorld(L.LoopClearPad);
            // R893: the Blender pads (YardPadRecord: a brass rim, a brass ring round a raised red dot; YardPadClear:
            // a raised red cross) - the face is the code's to light, as before. Plain shapes if the models are missing.
            recordPad = ModelPad("YardPadRecord", "Record pad", recordAt, padRed, padRedOn);
            clearPad = ModelPad("YardPadClear", "Clear pad", clearAt, padGrey, padRed);
            if (recordPad == null)
            {
                recordPad = Pad("Record pad", recordAt, padRed);
                Mark(recordAt, PrimitiveType.Sphere, new Vector3(.36f, .1f, .36f), 0f, padRedOn);
            }
            if (clearPad == null)
            {
                // What they are, without words: the record pad a ring with a dot, the clear pad a cross.
                clearPad = Pad("Clear pad", clearAt, padGrey);
                Mark(clearAt, PrimitiveType.Cube, new Vector3(.7f, .05f, .12f), 45f, padRed);
                Mark(clearAt, PrimitiveType.Cube, new Vector3(.7f, .05f, .12f), -45f, padRed);
            }
        }

        // A pad model: its "Face" in `face` (the renderer handed back, lit by the code), its "Mark" in `mark`.
        Renderer ModelPad(string model, string title, Vector3 at, Material face, Material mark)
        {
            var root = YardModels.Make(YardModels.Props + model, transform, at, L.PianoYaw + 180f, 1f,
                                       (r, key) => r.StartsWith("Face", System.StringComparison.Ordinal) ? face
                                                 : r.StartsWith("Mark", System.StringComparison.Ordinal) ? mark : null);
            var faceRenderer = YardModels.Part(root, "Face");
            if (faceRenderer == null) { if (root != null) Destroy(root.gameObject); return null; }
            root.name = title;
            return faceRenderer;
        }

        Material Made(Color color, Color glow)
        {
            var m = LitMaterials.NewLit(color, .5f);
            LitMaterials.SetEmission(m, glow);
            made.Add(m);
            return m;
        }

        Renderer Pad(string title, Vector3 at, Material look)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Destroy(go.GetComponent<Collider>());
            go.name = title;
            go.transform.SetParent(transform, false);
            go.transform.position = at + Vector3.up * 0.015f;
            go.transform.localScale = new Vector3(L.ChessPadRadius * 2f, 0.015f, L.ChessPadRadius * 2f);
            var r = go.GetComponent<Renderer>();
            r.sharedMaterial = look;
            return r;
        }

        void Mark(Vector3 at, PrimitiveType shape, Vector3 size, float yaw, Material look)
        {
            var go = GameObject.CreatePrimitive(shape);
            Destroy(go.GetComponent<Collider>());
            go.name = "Mark";
            go.transform.SetParent(transform, false);
            go.transform.SetPositionAndRotation(at + Vector3.up * 0.05f, Quaternion.Euler(0f, yaw, 0f));
            go.transform.localScale = size;
            go.GetComponent<Renderer>().sharedMaterial = look;
        }

        void OnDestroy()
        {
            if (piano != null) { piano.Played -= OnPlayed; piano.CardTaken = false; }
            foreach (var c in clones) Dismiss(c);
            foreach (var m in made) if (m != null) Destroy(m);
        }

        void Dismiss(Clone c)
        {
            if (c.pawn != null)
            {
                if (piano != null) piano.Ignore(c.pawn, false);
                // Not transform.root: the clones are made under the yard's own object, and its root is the whole yard.
                Destroy(c.made != null ? c.made : c.pawn.gameObject);
            }
            if (c.look != null) Destroy(c.look);
            foreach (var look in c.pieceLooks.Values) if (look != null) Destroy(look);
        }

        // ------------------------------------------------------------------ recording

        /// <summary>The record pad (the check presses it too): four ticks, then one whole loop is taken.</summary>
        public bool StartRecording()
        {
            var hud = PracticeYardHud.Current;
            var pawn = course != null ? course.Pawn : null;
            if (phase != Phase.Idle || pawn == null) return false;
            if (course.Local.Mounted) { hud?.Notice(Loc.T("탈것에서 내린 뒤에 녹화할 수 있어요"), 2.5f); return false; }
            if (clones.Count >= L.MaxClones) { hud?.Notice(Loc.T("분신은 넷까지예요. 회색 발판에서 모두 보낸 뒤 다시 녹화하세요"), 3f); return false; }
            double now = Time.timeAsDouble;
            if (double.IsNaN(origin)) origin = now;   // the first recording sets the loop's clock going
            // On the beat, four beats from now.
            double sinceBeat = (now - origin) % Beat;
            startAt = now + (Beat - sinceBeat) % Beat + 4.0 * Beat;
            for (int i = 0; i < 4; i++) piano?.Tick(i == 0, startAt - (4 - i) * Beat - now);
            nextTickAt = startAt;
            phase = Phase.CountIn;
            taking = new Clone { frames = new RagdollPose[frames], tint = Tints[clones.Count % Tints.Length] };
            if (piano != null) piano.CardTaken = true;
            if (recordPad != null) recordPad.sharedMaterial = padRedOn;
            return true;
        }

        // A key the player's own pawn sounded while its loop is being taken.
        void OnPlayed(RagdollPawn pawn, int key, float hard)
        {
            if (phase != Phase.Recording || taking == null || course == null || pawn != course.Pawn) return;
            double at = Mod(Time.timeAsDouble - origin);
            // A little toward the nearest sixteenth.
            double grid = Beat / 4.0, nearest = System.Math.Round(at / grid) * grid;
            taking.notes.Add(new Note { at = Mod(at + (nearest - at) * L.LoopSnap), key = key, hard = hard });
        }

        void Take(RagdollPawn pawn, double now)
        {
            // Every thirtieth of a second of the loop since the last frame gets the pose as it is now.
            int frame = (int)(Mod(now - origin) * Rate) % frames;
            int from = lastFrame < 0 ? frame : (lastFrame + 1) % frames;
            pawn.CaptureNetworkPose(scratch);
            for (int f = from, guard = 0; guard < frames; f = (f + 1) % frames, guard++)
            {
                if (taking.frames[f] == null) taking.frames[f] = new RagdollPose();
                taking.frames[f].CopyFrom(scratch);
                if (f == frame) break;
            }
            lastFrame = frame;
        }

        void Finish(RagdollPawn pawn)
        {
            phase = Phase.Idle;
            if (piano != null) piano.CardTaken = false;
            if (recordPad != null) recordPad.sharedMaterial = padRed;
            var done = taking;
            taking = null;
            for (int f = 0; f < frames; f++)
                if (done.frames[f] == null) { done.frames[f] = new RagdollPose(); done.frames[f].CopyFrom(scratch); }
            var prefab = course.Spawner != null ? course.Spawner.CharacterPrefab : null;
            if (prefab == null) return;
            var go = Instantiate(prefab, pawn.Hips.position, Quaternion.identity, transform);
            go.name = "Clone " + (clones.Count + 1);
            var driver = go.GetComponentInChildren<RagdollDriver>();
            if (driver == null) { Destroy(go); return; }
            done.pawn = driver.Pawn;
            done.made = go;
            done.pawn.Team = pawn.Team;
            done.pawn.IsSelf = false;
            done.pawn.DisplayName = Loc.T("분신") + " " + (clones.Count + 1);
            if (done.pawn.skin != null && done.pawn.skin.sharedMaterial != null)
            {
                done.look = new Material(done.pawn.skin.sharedMaterial) { color = done.tint };
                done.pawn.skin.sharedMaterial = done.look;
            }
            done.pawn.SetNetworkPuppet(true);
            if (ghosts) Ghost(done.pawn, true);
            if (piano != null) piano.Ignore(done.pawn);
            clones.Add(done);
            heardTo = System.Math.Max(heardTo, Time.timeAsDouble);   // never back: a note already handed over is not handed over twice
            PracticeYardHud.Current?.Notice(Loc.F("분신 {0} 등장! 한 겹 더 쌓아 보세요", clones.Count), 3.5f);
        }

        /// <summary>The grey pad: every clone goes (the loop's clock too: the next recording starts it afresh).</summary>
        public void Clear()
        {
            foreach (var c in clones) Dismiss(c);
            clones.Clear();
            origin = double.NaN;
        }

        bool ghosts;

        static void Ghost(RagdollPawn pawn, bool on)
        {
            if (pawn == null) return;
            foreach (var body in pawn.bodies)
            {
                if (body == null) continue;
                foreach (var c in body.GetComponentsInChildren<Collider>(true)) c.enabled = !on;
            }
        }

        // ------------------------------------------------------------------ every frame

        void Update()
        {
            double now = Time.timeAsDouble;
            var hud = PracticeYardHud.Current;
            var pawn = course != null ? course.Pawn : null;
            bool riding = course != null && course.Local.Mounted;
            // R895: with other players in the yard the clones are this PC's own picture only - nobody bumps into them
            // (a clone the others cannot see would stop their pawns on the PC that simulates the yard).
            bool ghost = course != null && course.Online;
            if (ghost != ghosts)
            {
                ghosts = ghost;
                foreach (var c in clones) Ghost(c.pawn, ghost);
            }

            if (phase == Phase.CountIn)
            {
                if (riding) { Cancel(hud); return; }
                int left = Mathf.Clamp(Mathf.CeilToInt((float)((startAt - now) / Beat)), 1, 4);
                hud?.Coach(Loc.F("분신 녹화 {1}개 중 {0}번째", clones.Count + 1, L.MaxClones), Loc.F("준비… {0}", left), 0f);
                if (now >= startAt) { phase = Phase.Recording; lastFrame = -1; }
            }
            if (phase == Phase.Recording && pawn != null)
            {
                if (riding) { Cancel(hud); return; }
                Take(pawn, now);
                // The metronome goes on quietly under the take.
                while (now + 0.1 >= nextTickAt)
                {
                    int beat = (int)System.Math.Round((nextTickAt - origin) / Beat);
                    if (nextTickAt < startAt + L.LoopSeconds - 0.01) piano?.Tick(beat % 4 == 0, System.Math.Max(0.0, nextTickAt - now));
                    nextTickAt += Beat;
                }
                float share = (float)((now - startAt) / L.LoopSeconds);
                hud?.Coach(Loc.F("분신 녹화 {1}개 중 {0}번째", clones.Count + 1, L.MaxClones), Loc.T("녹화 중! 움직이고, 건반을 연주해 보세요"), share);
                if (share >= 1f) { Finish(pawn); hud?.Coach(null, null, 0f); }
            }

            Play(now);
            Pads(pawn, hud, riding);
        }

        void Cancel(PracticeYardHud hud)
        {
            phase = Phase.Idle;
            taking = null;
            if (piano != null) piano.CardTaken = false;
            if (recordPad != null) recordPad.sharedMaterial = padRed;
            hud?.Coach(null, null, 0f);
            hud?.Notice(Loc.T("독수리에 타서 녹화를 그만뒀어요"), 2.5f);
        }

        // The clones shown where their recording has them now, and their notes for the next moment handed to the keyboard.
        void Play(double now)
        {
            if (clones.Count == 0 || double.IsNaN(origin)) return;
            double at = Mod(now - origin) * Rate;
            int a = (int)at % frames, b = (a + 1) % frames;
            float t = (float)(at - System.Math.Floor(at));
            double ahead = now + 0.12;
            foreach (var c in clones)
            {
                if (c.pawn == null) continue;
                Woken(c);
                if (c.awake) continue;
                var one = c.frames[a];
                var two = c.frames[b];
                // Across the loop's seam (and any jump in the take) it is not slid between two places: it is there.
                bool jump = (two.hips - one.hips).sqrMagnitude > 1f;
                scratch.CopyFrom(one);
                if (!jump)
                {
                    scratch.hips = Vector3.Lerp(one.hips, two.hips, t);
                    for (int i = 0; i < RagdollPawn.Count; i++) scratch.rotations[i] = Quaternion.Slerp(one.rotations[i], two.rotations[i], t);
                }
                c.pawn.ApplyNetworkPose(scratch);
                Colour(c);
                // Its notes that fall between what was handed over already and a moment ahead of now.
                foreach (var note in c.notes)
                {
                    double due = origin + System.Math.Floor((heardTo - origin) / L.LoopSeconds) * L.LoopSeconds + note.at;
                    if (due < heardTo) due += L.LoopSeconds;
                    if (due >= ahead) continue;
                    piano?.Sound(note.key, note.hard, System.Math.Max(0.0, due - now), c.tint);
                    NotesReplayed++;
                }
            }
            heardTo = ahead;
        }

        // The recorded pose says what piece it was (R1159, YardPieces), and a piece comes in its side's look: back into this
        // clone's colour, over the piece's own (white) look.
        static void Colour(Clone c)
        {
            var skin = c.pawn.skin;
            if (skin == null || c.look == null) return;
            var kind = c.pawn.Piece;
            Material look = c.look;
            if (kind != PieceKind.Pawn && !c.pieceLooks.TryGetValue(kind, out look))
            {
                var prefab = Resources.Load<GameObject>("PieceModels/PawnRush/" + kind);
                if (prefab == null) prefab = Resources.Load<GameObject>("PieceModels/" + kind);
                var drawn = prefab != null ? prefab.GetComponentInChildren<SkinnedMeshRenderer>(true) : null;
                look = drawn != null && drawn.sharedMaterial != null ? new Material(drawn.sharedMaterial) { color = c.tint } : null;
                c.pieceLooks[kind] = look;
            }
            if (look != null && skin.sharedMaterial != look) skin.sharedMaterial = look;
        }

        // Taken by an eagle, a clone wakes into a real pawn (a puppet cannot be pulled along); let go, it goes back
        // into its loop after a moment.
        void Woken(Clone c)
        {
            bool held = false;
            if (course != null)
                foreach (var e in course.Eagles)
                    if (e != null && e.Carried == c.pawn) held = true;
            if (held)
            {
                if (!c.awake) { c.awake = true; c.pawn.SetNetworkPuppet(false); }
                c.backAt = Time.time + BackAfter;
            }
            else if (c.awake && Time.time >= c.backAt)
            {
                c.awake = false;
                c.pawn.SetNetworkPuppet(true);
            }
        }

        void Pads(RagdollPawn pawn, PracticeYardHud hud, bool riding)
        {
            Vector3 at = pawn != null && pawn.Hips != null && !riding ? pawn.Hips.position : Vector3.one * 1e5f;
            bool onRecord = at.y < 2f && new Vector2(at.x - recordAt.x, at.z - recordAt.z).magnitude < L.ChessPadRadius + 0.15f;
            bool onClear = at.y < 2f && new Vector2(at.x - clearAt.x, at.z - clearAt.z).magnitude < L.ChessPadRadius + 0.15f;
            string key = "[" + GameSettings.KeyCap(GameKey.Grab) + "]";
            if ((onRecord || onClear) && phase == Phase.Idle && Time.time - padToldAt > 4f)
            {
                padToldAt = Time.time;
                hud?.Notice(onRecord ? Loc.F("{0} 키를 누르면 16초 동안 내 움직임과 연주를 분신으로 녹화합니다", key)
                                     : Loc.F("{0} 키를 누르면 분신이 모두 사라집니다", key), 3.5f);
            }
            bool free = Application.isFocused && !GameMenu.IsOpen && !ChatBox.KeysHeld && !SettingsWindow.IsOpen && !NameScreen.Showing;
            bool grab = free && GameSettings.Held(GameKey.Grab);
            bool pressed = grab && !grabWas;
            grabWas = grab;
            if (!pressed) return;
            if (onRecord) StartRecording();
            else if (onClear && phase == Phase.Idle && clones.Count > 0)
            {
                Clear();
                hud?.Notice(Loc.T("분신을 모두 보냈어요"), 2f);
            }
        }
    }
}
