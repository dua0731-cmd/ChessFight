using System;
using System.Collections.Generic;
using ChessFight.Gameplay;
using UnityEngine;
using Random = UnityEngine.Random;
using B = ChessFight.PawnRush.RoyalClockTowerBuilder;
using T = ChessFight.PawnRush.RoyalClockTowerTimes;

namespace ChessFight.PawnRush
{
    public sealed partial class RoyalClockTowerDressing
    {
        static readonly Action<RoyalClockTowerDressing> ClockFx = d =>
        {
            if (RoyalClockTowerFx.Enabled) d.gameObject.AddComponent<RoyalClockTowerFx>().Set(d);
        };
    }

    // The royal clock tower's staging (R1098 12-18; the user: "왕의 시계탑 좀 연출 vfx 효과를 진행한다 ... 나머지는 알아서
    // 진행", then "바닥 안내 금빛을 제외하고 다른 곳에 예고 라는지 금빛 효과는 넣지마"). Pictures only, read off the devices'
    // clock (ObstacleClock, so every PC sees the same moments) and the noon hammers' state (their net bytes) - no collider,
    // no judging, no online byte of its own; the particles themselves are each PC's own.
    //
    // No warnings and no gold: nothing here shows before a device acts (the devices' own warning colours are the builder's
    // and stay as they were), and nothing glows gold - the floor chevrons (RoyalClockTowerWayDecals) are the tower's only
    // gold. Each effect is what the real clockwork would throw off at the moment it acts:
    //   the tick       every tick (2.5 s) the whole tower steps once: a little dust sifts down from the floor over the
    //                  camera (only while the camera is in the tower).
    //   ① pendulum     its lens passes the bottom of its swing on every tick: the draught lifts the sand under it, a low
    //                  wave of sand dust and a spray of grains blown the way it goes.
    //   ② drums        resting, a drum is jolted back a notch on every tick: dust shaken off its back drifts down into the
    //                  weight shaft; winding, a little fibre dust off the rope where it coils on.
    //   ②→③ oiler      oil drips from the apprentice's can as he goes (falling to whatever is under it, a small dark
    //                  splash there).
    //   ③ great bell   on the strike: a pale ring of sound spreading from the bell (three, fainter each), dust and grit
    //                  shaken off the undersides of every beam of the frame, a breath of dust off the bell's lip.
    //                  (12-18, the user on a picture of the bell and its hammer: "이 부분 신경써서 연출 해줘", then "지금
    //                  망치가 뚝뚝 끊기면서 쳐 자연스럽게 팡") where the hammer lands: a quick small pale ring, a burst of
    //                  dust and grit thrown back off the bronze, dust shaken off the crown and headstock; and the bell
    //                  itself gives - the model's bell turns on its headstock away from the hammer and rocks back
    //                  (BellSway, a function of the clock like the devices), with a fast shiver over it. The hammer's
    //                  own spring in and bounce: RoyalClockTowerTimes.HammerAngle.
    //   ③→④ louvres    the slats slapping shut puff dust out of the window, both sides.
    //   ④ noon hammers a hammer whose catch slipped hits its chime bell (LeverSwing after it went): a small pale ring of
    //                  sound and dust off the beam it hangs under.
    //   ⑤ minute hand  stepping onto a numeral's ledge it sweeps the ledge: dust and grit pushed off its north edge.
    //   festival       the noon chime is tested on a festival day (concept A): a few petals drift over the clock yard and
    //                  the upper palace's bridge on the wind.
    // Emitted only while the camera is near the tower (Watched); the moments are kept counted either way, so nothing fires
    // late when the camera comes back.
    [DefaultExecutionOrder(1100)]
    public sealed class RoyalClockTowerFx : MonoBehaviour
    {
        public static bool Enabled = true;
        public static float Amount = 1f;   // every count times this (a switch for pictures and slow PCs)
        // R1098 12-19: an oil drop reached the floor (this PC's own drops; RoyalClockTowerSound plays its drip there).
        public static event Action<Vector3> OilDripped;

        const string LitDustMaterial = "KnightStables/Materials/KS_HoofDust";   // URP particles Simple Lit, soft (12-18)
        const string UnlitMaterial = "PortraitGallery/Fx/PG Dust";              // URP particles Unlit, alpha, soft
        const float WatchDistance = 85f, PetalDistance = 55f;

        static readonly Color TowerDust = new Color(.78f, .72f, .62f, .5f), SandDust = new Color(.84f, .75f, .56f, .55f);
        static readonly Color Grain = new Color(.62f, .54f, .4f, 1f), Grit = new Color(.32f, .27f, .21f, 1f), Oil = new Color(.11f, .075f, .03f, .92f);
        static readonly Color Sound = new Color(.92f, .95f, 1f, 1f);   // a cool pale ring, not a glow
        static readonly Color[] Petals =
        {
            new Color(.78f, .12f, .14f), new Color(.97f, .95f, .92f), new Color(.95f, .62f, .7f), new Color(.38f, .56f, .86f),
        };

