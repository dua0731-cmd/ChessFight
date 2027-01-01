using ChessFight.Gameplay;
using ChessFight.Network;
using ChessFight.ProtectKing;
using UnityEngine;

namespace ChessFight.PawnRush
{
    // The cover over the Royal Observatory's great telescope and the seven star pads that open it (R1233; the rules and why:
    // TelescopeCoverRules). This stands in the middle of the observing stage. The authority says who stands on what and
    // throws who stood on a false star back to the stage's middle; what every PC draws comes from the rules' state: the pads'
    // colour, the light that fills the one being read, the finder scope turned to it with its beam, the lamps on the lid, and
    // the lid swinging up.
    //
    // StateDrivenMover: the lid opens because of what pawns did, not by the shared clock. It is a picture (no collider, no
    // body); what holds pawns is `block`, a box switched off as the cover opens. Online the state is in the course state
    // (ISectionNetPart), so whoever becomes the host has it already.
    public sealed class TelescopeCover : MonoBehaviour, ISectionPart, ISectionNetPart
    {
        public const float LidTurn = 165f, LidSpeed = 140f;
        const int Salt = 61;

        [SerializeField] Transform[] pads = new Transform[0];      // each one's middle, on the stage's top
        [SerializeField] Renderer[] plates = new Renderer[0];
        [SerializeField] Transform[] fills = new Transform[0];     // the light that grows while a pad is read
        [SerializeField] Renderer[] lamps = new Renderer[0];
        [SerializeField] Transform lid, finder, beam;
        [SerializeField] Collider block;
        [SerializeField] float padRadius = 1.1f, throwSpeed = 3.6f, throwLift = 4f, knockdown = .5f;

        readonly TelescopeCoverRules rules = new TelescopeCoverRules();
        readonly bool[] on = new bool[TelescopeCoverRules.Pads];
        readonly Collider[] overlaps = new Collider[96];
        Material plain, lit, dark, lampOff;
        Quaternion lidShut;
        float turned;
        bool begun, received;

        public bool Open => rules.Open;
        public int Found => rules.Found;
        public int Reading => rules.Reading;
        public float Progress => rules.Progress;
        public int Count => pads.Length;
        public bool IsRead(int pad) => rules.IsRead(pad);
        public bool Lit(int pad) => rules.Lit(pad);
        public bool IsReal(int pad) => rules.IsReal(pad);          // for the checks: no pawn, person or bot, may ask this
        public Vector3 PadAt(int pad) => pads[pad].position;
        public Vector3 LidAt => block != null ? block.bounds.center : transform.position;
        public bool Blocks => block != null && block.enabled;
        public int Thrown { get; private set; }

        // For the builder: on an inactive object.
        public void Configure(Transform[] pads, Renderer[] plates, Transform[] fills, Renderer[] lamps, Transform lid, Transform finder, Transform beam,
                              Collider block, float padRadius)
        {
            this.pads = pads;
            this.plates = plates;
            this.fills = fills;
            this.lamps = lamps;
            this.lid = lid;
            this.finder = finder;
            this.beam = beam;
            this.block = block;
            this.padRadius = padRadius;
        }

        // The dressing's materials for a pad that is still to be read and for one that has gone dark.
        public void Dress(Material plate, Material spent)
        {
            if (plate != null) plain = plate;
            if (spent != null) dark = lampOff = spent;
            Draw();
        }

        void Awake() => Prepare();

        void Prepare()
        {
            if (lit != null) return;
            lit = Arena.Glow(new Color(1f, .84f, .4f, 1f));
            if (plain == null && plates.Length > 0) plain = plates[0].sharedMaterial;
            if (lampOff == null && lamps.Length > 0) lampOff = lamps[0].sharedMaterial;
            if (dark == null) dark = lampOff;
            if (lid != null) lidShut = lid.localRotation;
        }

        public void OnSection(PawnRushSection section)
        {
            Prepare();
            rules.Begin(SeededSchedule.Hash(section.Seed, Salt));
            begun = true;
            received = false;
            Thrown = 0;
            turned = 0f;
            Draw();
        }

        // The section's relief: the cover is open, whatever has been read.
        public void Relieve()
        {
            rules.Relieve();
            Draw();
        }

        // ------------------------------------------------------------------ online

        public int NetBytes => TelescopeCoverRules.NetBytes;
        public void WriteNet(ref NetBlock block) => rules.Write(ref block);

