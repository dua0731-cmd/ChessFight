using UnityEngine;
using R = ChessFight.Network.RoyalVaultRules;
using N = ChessFight.PawnRush.RoyalVaultBuilder.Names;

namespace ChessFight.PawnRush
{
    // FX doc D3, the six guards (the user: "경비병은 레이저 쏘기 등등 하나하나 세부적으로"). VaultGuards draws the gameplay cues
    // (the laser line, the muzzle flash cube, the shot box, the "!" and the lamp) and is host-stepped; everything here reads
    // what every PC already has - the received state (Phase, Since), the cues' own renderers - and only adds on top:
    //   spotting   the "!" pops (0 -> 1.3 -> 1 over 0.18 s) with a white flash; an alert chirp
    //   tracking   the laser drawn as a hot red core (its width the guard's own) inside a soft halo, a glowing dot where it
    //              ends on the target; a rising lock-on whine, the beam's hum while it is on
    //   locked     the core blinks brighter, a red glow on the guard; three fast beeps
    //   fire       (the flash cue lighting up) a white-hot muzzle flare, a light flash, sparks forward, a puff of smoke; the
    //              shot itself warm gold-white (not red: a shot is not a laser) with a short trail; the shot's crack.
    //              12-02 (the user: "경비병이 투사체를 쏠 때 약간의 반동과 그에따른 잔 연기"): the hung head-and-gun model
    //              kicks back (RecoilBack) and its muzzle up (RecoilPitch) in RecoilIn, settling over RecoilOut, and thin
    //              wisps keep curling up from the muzzle for WispTime after the shot - the picture only: the aim
    //              transform (VaultGuards turns it, the Rules aim the shot) is never moved.
    //   wall hit   (the shot gone) sparks and an ember where it ended; a sizzle
    //   reload     a little steam from the muzzle and the mechanism's click-clack
    // A pawn hit is the hits' (VaultGuards.Struck -> CourseHitSound, every PC).
    public sealed partial class RoyalVaultShow
    {
        VaultGuards guardsSystem;
        LineRenderer[] lasers, halos;
        Transform[] dots, alerts;
        Vector3[] alertScale;
        float[] alertAt;
        Renderer[] flashCues, shotCues;
        TrailRenderer[] shotTrails;
        Vector3[] shotLast;
        bool[] flashWas, shotWas, reloadDone, laserWas;
        R.GuardPhase[] lastPhase;
        double[] lastSince;
        Light[] lockLights;
        Loop[] hums;
        ParticleSystem flare;
        Material coreMat, haloMat, dotMat;
        Transform[] gunModels;
        Vector3[] gunPos;
        Quaternion[] gunRot;
        float[] firedAt, wispClock;
        const float RecoilBack = .09f, RecoilPitch = 6f, RecoilIn = .035f, RecoilOut = .32f, WispTime = 1.5f, WispRate = 9f;

