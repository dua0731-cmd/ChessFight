using System;
using System.Collections;
using UnityEngine;

namespace ChessFight.PawnRush
{
    // The user 12-19 (the east upper ladder's picture): "6번 가기 전 나무 계단이 벽 색이랑 똑같아서 헷갈려 색을 다르게 해".
    // The ladder up to the skylight's floor (pg_g5_east_upper's pg_g5_upper_ladder, and its LOD1 copy) was the honey
    // wood of the passage's plank walls and of the ladder block behind it, so it did not stand out. Its wood is drawn
    // with the dark walnut of the gallery's wainscot instead (PG_Walnut); its iron straps stay. Pictures only. A frame
    // after the dressing, so the LOD1 copies (PortraitGalleryDressing.Lod) are there too.
    public sealed partial class PortraitGalleryDressing
    {
        const string LadderModel = "pg_g5_upper_ladder";
        static readonly Action<PortraitGalleryDressing> DarkLadder = d => d.StartCoroutine(d.PaintLadder());

        IEnumerator PaintLadder()
        {
            yield return null;
            var walnut = Library("PG | walnut");
            if (walnut == null) yield break;
            var wood = Library("PG | wood");
            int n = 0;
            foreach (var r in GetComponentsInChildren<Renderer>(true))
            {
                if (!r.name.StartsWith(LadderModel, StringComparison.Ordinal)) continue;
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                    if (mats[i] != null && (mats[i] == wood || Library(mats[i].name) == wood)) { mats[i] = walnut; n++; }
                r.sharedMaterials = mats;
            }
            Debug.Log("[초상화 회랑] 동쪽 위층 사다리를 짙은 호두나무로 " + n + "곳");
        }
    }

    // The floor words (PortraitGalleryBuilder.FloorWords) drawn with the flag drill yard's one-sided sign text: the
    // font's own material does not test depth, so a word on the floor would show through every floor and wall above
    // and in front of it. Front face only (TextMesh's -z, turned up): from below a word shows nothing.
    public sealed class PortraitGalleryFloorWords : MonoBehaviour
    {
        void Start() => FlagDrillYardText.OneSided(transform);
    }
}
