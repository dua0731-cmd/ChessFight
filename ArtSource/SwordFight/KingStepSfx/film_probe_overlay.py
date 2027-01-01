import sys
R=sys.argv[1]; src=open(R+'/Assets/Scripts/RagdollLab/SwordUltFilmProbe.cs',encoding='utf-8-sig',newline='').read().replace('\r\n','\n')
src=src.replace('''                    yield return Film(view.Trim());''','''                    if (view.Trim() == "steps") { yield return Steps(); if (Done) yield break; continue; }
                    yield return Film(view.Trim());''',1)
src=src.replace('''        // ---------------------------------------------------------------- playing him
''','''        int tick;
        float Clk => tick * Frame;
        void HeardClip(AudioClip c, float v, float p, float d) => Line($"SND {Clk:0.000} {c.name} {v:0.000} {p:0.000} {d:0.000}");
        void HeardState(SkillFxEvent e)
        {
            if (hero == null || e.by != hero.Pawn) return;
            Line($"EV {Clk:0.000} {e.kind} {e.count} {e.size:0.00} {(e.target != null ? e.target.DisplayName.Replace(' ', '_') : "-")}");
        }
        IEnumerator Steps()
        {
            UnityEngine.Random.InitState(20270102);
            var allies = bed.Ensure(0, 3);
            var foes = bed.Ensure(1, 2);
            hero = me;
            foreach (var f in foes) bed.SetPieceNow(f, PieceKind.Knight);
            PieceKind[] kinds = { PieceKind.Rook, PieceKind.Bishop, PieceKind.Knight };
            for (int i = 0; i < allies.Count; i++) bed.SetPieceNow(allies[i], kinds[i % 3]);
            bed.SetPieceNow(hero, PieceKind.King);
            yield return Frames(20);
            Stand(hero, new Vector3(-3.5f, 0f, -4.6f), Vector3.forward);
            Vector3[] spots = { new Vector3(-1.3f, 0f, -.6f), new Vector3(-1.2f, 0f, 1.0f), new Vector3(.2f, 0f, 1.6f) };
            for (int i = 0; i < allies.Count; i++) { allies[i].Scripted = true; Stand(allies[i], spots[i % 3], Vector3.left); }
            Stand(foes[0], new Vector3(5.2f, 0f, -3.4f), Vector3.back);
            Stand(foes[1], new Vector3(3.8f, 0f, -4.6f), Vector3.back);
            bed.Game.CameraRig.yaw = 0f;
            PawnRushSkillFx.ViewOverride = shooter;
            SwordFightSkillFx.ViewOverride = shooter;
            aim = Vector3.forward;
            for (int i = 0; i < 100; i++) { Drive(Vector3.zero); Cam(); yield return null; }
            heard.Clear();
            hero.Skills.AddUlt(100f);
            tick = 0;
            PawnRushSkillFx.UltSoundPlayed += HeardClip;
            RagdollPawn.SkillFx += HeardState;
            hero.Skills.PressUlt();
            bool clickedOnce = false;
            Vector3[] way = { new Vector3(-3.5f, 0f, 3.6f), new Vector3(3.4f, 0f, 3.8f), new Vector3(4.2f, 0f, 0f) };
            int leg = 0, shot = 0;
            var small = new Texture2D(2, 2);
            while (tick < 570)
            {
                Vector3 at = hero.Pawn.FeetPoint, move = Vector3.zero;
                if (Clk > 1.2f && leg < way.Length)
                {
                    Vector3 to = way[leg] - at; to.y = 0f;
                    if (to.magnitude < .5f) leg++;
                    else { move = to.normalized; aim = Vector3.RotateTowards(aim, move, 4f * Time.deltaTime, 0f); }
                }
                bool click = false;
                if (leg >= way.Length)
                {
                    aim = Vector3.RotateTowards(aim, Vector3.back, 5f * Time.deltaTime, 0f);
                    if (!clickedOnce && Vector3.Angle(aim, Vector3.back) < 6f) { clickedOnce = true; click = true; }
                }
                Drive(move, click);
                // Each teammate walks onto the road once he is past.
                for (int i = 0; i < allies.Count; i++)
                {
                    Vector3 p = allies[i].Pawn.FeetPoint, go = Vector3.zero;
                    float since = i == 0 ? at.z - 1.2f : i == 1 ? at.z - 2.9f : at.x - 1.7f;
                    if (since > 0f) go = i < 2 ? Vector3.left : Vector3.forward;
                    if (RagdollPawn.All.Contains(allies[i].Pawn) && heard.ContainsKey("in" + i)) go = Vector3.zero;
                    allies[i].SetInput(new PawnInput { move = go, aim = go == Vector3.zero ? aim : go, ability2 = allies[i].ClassicControls });
                }
                Cam();
                if (tick % 4 == 0)
                {
                    Shoot();
                    var t = Small();
                    File.WriteAllBytes(Path.Combine(folder, $"steps_{shot:000}.jpg"), t.EncodeToJPG(88));
                    Line($"SHOT steps {shot} {Clk:0.000}");
                    Destroy(t);
                    shot++;
                }
                if (tick % 15 == 0) Line($"AT {Clk:0.000} {at.x:0.00} {at.z:0.00} v {hero.Pawn.Hips.linearVelocity.magnitude:0.00}");
                tick++;
                yield return null;
            }
            PawnRushSkillFx.UltSoundPlayed -= HeardClip;
            RagdollPawn.SkillFx -= HeardState;
            Destroy(small);
        }
        void Cam()
        {
            var rig = bed.Game.CameraRig;
            rig.yaw = Mathf.Atan2(aim.x, aim.z) * Mathf.Rad2Deg;
            shooter.orthographic = false;
            Vector3 c = hero.Pawn.FeetPoint, side = new Vector3(aim.z, 0f, -aim.x);
            Look(c + side * 4.8f - aim * 3.4f + Vector3.up * 3.6f, c + aim * .6f + Vector3.up * 1.1f, 62f);
        }

        // ---------------------------------------------------------------- playing him
''',1)
open('probe.cs','w',encoding='utf-8').write(src)
p=R+'/Assets/Scripts/RagdollLab/PawnRushSkills/PawnRushSkillFx.UltBreak.King.cs'
k=open(p,encoding='utf-8-sig',newline='').read().replace('\r\n','\n')
a='            KwBreakStep(u, b, f, s, by, Mathf.Max(1f, GiantScaleOf(by)), step);'
assert k.count(a)==1
k=k.replace(a,'            SwordUltFilmProbe.Stepped(step);\n'+a)
b='                // His weight comes onto the board.\n'; assert k.count(b)==1
k=k.replace(b,b+'                SwordUltFilmProbe.Stepped(-1);\n')
open('king.cs','w',encoding='utf-8').write(k)
src=src.replace('        int tick;\n','        static SwordUltFilmProbe one;\n        public static void Stepped(int n) { if (one != null) one.Line($"STEP {one.Clk:0.000} {n}"); }\n        int tick;\n',1).replace('            hero = me;\n            foreach (var f in foes) bed.SetPieceNow(f, PieceKind.Knight);','            hero = me;\n            one = this;\n            foreach (var f in foes) bed.SetPieceNow(f, PieceKind.Knight);',1)
open('probe.cs','w',encoding='utf-8').write(src)
