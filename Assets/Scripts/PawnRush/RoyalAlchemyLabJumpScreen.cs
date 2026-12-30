using System;
using ChessFight.Game;
using ChessFight.Gameplay;
using UnityEngine;
using UnityEngine.Rendering;
using T = ChessFight.PawnRush.RoyalAlchemyLabTimes;

namespace ChessFight.PawnRush
{
    public sealed partial class RoyalAlchemyLabDressing
    {
        static readonly Action<RoyalAlchemyLabDressing> JumpScreen = d => d.gameObject.AddComponent<AlchemyJumpScreen>().Set(d);
    }

    // What a super jump looks like to whoever it throws (R1122, 2026-12-30, the user: "슈퍼 점프 할 때 각 플레이어 화면에 보이는 드로우콜 넣어줘"): on that
    // player's own screen and nobody else's, one draw over the picture and under the HUD (AlchemyJumpScreen.shader): steam shoots up past
    // the edges with the throw, lines of air go by on the way, a puff comes from below with the landing; the middle stays clear.
    // Only the host throws, and nothing is sent for this: each PC watches its own pawn (MiniGameBase.LocalDriver) with the device's own test
    // - in the circle at the moment it fires - and starts at once; if the pawn has not gone up by ConfirmBy s it was not thrown after all
    // (a client sees its pawn a little late) and the picture goes. A weak circle's (7) looks just the same: it must not tell.
    [DisallowMultipleComponent]
    public sealed class AlchemyJumpScreen : MonoBehaviour
    {
        public const float ConfirmBy = .7f, Rise = 1.1f, LongestFlight = 6f, PuffFor = .6f, SteamFor = .75f;
        static readonly int FlightId = Shader.PropertyToID("_Flight"), AgesId = Shader.PropertyToID("_Ages"), MetalId = Shader.PropertyToID("_Metal");

        AlchemyDevices devices;
        Transform frame;
        MeshRenderer sheet;
        Mesh mesh;
        MaterialPropertyBlock block;
        readonly long[] fires = new long[AlchemyDevices.Circles];
        ICharacterDriver mine;
        Vector3 last, speed;                      // the hips (the world's frame) a frame ago, m/s smoothed
        double lastTime = double.NaN;
        float since = 99f, landed = 99f, startY, lines, much;
        int circle = -1;
        bool flying, sure, falling, inCircle;
        int inWhich = -1;

        // For the checks: how many throws it has shown, whether one is on, and how much of it.
        public int Shown { get; private set; }
        public int Landed { get; private set; }
        public bool Flying => flying;
        public int From => circle;
        public float Lines => lines;
        public bool Drawing => sheet != null && sheet.enabled;

        public void Set(RoyalAlchemyLabDressing d)
        {
            frame = d.Frame;
            var material = d.Named("AL_JumpScreen");
            if (material == null || material.shader == null || !material.shader.isSupported) { enabled = false; return; }
            mesh = SheetMesh(GameSettings.Preset == 0 ? 110 : 220);
            var go = new GameObject("AL jump screen");
            go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            sheet = go.AddComponent<MeshRenderer>();
            sheet.sharedMaterial = material;
            sheet.shadowCastingMode = ShadowCastingMode.Off;
            sheet.receiveShadows = false;
            sheet.lightProbeUsage = LightProbeUsage.Off;
            sheet.reflectionProbeUsage = ReflectionProbeUsage.Off;
            sheet.enabled = false;
            block = new MaterialPropertyBlock();
            Forget();
        }

        void OnEnable() { RenderPipelineManager.beginCameraRendering += OnCamera; Forget(); }
        void OnDisable() { RenderPipelineManager.beginCameraRendering -= OnCamera; if (sheet != null) sheet.enabled = false; }
        void OnDestroy() { if (mesh != null) Destroy(mesh); }

        // Only the player's own view: not a portrait's or a map's camera.
        void OnCamera(ScriptableRenderContext _, Camera camera) { if (sheet != null && sheet.enabled) sheet.forceRenderingOff = camera != Camera.main; }

        void Forget()
        {
            flying = sure = falling = inCircle = false;
            since = landed = 99f; lines = much = 0f; circle = inWhich = -1; lastTime = double.NaN; mine = null; speed = Vector3.zero;
        }

