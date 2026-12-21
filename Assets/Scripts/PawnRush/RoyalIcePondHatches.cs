using ChessFight.Gameplay;
using ChessFight.Network;
using ChessFight.ProtectKing;
using UnityEngine;
using T = ChessFight.PawnRush.RoyalIcePondTimes;

namespace ChessFight.PawnRush
{
    // ⑥ The ice house's loading hatches under the straw mats (빙고 반입 구멍의 짚 거적, the royal ice pond's catch-up, R1120):
    // five rows of two mats on the ice house's roof (6.6 m) between six stone ribs. In every row one mat lies over an open
    // loading hatch and the other over the roof; the two look the same. Which is which comes from the section's seed - the
    // same for the whole round and on every PC. A body's middle over the wrong mat for SagAfter seconds sags it into the
    // hatch: its collider goes, the mat hangs into the hole and the hatch's cold mist rises out of it for the rest of the
    // round. A body over a right mat leaves footprints on it (each PC sees them for itself: a picture). Those who drop in
    // fall into the tank's ice water and come back at checkpoint 7 after 1.5 s, like the pond's water.
    //
    // Online (ISectionNetPart): the host judges the sagging (ObstacleClock.Authority) and sends one byte a round - a bit a
    // row, "its wrong mat has sagged". The answer itself is the seed and is never sent.
    public sealed class IceHouseMats : MonoBehaviour, ISectionPart, ISectionNetPart
    {
        [Tooltip("Row by row from the south-east end: the mat on the pond side (r 43 - 46.5) and the one on the drift side (46.5 - 50).")]
        [SerializeField] GameObject[] inner = new GameObject[0];
        [SerializeField] GameObject[] outer = new GameObject[0];
        [SerializeField] GameObject[] mist = new GameObject[0];        // [row * 2 + side]: the mist column over that mat's hatch
        [SerializeField] GameObject[] prints = new GameObject[0];      // [row * 2 + side]: footprints on that mat
        [SerializeField] float sagAfter = T.Sag;
        [SerializeField] int salt = 1120;

        bool[] innerHolds;
        float[] standing, printing;
        int sagged;                    // bit per row: its wrong mat has sagged
        Vector3[] homePosition;
        Quaternion[] homeRotation;
        readonly Collider[] overlaps = new Collider[64];

        public int Rows => Mathf.Min(inner.Length, outer.Length);
        public int Sagged => sagged;
        public int SagCount { get; private set; }
        public bool InnerHolds(int row) => innerHolds != null && row >= 0 && row < innerHolds.Length && innerHolds[row];
        public GameObject Mat(int row, int side) => side == 0 ? inner[row] : outer[row];

        // For the builder: on an inactive object, before Awake.
        public void Configure(GameObject[] innerMats, GameObject[] outerMats, GameObject[] mistColumns, GameObject[] footprints)
        {
            inner = innerMats;
            outer = outerMats;
            mist = mistColumns;
            prints = footprints;
        }

        public void OnSection(PawnRushSection section) => Deal(section.Seed);

        // A new round's answer (the validation calls this with a seed of its own).
        public void Deal(int seed)
        {
            int rows = Rows;
            var rng = new SeededRandom(SeededSchedule.Hash(seed, salt));
            innerHolds = new bool[rows];
            for (int i = 0; i < rows; i++) innerHolds[i] = (rng.NextUInt() & 1u) == 0u;
            standing = new float[rows * 2];
            printing = new float[rows * 2];
            Remember();
            sagged = 0;
            for (int i = 0; i < rows * 2; i++)
            {
                Whole(i);
                if (i < prints.Length && prints[i] != null) prints[i].SetActive(false);
            }
        }

        void Remember()
        {
            if (homePosition != null) return;
            homePosition = new Vector3[Rows * 2];
            homeRotation = new Quaternion[Rows * 2];
            for (int i = 0; i < Rows * 2; i++)
            {
                var mat = Square(i);
                if (mat == null) continue;
                homePosition[i] = mat.transform.localPosition;
                homeRotation[i] = mat.transform.localRotation;
            }
        }

