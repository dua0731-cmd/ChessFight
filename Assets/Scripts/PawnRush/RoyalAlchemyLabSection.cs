using UnityEngine;

namespace ChessFight.PawnRush
{
    // 2-7 The Royal Alchemy Lab (왕실 연금술실, R1122: structure A "the hub", devices as picked, design v0.1
    // Docs/PawnRush/PAWN_RUSH_ROYAL_ALCHEMY_LAB_DESIGN_v0.1.md; Assets/Prefabs/PawnRushSections/Mid_2-7_RoyalAlchemyLab.prefab):
    // a draft for the middle obstacle slot, grey-box. The distillery hall on a day the still runs by itself: the pawn goes
    // round the still like the spirit it makes - blown along the stem pipe by the bellows, over the pipe joints, '펑' through
    // the pipes of the athanors, up the cooling worm, past the pot stills and under the helmet's steam ring, and through
    // the forked pipes into the cooling tank and the gold receiving flask. No pieces appear (the user, 12-16): every device
    // is a machine you can see - bellows on a cam shaft, pistons, valve boards and gauges, a beam pump, pots, the helmet.
    // The prefab holds only the root (PawnRushSection + this); Awake builds the content (RoyalAlchemyLabBuilder) when it is
    // empty, as the other grey boxes do. Nobody has run it yet.
    [RequireComponent(typeof(PawnRushSection))]
    public sealed class RoyalAlchemyLabSection : MonoBehaviour
    {
        public const string Id = "Mid_2-7_RoyalAlchemyLab";
        public const string DisplayName = "왕실 연금술실";
        public const string ContentName = "Content";

        // The south door's threshold (its floor is the section's frame) and the north door over the receiving flask, 17.6 m up.
        public static readonly Vector3 Entry = Vector3.zero;
        public static readonly Vector3 Exit = new Vector3(0f, RoyalAlchemyLabBuilder.L4, RoyalAlchemyLabBuilder.ExitZ);

        [SerializeField] bool buildIfEmpty = true;

        public bool HasContent => transform.Find(ContentName) != null;

        // v0.4 (12-28): the 8 m rule the design counts on (a fall of more than 8 m goes back to the checkpoint at once) holds only
        // inside an area put under it (FallDistanceRespawn.Cover, since R1098), and the lab never was: whoever fell off the top deck
        // on to the front plate, or off the forked landing on to the neck ring, went on from there, floors back.
        public static readonly Bounds FallRuleArea = Box(
            new Vector3(-RoyalAlchemyLabBuilder.HallR - 1f, RoyalAlchemyLabBuilder.Cellar - 1f, RoyalAlchemyLabBuilder.HallC.y - RoyalAlchemyLabBuilder.HallR - 1f),
            new Vector3(RoyalAlchemyLabBuilder.HallR + 1f, RoyalAlchemyLabBuilder.Ceiling, RoyalAlchemyLabBuilder.HallC.y + RoyalAlchemyLabBuilder.HallR + 1f));

        static Bounds Box(Vector3 min, Vector3 max)
        {
            var b = new Bounds();
            b.SetMinMax(min, max);
            return b;
        }

        void Awake()
        {
            if (buildIfEmpty && !HasContent) RoyalAlchemyLabBuilder.Build(this);
        }

        void OnEnable()
        {
            ChessFight.Gameplay.FallDistanceRespawn.Cover(transform, FallRuleArea);
            ChessFight.Gameplay.FallDistanceRespawn.Except(transform, RoyalAlchemyLabBuilder.FlaskInside);   // 12-29: into the open flask's gold
        }

        void OnDisable() => ChessFight.Gameplay.FallDistanceRespawn.Uncover(transform);
    }
}
