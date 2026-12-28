using ChessFight.Game;
using UnityEngine;
using UnityEngine.Rendering;
using T = ChessFight.PawnRush.RoyalJewelWorkshopTimes;

namespace ChessFight.PawnRush
{
    // R1123 12-27: riding a light, on the rider's own screen (the user: "빛을 탈 때 플레이어 화면에도 빛을 타는 것 같은 화면이 나오게 해줘").
    // While the body this PC's camera follows rides one - as the sounds know it, the same on the host and on a client
    // (RoyalJewelWorkshopSound.Ride) - JewelRide.shader is drawn over its picture: the light's threads running past, along
    // the way it goes, and its glow at the edges. Faster and fuller in a sprint; it swells up as one is caught and is gone at
    // once when one is thrown out. A picture only: nothing is judged or sent, and it is not drawn at all off a light.
    [DefaultExecutionOrder(1250)]   // after OrbitCamera has put the camera
    public sealed class RoyalJewelWorkshopRideView : MonoBehaviour
    {
        const string ShaderPath = "RoyalJewelWorkshopFx/JewelRide";
        const float In = .28f, Out = .4f, Fell = .14f, SwellS = .55f, TurnRate = 9f, Past = 1.5f, Again = 4096f, Ahead = 16f;
        static readonly int OnId = Shader.PropertyToID("_On"), SwellId = Shader.PropertyToID("_Swell"), RushId = Shader.PropertyToID("_Rush"),
                            GoneId = Shader.PropertyToID("_Gone"), AlongId = Shader.PropertyToID("_Along"), EyeId = Shader.PropertyToID("_Eye");

        /// <summary>For the checks' own cameras: whose ride it shows (null: whom the game's camera follows).</summary>
        public static Transform Follow;
        /// <summary>How far it is up now, 0 .. 1.</summary>
        public float On { get; private set; }

        RoyalJewelWorkshopSound sound;
        Material mine;
        MeshRenderer shown;
        Camera eye;
        OrbitCamera orbit;
        Vector3 along = Vector3.forward;
        float swell, rush, gone;
        bool rode, landed;

        void Start()
        {
            sound = GetComponentInParent<RoyalJewelWorkshopSound>();
            var shader = Resources.Load<Shader>(ShaderPath);
            if (shader == null || !shader.isSupported)
            {
                Debug.LogWarning("[왕실 세공실 빛] Resources/" + ShaderPath + " 셰이더가 없거나 안 됨: 빛 타는 화면 없이");
                enabled = false;
                return;
            }
            mine = new Material(shader) { name = "JW ride view" };
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            go.name = "JW ride view";
            DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(transform, false);
            shown = go.GetComponent<MeshRenderer>();
            shown.sharedMaterial = mine;
            shown.shadowCastingMode = ShadowCastingMode.Off;
            shown.receiveShadows = false;
            shown.lightProbeUsage = LightProbeUsage.Off;
            shown.reflectionProbeUsage = ReflectionProbeUsage.Off;
            shown.localBounds = new Bounds(Vector3.zero, Vector3.one * 50f);
            shown.enabled = false;
        }

        void OnDisable()
        {
            On = swell = 0f;
            rode = false;
            if (shown != null) shown.enabled = false;
        }

        void OnDestroy() => Destroy(mine);

        void LateUpdate()
        {
            if (eye == null || !eye.isActiveAndEnabled) { eye = Camera.main; orbit = eye != null ? eye.GetComponent<OrbitCamera>() : null; }
            if (eye == null || sound == null) { if (shown.enabled) OnDisable(); return; }
            float dt = Time.deltaTime;
            var body = Follow != null ? Follow : orbit != null ? orbit.Followed : null;
            sound.Watched = body;
            Vector3 way = Vector3.zero;
            float speed = 0f, left = 0f;
            bool rides = body != null && sound.Ride(body, out way, out speed, out left);
            if (rides)
            {
                // out of where the light takes one, as this picture has it: the camera hangs over the light, and straight along it
                // they ran out of the air above
                way = (body.position + way * Ahead - eye.transform.position).normalized;
                if (!rode) { swell = 1f; if (On <= 0f) along = way; }
                along = Vector3.Slerp(along, way, 1f - Mathf.Exp(-TurnRate * dt)).normalized;   // round a mirror
                rush = Mathf.MoveTowards(rush, Mathf.InverseLerp(T.RideV, T.SprintV, speed), dt / .3f);
                landed = left < 1.5f;
            }
            rode = rides;
            swell = Mathf.MoveTowards(swell, 0f, dt / SwellS);
            On = Mathf.MoveTowards(On, rides ? 1f : 0f, dt / (rides ? In : landed ? Out : Fell));
            if (On <= 0f) { if (shown.enabled) shown.enabled = false; rush = 0f; return; }
            gone = Mathf.Repeat(gone + (rides ? speed : T.LandV) * Past * dt, Again);
            shown.enabled = true;
            shown.transform.position = eye.transform.position + eye.transform.forward;
            mine.SetFloat(OnId, On * On * (3f - 2f * On));
            mine.SetFloat(SwellId, swell);
            mine.SetFloat(RushId, rush);
            mine.SetFloat(GoneId, gone);
            mine.SetVector(AlongId, along);
            mine.SetVector(EyeId, eye.transform.position);
        }
    }
}