        Transform frame;
        ChimeHammers chimes;
        Transform oilCan;
        Transform[] bells = new Transform[0];
        Vector3[] bellPos;
        Quaternion[] bellRot;
        ParticleSystem dust, grains, oil, rings, petals;
        bool started;
        long lastTick, handTick, lastStrike, lastShut;
        bool[] chimeWas;
        float dripIn;
        readonly List<(float at, Action act)> later = new List<(float, Action)>();

        public void Set(RoyalClockTowerDressing dressing)
        {
            frame = dressing.transform;
            chimes = GetComponentInChildren<ChimeHammers>(true);
            var cans = dressing.FindAll("CT oil can");
            oilCan = cans.Count > 0 ? cans[0] : null;
            var lit = Resources.Load<Material>(LitDustMaterial);
            var unlit = Resources.Load<Material>(UnlitMaterial);
            if (lit == null) lit = unlit;
            if (unlit == null)
            {
                Debug.LogWarning("[왕실 시계탑 연출] 입자 재질이 없습니다: Resources/" + UnlitMaterial);
                enabled = false;
                return;
            }
            // the great bell of the bell loft model (z3_bell_loft's "Z3 great bell"; its far half is hung under it)
            var found = new List<Transform>();
            foreach (var loft in dressing.FindAll("z3_bell_loft (model)"))   // the dressing's own Find stops at models
                foreach (var t in loft.GetComponentsInChildren<Transform>(true))
                    if (t.name == BellNode && (t.parent == null || t.parent.name != BellNode)) found.Add(t);
            bells = found.ToArray();
            bellPos = new Vector3[bells.Length];
            bellRot = new Quaternion[bells.Length];
            for (int i = 0; i < bells.Length; i++) { bellPos[i] = bells[i].localPosition; bellRot[i] = bells[i].localRotation; }
            dust = Dust(lit);
            grains = Grains(unlit);
            oil = OilDrops(unlit);
            rings = Rings(unlit);
            petals = PetalSystem(lit);
            Debug.Log("[왕실 시계탑 연출] 먼지 · 모래 · 기름 · 종소리 물결 · 꽃잎" + (chimes == null ? " (정오 종 망치 없음)" : "") + (oilCan == null ? " (기름통 없음)" : "")
                      + (bells.Length == 0 ? " (큰 종 모델 없음: 흔들림 없음)" : " · 큰 종 흔들림"));
        }

        // ------------------------------------------------------------------ the moments

        void Update()
        {
            if (frame == null) return;
            double now = ObstacleClock.Now;
            long tick = T.TickOf(now);
            T.Ringing(now, out long strike);
            long round = T.LouvreRound(now);
            if (!started)
            {
                // count what has already happened, so nothing fires for it now
                started = true;
                lastTick = handTick = tick;
                lastStrike = strike;
                lastShut = round;
                if (chimes != null)
                {
                    chimeWas = new bool[T.Rows * 2];
                    for (int k = 0; k < chimeWas.Length; k++) chimeWas[k] = chimes.Struck(k / 2, k % 2);
                }
                return;
            }
            bool watched = Watched(out Vector3 eye);

            if (tick != lastTick)
            {
                lastTick = tick;
                if (watched) OnTick(now, eye);
            }
            // ⑤ the hand stands on its numeral at the end of the Step after the tick
            if (handTick != tick && T.InTick(now) >= T.Step)
            {
                handTick = tick;
                int k = T.HandAt(now);
                if (watched && k < T.Ledges) HandSweeps(k);
            }
            // ③ the strike (Ringing starts at it)
            if (T.Ringing(now, out _) && strike != lastStrike)
            {
                lastStrike = strike;
                if (watched) BellStrikes();
            }
            // ③→④ the slats lie flat: shut
            if (round != lastShut && !T.LouvresOpen(now) && T.Mod(now, T.LouvreOpen + T.LouvreShut) >= T.LouvreOpen + T.LouvreTurn)
            {
                lastShut = round;
                if (watched) LouvresShut();
            }
            // ④ a catch slipped (the host's state on every PC): its hammer reaches its bell LeverSwing later
            if (chimes != null && chimeWas != null)
                for (int k = 0; k < chimeWas.Length; k++)
                {
                    bool s = chimes.Struck(k / 2, k % 2);
                    if (s && !chimeWas[k] && watched)
                    {
                        int row = k / 2, side = k % 2;
                        Later(T.LeverSwing, () => ChimeRings(row, side));
                    }
                    chimeWas[k] = s;
                }
            if (watched) Steady(now, Time.deltaTime, eye);
            RunLater();
        }

        bool Watched(out Vector3 eye)
        {
            var cam = BanquetShowKit.Viewer();   // the main camera, else any camera drawing
            eye = cam != null ? cam.transform.position : Vector3.zero;
            return cam != null && Vector3.Distance(eye, W(0f, 12f, 36f)) < WatchDistance && Amount > 0f;
        }

