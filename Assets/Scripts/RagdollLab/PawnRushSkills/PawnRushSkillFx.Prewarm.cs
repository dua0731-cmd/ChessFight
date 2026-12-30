using System.Collections.Generic;
using ChessFight.Game;
using UnityEngine;
using Kit = ChessFight.RagdollLab.SkillInkKit;
using Object = UnityEngine.Object;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// R1052: what this layer makes and draws the first time a skill, a knock-down or an ultimate wants it, handed to the
    /// warm-ups behind a match's loading screen (PawnRushPrewarm in a Pawn Rush round; SwordFightPrewarm takes the
    /// particles here and PrewarmSwordUlts, PawnRushSkillFx.SwordLook.cs). What OnDestroy gives back is made into its own
    /// field, as the effect would make it (DestroyDesignA, DestroySetThree and DestroyUlt free it as before); what an effect
    /// makes anew each time or keeps to itself is stood in for by a copy made the same way, put in the caller's list to
    /// destroy. Nothing is shown, played, timed or started here, and the game's random numbers are left where they were.
    /// </summary>
    public partial class PawnRushSkillFx
    {
        /// <summary>The piece skills' parts, each handed to <paramref name="draw"/> with meshes of the kinds it is drawn on:
        /// the glow and cartoon materials and design A's kit (made in Awake, not drawn yet), the real looks, the set four's
        /// and JY's, the comic props, the lasso, the king's call, the rook's chain, the bishop's rope and stake; stand-ins
        /// for the air, the dust, the arc and JY's white flash, put in <paramref name="made"/>.</summary>
        internal void PrewarmCourse(System.Action<Material, Mesh> draw, List<Object> made)
        {
            if (draw == null || made == null) return;
            var random = Random.state;
            try { PrewarmCourseParts(draw, made); }
            finally { Random.state = random; }
        }

        /// <summary>R1149: what the first new skill's moment made on every screen at once, right after the go (0.2 - 0.3 s; the first
        /// JyStep in the logs of 12-22, on all four PCs), one part a step: its pictures with half of its sounds (made in code,
        /// some 50 s of them), then the other half.</summary>
        internal const int PrewarmSoundSteps = 2;
        internal void PrewarmSounds(int step)
        {
            var random = Random.state;
            try
            {
                if (step == 0) S3Build();
                else UltSoundsBuild();
            }
            finally { Random.state = random; }
        }

        void PrewarmCourseParts(System.Action<Material, Mesh> draw, List<Object> made)
        {
            void Pair(Material m, Mesh mesh)
            {
                if (m != null && mesh != null) draw(m, mesh);
            }
            void Pairs(List<Material> mats, List<Mesh> meshes)
            {
                foreach (var m in mats)
                    foreach (var mesh in meshes) Pair(m, mesh);
            }
            Material Copy(Shader shader)
            {
                if (shader == null) return null;
                var m = new Material(shader) { hideFlags = HideFlags.HideAndDontSave, name = "Pawn Rush warm-up" };
                made.Add(m);
                return m;
            }
            Shader Named(string name, string resource)
            {
                var s = Shader.Find(name);
                return s != null ? s : Resources.Load<Shader>(resource);
            }

            // What a skill makes the first time it wants it, into its own field.
            if (kit != null) EnsureChainMeshes();
            EnsureKingCall();
            var props = new List<Mesh> { meshArrow, meshChainLink, meshChainHook, meshChainHandle, meshChainGrip, RopeKnotMesh() };
            if (kit != null)
            {
                props.AddRange(new[] { S4BrickMesh(), S4CapMesh(), S4CrownMesh(), S4MoundMesh(), S4StarMesh(), S4ShadeMesh() });
                props.AddRange(new[] { S4bBellMesh(), S4bBladeMesh(), S4bFanMesh(), S4bKeyMesh() });
                props.AddRange(new[] { S4cEarMesh(), S4cClaspMesh(), S4cPinMesh(), S4cCylinderMesh(), S4cThroneMesh() });
                props.AddRange(new[] { JyPauseBar(), JyPlayMesh() });
            }
            var comic = new List<Mesh> { CmRockMesh(), CmBladeMesh(), CmHiltMesh(), CmFlaskMesh(), CmCrossMesh(), CmStarMesh(), CmPuddleMesh(), CmCorkMesh() };
            props.AddRange(comic);
            foreach (var (mesh, _) in hookParts) props.Add(mesh);
            foreach (var (mesh, _) in handleParts) props.Add(mesh);
            var stake = new List<Mesh>();
            foreach (var (mesh, _) in stakeParts) stake.Add(mesh);
            props.AddRange(stake);
            props.RemoveAll(m => m == null);

            var lit = new List<Material> { S4IronMaterial(), S4bSickMaterial(), S4cGoldMaterial(), JyGreyMaterial(), RealChipMaterial(), LassoMaterial() };
            if (lassoWhiteMat == null) lassoWhiteMat = LassoTeamMaterial(false);
            if (lassoBlackMat == null) lassoBlackMat = LassoTeamMaterial(true);
            lit.Add(lassoWhiteMat);
            lit.Add(lassoBlackMat);
            // JY's white flash on a frozen piece (made in the moment, SetFourJY.cs): a stand-in made the same way.
            if (LitMaterials.Lit != null)
            {
                var white = LitMaterials.NewLit(Color.white, 0.2f, 0f);
                white.hideFlags = HideFlags.HideAndDontSave;
                white.name = "Pawn Rush warm-up";
                if (white.HasProperty("_EmissionColor"))
                {
                    white.EnableKeyword("_EMISSION");
                    white.SetColor("_EmissionColor", Color.white * 0.8f);
                }
                made.Add(white);
                lit.Add(white);
            }
            lit.RemoveAll(m => m == null);

            // The meshes the glow and cartoon parts are drawn on (Parts.cs, Toon.cs).
            var shapes = new List<Mesh> { meshQuad, meshCylinder, meshSphere, meshBox, meshPuff, meshArrow };
            if (chessMeshes != null) shapes.AddRange(chessMeshes);
            shapes.RemoveAll(m => m == null);
            var round = new List<Mesh> { meshSphere };
            if (kit != null) round.Add(kit.meshBall);
            round.RemoveAll(m => m == null);

            // The glow and cartoon materials (with the board's and the stage's when made), on their meshes.
            var glow = new List<Material>(materials);
            glow.AddRange(new[] { matChess, matChessGold, matChessSilver, matRodBoard });
            glow.RemoveAll(m => m == null);
            Pairs(glow, shapes);

            // Design A's kit on its own meshes and on every prop (a prop is the kit's paint and its ink edge).
            if (kit != null)
            {
                var inks = new List<Material> { kit.matTile, kit.matInk, kit.matLine, kit.matBand, kit.matToon, kit.matBoard, kit.matGloss };
                inks.RemoveAll(m => m == null);
                var kitMeshes = new List<Mesh> { kit.meshQuad, kit.meshPuff, kit.meshBall, kit.meshTorus };
                kitMeshes.RemoveAll(m => m == null);
                Pairs(inks, kitMeshes);
                Pairs(inks, props);
            }

            // The lit ones (iron, ice-blue, gold, grey, chips, hemp, JY's white) on the props and round shapes.
            Pairs(lit, props);
            Pairs(lit, round);

            // The rest, on what each is drawn on.
            var outline = JyOutlineMaterial();
            foreach (var mesh in round) Pair(outline, mesh);
            if (chessMeshes != null && chessMeshes.Length > 0) Pair(outline, chessMeshes[0]);
            var fill = CmFillMaterial();
            foreach (var mesh in comic) Pair(fill, mesh);
            Pair(fill, meshQuad);
            Pair(RealFlashMaterial(), meshQuad);
            Pair(RealSquareMaterial(), meshQuad);
            Pair(matShockShell, meshSphere);
            Pair(matShockRing, meshQuad);
            Pair(matShockRing, meshSphere);
            Pair(matRope, meshRopeKnot);
            Pair(matRope, meshCylinder);
            foreach (var mesh in stake) Pair(matWood, mesh);
            Pair(matWood, meshCylinder);
            Pair(matBeam, meshCylinder);
            Pair(matBeam, meshQuad);

            // Stand-ins for what keeps its material to itself: the air shoved back (SkillAir), the dust (SkillDust), the arc
            // (SkillArc) - plain copies of their shaders, as those make theirs.
            Pair(Copy(Named("ChessFight/Skill Air", "PawnRushSkillFx/SkillAir")), meshSphere);
            Pair(Copy(Named("ChessFight/Skill Dust", "PawnRushSkillFx/SkillDust")), meshQuad);
            Pair(Copy(Named("ChessFight/Skill Arc", "PawnRushSkillFx/SkillArc")), meshQuad);

            // R1227: the real set's own - metal, glass, water, the streaks, the inlay, the tower's ghost, the cloth, the wall's stone.
            if (!RealSet || kit == null) return;
            foreach (var m in new[] { RealMetalMaterial(), RealPolishMaterial(), RealGlassMaterial(), RealSpiritMaterial(), RealClothMaterial() })
            {
                Pair(m, meshSphere);
                Pair(m, meshCylinder);
                foreach (var mesh in comic) Pair(m, mesh);
            }
            foreach (var m in new[] { RealWaterMaterial(), RealInlayMaterial(), RealWispMaterial(false), RealWispMaterial(true), RealWispMaterial(false, true), RealWispMaterial(true, true) })
                Pair(m, meshQuad);
            for (int i = 0; i < 4; i++) Pair(PawnRushRealStone.Wall((i & 1) != 0, (i & 2) != 0), meshBox);
            for (int i = 0; i < 3; i++) Pair(PawnRushRealStone.Band(i), meshBox);
        }

        /// <summary>The layer's particle emitters' looks (sparks stretched, motes and smoke as billboards), for stand-in
        /// particles of the same material and render mode (WarmupDraws.Particles).</summary>
        internal void PrewarmParticles(System.Action<Material, bool> particle)
        {
            if (particle == null) return;
            foreach (var e in new[] { sparks, motes, smoke })
            {
                if (e == null || e.ps == null) continue;
                var r = e.ps.GetComponent<ParticleSystemRenderer>();
                if (r != null && r.sharedMaterial != null) particle(r.sharedMaterial, r.renderMode == ParticleSystemRenderMode.Stretch);
            }
        }

        /// <summary>The knock-down names (CcNamePop: each state's name and "!" in this layer's font at 64, bold, with the ink
        /// edge) made once under <paramref name="holder"/>: their letters put in the font, its material drawn. The caller
        /// destroys the holder. Returns how many.</summary>
        internal int PrewarmWords(Transform holder)
        {
            if (holder == null || font == null) return 0;
            int n = 0;
            foreach (Cc4 kind in System.Enum.GetValues(typeof(Cc4)))
            {
                if (kind == Cc4.None || kind == Cc4.Flop) continue;   // (CcNamePop shows none for these)
                string word = RagdollPawn.CcName(kind);
                if (string.IsNullOrEmpty(word)) continue;
                var text = new Text3D(holder, font, word + "!", Color.white, 1f);
                text.root.localPosition = new Vector3(0f, 0.6f, n * 0.01f);
                n++;
            }
            return n;
        }

        /// <summary>The ultimates' parts as Pawn Rush draws them (the frame, the sky and the dome, the stage's glows, the
        /// board's patches, the bishop's descent, the king's and the queen's holograms, the rook's phantom), made into their
        /// own fields and handed to <paramref name="draw"/>. Returns the key spot's cookie (the soft square), for the
        /// warm-up's own spot light.</summary>
        internal Texture2D PrewarmRushUlts(System.Action<Material, Mesh> draw)
        {
            var random = Random.state;
            try
            {
                BuildUltParts();
                StgBuild();
                BrdBuild();
                HdBuild();
                foreach (bool foe in new[] { false, true })
                {
                    KwHoloMat(foe, false);
                    KwHoloMat(foe, true);
                    for (int kind = 0; kind < 3; kind++) QdHoloMat(foe, kind);
                }
                var ghost = RrGhostMaterial();
                if (draw != null)
                {
                    foreach (var m in materials)
                    {
                        if (m == null) continue;
                        foreach (var mesh in new[] { meshQuad, meshCube, meshSphere, meshCylinder })
                            if (mesh != null) draw(m, mesh);
                    }
                    if (ghost != null && meshSphere != null) draw(ghost, meshSphere);
                }
                return stgTexSoftSquare;
            }
            finally { Random.state = random; }
        }
    }
}
