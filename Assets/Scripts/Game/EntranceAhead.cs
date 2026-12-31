using System.Collections.Generic;
using ChessFight.Network;
using UnityEngine;

namespace ChessFight.Game
{
    /// <summary>
    /// R1236 (the 12-29 test film: the piece pick stood with an empty stage and five empty cards): what Sword Fight's entrance
    /// screen shows and sounds - the five pieces' swords, this PC's own and its players' skins, the entrances' sounds - asked for
    /// before the match scene. The scene is held from switching on while the pick runs, and Unity starts nothing asked for in the
    /// background after a held scene until that scene switches on: asked for by the screen itself, they came once it was over.
    /// MatchLoader.Begin asks, SwordModels and the screen's sounds look here first, MatchLoader.Finish lets go.
    /// </summary>
    public static class EntranceAhead
    {
        static readonly Dictionary<string, ResourceRequest> asked = new Dictionary<string, ResourceRequest>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() => asked.Clear();

        /// <summary>Before the scene's own load starts. `looks`: what each player of the match wears (CourtInventory).</summary>
        public static void Ask(IEnumerable<int> looks)
        {
            Clear();
            foreach (var piece in SwordMatchRules.Pickable) Model(SwordModels.Path(piece, -1));
            foreach (int look in looks)
                foreach (var piece in SwordMatchRules.Pickable) Model(SwordModels.Path(piece, CourtInventory.SwordOf(look, piece)));
            foreach (string path in LoadingScreenView.EntranceSounds)
                if (!asked.ContainsKey(path)) asked[path] = Resources.LoadAsync<AudioClip>(path);
        }

        static void Model(string path)
        {
            if (!asked.ContainsKey(path)) asked[path] = Resources.LoadAsync<GameObject>(path);
        }

        public static bool TryGet(string path, out ResourceRequest request) => asked.TryGetValue(path, out request);

        public static void Clear() => asked.Clear();
    }
}