        void Later(float seconds, Action act) => later.Add((Time.time + seconds, act));

        void RunLater()
        {
            for (int i = later.Count - 1; i >= 0; i--)
            {
                if (Time.time < later[i].at) continue;
                var act = later[i].act;
                later.RemoveAt(i);
                try { act(); }
                catch (Exception e) { Debug.LogException(e, this); }
            }
        }

        // ------------------------------------------------------------------ the tick, ① the pendulum, ② the drums

        void OnTick(double now, Vector3 eye)
        {
            // ① the lens through the bottom of its swing, going east on even ticks
            float going = T.PendulumGoing(now + .05);
            Vector3 way = D(going, 0f, 0f);
            for (int i = 0, n = Count(7); i < n; i++)
            {
                Vector3 at = W(going * Random.Range(-1.6f, 1.2f), B.SandY + .15f, T.PivotZ + Random.Range(-.6f, .6f));
                Puff(at, way * Random.Range(1.2f, 2.4f) + D(0f, Random.Range(.15f, .45f), Random.Range(-.3f, .3f)), Random.Range(.6f, 1f),
                     Random.Range(1.6f, 2.4f), SandDust);
            }
            for (int i = 0, n = Count(14); i < n; i++)
                Speck(W(going * Random.Range(-1.2f, .8f), B.SandY + .05f, T.PivotZ + Random.Range(-.5f, .5f)),
                      way * Random.Range(1.5f, 3.2f) + D(0f, Random.Range(.8f, 2f), Random.Range(-.4f, .4f)), Random.Range(.025f, .045f), 1.2f, Grain);

            // ② each resting drum is jolted back a notch: dust off its back, drifting down into the shaft
            for (int d = 0; d < T.Drums; d++)
            {
                if (T.DrumWinding(d, now)) continue;
                for (int i = 0, n = Count(4); i < n; i++)
                {
                    float z = T.DrumStart(d) + Random.Range(.4f, T.DrumL - .4f);
                    float a = Random.Range(20f, 160f) * Mathf.Deg2Rad;   // round the drum's top
                    Vector3 at = W(T.DrumX + Mathf.Cos(a) * T.DrumD * .5f, T.DrumY + Mathf.Sin(a) * T.DrumD * .5f, z);
                    Puff(at, D(-T.JoltV * Random.Range(.4f, .9f), -Random.Range(.1f, .35f), 0f), Random.Range(.35f, .55f), Random.Range(1.5f, 2.2f), Faint(TowerDust, .8f));
                }
            }

            // the tick: dust sifts down from the floor over the camera, if the camera is in the tower
            Vector3 c = frame.InverseTransformPoint(eye);
            if (c.x < B.X0 || c.x > B.X1 || c.z < B.Z0 || c.z > B.Z1 || c.y < B.SandY || c.y > B.TopY) return;
            float roof = B.WallTop;
            foreach (float y in new[] { B.MachineY, B.DeckY, B.LoftY, B.BeamY - B.BeamDeep, B.TopY - .6f })
                if (y > c.y + 1.5f && y < roof) roof = y;
            for (int i = 0, n = Count(4); i < n; i++)
            {
                Vector2 r = Random.insideUnitCircle * 7f;
                Vector3 at = new Vector3(Mathf.Clamp(c.x + r.x, B.X0 + .5f, B.X1 - .5f), roof - .1f, Mathf.Clamp(c.z + r.y, B.Z0 + .5f, B.Z1 - .5f));
                Puff(frame.TransformPoint(at), D(0f, -Random.Range(.15f, .3f), 0f), Random.Range(.2f, .35f), Random.Range(2.5f, 3.5f), Faint(TowerDust, .45f));
                Speck(frame.TransformPoint(at), D(0f, -.1f, 0f), .015f, 2f, Grit * new Color(1f, 1f, 1f, .7f));
            }
        }

        // ------------------------------------------------------------------ ③ the great bell, ③→④ the louvres

        const string BellNode = "Z3 great bell";
        // The bell turns on its headstock's axle (the section's z, at the headstock's middle): SwayDegrees at most, away
        // from the hammer only (it never comes back past where it hangs, so it never meets the hammer head), rocking
        // SwayPeriod and dying away over SwayFade; over it a fast shiver of ShiverDegrees at ShiverHz, gone in a quarter
        // second. Degrees about the section's z; negative swings the mouth west, away from the hammer on the east lip.
        public const float SwayDegrees = 1.2f, SwayPeriod = 1f, SwayFade = .9f, SwayFor = 3f, ShiverDegrees = .15f, ShiverHz = 13f;

