using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace ChessFight.PawnRush
{
    // The hall's ring of twenty bays with its two doors (R1122, 2026-12-29; al_hall.py) and what stands in the niches (al_props.py): one FBX a
    // piece, set down by places.txt. The grey wall stays the collider, 40 m from the middle: the piers stand about 1 m out of it, the
    // doors' frames 2.5 m. The floor (al_floor.py, after concept C) is a picture over the builder's: whoever falls comes back
    // to a checkpoint. The hall has no ceiling (the user, 12-29), and the store's grey casks are gone (nobody had drawn them).
    public sealed partial class RoyalAlchemyLabDressing
    {
        static readonly Hang[] Hall =
        {
            new Hang { zone = "Hall", covers = new[] { "AL hall wall" }, off = new[] { "AL cask" } },
            new Hang { zone = "Floor", model = "AL_Floor", covers = new[] { "AL store floor" } },
            new Hang { zone = "Props" },
        };

        // A level sheet round c, w and l metres to each side.
        void Sheet(string name, Vector3 c, float w, float l, bool up, string material)
        {
            var mesh = new Mesh { name = name };
            mesh.vertices = new[] { c + new Vector3(-w, 0f, -l), c + new Vector3(-w, 0f, l), c + new Vector3(w, 0f, l), c + new Vector3(w, 0f, -l) };
            mesh.uv = Array.ConvertAll(mesh.vertices, v => new Vector2(v.x, v.z));       // metres, as the models'
            mesh.normals = new[] { up ? Vector3.up : Vector3.down, up ? Vector3.up : Vector3.down, up ? Vector3.up : Vector3.down, up ? Vector3.up : Vector3.down };
            mesh.colors = new[] { new Color(1f, 1f, 1f, 0f), new Color(1f, 1f, 1f, 0f), new Color(1f, 1f, 1f, 0f), new Color(1f, 1f, 1f, 0f) };
            mesh.triangles = up ? new[] { 0, 1, 2, 0, 2, 3 } : new[] { 0, 2, 1, 0, 3, 2 };
            mesh.RecalculateTangents();
            var go = new GameObject(name);
            go.transform.SetParent(Frame, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = Named(material);
            r.shadowCastingMode = ShadowCastingMode.Off;
        }
    }
}
