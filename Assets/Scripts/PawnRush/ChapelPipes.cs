using System.Collections.Generic;
using ChessFight.Gameplay;
using ChessFight.Network;
using UnityEngine;
using RC = ChessFight.Network.RoyalChapelRules;

namespace ChessFight.PawnRush
{
    // ④ The organ's pipes on the nave's west wall (R1131 v2, 12-22). The organ plays its processional on the shared clock
    // (RoyalChapelRules.PipeSounds: on each stage of its front one lane's pipe at a time, in the stage's tune), so nothing is
    // sent; every PC shows it alike, and the PC that simulates the characters judges it: while a lane's pipe speaks, whoever
    // clings to the face in front of its mouth (his hips within GustHalf of MouthY, within GustReach of the face) is blown
    // off the wall (IHitReceiver: let go, GustOut away from the face and GustUp, no knockdown) - once a note. Pictures: each
    // lane's breath, a red band on the face over its mouth while it speaks; the lamps are VaultCue's (RoyalChapelRules.PipeCue).
    // This object's parent is the organ's frame (x along its face, z into it, y the section's height).
    public sealed class ChapelPipes : MonoBehaviour
    {
        [SerializeField] Renderer[] breaths = new Renderer[0];     // [stage * PipeLanes + lane]

        readonly ChapelElbows elbows = new ChapelElbows();
        readonly List<ICharacterDriver> found = new List<ICharacterDriver>(), climbers = new List<ICharacterDriver>();
        readonly HashSet<ICharacterDriver>[] blown = new HashSet<ICharacterDriver>[RC.PipeStages * RC.PipeLanes];
        readonly long[] note = new long[RC.PipeStages * RC.PipeLanes];

        Transform Frame => transform.parent != null ? transform.parent : transform;

        // Climbers blown off since the round began (on this PC).
        public int Blown { get; private set; }
        public int Softened => elbows.Softened;

        public void Configure(Renderer[] breathLooks) => breaths = breathLooks;

        void OnEnable()
        {
            for (int i = 0; i < blown.Length; i++)
            {
                blown[i] = blown[i] ?? new HashSet<ICharacterDriver>();
                blown[i].Clear();
                note[i] = long.MinValue;
            }
        }

        void OnDisable() => elbows.Clear();

        void Update()
        {
            double now = ObstacleClock.Now;
            for (int s = 0; s < RC.PipeStages; s++)
                for (int l = 0; l < RC.PipeLanes; l++)
                {
                    int i = s * RC.PipeLanes + l;
                    if (i < breaths.Length && breaths[i] != null) breaths[i].enabled = RC.PipeSounds(now, s, l);
                }
        }

        void FixedUpdate()
        {
            if (!ObstacleClock.Authority) return;
            double now = ObstacleClock.Now;
            var frame = Frame;
            float reach = (float)RC.GustReach, band = (float)RC.GustHalf, half = (float)RC.LaneWide / 2f;
            // Everyone at the organ's front: whoever starts up it does not kick the one beside him.
            float low = (float)RC.NaveY, high = (float)RC.GalleryY, wide = (float)RC.PipeHalf + 1f;
            elbows.Step(ChapelReach.Near(frame.TransformPoint(new Vector3(0f, (low + high) * .5f, 0f)), new Vector2(wide, (high - low) * .5f + 1f).magnitude, climbers));
            for (int s = 0; s < RC.PipeStages; s++)
                for (int l = 0; l < RC.PipeLanes; l++)
                {
                    if (!RC.PipeSounds(now, s, l)) continue;
                    int i = s * RC.PipeLanes + l;
                    long n = RC.PipeNote(now, s, l);
                    if (note[i] != n)
                    {
                        note[i] = n;
                        blown[i].Clear();
                    }
                    float x = (float)RC.LaneX(l), y = (float)RC.MouthY[s], face = (float)RC.StageFace(s);
                    var centre = frame.TransformPoint(new Vector3(x, y, face - reach / 2f));
                    foreach (var who in ChapelReach.In(centre, new Vector3(half, band + .6f, reach / 2f + .3f), frame.rotation, found))
                    {
                        if (blown[i].Contains(who) || ChapelReach.Down(who)) continue;
                        var at = frame.InverseTransformPoint(ChapelReach.Hips(who));
                        if (Mathf.Abs(at.x - x) > half || Mathf.Abs(at.y - y) > band || at.z < face - reach || at.z > face + .1f) continue;
                        blown[i].Add(who);
                        ChapelReach.Hit(who, this, frame.TransformDirection(new Vector3(0f, (float)RC.GustUp, -(float)RC.GustOut)), 0f);
                        Blown++;
                    }
                }
        }
    }
}