        int SetupGuards()
        {
            guardsSystem = GetComponentInChildren<VaultGuards>(true);
            if (guardsSystem == null) return 0;
            guardsSystem.Struck += OnStruck;
            int n = R.GuardCount;
            lasers = new LineRenderer[n]; halos = new LineRenderer[n]; dots = new Transform[n]; alerts = new Transform[n];
            alertScale = new Vector3[n]; alertAt = new float[n]; flashCues = new Renderer[n]; shotCues = new Renderer[n];
            shotTrails = new TrailRenderer[n]; shotLast = new Vector3[n]; flashWas = new bool[n]; shotWas = new bool[n];
            reloadDone = new bool[n]; laserWas = new bool[n]; lastPhase = new R.GuardPhase[n]; lastSince = new double[n];
            lockLights = new Light[n]; hums = new Loop[n];
            gunModels = new Transform[n]; gunPos = new Vector3[n]; gunRot = new Quaternion[n];
            firedAt = new float[n]; wispClock = new float[n];
            var beam = BeamTexture();
            made.Add(beam);
            coreMat = Additive(beam, new Color(1f, .165f, .118f) * 6f);
            haloMat = Additive(beam, new Color(1f, .165f, .118f) * 1.4f);
            dotMat = Additive(dotTex, new Color(1f, .2f, .14f) * 8f);
            var tracerMat = Additive(dotTex, new Color(1f, .816f, .541f) * 6f);
            flare = MakeSystem(transform, "Muzzle flare", Additive(dotTex, new Color(14f, 10f, 7f)), 40, 0f, false);
            int found = 0;
            for (int g = 0; g < n; g++)
            {
                var laser = Find(N.GuardLaser(g));
                if (laser != null && laser.TryGetComponent<LineRenderer>(out var line))
                {
                    lasers[g] = line;
                    if (coreMat != null) line.sharedMaterial = coreMat;
                    var hg = new GameObject("Guard laser halo " + (g + 1));
                    hg.transform.SetParent(transform, false);
                    var halo = hg.AddComponent<LineRenderer>();
                    halo.useWorldSpace = true;
                    halo.positionCount = 2;
                    halo.sharedMaterial = haloMat;
                    halo.numCapVertices = 2;
                    halo.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    halo.receiveShadows = false;
                    halo.enabled = false;
                    halos[g] = halo;
                    var dot = GameObject.CreatePrimitive(PrimitiveType.Quad);
                    dot.name = "Guard laser dot " + (g + 1);
                    Destroy(dot.GetComponent<Collider>());
                    dot.transform.SetParent(transform, false);
                    dot.transform.localScale = Vector3.one * .12f;
                    var dr = dot.GetComponent<MeshRenderer>();
                    dr.sharedMaterial = dotMat;
                    dr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    dr.receiveShadows = false;
                    dr.enabled = false;
                    dots[g] = dot.transform;
                    found++;
                }
                var alert = Find(N.GuardAlert(g));
                if (alert != null) { alerts[g] = alert; alertScale[g] = alert.localScale; alertAt[g] = -1f; }
                var flash = Find(N.GuardFlash(g));
                if (flash != null) flashCues[g] = flash.GetComponent<Renderer>();
                var shot = Find(N.GuardShot(g));
                if (shot != null)
                {
                    shotCues[g] = shot.GetComponent<Renderer>();
                    if (shotCues[g] != null && tracerMat != null) shotCues[g].sharedMaterial = tracerMat;
                    shotTrails[g] = Trail(shot, .12f, .09f, new Color(1f, .82f, .55f, .6f));
                }
                var lg = new GameObject("Guard lock glow " + (g + 1));
                lg.transform.SetParent(transform, false);
                var l = lg.AddComponent<Light>();
                l.type = LightType.Point;
                l.shadows = LightShadows.None;
                l.color = new Color(1f, .165f, .118f);
                l.range = 2.5f;
                l.intensity = 0f;
                l.bounceIntensity = 0f;
                l.enabled = false;
                lockLights[g] = l;
                var aim = guardsSystem.Aim(g);
                firedAt[g] = -1f;
                if (aim != null)
                {
                    // the dressing's head-and-gun model hung under the aim ("rv_guard_aim_* (model)"): what kicks back
                    foreach (Transform child in aim)
                        if (child.name.EndsWith(" (model)")) { gunModels[g] = child; gunPos[g] = child.localPosition; gunRot[g] = child.localRotation; break; }
                    hums[g] = AddLoop(aim, Vector3.zero, "RvLaserHum", 2f, 16f, g, false);
                    lastPhase[g] = guardsSystem.State(g).Phase;
                    lastSince[g] = guardsSystem.State(g).Since;
                }
            }
            return found;
        }