        public static float BellSway(double t)
        {
            double since = t - T.StrikeTime(0);
            if (since < 0.0) return 0f;
            float s = (float)T.Mod(since, T.Tick * T.StrikeEvery);
            if (s >= SwayFor) return 0f;
            float sway = SwayDegrees * Mathf.Exp(-s / SwayFade) * (1f - Mathf.Cos(2f * Mathf.PI * s / SwayPeriod)) * .5f;
            float shiver = ShiverDegrees * Mathf.Exp(-s / .25f) * Mathf.Sin(2f * Mathf.PI * ShiverHz * s);
            return -(sway + shiver);
        }

        void LateUpdate()
        {
            if (frame == null || bells.Length == 0) return;
            var turn = Quaternion.AngleAxis(BellSway(ObstacleClock.Now), frame.forward);
            Vector3 axle = W(B.BellX, B.BellHead + .5f, B.BellZ);
            for (int i = 0; i < bells.Length; i++)
            {
                var b = bells[i];
                if (b == null) continue;
                var parent = b.parent;
                Vector3 rest = parent != null ? parent.TransformPoint(bellPos[i]) : bellPos[i];
                Quaternion restRot = parent != null ? parent.rotation * bellRot[i] : bellRot[i];
                b.SetPositionAndRotation(axle + turn * (rest - axle), turn * restRot);
            }
        }

        // where the hammer's face meets the bell (its east side, at the waist under the shoulder band: the head swung up
        // HammerStrike degrees), from the bell's axis and its mouth
        const float HitRadius = 1.74f, HitHeight = 2.6f;

        void BellStrikes()
        {
            Vector3 bell = W(B.BellX, (B.BellMouth + B.BellHead) * .5f, B.BellZ);
            // the sound: three pale rings, each later and fainter
            Ring(bell, 16f, 1.1f, .2f);
            Later(.16f, () => Ring(bell, 12f, 1f, .13f));
            Later(.34f, () => Ring(bell, 9f, .9f, .08f));
            // where the hammer lands: a quick small ring, dust and grit thrown back off the bronze (east, the hammer's side)
            Vector3 hit = W(B.BellX + HitRadius, B.BellMouth + HitHeight, B.BellZ);
            Ring(hit, 2.6f, .32f, .42f);
            for (int i = 0, n = Count(9); i < n; i++)
            {
                Vector2 r = Random.insideUnitCircle * .9f;
                Puff(hit + D(.05f, r.y * .3f, r.x * .4f), D(Random.Range(.6f, 1.6f), Random.Range(-.3f, .6f), r.x * 1.2f),
                     Random.Range(.22f, .42f), Random.Range(1f, 1.6f), Faint(TowerDust, .8f));
            }
            for (int i = 0, n = Count(10); i < n; i++)
                Speck(hit, D(Random.Range(1f, 2.6f), Random.Range(-.2f, 1.4f), Random.Range(-1.2f, 1.2f)), Random.Range(.018f, .03f), 1.1f, Grit);
            // the crown and the headstock shake theirs off
            for (int i = 0, n = Count(7); i < n; i++)
            {
                Vector3 at = W(B.BellX + Random.Range(-1.3f, 1.3f), B.BellHead + Random.Range(-.2f, .5f), B.BellZ + Random.Range(-1.5f, 1.5f));
                Puff(at, D(Random.Range(-.15f, .15f), -Random.Range(.3f, .6f), Random.Range(-.15f, .15f)), Random.Range(.3f, .5f), Random.Range(1.6f, 2.2f), Faint(TowerDust, .6f));
            }
            // every walked beam shakes its underside's dust and grit off
            float under = B.BeamY - B.BeamDeep - .05f;
            foreach (var b in B.Beams)
            {
                float lx = b.y - b.x, lz = b.w - b.z;
                int n = Count(Mathf.CeilToInt(Mathf.Max(lx, lz) / 1.6f));
                for (int i = 0; i < n; i++)
                {
                    Vector3 at = W(Random.Range(b.x, b.y), under, Random.Range(b.z, b.w));
                    Puff(at, D(Random.Range(-.2f, .2f), -Random.Range(.4f, .9f), Random.Range(-.2f, .2f)), Random.Range(.4f, .7f), Random.Range(1.8f, 2.6f), Faint(TowerDust, .75f));
                    Speck(at, D(Random.Range(-.3f, .3f), -Random.Range(0f, .5f), Random.Range(-.3f, .3f)), Random.Range(.02f, .035f), 1.6f, Grit);
                }
            }
            // a breath off the bell's lip, outward all round
            for (int i = 0, n = Count(8); i < n; i++)
            {
                float a = (i + Random.value) / Mathf.Max(1, n) * Mathf.PI * 2f;
                Vector3 out_ = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                Puff(W(B.BellX + out_.x * B.BellD * .5f, B.BellMouth + .1f, B.BellZ + out_.z * B.BellD * .5f),
                     D(out_.x * 1.1f, -.1f, out_.z * 1.1f), Random.Range(.4f, .6f), Random.Range(1.2f, 1.8f), Faint(TowerDust, .6f));
            }
        }

