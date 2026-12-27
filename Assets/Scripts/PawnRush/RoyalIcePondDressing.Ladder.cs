using UnityEngine;

namespace ChessFight.PawnRush
{
    // The slide tower's ladder in candy stripes (R1120, 2026-12-27; the user, with its picture: "여기 계단을 잘 모른다고 해서
    // 계단 재질을 구별되게 해줘"). Its rungs and uprights were the honey wood of the boards behind them. They wear the sled
    // chute's and the candy poles' stripe now, slanting along each log; the bolts stay gold, the boards wood. A picture only:
    // the held face and its collider are the builder's. Called by Paint, so for the far half (LOD1) too.
    public sealed partial class RoyalIcePondDressing
    {
        const string TowerLadder = "ip tower lattice";
        const float LadderStripe = .5f;   // stripe UV per metre, as the sled chute's (ip_sled.py)

        // ip_z3_tower.py's lattice(): the rungs' heights and line, the uprights' x and line (builder frame)
        const float RungY0 = RoyalIcePondTimes.BankY + .6f, RungStep = .92f, RungZ = 109.835f;
        static readonly float[] UprightX = { 2.13f, 3.08f, 4f, 4.87f };

        public int StripedLadders { get; private set; }

        void StripeLadder(Renderer r)
        {
            var mf = r.GetComponent<MeshFilter>();
            var stripe = Library("IP | stripe");
            var wood = Library("IP | wood");
            if (mf == null || mf.sharedMesh == null || stripe == null) return;
            var mats = r.sharedMaterials;
            for (int i = 0; i < mats.Length; i++) if (mats[i] == wood) mats[i] = stripe;
            r.sharedMaterials = mats;
            StripedLadders++;
            if (!mf.sharedMesh.isReadable) return;

            // The same mesh (vertices, indices) with the stripe laid along each log.
            var mesh = Instantiate(mf.sharedMesh);
            mesh.name = mf.sharedMesh.name;
            var at = mesh.vertices;
            var uv = mesh.uv;
            if (uv.Length != at.Length) uv = new Vector2[at.Length];
            for (int s = 0; s < mesh.subMeshCount && s < mats.Length; s++)
            {
                if (mats[s] != stripe) continue;
                var t = mesh.GetTriangles(s);
                for (int i = 0; i < t.Length; i += 3)
                {
                    Vector3 a = OnFrame(r, at[t[i]]), b = OnFrame(r, at[t[i + 1]]), c = OnFrame(r, at[t[i + 2]]), mid = (a + b + c) / 3f;
                    float rung = RungY0 + RungStep * Mathf.Clamp(Mathf.Round((mid.y - RungY0) / RungStep), 0f, 4f);
                    float x = UprightX[0];
                    foreach (float u in UprightX) if (Mathf.Abs(mid.x - u) < Mathf.Abs(mid.x - x)) x = u;
                    // a rung's skin lies .11 m round its line; whatever does not is an upright's
                    bool isRung = new Vector2(mid.y - rung, mid.z - RungZ).magnitude < .115f;
                    for (int k = 0; k < 3; k++)
                    {
                        Vector3 p = k == 0 ? a : k == 1 ? b : c;
                        uv[t[i + k]] = isRung ? new Vector2((p.x + p.y - rung) * LadderStripe, p.z - RungZ)
                                              : new Vector2((p.y + p.x - x) * LadderStripe, p.z - RungZ);
                    }
                }
            }
            mesh.uv = uv;
            mesh.RecalculateTangents();
            mf.sharedMesh = mesh;
        }

        Vector3 OnFrame(Renderer r, Vector3 local) => Frame.InverseTransformPoint(r.transform.TransformPoint(local));
    }
}