        // The guards' moments, from their state (every PC has it) and their cues' renderers.
        void GuardsUpdate(double now, bool live)
        {
            if (guardsSystem == null) return;
            for (int g = 0; g < R.GuardCount; g++)
            {
                var aim = guardsSystem.Aim(g);
                if (aim == null) continue;
                var s = guardsSystem.State(g);
                var muzzle = aim.position + aim.forward * .9f;
                if (live && s.Phase != lastPhase[g])
                {
                    if (s.Phase == R.GuardPhase.Track && lastPhase[g] == R.GuardPhase.Watch)
                    {
                        Play("RvGuardAlert", aim.position + Vector3.up * .8f, 3f, 28f);
                        Play("RvGuardTrack", muzzle, 3f, 24f);
                        if (alerts[g] != null) { alertAt[g] = Time.time; Glint(alerts[g].position, .9f, .12f, GlintWhite); }
                    }
                    if (s.Phase == R.GuardPhase.Lock) Play("RvGuardLock", muzzle, 3f, 26f);
                    if (s.Phase == R.GuardPhase.Reload) reloadDone[g] = false;
                }
                // (another shot; the same one is only dated better by a later word)
                if (s.Phase == R.GuardPhase.Reload && System.Math.Abs(s.Since - lastSince[g]) >= R.GuardReloadSeconds) reloadDone[g] = false;
                if (live && s.Phase == R.GuardPhase.Reload && !reloadDone[g] && now - s.Since >= .35)
                {
                    reloadDone[g] = true;
                    Play("RvGuardReload", muzzle, 2f, 16f);
                    for (int i = 0; i < 4; i++)
                        Emit(steam, muzzle, aim.forward * .4f + Vector3.up * Random.Range(.3f, .6f), Random.Range(.12f, .2f), Random.Range(.6f, .9f), Color.white);
                }
                lastPhase[g] = s.Phase;
                lastSince[g] = s.Since;

                // fire: the flash cue lighting up is the one moment every PC sees
                bool flashOn = flashCues[g] != null && flashCues[g].enabled;
                if (flashOn && !flashWas[g])
                {
                    Play("RvGuardShot", muzzle, 4f, 34f);
                    Emit(flare, muzzle, Vector3.zero, .35f, .06f, Color.white);
                    Flash(muzzle, new Color(1f, .85f, .6f), 6f, 4f, .08f);
                    Sparks(muzzle, aim.forward, 10, 6f);
                    for (int i = 0; i < 3; i++)
                        Emit(smoke, muzzle + aim.forward * .1f, aim.forward * Random.Range(.3f, .7f) + Vector3.up * .2f, Random.Range(.2f, .35f), 1.2f, Color.white);
                    firedAt[g] = Time.time;
                    wispClock[g] = 0f;
                }
                flashWas[g] = flashOn;

                // the shot: its trail from the muzzle, and where it ended
                bool shotOn = shotCues[g] != null && shotCues[g].enabled;
                if (shotTrails[g] != null)
                {
                    if (shotOn && !shotWas[g]) shotTrails[g].Clear();
                    shotTrails[g].emitting = shotOn;
                }
                if (shotOn) shotLast[g] = shotCues[g].transform.position;
                if (!shotOn && shotWas[g] && live && guardsSystem.ShotEnd(g) < R.GuardShotReach - .05)
                {
                    R.GuardShotLine(g, s, out double sx, out double sy, out double sz, out double dx, out double dy, out double dz);
                    var dir = new Vector3((float)dx, (float)dy, (float)dz).normalized;
                    var at = At(sx, sy, sz) + Dir(dir) * guardsSystem.ShotEnd(g);
                    Play("RvShotWall", at, 3f, 26f);
                    Sparks(at, -aim.forward, 12, 4f, true);
                    Glint(at, .45f, 1f, GlintWarm);
                }
                shotWas[g] = shotOn;

                // lock: a red glow on the guard, blinking with the laser
                var l = lockLights[g];
                if (l != null)
                {
                    bool locked = s.Phase == R.GuardPhase.Lock;
                    l.enabled = locked;
                    if (locked)
                    {
                        l.transform.position = aim.position + Vector3.up * .2f;
                        l.intensity = 1.2f * (R.Blink(now) ? 1f : .45f);
                    }
                }
                bool laserOn = guardsSystem.LaserOn(g);   // not the line's own switch: it blinks while locked
                Ease(hums[g], laserOn, 1f, 10f);
                laserWas[g] = laserOn;
            }
        }

