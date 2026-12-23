using UnityEngine;

namespace ChessFight.Game
{
    // R1135 ⑤ (the user, 2026-12-23: "왼쪽에 동영상 말고 3d로", "스킬을 누르면 카메라가 자연스럽게 움직이고"): a piece of 기물 도감 does its skill
    // where it stands, not in a picture. For that long the page is seen by the show's own camera (RagdollLab/CodexSkillShow),
    // which begins and ends exactly where this one sees the stand; behind it is the same soft hall. Here: what the show has
    // to know of the stand, and this camera seeing nothing meanwhile.
    public sealed partial class LobbyStage
    {
        // The figure on a page's stand, in the world.
        public struct StandView
        {
            public Vector3 Foot;
            public float Facing;    // degrees about the vertical, 0 = +z
            public float Tall;      // feet to top
        }

        Camera theatre;

        /// <summary>The camera the lobby is seen by now.</summary>
        public Camera Seen => theatre != null ? theatre : view;

        /// <summary>What lies behind a page, by the place on the screen (null: no page over the hall).</summary>
        public Material PageSheet => softUp ? softSheet : null;

        /// <summary>What shines on the stand reflects this (null: no hall): a show far off has none of its own.</summary>
        public Texture Reflected => hallRoom;
        public const float ReflectedBy = HallReflectionIntensity;

        public bool OnStand(out StandView stand)
        {
            stand = default;
            if (view == null || standAt == null || showcase == null) return false;
            stand.Foot = transform.TransformPoint(standSpot);
            stand.Facing = showcase.Root.transform.eulerAngles.y;
            stand.Tall = standFigure * standSize * transform.lossyScale.y;
            return true;
        }

        /// <summary>The stand as it is here, `scale` times as big, its top at the parent's middle.</summary>
        public GameObject StandCopy(Transform parent, float scale)
        {
            if (standBody == null) return null;
            var copy = Instantiate(standBody, parent, false);
            copy.name = "Codex stand";
            copy.SetActive(true);
            foreach (var t in copy.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = 0;
            copy.transform.localPosition = Vector3.zero;
            copy.transform.localRotation = Quaternion.identity;
            copy.transform.localScale = standBody.transform.lossyScale * scale;
            return copy;
        }

        /// <summary>From now on `eye` shows the page (null: this stage's own camera again, in this very frame).</summary>
        public void Theatre(Camera eye)
        {
            bool was = theatre != null;
            theatre = eye;
            if (eye != null) return;
            if (covered && !NameScreen.Covers) Uncover();
            // Back on the stand as from a hop; without a sword it waves again.
            if (was && showcase != null) showcaseSince = Time.unscaledTime - .2f;
        }
    }
}
