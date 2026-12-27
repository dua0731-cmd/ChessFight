using ChessFight.Game;
using UnityEngine;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// What comes down from the sky, and the wind (R1159 ③; user 12-25: "진짜 눈 속에서 장난치는 것처럼"): a light fall of flakes round
    /// the camera, over the whole yard; now and then a breath of wind that drives them aside and sends powder running low over the
    /// drifts; and whoever stands still for long is snowed on. A cap of it grows on the head, higher and higher, until its owner
    /// runs, leaps, is hit or goes down: then it comes off. Every screen does all of it by itself; nothing is sent.
    /// </summary>
    public sealed partial class YardSnow
    {
        const float FlakesPerSecond = 46f;
        /// <summary>From one breath of wind to the next at least, and at most so much longer; how long one blows (s); how fast (m/s);
        /// and how much powder it lifts a second.</summary>
        const float GustEvery = 12f, GustVaries = 14f, GustLasts = 3.8f, LiftsPerSecond = 26f, WindLoud = 0.2f;
        static readonly Vector3 WindWay = new Vector3(2.7f, 0f, 0.7f);
        /// <summary>The cap: after standing still for so long (s) it lies so wide and so high (m); how slowly it comes (s), how fast its
        /// owner may walk under it (m/s), and how far from the camera there is one (m).</summary>
        static readonly float[] CapAfter = { 9f, 19f, 32f }, CapWide = { 0.12f, 0.155f, 0.19f }, CapHigh = { 0.026f, 0.05f, 0.08f };
        const float CapComes = 3f, CapStays = 2.1f, CapWithin = 26f;

        AudioSource windVoice;
        AudioClip windClip;
        float gustAt, liftDebt;
        bool blowing;

        /// <summary>For the check and the film: how high the cap on this pawn's head is (0: none .. 3), as if it had stood there so
        /// much longer, and the wind comes now.</summary>
        public int CapOn(RagdollPawn pawn) => pawn != null && byPawn.TryGetValue(pawn, out var t) && Capped(t) ? t.capped : 0;
        public void SnowOnFor(RagdollPawn pawn, float seconds) { if (pawn != null && byPawn.TryGetValue(pawn, out var t)) t.idle += seconds; }
        public void BlowNow() { gustAt = Time.time; blowing = false; }

        void BuildWeather()
        {
            gustAt = Time.time + Random.Range(5f, 9f);
            windVoice = YardEffects.Voice(transform, "Wind over the snow", 12f, 60f);
            if (windVoice == null && HeardForFilm == null) return;
            const int rate = 22050;
            windClip = Own(YardEffects.Clip("Wind over the snow", YardSnowSounds.Gust(rate, GustLasts + 0.8f, new System.Random(1226)), rate));
        }

        // ------------------------------------------------------------------ the sky

        // A light fall of flakes round the camera, over the whole yard, and the wind in it.
        void Snowfall(float now, float dt)
        {
            var camera = Camera.main;
            if (flakes == null || camera == null) return;
            float wind = Wind(now, camera.transform.position);
            Vector3 middle = camera.transform.position + camera.transform.forward * 5f, drives = WindWay * wind;
            flakeDebt = Mathf.Min(flakeDebt + dt * FlakesPerSecond * (1f + wind), 20f);
            while (flakeDebt >= 1f)
            {
                flakeDebt -= 1f;
                flakes.Emit(new ParticleSystem.EmitParams
                {
                    position = middle - drives * 1.5f + new Vector3(Random.Range(-13f, 13f), Random.Range(1.5f, 8f), Random.Range(-13f, 13f)),
                    velocity = drives * Random.Range(0.7f, 1.15f) + new Vector3(Random.Range(-0.1f, 0.7f), Random.Range(-1.5f, -0.85f), Random.Range(-0.3f, 0.4f)),
                    startSize = Random.Range(0.03f, 0.075f), startLifetime = Random.Range(5f, 7.5f), startColor = Color.white,
                }, 1);
            }
            // Powder off the drifts, low over them.
            Vector3 ahead = Flat(camera.transform.forward), eyes = Flat(camera.transform.position);
            ahead = ahead.sqrMagnitude > 0.01f ? ahead.normalized : Vector3.forward;
            Vector3 across = Vector3.Cross(Vector3.up, ahead);
            liftDebt = Mathf.Min(liftDebt + dt * LiftsPerSecond * wind, 6f);
            while (liftDebt >= 1f)
            {
                liftDebt -= 1f;
                Vector3 at = eyes + ahead * Random.Range(1.5f, 15f) + across * Random.Range(-8f, 8f);
                float snow = SnowTop(at);
                if (snow <= Thin) continue;
                at.y = snow + Random.Range(0.03f, 0.1f);
                flakes.Emit(new ParticleSystem.EmitParams
                {
                    position = at, velocity = drives * Random.Range(0.75f, 1.35f) + Vector3.up * Random.Range(0.02f, 0.2f), startSize = Random.Range(0.3f, 0.65f),
                    startLifetime = Random.Range(0.6f, 1.3f), startColor = new Color(1f, 1f, 1f, 0.2f), rotation = Random.Range(0f, 360f),
                }, 1);
            }
        }

        // How hard it blows now (0..1): nearly always not at all.
        float Wind(float now, Vector3 heard)
        {
            float since = now - gustAt;
            if (since < 0f) return 0f;
            if (since > GustLasts)
            {
                gustAt = now + Random.Range(GustEvery, GustEvery + GustVaries);
                blowing = false;
                return 0f;
            }
            if (!blowing)
            {
                blowing = true;
                if (windClip != null) HeardForFilm?.Invoke(windClip.name, heard, WindLoud, 1f, new Vector2(12f, 60f));
                if (windVoice != null && windClip != null)
                {
                    windVoice.transform.position = heard;
                    windVoice.pitch = Random.Range(0.9f, 1.1f);
                    windVoice.PlayOneShot(windClip, WindLoud * GameSettings.Effects);
                }
            }
            float swell = Mathf.Sin(Mathf.PI * since / GustLasts);
            return swell * swell;
        }

        // ------------------------------------------------------------------ snowed on

        bool Capped(Thrower t) => t.cap != null && t.cap.born >= 0f && t.cap.born == t.capBorn && t.pawn != null && t.cap.on == t.pawn.skin;

        static Vector3 Crown(RagdollPawn pawn) => Of(pawn, BodyId.Head, 0.37f * RagdollPawn.PieceHeightOverPawn(pawn.Piece));

        // Whoever stands still long enough gets a cap; walking it keeps it.
        void Settle(Thrower t, float now, float dt, float fast)
        {
            var pawn = t.pawn;
            var skin = pawn.skin;
            if (skin == null) return;
            if (skin.sharedMesh != t.capWorn)
            {
                // Another model: a clean one (its marks go by themselves, DrawMarks).
                t.capWorn = skin.sharedMesh;
                t.idle = 0f;
                t.capped = 0;
                t.cap = null;
            }
            if (t.play.Buried || pawn.Diving || pawn.State == PawnState.Ragdoll || t.quick > CapStays || Mathf.Abs(t.pace.y) > 1.6f) { ShakeOff(t, now); return; }
            if (fast > 0.3f) return;
            t.idle += dt;
            if (t.capped >= CapAfter.Length || t.idle < CapAfter[t.capped] || !skin.enabled || Away(t.stood) > CapWithin) return;
            var splash = Splashed(skin, Crown(pawn), Vector3.down, CapWide[t.capped] * Random.Range(0.92f, 1.08f), CapHigh[t.capped] * Random.Range(0.9f, 1.1f));
            if (splash == null) return;
            splash.cap = t;
            waiting.Enqueue(splash);
            t.capped++;
        }

        // The cap is cut out and lies there from now on, over the lower one it grew from.
        void PutCap(Thrower t, Mark mark, float now)
        {
            if (Capped(t)) t.cap.stays = now - t.cap.born + CapComes;
            t.cap = mark;
            t.capBorn = mark.born;
            mark.comes = CapComes;
            mark.stays = float.MaxValue * 0.5f;
        }

        // Down it comes.
        void ShakeOff(Thrower t, float now)
        {
            int high = t.capped;
            t.idle = 0f;
            t.capped = 0;
            if (high == 0) return;
            bool there = Capped(t);
            var cap = t.cap;
            t.cap = null;
            if (!there) return;
            cap.stays = now - cap.born - Melts * 0.55f;   // most of it is gone at once, the rest melts
            if (Away(t.stood) > PuffsWithin) return;
            Vector3 top = Crown(t.pawn), going = Flat(t.pace);
            Crumbs(top, going * 0.35f + Vector3.up * 0.7f, 3 + 4 * high, 1f, 0.35f + 0.15f * high);
            Powder(top, going * 0.2f + Vector3.up * 0.4f, 2 + 2 * high, 0.6f, 0.16f + 0.05f * high);
            if (high > 1) Lumps(top, 0.07f * high, going * 0.3f, high - 1);
            Sound(pat, top, 0.12f + 0.09f * high, 1.2f);
        }
    }
}