        void LouvresShut()
        {
            float h = B.TopY - B.BeamY;
            for (int i = 0, n = Count(10); i < n; i++)
            {
                float side = i % 2 == 0 ? -1f : 1f;   // out of the window and into the loft
                Vector3 at = W(Random.Range(B.LouvreX0 + .2f, B.LouvreX1 - .2f), B.BeamY + Random.Range(.2f, h - .2f), B.LouvreZ1 + side * .15f);
                Puff(at, D(Random.Range(-.3f, .3f), Random.Range(-.05f, .15f), side * Random.Range(.6f, 1.2f)), Random.Range(.35f, .55f), Random.Range(1.2f, 1.8f), Faint(TowerDust, .7f));
            }
        }

        // ------------------------------------------------------------------ ④ a noon hammer, ⑤ the minute hand

        void ChimeRings(int row, int side)
        {
            float x = T.LeverX[side], z1 = T.RowStart(row) + T.LeverL;
            Ring(W(x, B.TopY - 2.1f, z1 - .4f), 5f, .6f, .16f);
            for (int i = 0, n = Count(5); i < n; i++)
            {
                Vector3 at = W(x + Random.Range(-.9f, .9f), B.TopY - .75f, z1 + Random.Range(.2f, T.RowBeam - .2f));
                Puff(at, D(Random.Range(-.2f, .2f), -Random.Range(.3f, .7f), 0f), Random.Range(.3f, .5f), Random.Range(1.4f, 2f), Faint(TowerDust, .7f));
                Speck(at, D(Random.Range(-.3f, .3f), 0f, Random.Range(-.3f, .3f)), .025f, 1.5f, Grit);
            }
        }

        void HandSweeps(int k)
        {
            Vector2 n = T.Numeral(k);
            float z = (B.DialZ0 + B.LedgeZ1) * .5f;
            for (int i = 0, c = Count(5); i < c; i++)
                Puff(W(n.x + Random.Range(-.8f, .8f), n.y + .1f, z + Random.Range(0f, .9f)),
                     D(Random.Range(-.3f, .3f), Random.Range(0f, .2f), Random.Range(.9f, 1.6f)), Random.Range(.35f, .55f), Random.Range(1.4f, 2f), Faint(TowerDust, .7f));
            for (int i = 0, c = Count(9); i < c; i++)
                Speck(W(n.x + Random.Range(-.8f, .8f), n.y + .05f, B.LedgeZ1 - .1f),
                      D(Random.Range(-.4f, .4f), Random.Range(.2f, .9f), Random.Range(1.2f, 2.4f)), Random.Range(.02f, .04f), 2f, Grit);
        }

        // ------------------------------------------------------------------ steady: the ropes, the oiler, the petals

        void Steady(double now, float dt, Vector3 eye)
        {
            // ② rope fibre where a winding drum takes its rope in
            for (int d = 0; d < T.Drums; d++)
                if (T.DrumWinding(d, now) && Random.value < 1.2f * dt * Amount)
                    Puff(W(T.DrumX - T.RopeR, T.DrumY + Random.Range(-.3f, .3f), T.RopeZ(d)), D(-.15f, -.1f, Random.Range(-.1f, .1f)), .25f, 1.4f, Faint(TowerDust, .55f));

            // ②→③ the oiler's can drips as he goes (not while he waits at the ladder's head)
            if (oilCan != null && T.Oiler(now, out _) < 4)
            {
                dripIn -= dt;
                if (dripIn <= 0f)
                {
                    dripIn = Random.Range(.6f, 1.1f) / Mathf.Max(.2f, Amount);
                    Drip(oilCan.position + oilCan.up * -.2f + Random.insideUnitSphere * .05f);
                }
            }

            // festival petals over the clock yard and the bridge
            PetalsOver(eye, dt, new Vector3(0f, 0f, 8f), new Vector3(13f, 0f, 8.5f), 7.5f);
            PetalsOver(eye, dt, new Vector3(0f, B.BridgeY, 66f), new Vector3(4.5f, 0f, 7f), B.BridgeY + 5.5f);
        }

        void Drip(Vector3 from)
        {
            float g = -Physics.gravity.y;
            if (g < 1f) g = 9.81f;
            float fall = 2f;
            Vector3 hitAt = Vector3.zero;
            bool hit = Physics.Raycast(from, Vector3.down, out var rh, 30f, ~0, QueryTriggerInteraction.Ignore);
            if (hit)
            {
                fall = Mathf.Sqrt(2f * Mathf.Max(.05f, rh.distance) / g);
                hitAt = rh.point + rh.normal * .02f;
            }
            var e = new ParticleSystem.EmitParams
            {
                position = from,
                velocity = Vector3.zero,
                startSize = Random.Range(.035f, .05f),
                startLifetime = fall,
                startColor = Oil,
            };
            oil.Emit(e, 1);
            if (hit)
            {
                Later(fall, () =>
                {
                    for (int i = 0; i < 4; i++)
                    {
                        Vector2 r = Random.insideUnitCircle.normalized;
                        Speck(hitAt, new Vector3(r.x * Random.Range(.3f, .7f), Random.Range(.4f, .9f), r.y * Random.Range(.3f, .7f)), .02f, .35f, Oil);
                    }
                });
                Later(fall, () => OilDripped?.Invoke(hitAt));
            }
        }

