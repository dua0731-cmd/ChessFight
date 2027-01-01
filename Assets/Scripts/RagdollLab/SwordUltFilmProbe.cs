using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using ChessFight.Network;
using UnityEngine;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// 2027-01-01 (R1028, the ultimates drawn again to match the skills): films the king's walk on the match's board, moment by
    /// moment, the same way before and after a change - Q, the night and the board, two steps of the walk, three waves, the
    /// judgement and the night lifting. One run for each view (-ultviews player,top,side,foe,train): as its player sees it, from
    /// straight above, from the side; foe: another king's, as the other side sees it (the red); train: with a teammate's place
    /// on his road (on in Sword Fight since the same day, R1028 ⑰).
    /// -ultpieces King,Queen,Bishop,Rook,Knight: the others' ultimates the same way (R1033, R1029, R1038), each with moments of its own;
    /// their pictures are &lt;piece&gt;_&lt;view&gt;_..., the king's as they were.
    /// Sheets Logs/SwordUltFilm/&lt;view&gt;_1cast · _2wave · _3end.png, every picture large beside them (.jpg), report.txt.
    /// Played by SwordUltFilmCheck in batch mode on a copy (Tools/Run-SwordUltFilm.ps1). Pictures, not a play test; no HUD.
    /// </summary>
    [DefaultExecutionOrder(30000)]
    public sealed class SwordUltFilmProbe : SwordSkillFilm
    {
        protected override string Folder => "Logs/SwordUltFilm";

        /// <summary>A picture: so long after a moment of the ultimate.</summary>
        readonly struct Shot
        {
            public readonly string sheet, from;
            public readonly float after;
            public Shot(string sheet, string from, float after) { this.sheet = sheet; this.from = from; this.after = after; }
        }

        Shot[] Shots = Make(PieceKind.King);
        PieceKind piece = PieceKind.King;

        static Shot[] Make(PieceKind piece)
        {
            var l = new List<Shot>();
            void Add(string sheet, string from, params float[] after) { foreach (float a in after) l.Add(new Shot(sheet, from, a)); }
            switch (piece)
            {
                case PieceKind.Bishop:
                    Add("1cast", "cast", .05f, .15f, .3f, .45f, .6f, .8f, 1f, 1.15f);
                    Add("2chain", "bind", .04f, .1f, .18f, .28f, .4f);
                    Add("2chain", "drag", .2f, .6f, 1f, 1.5f, 2f, 2.5f);
                    Add("3sword", "sword", .3f, .7f, 1.2f, 1.8f, 2.4f, 2.85f, 3.05f, 3.15f);
                    Add("4blow", "blow", .017f, .05f, .1f, .18f, .3f, .5f, .8f, 1.2f, 1.7f, 2.2f, 2.8f);
                    Add("5end", "down", .3f, .55f);
                    Add("5end", "end", .3f, .8f, 1.4f, 2f, 2.8f);
                    return l.ToArray();
                case PieceKind.Rook:
                    Add("1cast", "cast", .05f, .15f, .3f, .45f, .6f, .8f, 1.05f, 1.4f);
                    Add("2roll", "hit1", -.05f, .03f, .08f, .16f, .3f, .5f);
                    Add("2roll", "hit2", .03f, .1f, .25f);
                    Add("2roll", "hit3", .03f, .1f, .25f);
                    Add("2roll", "cast", 3f, 4f, 5f, 6f, 6.8f);
                    Add("3end", "stand", .04f, .12f, .25f, .45f, .7f, 1.1f, 1.6f);
                    Add("3end", "end", .6f, 1.4f, 2.2f, 3f);
                    return l.ToArray();
                case PieceKind.Knight:
                    Add("1cast", "cast", .05f, .15f, .3f, .45f, .6f, .8f, 1f);
                    Add("2leap", "leap1", .06f, .16f, .3f, .45f);
                    Add("2leap", "land1", .017f, .06f, .12f, .22f, .4f, .7f);
                    Add("2leap", "leap2", .12f, .3f);
                    Add("2leap", "land2", .03f, .1f, .25f, .5f);
                    Add("3end", "leap4", .15f, .35f);
                    Add("3end", "land4", .03f, .1f, .25f);
                    Add("3end", "end", .03f, .1f, .2f, .35f, .6f, 1f, 1.5f, 2.1f, 2.8f);
                    return l.ToArray();
                case PieceKind.Queen:
                    Add("1cast", "cast", .05f, .15f, .3f, .45f, .6f, .8f, 1.05f, 1.2f);
                    Add("2cut", "warn1", .04f, .12f, .25f);
                    Add("2cut", "wave1", .03f, .08f, .14f, .22f, .4f);
                    Add("2cut", "warn2", .12f, .26f);
                    Add("2cut", "wave2", .06f, .14f, .22f, .4f);
                    Add("2cut", "warn3", .12f, .26f);
                    Add("2cut", "wave3", .06f, .12f, .18f, .28f);
                    Add("3mate", "wave3", .42f, .52f);
                    Add("3mate", "mate", .017f, .04f, .07f, .11f, .16f, .24f, .35f, .5f, .75f, 1f);
                    Add("4end", "end", 1.4f, 2f, 2.8f);
                    Add("5night", "night", 1.24f, 1.36f, 1.42f, 1.48f, 1.56f, 1.64f, 1.72f, 1.80f, 1.90f, 2.02f, 2.20f, 2.60f);
                    return l.ToArray();
            }
            Add("1cast", "cast", .05f, .15f, .3f, .45f, .6f, .8f, 1.05f, 1.4f, 1.8f, 2.2f, 2.6f, 3f);
            Add("2wave", "warn1", .08f, .2f, .34f);
            Add("2wave", "wave1", .017f, .07f, .13f, .2f, .3f, .45f, .7f, 1.1f, 1.5f);
            Add("3end", "shove1", .06f);
            Add("3end", "warn2", .3f);
            Add("3end", "wave2", .1f, .3f);
            Add("3end", "warn3", .3f);
            Add("3end", "wave3", .1f, .3f);
            Add("3end", "end", .05f, .3f, .6f, 1f, 1.4f, 1.8f, 2.3f, 3f, 3.8f);
            // (Real seconds, not the game's: the show slows the game after the last blow, and the night parts in real time.)
            Add("4night", "night", 1.20f, 1.36f, 1.42f, 1.48f, 1.56f, 1.64f, 1.72f, 1.80f, 1.90f, 2.02f, 2.20f, 2.60f);
            return l.ToArray();
        }

        readonly Dictionary<string, float> heard = new Dictionary<string, float>();
        SwordFightPawn hero;
        int warns, waves, shoves, strikes, leaps, lands, hits;
        float castAt;

        protected override void OnDestroy()
        {
            RagdollPawn.SkillFx -= Hear;
            if (PawnRushSkillFx.ViewOverride == shooter) PawnRushSkillFx.ViewOverride = null;
            PawnRushSkillFx.SwordSidesOffline = false;
            base.OnDestroy();
        }

        void Hear(SkillFxEvent e)
        {
            if (hero == null || e.by != hero.Pawn) return;
            switch (e.kind)
            {
                case SkillFxKind.UltCast: Mark("cast"); break;
                case SkillFxKind.DriveWarn: Mark("warn" + ++warns); break;
                case SkillFxKind.DriveLine: Mark("wave" + ++waves); break;
                case SkillFxKind.PawnHit: if (heard.ContainsKey("wave1")) Mark("shove" + ++shoves); break;
                case SkillFxKind.UltStrike:
                    strikes++;
                    if (piece == PieceKind.Rook) Mark("hit" + ++hits);
                    break;
                case SkillFxKind.UltGo when piece == PieceKind.Knight: Mark("leap" + ++leaps); break;
                case SkillFxKind.DriveLand when piece == PieceKind.Knight: Mark("land" + ++lands); break;
                case SkillFxKind.DriveLand when piece == PieceKind.Bishop: Mark("blow"); break;
                case SkillFxKind.DriveLand when piece == PieceKind.Queen: Mark("mate"); break;
                case SkillFxKind.DriveState when piece == PieceKind.Bishop:
                    if (e.count == RagdollPawn.HdBind) Mark("bind");
                    else if (e.count == RagdollPawn.HdDrag) Mark("drag");
                    else if (e.count == RagdollPawn.HdSword) Mark("sword");
                    else if (e.count == RagdollPawn.HdDown) Mark("down");
                    else if (e.count == RagdollPawn.HdHole) Mark("hole");
                    break;
                case SkillFxKind.DriveState when piece == PieceKind.Rook && e.count == RagdollPawn.RrStand: Mark("stand"); break;
                case SkillFxKind.UltHit: Mark("end"); break;
                case SkillFxKind.UltEnd: Mark("end"); break;
            }
        }

        void Mark(string what)
        {
            if (heard.ContainsKey(what)) return;
            heard[what] = Time.time;
            Line($"  {what} at {(heard.TryGetValue("cast", out float c) ? Time.time - c : 0f):0.00} s");
        }

        static string Arg(string name, string or)
        {
            var said = Environment.GetCommandLineArgs();
            for (int i = 0; i + 1 < said.Length; i++) if (said[i] == name) return said[i + 1];
            return or;
        }

        protected override IEnumerator Run()
        {
            yield return Begin("킹 워크");
            if (Done) yield break;
            me = bed.Local;
            bed.RivalView.Choose(SwordRivalView.Size.Off);
            RagdollPawn.SkillFx += Hear;
            foreach (var old in Directory.GetFiles(folder, "*.jpg")) File.Delete(old);
            foreach (string kind in Arg("-ultpieces", "King").Split(','))
            {
                piece = (PieceKind)Enum.Parse(typeof(PieceKind), kind.Trim());
                Shots = Make(piece);
                foreach (string view in Arg("-ultviews", "player,top,side").Split(','))
                {
                    if (piece != PieceKind.King && view.Trim() == "train") continue;
                    yield return Film(view.Trim());
                    if (Done) yield break;
                }
            }
            Finish();
        }

        IEnumerator Film(string view)
        {
            string called = piece == PieceKind.King ? view : piece.ToString().ToLowerInvariant() + "_" + view;
            Line(called + ":");
            bool foe = view == "foe", train = view == "train";
            UnityEngine.Random.InitState(20270101);
            var allies = bed.Ensure(0, 2);
            var foes = bed.Ensure(1, 4);
            hero = foe ? foes[3] : me;
            if (foe) hero.Scripted = true;
            PawnRushSkillFx.SwordSidesOffline = foe;   // (as online: what the other side does is red on this screen)
            foreach (var f in foes) if (f != hero) bed.SetPieceNow(f, PieceKind.Knight);
            foreach (var a in allies) bed.SetPieceNow(a, PieceKind.Bishop);
            bed.SetPieceNow(hero, piece);
            if (foe) bed.SetPieceNow(me, PieceKind.Rook);
            yield return Frames(20);
            Stand(hero, new Vector3(-3f, 0f, -5.2f), Vector3.forward);
            // Two in the first wave's way, one he walks into, one for the second wave.
            var targets = foe ? new List<SwordFightPawn> { allies[0], allies[1], foes[0] } : new List<SwordFightPawn> { foes[0], foes[1], foes[2], foes[3] };
            Vector3[] spots = { new Vector3(-4.4f, 0f, 2.6f), new Vector3(-1.9f, 0f, 3.6f), new Vector3(.4f, 0f, -.9f), new Vector3(6.2f, 0f, -.6f) };
            for (int i = 0; i < targets.Count; i++) Stand(targets[i], spots[i], Vector3.back);
            if (piece != PieceKind.King)
            {
                Vector3[] at = piece == PieceKind.Knight ? new[] { new Vector3(-3.4f, 0f, -.6f), new Vector3(1.2f, 0f, 1.8f), new Vector3(4.6f, 0f, -1.4f), new Vector3(.6f, 0f, -4.4f) }
                    : piece == PieceKind.Rook ? new[] { new Vector3(-2.7f, 0f, -.4f), new Vector3(-2.2f, 0f, 1.6f), new Vector3(1.8f, 0f, 2.4f), new Vector3(4.4f, 0f, -.6f) }
                    : piece == PieceKind.Queen ? new[] { new Vector3(-2.9f, 0f, -1.6f), new Vector3(-1.6f, 0f, 1.6f), new Vector3(1.6f, 0f, .2f), new Vector3(3.6f, 0f, -.9f) }
                    : new[] { new Vector3(-4.6f, 0f, 1.6f), new Vector3(.8f, 0f, 4.4f), new Vector3(4.6f, 0f, .4f), new Vector3(1.8f, 0f, -2.6f) };
                for (int i = 0; i < targets.Count; i++) Stand(targets[i], at[i], Vector3.back);
            }
            film = targets;
            if (!foe)
            {
                Stand(allies[0], train ? new Vector3(-3.3f, 0f, -7.2f) : new Vector3(-6.4f, 0f, -6.4f), Vector3.forward);
                Stand(allies[1], new Vector3(6.6f, 0f, -6.6f), Vector3.forward);
            }
            else
            {
                Stand(me, new Vector3(3.6f, 0f, -5.6f), Vector3.forward);
                foreach (var f in foes) if (f != hero && f != foes[0]) Stand(f, new Vector3(6.6f, 0f, 6.6f), Vector3.back);
            }
            bed.Game.CameraRig.yaw = foe ? -35f : 0f;
            PawnRushSkillFx.ViewOverride = shooter;
            SwordFightSkillFx.ViewOverride = shooter;
            aim = Vector3.forward;
            for (int i = 0; i < 100; i++) { Drive(Vector3.zero); Aim(view); yield return null; }
            heard.Clear();
            warns = waves = shoves = strikes = leaps = lands = hits = 0;
            clicked = -1;
            var numbers = hero.Pawn.PawnRushSkills;
            if (numbers == null) { Fail(view + ": the pawn has no ultimate numbers"); yield break; }
            hero.Skills.AddUlt(100f);
            hero.Skills.PressUlt();
            for (int i = 0; i < 60 && !heard.ContainsKey("cast"); i++) { Drive(Vector3.zero); Aim(view); yield return null; }
            if (!heard.TryGetValue("cast", out castAt)) { Fail(view + ": the ultimate did not start"); yield break; }
            var taken = new bool[Shots.Length];
            var sheets = new Dictionary<string, List<Texture2D>>();
            int left = Shots.Length, broken = 0;
            float worst = 0f, sinceEnd = 0f;
            while (left > 0 && Time.time - castAt < 20f)
            {
                float t = Time.time - castAt;
                if (heard.ContainsKey("end")) sinceEnd += Time.captureDeltaTime > 0f ? Time.captureDeltaTime : Time.unscaledDeltaTime;
                Play(t);
                Aim(view);
                for (int i = 0; i < Shots.Length; i++)
                {
                    if (taken[i]) continue;
                    if (Shots[i].from == "night" ? sinceEnd < Shots[i].after - .002f : !heard.TryGetValue(Shots[i].from, out float at) || Time.time < at + Shots[i].after - .002f) continue;
                    taken[i] = true;
                    left--;
                    // (The picture first: what Graphics.DrawMesh was given this frame is drawn by the first Render() only, so a count
                    // before it took the night's sheet and the blow's screen out of every picture.)
                    Shoot();
                    int bad = Broken();
                    broken += bad;
                    if (bad > 0) Line($"  {bad} broken at {Shots[i].from} + {Shots[i].after:0.00}: {BrokenAt()}");
                    worst = Mathf.Max(worst, White());
                    if (!sheets.TryGetValue(Shots[i].sheet, out var list)) sheets[Shots[i].sheet] = list = new List<Texture2D>();
                    list.Add(Small());
                    File.WriteAllBytes(Path.Combine(folder, $"{called}_{Shots[i].sheet}_{i:00}_{Shots[i].from}_{Mathf.RoundToInt(Shots[i].after * 1000f):0000}.jpg"), high.EncodeToJPG(92));
                }
                yield return null;
            }
            foreach (var s in sheets)
            {
                NewSheet(s.Value.Count);
                int rows = sheet.height / TileH;
                for (int i = 0; i < s.Value.Count; i++)
                {
                    sheet.SetPixels32(i % Across * TileW, (rows - 1 - i / Across) * TileH, TileW, TileH, s.Value[i].GetPixels32());
                    Destroy(s.Value[i]);
                }
                SaveSheet(called + "_" + s.Key);
            }
            Line($"  {strikes} struck, {waves} waves, brightest picture {worst * 100f:0.0} % white");
            Check(left == 0, $"{view}: every picture taken ({left} missing)");
            Check(broken == 0, $"{view}: {broken} broken (NaN) pixels");
            Check(piece != PieceKind.King && piece != PieceKind.Queen || waves == 3, $"{view}: three waves ({waves})");
            Drive(Vector3.zero);
            yield return Frames(60);
            // (The lifted squares are still on their way down here: given ten seconds more, not one part may stay.)
            float since = Time.time;
            while (Left() > 0 && Time.time - since < 10f) yield return null;
            Check(Left() == 0, $"{view}: nothing of it is left at the end ({Left()} parts{names}; {Time.time - since:0.0} s more)");
            yield return Frames(120);
            hero.Scripted = false;
            for (int i = 0; i < 400 && !AllBack(); i++) yield return null;
        }

        bool AllBack()
        {
            foreach (var f in bed.Game.Fighters.Values) if (f != null && !f.Alive) return false;
            return true;
        }

        /// <summary>What of the redrawn ultimate is still in the scene (its parts are all named "Ult break ...").</summary>
        static string names = "";

        static int Left()
        {
            int n = 0;
            names = "";
            foreach (var r in FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None)) if (r.enabled && r.name.StartsWith("Ult break")) { n++; names += ", " + r.name; }
            return n;
        }

        /// <summary>Where the broken pixels are, and what the eye's ray meets there.</summary>
        string BrokenAt()
        {
            var px = wide.GetRawTextureData<ushort>();
            Vector2 sum = Vector2.zero, lo = Vector2.one * 9999f, hi = Vector2.zero;
            int n = 0;
            for (int i = 0; i < TileW * TileH; i++)
            {
                bool bad = false;
                for (int c = 0; c < 3; c++) bad |= (px[i * 4 + c] & 0x7c00) == 0x7c00;
                if (!bad) continue;
                var p = new Vector2(i % TileW, i / TileW);
                sum += p; lo = Vector2.Min(lo, p); hi = Vector2.Max(hi, p); n++;
            }
            if (n == 0) return "none";
            Vector2 mid = sum / n;
            var ray = shooter.ViewportPointToRay(new Vector3(mid.x / TileW, mid.y / TileH, 0f));
            string met = Physics.Raycast(ray, out var hit, 200f, ~0, QueryTriggerInteraction.Ignore) ? $"{hit.collider.name} at {hit.point}" : "nothing";
            return $"{lo} .. {hi}, {met}";
        }

        // ---------------------------------------------------------------- playing him

        Vector3 aim = Vector3.forward;
        int clicked = -1;

        void Drive(Vector3 move, bool click = false)
        {
            hero.SetInput(new PawnInput { move = move, aim = aim, shove = click, shoveHeld = click, ability2 = hero.ClassicControls });
        }

        /// <summary>He grows, walks up, sends the first wave ahead; walks to the middle through an enemy, the second wave to
        /// the right; back up the board, the third wave to its far corner.</summary>
        void Play(float t)
        {
            Vector3 at = hero.Pawn.FeetPoint;
            if (piece != PieceKind.King) { PlayPiece(t, at); return; }
            (float from, Vector3 to, Vector3 look, float click)[] plan =
            {
                (1.5f, new Vector3(-3f, 0f, -1.4f), Vector3.forward, 3.05f),
                (4.3f, new Vector3(2f, 0f, -.6f), new Vector3(1f, 0f, .05f), 6.0f),
                (6.7f, new Vector3(1.6f, 0f, 2.2f), new Vector3(.55f, 0f, 1f), 7.95f),
            };
            Vector3 move = Vector3.zero;
            bool click = false;
            for (int i = 0; i < plan.Length; i++)
            {
                if (t < plan[i].from) break;
                Vector3 to = plan[i].to - at;
                to.y = 0f;
                bool last = i + 1 == plan.Length || t < plan[i + 1].from;
                if (!last) continue;
                aim = Vector3.RotateTowards(aim, plan[i].look.normalized, 4f * Time.deltaTime, 0f);
                if (to.magnitude > .3f && t < plan[i].click - .1f) move = to.normalized;
                if (t >= plan[i].click && clicked < i) { clicked = i; click = true; }
            }
            if (heard.ContainsKey("end")) move = Vector3.zero;
            Drive(move, click);
        }

        List<SwordFightPawn> film;
        float clickAt;

        /// <summary>The bishop only stands (his last enemy walks out of its hole as it opens); the rook rolls at one after the
        /// other and turns back from the edge; the knight looks at one after the other and leaps.</summary>
        void PlayPiece(float t, Vector3 at)
        {
            Vector3 Way(Vector3 v) { v.y = 0f; return v.sqrMagnitude > 1e-4f ? v.normalized : Vector3.forward; }
            Vector3 move = Vector3.zero;
            bool click = false, over = heard.ContainsKey("end");
            if (t < .1f) clickAt = 0f;
            if (piece == PieceKind.Bishop && film.Count > 3)
            {
                var runner = film[3];
                bool runs = heard.TryGetValue("hole", out float opened) && Time.time > opened + .35f && Time.time < opened + 1.4f;
                runner.Scripted = true;
                runner.SetInput(new PawnInput { move = runs ? Vector3.right : Vector3.zero, aim = Vector3.back, ability2 = runner.ClassicControls });
            }
            SwordFightPawn next = null;
            foreach (var f in film)
                if (f != null && f.Alive && f.Pawn.State == PawnState.Active && (next == null || (f.Pawn.FeetPoint - at).magnitude < (next.Pawn.FeetPoint - at).magnitude)) next = f;
            if (piece == PieceKind.Rook && !over)
            {
                Vector3 go = hero.Pawn.PlanDir;
                var board = SwordFightEdgeFloor.Current;
                float half = board != null && board.Found ? board.Area.width * .5f : 8f;
                Vector3 ahead = at + go * (hero.Pawn.Hips.linearVelocity.magnitude * .45f + 1.4f);
                bool edge = Mathf.Max(Mathf.Abs(ahead.x), Mathf.Abs(ahead.z)) > half - .5f;
                move = edge ? Way(-at) : next != null ? Way(next.Pawn.FeetPoint - at) : Quaternion.Euler(0f, 70f, 0f) * go;
                aim = move;
            }
            if (piece == PieceKind.Knight && !over && t > .5f && next != null)
            {
                Vector3 eye = hero.Pawn.bodies[(int)BodyId.Head].position + Vector3.up * 1.1f;
                aim = Vector3.RotateTowards(aim, (next.Pawn.FeetPoint + Vector3.up * .8f - eye).normalized, 6f * Time.deltaTime, 0f);
                move = Way(aim);
                click = t > 1.1f && t > clickAt && Vector3.Angle(aim, next.Pawn.FeetPoint + Vector3.up * .8f - eye) < 4f;
                if (click) clickAt = t + .5f;
            }
            if (piece == PieceKind.Queen && !over)
            {
                // Up through two of them, down across the board through two more and the second once again, and back through three.
                int stage = hero.Pawn.CmStageNow, cut = Mathf.Clamp(hero.Pawn.CmCutsNow, 0, 2);
                Vector3 look = cut == 0 ? new Vector3(.12f, 0f, 1f) : cut == 1 ? new Vector3(.8f, 0f, -.6f) : new Vector3(-1.6f, 0f, 1.6f) - at;
                aim = Vector3.RotateTowards(aim, Way(look), 7f * Time.deltaTime, 0f);
                click = stage == RagdollPawn.CmAim && t > clickAt && Vector3.Angle(aim, Way(look)) < 1.5f;
                if (click) clickAt = t + .3f;
            }
            Drive(move, click);
        }

        // ---------------------------------------------------------------- the cameras

        void Aim(string view)
        {
            var rig = bed.Game.CameraRig;
            if (view != "foe") rig.yaw = Mathf.Atan2(aim.x, aim.z) * Mathf.Rad2Deg;
            float top = SwordFightEdgeFloor.Current != null && SwordFightEdgeFloor.Current.Found ? SwordFightEdgeFloor.Current.Top : 0f;
            shooter.orthographic = view == "top";
            if (view == "top")
            {
                shooter.orthographicSize = 8.6f;
                shooter.transform.SetPositionAndRotation(new Vector3(0f, top + 24f, 0f), Quaternion.Euler(90f, 0f, 0f));
            }
            else if (view == "side")
            {
                Vector3 c = hero.Pawn.FeetPoint;
                Look(c + new Vector3(4.6f, 2.5f, -1.2f), c + new Vector3(-.2f, 1.1f, 1.2f), 58f);
            }
            else Player();
        }

        Texture2D Small()
        {
            var from = high.GetPixels32();
            var tile = new Color32[TileW * TileH];
            for (int y = 0; y < TileH; y++)
                for (int x = 0; x < TileW; x++)
                {
                    int i = y * 2 * HighW + x * 2;
                    Color32 a = from[i], b = from[i + 1], c = from[i + HighW], d = from[i + HighW + 1];
                    tile[y * TileW + x] = new Color32((byte)((a.r + b.r + c.r + d.r) / 4), (byte)((a.g + b.g + c.g + d.g) / 4), (byte)((a.b + b.b + c.b + d.b) / 4), 255);
                }
            var t = new Texture2D(TileW, TileH, TextureFormat.RGB24, false);
            t.SetPixels32(tile);
            return t;
        }

        /// <summary>How much of the picture is near white (the screen must not be covered).</summary>
        float White()
        {
            int n = 0;
            var px = high.GetPixels32();
            for (int i = 0; i < px.Length; i += 7) if (px[i].r > 238 && px[i].g > 238 && px[i].b > 225) n++;
            return n / (px.Length / 7f);
        }

        static void Stand(SwordFightPawn f, Vector3 at, Vector3 face)
        {
            var floor = SwordFightEdgeFloor.Current;
            float k = floor != null && floor.Found ? Mathf.Max(1f, floor.Area.width / 14f) : 1f;
            SwordFightSkillBed.Place(f, new Vector3(at.x / k, at.y, at.z / k), face);
        }
    }
}
