using System.Collections.Generic;
using ChessFight.Network;
using UnityEngine;
using UnityEngine.UIElements;

namespace ChessFight.Game
{
    // R1135: the pictures on the cards of 꾸미기, 도전과제 and 기물 도감 - the game's own models (the user 2026-12-22 of the painted
    // ones: "인 게임 이미지가 아닌 화면에 안그려지는 이미지"), photographed in the Editor (PawnRushEditor/GoodsBake) and kept as files, so
    // that a page of them costs a weak PC nothing. Take them again when a model or an emote changes. A spray's card is the very
    // picture it leaves on the ground.
    public static class GoodsPictures
    {
        public const string Folder = "Menu/Goods/";
        static readonly Dictionary<string, Texture2D> kept = new Dictionary<string, Texture2D>();
        static readonly HashSet<string> coming = new HashSet<string>();

        public static string FileOf(int item) => "Item_" + item;
        public static string FileOf(PieceKind kind, int team) => kind + (team == 1 ? "_Black" : "_White");

        /// <summary>The picture of an item as the element's background.</summary>
        public static void Put(VisualElement element, int item)
        {
            bool spray = CourtInventory.Kind(item) == CourtInventory.Spray;
            element.EnableInClassList("goods-spray", spray);
            Put(element, FileOf(item), spray ? CourtCloset.SprayPicture(item) : null);
        }

        /// <summary>A piece's (team 0 white, 1 black).</summary>
        public static void PutPiece(VisualElement element, PieceKind kind, int team) => Put(element, FileOf(kind, team), null);

        static void Put(VisualElement element, string file, Texture2D picture)
        {
            if (Equals(element.userData, file)) return;
            element.userData = file;
            if (picture == null) picture = Load(file);
            element.style.backgroundImage = picture != null ? new StyleBackground(picture) : new StyleBackground(StyleKeyword.None);
        }

        /// <summary>An item's picture for the match's own drawing (the emote wheel, R1220).</summary>
        public static Texture2D Of(int item) => Load(FileOf(item));

        static Texture2D Load(string file)
        {
            if (kept.TryGetValue(file, out var picture) && picture != null) return picture;
            return kept[file] = Resources.Load<Texture2D>(Folder + file);
        }

        /// <summary>Reads an item's picture ahead, beside the game (the shop's next page).</summary>
        public static void Ahead(int item)
        {
            if (CourtInventory.Kind(item) < 0 || CourtInventory.Kind(item) == CourtInventory.Spray) return;
            string file = FileOf(item);
            if ((kept.TryGetValue(file, out var had) && had != null) || !coming.Add(file)) return;
            var asked = Resources.LoadAsync<Texture2D>(Folder + file);
            asked.completed += _ => { coming.Remove(file); kept[file] = asked.asset as Texture2D; };
        }
    }
}