        // Petals over a stretch (centre, half size in x / z, at height `y` - the section's frame), on the wind.
        void PetalsOver(Vector3 eye, float dt, Vector3 centre, Vector3 half, float y)
        {
            if (Vector3.Distance(eye, frame.TransformPoint(centre)) > PetalDistance) return;
            if (Random.value >= 3.5f * dt * Amount) return;
            Vector3 at = W(centre.x + Random.Range(-half.x, half.x), y + Random.Range(-.8f, .8f), centre.z + Random.Range(-half.z, half.z));
            var c = Petals[Random.Range(0, Petals.Length)];
            var e = new ParticleSystem.EmitParams
            {
                position = at,
                velocity = D(Random.Range(.3f, .8f), -Random.Range(.25f, .45f), Random.Range(-.2f, .35f)),
                startSize = Random.Range(.07f, .11f),
                startLifetime = Random.Range(6f, 9f),
                rotation = Random.Range(0f, 360f),
                startColor = new Color(c.r, c.g, c.b, .95f),
            };
            petals.Emit(e, 1);
        }

        // ------------------------------------------------------------------ emitting

        int Count(int n)
        {
            float k = Mathf.Max(0, n) * Mathf.Max(0f, Amount);
            int i = (int)k;
            return i + (Random.value < k - i ? 1 : 0);
        }

        Vector3 W(float x, float y, float z) => frame.TransformPoint(new Vector3(x, y, z));
        static Color Faint(Color c, float k) => new Color(c.r, c.g, c.b, c.a * k);
        Vector3 D(float x, float y, float z) => frame.TransformDirection(new Vector3(x, y, z));

        void Puff(Vector3 at, Vector3 velocity, float size, float life, Color tint)
        {
            float v = Random.Range(.92f, 1.05f);
            var e = new ParticleSystem.EmitParams
            {
                position = at,
                velocity = velocity,
                startSize = size,
                startLifetime = life,
                rotation = Random.Range(0f, 360f),
                startColor = new Color(tint.r * v, tint.g * v, tint.b * v, tint.a * Random.Range(.75f, 1.1f)),
            };
            dust.Emit(e, 1);
        }

        void Speck(Vector3 at, Vector3 velocity, float size, float life, Color tint)
        {
            var e = new ParticleSystem.EmitParams
            {
                position = at,
                velocity = velocity,
                startSize = size,
                startLifetime = life * Random.Range(.8f, 1.2f),
                startColor = tint,
            };
            grains.Emit(e, 1);
        }

        void Ring(Vector3 at, float size, float life, float alpha)
        {
            var e = new ParticleSystem.EmitParams
            {
                position = at,
                startSize = size,
                startLifetime = life,
                rotation = Random.Range(0f, 360f),
                startColor = new Color(Sound.r, Sound.g, Sound.b, alpha),
            };
            rings.Emit(e, 1);
        }

        // ------------------------------------------------------------------ the systems

        ParticleSystem System(string name, int max, Material source, Texture2D texture, float gravity, out ParticleSystemRenderer r)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startSpeed = 0f;
            main.maxParticles = max;
            main.gravityModifier = gravity;
            main.ringBufferMode = ParticleSystemRingBufferMode.PauseUntilReplaced;
            var emission = ps.emission;
            emission.rateOverTime = 0f;
            var shape = ps.shape;
            shape.enabled = false;
            r = go.GetComponent<ParticleSystemRenderer>();
            var m = new Material(source) { name = name + " material", mainTexture = texture };
            if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", texture);
            r.sharedMaterial = m;
            r.renderMode = ParticleSystemRenderMode.Billboard;
            r.sortMode = ParticleSystemSortMode.Distance;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            ps.Play();
            return ps;
        }

