using System.Collections.Generic;
using ChessFight.Game;
using UnityEngine;
using Object = UnityEngine.Object;

namespace ChessFight.RagdollLab
{
    // Render-only accessories, grouped by finish once on creation. World contacts,
    // hit volumes, eagle pose and the fighter's sword body remain completely separate.
    public sealed class CourtProps
    {
        const uint Gold = 0xE8A442, Brass = 0xB96826, Ink = 0x271B26, Cream = 0xFFF2D2;
        const uint Blue = 0x164896, Red = 0xB82339, Chestnut = 0x995031, Caramel = 0xC57C47;
        public Transform Root { get; private set; }
        readonly Dictionary<uint, List<CombineInstance>> parts = new Dictionary<uint, List<CombineInstance>>();
        readonly List<Mesh> meshes = new List<Mesh>();
        readonly List<Material> finishes = new List<Material>();
        readonly Mesh sphere, bar, cylinder, plank;
        readonly int layer;

        CourtProps(string name, int renderLayer)
        {
            layer = renderLayer;
            Root = new GameObject(name) { layer = layer }.transform;
            // R1135: finer than Unity's own ball and cylinder (20 sides), as 꾸미기 shows a ride big and from every side.
            sphere = LastSceneArt.Sphere(.5f, 40, 26);
            bar = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
            cylinder = LastSceneArt.Cylinder(.5f, .5f, 1f, 56);
            plank = LastSceneArt.RoundedBox(new Vector3(.95f, .19f, 1.78f), .05f, 4);
        }

        void Add(Mesh mesh, uint color, Vector3 at, Vector3 scale, float x = 0, float y = 0, float z = 0)
        {
            if (!parts.TryGetValue(color, out var group)) parts.Add(color, group = new List<CombineInstance>());
            // The dimensions in this kit describe full extents, except for the cylinder's half-height.
            bool primitive = mesh == sphere || mesh == bar || mesh == cylinder;
            if (primitive)
            {
                var size = mesh.bounds.size;
                scale = new Vector3(scale.x / size.x, scale.y * (mesh == cylinder ? 2 : 1) / size.y, scale.z / size.z);
            }
            var matrix = Matrix4x4.TRS(at, Quaternion.Euler(x, y, z), scale);
            if (primitive) matrix *= Matrix4x4.Translate(-mesh.bounds.center);
            group.Add(new CombineInstance { mesh = mesh, transform = matrix });
        }

        void Ball(uint color, float x, float y, float z, float w, float h, float d, float pitch = 0, float lean = 0)
            => Add(sphere, color, new Vector3(x,y,z), new Vector3(w,h,d), pitch, 0, lean);