        GameObject Square(int i) => i % 2 == 0 ? inner[i / 2] : outer[i / 2];
        bool Holds(int i) => innerHolds == null || (i % 2 == 0 ? innerHolds[i / 2] : !innerHolds[i / 2]);
        int WrongOf(int row) => innerHolds[row] ? row * 2 + 1 : row * 2;

        // ------------------------------------------------------------------ online

        public int NetBytes => 1;

        public void WriteNet(ref NetBlock block) => block.U8(sagged);

        // Not the host: the host's sagged rows sag here too (none come back within a round).
        public void ReadNet(ref NetBlock block)
        {
            int v = block.ReadU8();
            if (innerHolds == null) return;
            for (int row = 0; row < Rows; row++)
                if ((v & (1 << row)) != 0 && (sagged & (1 << row)) == 0) Sag(row);
        }

        void Sag(int row)
        {
            sagged |= 1 << row;
            SagCount++;
            int i = WrongOf(row);
            var mat = Square(i);
            if (mat == null) return;
            var c = mat.GetComponent<Collider>();
            if (c != null) c.enabled = false;
            // Hung into the hole from its south-east edge (the rib it starts at).
            Vector3 size = mat.transform.localScale;
            mat.transform.localRotation = homeRotation[i] * Quaternion.Euler(75f, 0f, 0f);
            mat.transform.localPosition = homePosition[i] + homeRotation[i] * new Vector3(0f, -size.z * .48f, -size.z * .37f);
            if (i < mist.Length && mist[i] != null) mist[i].SetActive(true);
        }

        void Whole(int i)
        {
            var mat = Square(i);
            if (mat == null) return;
            var c = mat.GetComponent<Collider>();
            if (c != null) c.enabled = true;
            mat.transform.localPosition = homePosition[i];
            mat.transform.localRotation = homeRotation[i];
            if (i < mist.Length && mist[i] != null) mist[i].SetActive(false);
        }

        void FixedUpdate()
        {
            if (innerHolds == null) return;
            float dt = Time.fixedDeltaTime;
            for (int i = 0; i < Rows * 2; i++)
            {
                var mat = Square(i);
                if (mat == null) continue;
                int row = i / 2;
                if (Holds(i))
                {
                    // Footprints: anyone's body over a right mat a moment (a picture each PC shows for itself).
                    if (i < prints.Length && prints[i] != null && !prints[i].activeSelf)
                    {
                        printing[i] = BodyOver(mat) ? printing[i] + dt : 0f;
                        if (printing[i] >= sagAfter) prints[i].SetActive(true);
                    }
                    continue;
                }
                if ((sagged & (1 << row)) != 0 || !ObstacleClock.Authority) continue;
                standing[i] = BodyOver(mat) ? standing[i] + dt : 0f;
                if (standing[i] < sagAfter) continue;
                standing[i] = 0f;
                Sag(row);
            }
        }

        // A pawn's body middle over the mat: a box over the mat's top, 0.35 m in from its edges (a foot on the edge is
        // not a body on it), up to a body's height.
        bool BodyOver(GameObject mat)
        {
            var t = mat.transform;
            Vector3 size = t.lossyScale;
            Vector3 centre = t.position + t.up * (size.y * .5f + .75f);
            Vector3 half = new Vector3(Mathf.Max(.2f, size.x * .5f - .35f), .7f, Mathf.Max(.2f, size.z * .5f - .35f));
            int n = Physics.OverlapBoxNonAlloc(centre, half, overlaps, t.rotation, ~0, QueryTriggerInteraction.Ignore);
            for (int k = 0; k < n; k++)
            {
                var actor = ImportedObstacleActor.Find(overlaps[k]);
                if (actor == null || !actor.CanReceiveObstacle) continue;
                var driver = overlaps[k].GetComponentInParent<ICharacterDriver>();
                if (driver == null || driver.FollowTarget == null) return true;
                // The body's middle (the hips) over the mat, not just a hand or a foot.
                var hips = t.InverseTransformPoint(driver.FollowTarget.position);
                if (Mathf.Abs(hips.x) <= .5f && Mathf.Abs(hips.z) <= .5f) return true;
            }
            return false;
        }
    }

}