        void LateUpdate()
        {
            if (devices == null) devices = GetComponent<AlchemyDevices>();
            if (sheet == null || devices == null) return;
            Watch(ObstacleClock.Now, Time.deltaTime);
            bool on = much > .01f && !LoadingScreenView.Showing;
            if (sheet.enabled != on) sheet.enabled = on;
            if (!on) return;
            block.SetVector(FlightId, new Vector4(speed.x, speed.y, speed.z, much));
            block.SetVector(AgesId, new Vector4(since, landed, GameSettings.FlashScale, lines));
            block.SetVector(MetalId, AlchemyDevices.Metal(Mathf.Max(circle, 0)));   // (as it is in the circles' own colours: no conversion)
            sheet.SetPropertyBlock(block);
        }

        void Watch(double time, float dt)
        {
            var me = MiniGameBase.LocalDriver;
            var hips = me is Component c && c != null ? me.FollowTarget : null;
            if (hips == null) { if (mine != null) Forget(); much = 0f; return; }
            Vector3 at = hips.position;
            bool cut = me != mine || double.IsNaN(lastTime) || (at - last).sqrMagnitude > 9f || Math.Abs(time - lastTime) > 1.0;    // another pawn, put back on a checkpoint, another clock
            if (cut)
            {
                Forget();
                mine = me; last = at; lastTime = time;
                for (int k = 0; k < fires.Length; k++) fires[k] = FiresOf(k, time);
                return;
            }
            if (dt > 0f) speed = Vector3.Lerp(speed, Vector3.ClampMagnitude((at - last) / dt, 28f), 1f - Mathf.Exp(-dt * 14f));
            last = at; lastTime = time;
            since += dt; landed += dt;
            Vector3 local = frame.InverseTransformPoint(at);
            for (int k = 0; k < fires.Length; k++)
            {
                long now = FiresOf(k, time);
                bool fired = now > fires[k];
                fires[k] = now;
                if (!fired || !(inCircle && inWhich == k || In(k, local))) continue;
                circle = k; since = 0f; landed = 99f; startY = at.y;
                flying = true; sure = falling = false;
                Shown++;
            }
            inWhich = -1;
            for (int k = 0; k < fires.Length && inWhich < 0; k++) if (In(k, local)) inWhich = k;
            inCircle = inWhich >= 0;
            if (flying)
            {
                sure |= at.y - startY > Rise;
                falling |= sure && speed.y < -1.5f;
                if (!sure && since > ConfirmBy) flying = false;
                else if (falling && speed.y > -.9f) { flying = false; landed = 0f; Landed++; }
                else if (since > LongestFlight) flying = false;
            }
            bool taken = flying || landed < PuffFor || sure && since < SteamFor;
            much = Mathf.MoveTowards(much, taken ? 1f : 0f, dt * (taken ? 40f : 6f));
            float fast = Vector3.Dot(speed, speed) > 0f ? Mathf.InverseLerp(3.5f, 11f, speed.magnitude) : 0f;
            lines = Mathf.MoveTowards(lines, flying && sure ? Mathf.Lerp(.25f, 1f, fast) : 0f, dt * 5f);
        }

        long FiresOf(int k, double time)
        {
            var j = devices.Jump(k);
            return j != null ? T.Fires(j.Period, j.Phase, time) : 0L;
        }

        // SteamJump.Fire's own test.
        bool In(int k, Vector3 hips)
        {
            var j = devices.Jump(k);
            if (j == null) return false;
            Vector3 off = hips - j.FloorAt;
            return off.x * off.x + off.z * off.z <= j.Radius * j.Radius && off.y >= -.4f && off.y <= SteamJump.Tall;
        }

        static Mesh SheetMesh(int flecks)
        {
            var chance = new System.Random(30);
            float R() => (float)chance.NextDouble();
            int n = flecks + 1;
            var at = new Vector3[n * 4]; var a = new Vector4[n * 4]; var b = new Vector4[n * 4]; var f = new int[n * 6];
            for (int i = 0; i < n; i++)
            {
                var own = new Vector4(R(), R(), R(), R());
                for (int q = 0; q < 4; q++)
                {
                    a[i * 4 + q] = new Vector4(q % 2 == 0 ? -1f : 1f, q < 2 ? -1f : 1f, i == 0 ? 0f : 1f, 0f);
                    b[i * 4 + q] = own;
                }
                int v = i * 4, t = i * 6;
                f[t] = v; f[t + 1] = v + 2; f[t + 2] = v + 1; f[t + 3] = v + 1; f[t + 4] = v + 2; f[t + 5] = v + 3;
            }
            var m = new Mesh { name = "AL jump screen", vertices = at };
            m.SetUVs(0, a); m.SetUVs(1, b);
            m.SetTriangles(f, 0);
            m.bounds = new Bounds(Vector3.zero, Vector3.one * 4000f);     // wherever the camera is
            return m;
        }
    }
}