        void Finish(Transform parent = null)
        {
            foreach (var entry in parts)
            {
                uint c = entry.Key;
                bool metal = c == Gold || c == Brass;
                var material = LitMaterials.NewLit(MenuArt.Hex((int)c), metal ? .68f : .42f, metal ? .52f : .05f);
                material.name = "Enamel " + c.ToString("X6");
                finishes.Add(material);
                var mesh = new Mesh { name = "Court " + c.ToString("X6") };
                mesh.CombineMeshes(entry.Value.ToArray(), true, true, false);
                meshes.Add(mesh);
                var go = new GameObject(material.name) { layer = layer };
                go.transform.SetParent(parent != null ? parent : Root, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var view = go.AddComponent<MeshRenderer>();
                view.sharedMaterial = material;
                view.receiveShadows = false;
            }
            parts.Clear();
        }

        readonly List<Transform> wheels = new List<Transform>(4);
        float wheelAngle;
        public int WheelCount => wheels.Count;

        // One shared mesh set, four independent axles. The front pair steers.
        void Wheel(float x, float z)
        {
            Transform hub;
            if (wheels.Count == 0)
            {
                hub = new GameObject("Wheel") { layer = layer }.transform;
                hub.SetParent(Root, false);
                Add(cylinder, Red, Vector3.zero, new Vector3(.54f, .073f, .54f), 0, 0, 90);
                Add(cylinder, Gold, new Vector3(.075f, 0, 0), new Vector3(.405f, .02f, .405f), 0, 0, 90);
                Add(cylinder, Chestnut, new Vector3(.093f, 0, 0), new Vector3(.335f, .01f, .335f), 0, 0, 90);
                for (int spoke = 0; spoke < 3; ++spoke)
                    Add(bar, Gold, new Vector3(.106f, 0, 0), new Vector3(.021f, .376f, .046f), spoke * 60);
                Ball(Brass, .117f, 0, 0, .105f, .156f, .156f);
                Ball(Cream, .103f, .185f, 0, .035f, .043f, .043f);
                Finish(hub);
            }
            else hub = Object.Instantiate(wheels[0].gameObject, Root, false).transform;
            hub.name = (z > 0 ? "Front" : "Rear") + (x < 0 ? " left wheel" : " right wheel");
            hub.localPosition = new Vector3(x, -.61f, z);
            wheels.Add(hub);
            Roll(0, 0);
        }

        public void Roll(float metres, float steering)
        {
            wheelAngle = Mathf.Repeat(wheelAngle + metres / .27f * Mathf.Rad2Deg, 360f);
            foreach (var hub in wheels)
            {
                float turn = hub.localPosition.z > 0 ? steering * 24f : 0;
                hub.localRotation = Quaternion.Euler(0, turn, 0) * Quaternion.AngleAxis(wheelAngle, Vector3.right)
                    * Quaternion.Euler(0, hub.localPosition.x < 0 ? 180f : 0, 0);
            }
        }

        public static CourtProps Mount(int id, int layer)
        {
            var p = new CourtProps("Equipped mount", layer);
            if (id == 5)
            {
                const uint Honey = 0xFEC833;
                p.Ball(Honey,0,-.42f,0,1.48f,.99f,2.05f);
                p.Ball(Honey,0,.21f,.86f,1.03f,1.04f,.95f);
                p.Ball(Honey,0,-.25f,-.89f,.52f,.45f,.72f,36);
                p.Ball(0xFA8126,0,.09f,1.32f,.62f,.23f,.44f,9);
                p.Ball(Gold,0,.754f,.87f,.62f,.19f,.58f);
                for (int i=0; i<6; i++)
                {
                    float a=i*Mathf.PI/3;
                    float x=.24f*Mathf.Cos(a), z=.87f+.24f*Mathf.Sin(a);
                    p.Ball(Gold,x,.86f,z,.118f,.27f,.118f);
                    p.Ball(Red,x,.995f,z,.09f,.09f,.09f);
                }
                for (int s=-1; s<=1; s+=2)
                {
                    p.Ball(Ink,s*.274f,.31f,1.223f,.115f,.167f,.088f);
                    p.Ball(Cream,s*.284f,.35f,1.249f,.041f,.045f,.046f);
                    p.Ball(0xFB8958,s*.354f,.158f,1.14f,.126f,.091f,.104f);
                    p.Ball(0xFFE56B,s*.63f,-.358f,-.12f,.39f,.56f,1.31f,12);
                    p.Ball(Red,s*.148f,-.115f,1.015f,.34f,.24f,.19f,0,s*25);
                }
            }
            else
            {
                for (int s=-1; s<=1; s+=2) { p.Wheel(s*.52f, .56f); p.Wheel(s*.52f,-.56f); }
                p.Add(p.plank, Brass, new Vector3(0,-.563f,0), Vector3.one);
                if (id == 4)
                {
                    p.Ball(Caramel,0,-.31f,0,.9f,.88f,1.73f);
                    p.Ball(Caramel,0,.12f,.646f,.58f,1.33f,.601f,24);
                    p.Ball(Caramel,0,.551f,.968f,.651f,.69f,.976f,24);
                    p.Ball(Cream,0,.406f,1.259f,.512f,.43f,.47f,28);
                    p.Ball(Chestnut,0,-.38f,-.933f,.326f,.85f,.36f,-32);
                    p.Ball(Brass,0,.028f,-.928f,.087f,.52f,.09f);
                    for (int i=0; i<6; i++) p.Ball(Chestnut,0,.747f-i*.135f,.63f-i*.067f,.28f,.35f,.38f,28);
                    for (int s=-1; s<=1; s+=2)
                    {
                        p.Ball(Caramel,s*.158f,.855f,.874f,.127f,.373f,.163f,-20,s*-12);
                        p.Ball(Ink,s*.289f,.618f,1.029f,.089f,.132f,.141f);
                        p.Ball(Ink,s*.126f,.448f,1.45f,.067f,.069f,.064f);
                        p.Ball(Gold,s*.14f,.238f,-.928f,.368f,.292f,.113f);
                        p.Ball(Chestnut,s*.14f,.238f,-.935f,.165f,.122f,.122f);
                    }
                }
                else
                {
                    // The barrel is turned round its own axis (upward here, the muzzle on top) and laid to the front. It is
                    // open: past the lip one looks into it.
                    void Turned(string name, uint color, params Vector2[] profile)
                        => p.Add(LastSceneArt.Lathe("cannon " + name, profile, 56),color,new Vector3(0,-.211f,.17f),Vector3.one,84);
                    Vector2 At(float radius, float along) => new Vector2(radius, along);
                    Turned("barrel",Blue,At(0,-.995f),At(.405f,-.995f),At(.405f,-.995f),At(.405f,1f));
                    Turned("front band",Gold,At(.4f,.912f),At(.4535f,.912f),At(.4535f,.912f),At(.4535f,1.06f),At(.4535f,1.06f),At(.37f,1.06f));
                    Turned("lining",Brass,At(.335f,1.08f),At(.335f,.93f));
                    Turned("bore",Ink,At(.335f,.93f),At(.335f,.42f),At(.335f,.42f),At(0,.42f));
                    p.Ball(Blue,0,-.325f,-.758f,.866f,.8f,.62f);
                    p.Ball(Gold,0,-.27f,-1.07f,.217f,.229f,.229f);
                    for (int i=0;i<2;i++)
                        p.Add(p.cylinder,Gold,new Vector3(0,-.30f+i*.1f,-.65f+i*.9f),new Vector3(.907f,.074f,.907f),84);
                    p.Add(MenuArt.Torus(.385f, .068f, 56, 14),Gold,new Vector3(0,-.0925f,1.232f),Vector3.one,84);
                    for (int s=-1;s<=1;s+=2)
                        p.Add(p.bar,Gold,new Vector3(s*.419f,-.168f,.252f),new Vector3(.072f,.184f,.184f),45);
                }
            }
            p.Ball(Chestnut,0,-.07f,-.09f,.851f,.28f,.831f);
            p.Ball(Red,0,-.033f,-.09f,.882f,.256f,.792f);
            p.Finish();
            return p;
        }

        public void Dispose()
        {
            if (Root != null) { Root.gameObject.SetActive(false); Object.Destroy(Root.gameObject); }
            foreach (var mesh in meshes) Object.Destroy(mesh);
            foreach (var mat in finishes) Object.Destroy(mat);
        }
    }
}