        // After VaultGuards has drawn this frame's laser: the halo copies it, the end dot sits on its far end, the core
        // flickers brighter while locked; the "!" pops.
        void GuardsLate()
        {
            if (guardsSystem == null) return;
            var eye = Camera.main;
            for (int g = 0; g < R.GuardCount; g++)
            {
                var line = lasers[g];
                if (line != null)
                {
                    bool on = line.enabled && line.positionCount >= 2;
                    var halo = halos[g];
                    halo.enabled = on;
                    if (dots[g] != null) dots[g].GetComponent<MeshRenderer>().enabled = on;
                    if (on)
                    {
                        var a = line.GetPosition(0);
                        var b = line.GetPosition(line.positionCount - 1);
                        if (!line.useWorldSpace) { a = line.transform.TransformPoint(a); b = line.transform.TransformPoint(b); }
                        halo.SetPosition(0, a);
                        halo.SetPosition(1, b);
                        bool locked = guardsSystem.State(g).Phase == R.GuardPhase.Lock;
                        float w = line.widthMultiplier * (line.widthCurve != null && line.widthCurve.length > 0 ? line.widthCurve.Evaluate(0f) : 1f);
                        halo.widthMultiplier = Mathf.Max(.06f, w * 2.4f) * (locked ? 1.25f : 1f);
                        if (dots[g] != null)
                        {
                            dots[g].position = b - (b - a).normalized * .03f;
                            if (eye != null) dots[g].rotation = Quaternion.LookRotation(dots[g].position - eye.transform.position);
                            dots[g].localScale = Vector3.one * (locked && R.Blink(ObstacleClockNow()) ? .17f : .12f);
                        }
                    }
                }
                Recoil(g);
                if (alerts[g] != null && alertAt[g] >= 0f)
                {
                    float u = (Time.time - alertAt[g]) / .18f;
                    float k = u >= 1f ? 1f : u < .55f ? Mathf.Lerp(0f, 1.3f, u / .55f) : Mathf.Lerp(1.3f, 1f, (u - .55f) / .45f);
                    alerts[g].localScale = alertScale[g] * k;
                    if (u >= 1f) alertAt[g] = -1f;
                }
            }
        }

        // The kick (fast back and up, then a slower settle with a small overshoot) on the hung model, and the wisps from
        // where its muzzle is now - after VaultGuards has turned the aim this frame.
        void Recoil(int g)
        {
            if (firedAt[g] < 0f) return;
            var aim = guardsSystem.Aim(g);
            float t = Time.time - firedAt[g];
            float k = t < RecoilIn ? t / RecoilIn
                    : t < RecoilIn + RecoilOut ? Settle((t - RecoilIn) / RecoilOut)
                    : 0f;
            var gun = gunModels[g];
            if (gun != null)
            {
                gun.localPosition = gunPos[g] + Vector3.back * RecoilBack * k;
                gun.localRotation = Quaternion.Euler(-RecoilPitch * k, 0f, 0f) * gunRot[g];   // about the aim's own x: muzzle up
            }
            if (aim != null && t < WispTime)
            {
                // thin grey wisps, fewer and fainter as the barrel cools, drifting up and a little back
                var muzzle = aim.position + aim.forward * (.9f - RecoilBack * k);
                float left = 1f - t / WispTime;
                wispClock[g] += Time.deltaTime * WispRate * (.4f + .6f * left);
                while (wispClock[g] >= 1f)
                {
                    wispClock[g] -= 1f;
                    var drift = Vector3.up * Random.Range(.22f, .4f) - aim.forward * Random.Range(0f, .08f)
                                + Random.insideUnitSphere * .05f;
                    Emit(smoke, muzzle + Random.insideUnitSphere * .02f, drift, Random.Range(.07f, .13f) * (.7f + .3f * left),
                         Random.Range(1.1f, 1.7f), new Color(1f, 1f, 1f, .35f + .5f * left));
                }
            }
            if (t >= Mathf.Max(WispTime, RecoilIn + RecoilOut))
            {
                firedAt[g] = -1f;
                if (gun != null) { gun.localPosition = gunPos[g]; gun.localRotation = gunRot[g]; }
            }
        }

        // 1 -> 0 over u in 0..1, past zero by a tenth before resting (the gun settling back on the shoulder)
        static float Settle(float u)
        {
            u = Mathf.Clamp01(u);
            return (1f - u) * (1f - u) * Mathf.Cos(u * Mathf.PI * 1.2f);
        }

        static double ObstacleClockNow() => ChessFight.Gameplay.ObstacleClock.Now;

        // Bright along the middle of the beam's width, soft to its edges (a LineRenderer's v runs across it).
        static Texture2D BeamTexture()
        {
            const int W = 8, H = 32;
            var t = new Texture2D(W, H, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "Vault laser" };
            for (int y = 0; y < H; y++)
            {
                float v = (y + .5f) / H * 2f - 1f;
                float a = Mathf.Pow(Mathf.Clamp01(1f - Mathf.Abs(v)), 1.8f);
                for (int x = 0; x < W; x++) t.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
            t.Apply();
            return t;
        }
    }
}