        static void Fade(ParticleSystem ps, float inAt, float holdTo, float holdAlpha)
        {
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, inAt), new GradientAlphaKey(holdAlpha, holdTo), new GradientAlphaKey(0f, 1f) });
            col.color = g;
        }

        // Lit dust: ragged billows that grow, slow in the air, wander a little and thin out (the stables' 12-18 dust).
        ParticleSystem Dust(Material source)
        {
            var ps = System("CT dust (fx)", 600, source, Tex.DustAtlas(), -.01f, out var r);
            var sheet = ps.textureSheetAnimation;
            sheet.enabled = true;
            sheet.mode = ParticleSystemAnimationMode.Grid;
            sheet.numTilesX = 4;
            sheet.numTilesY = 2;
            sheet.animation = ParticleSystemAnimationType.WholeSheet;
            sheet.frameOverTime = new ParticleSystem.MinMaxCurve(0f, .999f);
            sheet.cycleCount = 1;
            var grow = ps.sizeOverLifetime;
            grow.enabled = true;
            grow.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, .55f, 3f, 3f), new Keyframe(.35f, 1.4f, 1.2f, 1.2f), new Keyframe(1f, 2.3f, .7f, .7f)));
            Fade(ps, .1f, .5f, .6f);
            var turn = ps.rotationOverLifetime;
            turn.enabled = true;
            turn.z = new ParticleSystem.MinMaxCurve(-.3f, .3f);
            var slow = ps.limitVelocityOverLifetime;
            slow.enabled = true;
            slow.limit = 5f;
            slow.drag = 2.4f;
            slow.multiplyDragByParticleSize = false;
            slow.multiplyDragByParticleVelocity = false;
            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = .15f;
            noise.frequency = .6f;
            noise.scrollSpeed = .2f;
            noise.octaveCount = 1;
            noise.quality = ParticleSystemNoiseQuality.Low;
            r.maxParticleSize = 1.5f;
            r.normalDirection = .25f;
            return ps;
        }

        // Sand grains and grit: small specks thrown and falling back.
        ParticleSystem Grains(Material source)
        {
            var ps = System("CT grains (fx)", 500, source, Tex.Dot(), 1f, out _);
            var slow = ps.limitVelocityOverLifetime;
            slow.enabled = true;
            slow.drag = .7f;
            slow.multiplyDragByParticleSize = false;
            slow.multiplyDragByParticleVelocity = false;
            Fade(ps, .02f, .8f, 1f);
            return ps;
        }

        // Oil drops: stretched along their fall.
        ParticleSystem OilDrops(Material source)
        {
            var ps = System("CT oil drops (fx)", 60, source, Tex.Dot(), 1f, out var r);
            r.renderMode = ParticleSystemRenderMode.Stretch;
            r.velocityScale = .03f;
            r.lengthScale = 1.6f;
            return ps;
        }

        // Sound rings: a thin pale ring spreading fast, then slower, and gone.
        ParticleSystem Rings(Material source)
        {
            var ps = System("CT sound rings (fx)", 16, source, Tex.Ring(), 0f, out var r);
            var grow = ps.sizeOverLifetime;
            grow.enabled = true;
            grow.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, .12f, 3.5f, 3.5f), new Keyframe(1f, 1f, .2f, .2f)));
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(.7f, .4f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            r.maxParticleSize = 4f;
            r.sortMode = ParticleSystemSortMode.OldestInFront;
            return ps;
        }

        // Festival petals: lit, fluttering down on the wind.
        ParticleSystem PetalSystem(Material source)
        {
            var ps = System("CT festival petals (fx)", 160, source, Tex.Petal(), .03f, out var r);
            Fade(ps, .06f, .85f, 1f);
            var turn = ps.rotationOverLifetime;
            turn.enabled = true;
            turn.z = new ParticleSystem.MinMaxCurve(-3.5f, 3.5f);
            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = .55f;
            noise.frequency = .45f;
            noise.scrollSpeed = .3f;
            noise.octaveCount = 1;
            noise.quality = ParticleSystemNoiseQuality.Low;
            var flutter = ps.sizeOverLifetime;   // a petal turning edge-on and back
            flutter.enabled = true;
            flutter.separateAxes = true;
            flutter.x = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(.15f, .35f), new Keyframe(.3f, 1f),
                                                                               new Keyframe(.5f, .4f), new Keyframe(.7f, 1f), new Keyframe(.85f, .3f), new Keyframe(1f, 1f)));
            flutter.y = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Constant(0f, 1f, 1f));
            flutter.z = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Constant(0f, 1f, 1f));
            r.normalDirection = .4f;
            return ps;
        }

        // ------------------------------------------------------------------ textures drawn once

        static class Tex
        {
            static Texture2D dot, ring, petal, dust;

            // A soft round point.
            public static Texture2D Dot()
            {
                if (dot != null) return dot;
                const int N = 32;
                dot = new Texture2D(N, N, TextureFormat.RGBA32, false) { name = "CT dot", wrapMode = TextureWrapMode.Clamp };
                var px = new Color32[N * N];
                for (int y = 0; y < N; y++)
                    for (int x = 0; x < N; x++)
                    {
                        float dx = (x + .5f) / N * 2f - 1f, dy = (y + .5f) / N * 2f - 1f;
                        float a = Mathf.Clamp01(1.25f * (1f - Mathf.Sqrt(dx * dx + dy * dy)));
                        px[y * N + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(a * a * 1.4f) * 255f));
                    }
                dot.SetPixels32(px);
                dot.Apply(false, true);
                return dot;
            }

            // A thin soft ring (the sound's front) with a faint, wavering fill behind it.
            public static Texture2D Ring()
            {
                if (ring != null) return ring;
                const int N = 128;
                ring = new Texture2D(N, N, TextureFormat.RGBA32, true) { name = "CT sound ring", wrapMode = TextureWrapMode.Clamp };
                var px = new Color32[N * N];
                for (int y = 0; y < N; y++)
                    for (int x = 0; x < N; x++)
                    {
                        float u = (x + .5f) / N * 2f - 1f, v = (y + .5f) / N * 2f - 1f;
                        float r = Mathf.Sqrt(u * u + v * v), a = Mathf.Atan2(v, u);
                        float front = .86f + .012f * Mathf.Sin(a * 7f) + .008f * Mathf.Sin(a * 13f + 1.3f);
                        float edge = Mathf.Exp(-Mathf.Pow((r - front) / .045f, 2f));
                        float fill = r < front ? .1f * Mathf.Pow(r / front, 3f) : 0f;
                        float alpha = Mathf.Clamp01(edge * .9f + fill);
                        px[y * N + x] = new Color32(255, 255, 255, (byte)(alpha * 255f));
                    }
                ring.SetPixels32(px);
                ring.Apply(true, true);
                return ring;
            }

            // A petal: a soft-edged oval, pinched at its foot, a crease down its middle.
            public static Texture2D Petal()
            {
                if (petal != null) return petal;
                const int N = 32;
                petal = new Texture2D(N, N, TextureFormat.RGBA32, true) { name = "CT petal", wrapMode = TextureWrapMode.Clamp };
                var px = new Color32[N * N];
                for (int y = 0; y < N; y++)
                    for (int x = 0; x < N; x++)
                    {
                        float u = (x + .5f) / N * 2f - 1f, v = (y + .5f) / N * 2f - 1f;
                        float w = .55f * Mathf.Clamp01(.35f + .65f * (v + 1f) * .5f + .25f);   // narrower at the foot (v -1)
                        float d = Mathf.Sqrt(u * u / (w * w) + v * v / .9f);
                        float a = Mathf.Clamp01((1f - d) / .18f);
                        float shade = .82f + .18f * Mathf.Clamp01(Mathf.Abs(u) / w * 1.4f) - .08f * (1f - (v + 1f) * .5f);
                        byte c = (byte)(Mathf.Clamp01(shade) * 255f);
                        px[y * N + x] = new Color32(c, c, c, (byte)(a * 255f));
                    }
                petal.SetPixels32(px);
                petal.Apply(true, true);
                return petal;
            }

            // Eight billows of dust (4 x 2, 96 px): a warped fractal noise under a soft gaussian fall-off it breaks up, so
            // no billow has a solid middle or a round rim (the stables' 12-18 dust), a little lighter on top.
            public static Texture2D DustAtlas()
            {
                if (dust != null) return dust;
                const int Tile = 96, W = 4 * Tile, H = 2 * Tile;
                dust = new Texture2D(W, H, TextureFormat.RGBA32, true) { name = "CT dust atlas", wrapMode = TextureWrapMode.Clamp };
                var px = new Color32[W * H];
                for (int f = 0; f < 8; f++)
                {
                    int ox = (f % 4) * Tile, oy = (f / 4) * Tile;
                    float sx = 4.3f + f * 11.9f, sy = 2.7f + f * 6.1f;
                    for (int y = 0; y < Tile; y++)
                        for (int x = 0; x < Tile; x++)
                        {
                            float u = (x + .5f) / Tile * 2f - 1f, v = (y + .5f) / Tile * 2f - 1f;
                            float wx = Fbm(sx + u * 1.5f, sy + v * 1.5f, 3) - .5f, wy = Fbm(sx + 5.2f + u * 1.5f, sy + 1.3f + v * 1.5f, 3) - .5f;
                            float n = Fbm(sx + 9.4f + u * 2.2f + wx, sy + 3.7f + v * 2.2f + wy, 4);
                            float r2 = u * u + v * v + .5f * (n - .5f);
                            float edge = Mathf.Clamp01((Mathf.Exp(-r2 * 3.2f) - .04f) / .96f);
                            float k = Mathf.Clamp01((n + .15f * edge - .38f) / .36f);
                            float a = edge * k * k * (3f - 2f * k);
                            float light = Mathf.Clamp01(.8f + .2f * v + .25f * (n - .5f) - .18f * a);
                            byte g = (byte)(light * 255f);
                            px[(oy + y) * W + ox + x] = new Color32(g, g, g, (byte)(Mathf.Clamp01(a) * 255f));
                        }
                }
                dust.SetPixels32(px);
                dust.Apply(true, true);
                return dust;
            }

            static float Fbm(float x, float y, int octaves)
            {
                float s = 0f, amp = .5f, sum = 0f, fr = 1f;
                for (int o = 0; o < octaves; o++) { s += amp * Mathf.PerlinNoise(x * fr, y * fr); sum += amp; amp *= .5f; fr *= 2.03f; }
                return s / sum;
            }
        }
    }
}