        public void ReadNet(ref NetBlock block)
        {
            rules.Read(ref block);
            // Whoever comes in late finds it standing open instead of seeing it swing.
            if (!received && rules.Open) turned = LidTurn;
            received = true;
        }

        // ------------------------------------------------------------------ the authority

        void FixedUpdate()
        {
            if (!begun) return;
            if (ObstacleClock.Authority && !rules.Open)
            {
                for (int i = 0; i < pads.Length; i++) on[i] = !rules.IsRead(i) && Standing(i, false);
                int done = rules.Step(Time.fixedDeltaTime, on);
                if (done >= 0 && !rules.IsReal(done)) Standing(done, true);
            }
            // With the state itself, on every PC, not with the picture.
            if (block != null && block.enabled == rules.Open) block.enabled = !rules.Open;
        }

        // Is somebody on that pad? `fling`: and everybody on it is thrown to the stage's middle.
        bool Standing(int pad, bool fling)
        {
            var at = pads[pad].position;
            int n = Physics.OverlapBoxNonAlloc(at + Vector3.up * .7f, new Vector3(padRadius, .6f, padRadius), overlaps, pads[pad].rotation, ~0, QueryTriggerInteraction.Ignore);
            bool any = false;
            ImportedObstacleActor last = null;
            for (int i = 0; i < n; i++)
            {
                var actor = ImportedObstacleActor.Find(overlaps[i]);
                if (actor == null || actor == last || !actor.CanReceiveObstacle) continue;
                // The body itself over it, not a hand or a foot.
                var off = actor.Position - at;
                if (off.x * off.x + off.z * off.z > padRadius * padRadius || off.y < -.3f || off.y > 1.4f) continue;
                if (!fling) return true;
                any = true;
                last = actor;
                if (thrown.Contains(actor)) continue;
                thrown.Add(actor);
                var way = transform.position - at;
                way.y = 0f;
                actor.AddObstacleHit(way.normalized * throwSpeed + Vector3.up * throwLift, knockdown);
                Thrown++;
            }
            thrown.Clear();
            return any;
        }

        readonly System.Collections.Generic.HashSet<ImportedObstacleActor> thrown = new System.Collections.Generic.HashSet<ImportedObstacleActor>();

        // ------------------------------------------------------------------ what is seen

        void Update()
        {
            if (!begun) return;
            turned = rules.Open ? Mathf.MoveTowards(turned, LidTurn, LidSpeed * Time.deltaTime) : 0f;
            Draw();
        }

        void Draw()
        {
            if (lit == null) return;
            int reading = rules.Reading;
            for (int i = 0; i < pads.Length; i++)
            {
                // With the cover open the pads are done with: only the three that opened it stay lit.
                Wear(plates[i], rules.Lit(i) ? lit : rules.IsRead(i) || rules.Open ? dark : plain);
                bool fills = i == reading && !rules.Open;
                if (this.fills[i].gameObject.activeSelf != fills) this.fills[i].gameObject.SetActive(fills);
                if (!fills) continue;
                float wide = Mathf.Max(.05f, rules.Progress) * padRadius * 1.9f;
                this.fills[i].localScale = new Vector3(wide, this.fills[i].localScale.y, wide);
            }
            for (int i = 0; i < lamps.Length; i++) Wear(lamps[i], i < rules.Found || rules.Open ? lit : lampOff);
            // The lid is hinged at its top and swings out over the stage and up.
            if (lid != null) lid.localRotation = lidShut * Quaternion.Euler(turned, 0f, 0f);
            bool looks = reading >= 0 && !rules.Open;
            if (finder != null)
            {
                var to = (looks ? pads[reading].position : transform.position) - finder.position;
                finder.rotation = Quaternion.Slerp(finder.rotation, Quaternion.LookRotation(to), 1f - Mathf.Exp(-Time.deltaTime * 9f));
                if (beam != null && looks)
                {
                    beam.position = finder.position + to * .5f;
                    beam.rotation = Quaternion.FromToRotation(Vector3.up, to);
                    beam.localScale = new Vector3(.22f, to.magnitude * .5f, .22f);
                }
            }
            if (beam != null && beam.gameObject.activeSelf != looks) beam.gameObject.SetActive(looks);
        }

        static void Wear(Renderer r, Material material)
        {
            if (r != null && material != null && r.sharedMaterial != material) r.sharedMaterial = material;
        }
    }
}
