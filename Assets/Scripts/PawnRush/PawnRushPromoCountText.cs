using ChessFight.Network;
using UnityEngine;

namespace ChessFight.PawnRush
{
    // 12-05 fun test (PawnRushPromoFun, builder 3): the promotions left, small, over the pad - "남은 승격 2" and under it
    // "팀 3/5명 승격", "고르는 중", or "이 방 몫 끝" / "승격 다 했어요". Only while the count plays (else nothing shows). Every
    // PC works it out from its own runner list and pads (a client may be a state behind the host).
    //
    // The pad's own label was hidden in the palace rooms because a text mesh shows through walls: this one is hidden
    // past ShowWithin metres and while a wall stands between it and the camera (a ray four times a second).
    public sealed class PawnRushPromoCountText : MonoBehaviour
    {
        public static float ShowWithin = 14f, Height = 2.75f, LetterHeight = 0.32f;

        StationPromotion pad;
        TextMesh text;
        float nextLook;
        bool seen;

        public static void Attach(StationPromotion pad)
        {
            if (pad == null || pad.GetComponent<PawnRushPromoCountText>() != null) return;
            var view = pad.gameObject.AddComponent<PawnRushPromoCountText>();
            view.pad = pad;
        }

        void Start()
        {
            text = Arena.Text(transform, "Promotion count (fun test)", new Vector3(0f, Height, 0f), LetterHeight, new Color(1f, .93f, .6f));
            text.text = "";
            text.gameObject.SetActive(false);
        }

        void LateUpdate()
        {
            if (text == null || pad == null || pad.Station == null) return;
            bool counting = PawnRushPromoTeam.Counts(pad);
            var cam = Camera.main;
            if (counting && cam != null && Time.time >= nextLook)
            {
                nextLook = Time.time + .25f;
                Vector3 from = cam.transform.position, to = text.transform.position;
                seen = (to - from).sqrMagnitude <= ShowWithin * ShowWithin
                       && !(Physics.Linecast(from, to, out var hit, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) && hit.rigidbody == null);
            }
            bool show = counting && cam != null && seen;
            if (text.gameObject.activeSelf != show) text.gameObject.SetActive(show);
            if (!show) return;
            string now = Words();
            if (text.text != now) text.text = now;
            text.transform.rotation = Quaternion.LookRotation(text.transform.position - cam.transform.position, Vector3.up);
        }

        string Words()
        {
            int team = pad.Station.Team, quota = PawnRushPromoTeam.Quota(team), taken = PawnRushPromoTeam.Taken(team);
            // (12-05 merge: in the player's language, as the pad's own label - StationPromotion.)
            string under = "\n<size=40>" + Loc.F("팀 {1}명 중 {0}명 승격", Mathf.Min(taken, quota), quota) + "</size>";
            if (pad.Choosing != null) return Loc.T("고르는 중") + under;
            int left = PawnRushPromoTeam.Left(pad);
            if (left > 0) return Loc.F("남은 승격 {0}", left) + under;
            return Loc.T(taken >= quota ? "승격 다 했어요" : "이 방 몫은 끝, 다음 방에서") + under;
        }
    }
}
