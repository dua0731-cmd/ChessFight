# Unity garden v33 (R309)

Same files (424 meshes, 4 tracks, 8 bobbers). Zone G builds the v31 section inside an inactive `Royal garden layout` holder, so every `ObstacleMotion` is still at its rest pose: each mesh role with `attach` is reparented with its world pose kept (`SetParent(target, true)`; `A/B` finds child `B` of part `A`), then the holder is switched on. The covered graybox (canal walk, ramp, landings, lock, dyke, tunnels, boat hulls and decks, posts, pads, spin bar bars and hubs, geyser rims and grates, steps, exit, island, every rail and stem) stops drawing and keeps its colliders. Meshes named `V19 | V33 obstacle | …` (the stand-in obstacles: spin bars, geyser rims, shortcut posts, lotus pads, sluice gate panels, boats) get the orange `Garden obstacle placeholder` instead of clay; they are to be replaced by assets. Zone version 35. Rebuild: `build_v33.py`, `export_unity_v33.py`.

# Unity garden v32 (R307)

Same files. Zone G builds main's v31 graybox (`Course01Kit.royalWaterGarden` → `RoyalWaterGardenBuilder.Build`) and lays these models over it. Mesh roles carry `attach`: a drum is reparented to the named `Bobbing platform Pn` with its offset from `PlatformTop(n-1)`. The graybox parts the models cover keep their colliders and stop drawing; the v31 robot arms, gantries and axles are destroyed (the Blender arms swing instead); the garden water's kill volume goes 0.9 m down to the model water (−1.7). The castle collision proxies are not exported (the v31 code walls hold the edge). Zone version 32. Rebuild: `build_v32.py`, `export_unity_v32.py`.

# Unity garden v31 (R296)

Same files and node names as v30, 3.99 M triangles instead of 6.47 M (decimated V19 / V16 meshes). Zone version 27. Rebuild: `build_v31.py`, `export_unity_v31.py`, `check_unity_export_v31.py`.

# Unity garden v30 (R287)

Same files, v30 content (313 meshes, 13 tracks) plus a `parade` take (track = the boat pivot's node, 2111 samples of world pose in Blender coordinates, `forward` in the boat's own frame). Zone version 23. Node names are `GW_` + the first 12 hex digits of the SHA-1 of the Blender name (no longer sort numbers), so adding or removing an object does not rename the others. Rebuild: `build_v30.py`, `export_unity_v30.py`, `check_unity_export_v30.py`. The gate is a box collider; the boat and the arch water never collide. `GardenBoatParade` plays the take from `Time.time` (local only) and hides the boat between tours. The water shader's hull arrays are now `_GardenHull*` with three entries.

# Unity garden v29 (R286)

Same files, v29 content (391 meshes, 13 tracks). Zone version 21. Rebuild: `build_v29.py`, `export_unity_v29.py`, `check_unity_export_v29.py`. The castle walls and corner towers (`V29 | castle …`) keep their own stone, blue roof and gold materials and have no colliders; `V29 | castle collision W/E/N/S` are proxies (MeshCollider, renderer off) on the play edge.

# Unity garden v28 (R285)

Same files, v28 content (527 meshes, 13 tracks). Zone version 20. Rebuild: `build_v28.py`, `export_unity_v28.py`, `check_unity_export_v28.py`. The boat pivots are keyframed (knock at the quay walls); the runtime plays the samples as before.

# Unity garden v27 (R284)

Same files, v27 content (528 meshes, 13 tracks, same 17 `splashes`). Zone version 19. Rebuild: `build_v27.py`, `export_unity_v27.py`, `check_unity_export_v27.py`. The tank water (`V22 | tank water`) gets `PR_GardenWaterShallow` by source name: the tanks are 3 cm deep, so the moat's swell would show their floor. Water colour E; boat rings and the glow of water heaped at a hull have their own properties (`_BoatRingHeight`, `_BoatGlow`).

# Unity garden v26 (R283)

Same files (`RoyalWaterGarden.fbx` / `_Motion.json`), now the v26 content: 528 meshes, 13 tracks, 17 `splashes`. Zone version 18. Rebuild: `build_v26.py`, `export_unity_v26.py` (outlet stone `V26 | spout stone …` = box), `check_unity_export_v26.py`. `V26 | spout shadow …` keeps its near-black colour; `V26 | fall …` gets `PR_GardenFallSheet` by object name. The water shader reads `_GardenLanding*` (renamed from `_GardenSplash*`, 24 entries) and `_GardenBoatInfo`; the fall shader reads `_GardenFoot` and draws after the water.

# Unity garden: fixed file names (R282)

> **R961 (2026-11-30):** `Assets/Resources/PawnRushGarden/` was removed in the size cleanup. The game builds the garden from the `PawnRushGardenConcept` kit and nothing read these models any more. The `.meta` that export scripts used as their template now lives at `ArtSource/Common/ModelImportTemplate.fbx.meta`. Older `.blend` versions (v10 - v32) and the review renders in this folder went too; v33 is the source. To get any of it back: `git checkout 3f06ec13 -- <path>`.

From R282 the garden lives at `Assets/Resources/PawnRushGarden/RoyalWaterGarden.fbx` and `RoyalWaterGarden_Motion.json` (the v25 content, GUIDs kept). Future exports overwrite these two files instead of adding `_v2x` copies, so a pulled scene never points at a deleted model. `export_unity_v25.py` / `check_unity_export_v25.py` already use the fixed names.

# Unity garden v25 (R281)

Unity loads `RoyalWaterGarden_v25.fbx` / `_Motion.json` (483 meshes, 13 tracks). Zone version 16. Rebuild: `build_v25.py`, `export_unity_v25.py` (`colors_type='LINEAR'` keeps the fall data exact), `check_unity_export_v25.py`. Fall meshes carry UV0 (metres) and vertex colour (r across, g lip→landing, b seed, a stream); `GardenWaterLook.ApplyBySource` assigns `PR_GardenFallSheet` by object name. The water shader draws no white foam; boats bend the surface with a Kelvin wake and bow/stern waves.

## v24 (R280)

Unity loads `RoyalWaterGarden_v24.fbx` / `_Motion.json` (474 meshes, 13 tracks, `splashes`, `boats`, `bobbers`). Zone version 15. Rebuild: `build_v24.py` (v23 → v24 .blend, writes `water_interaction_v24.json`), `export_unity_v24.py`, `check_unity_export_v24.py`. The six zigzag platforms keep their Blender drivers (`0.35*(1-cos(2*pi*(frame-1)/180+phase))`), sampled like the other tracks. The water shader's swell is now Gerstner waves with the finite-depth dispersion relation; `GardenWaterInteraction` also feeds the platforms' rims and vertical speeds.

## v23 (R279)

Unity loads `RoyalWaterGarden_v23.fbx` / `_Motion.json` (483 meshes, 15 tracks, plus `splashes` and `boats` for `GardenWaterInteraction`). Zone version 14. Rebuild: `build_v23.py` (v22 → v23 .blend, writes `water_interaction_v23.json`), `export_unity_v23.py`, `check_unity_export_v23.py`. Fall sheets carry UV0 (metres across/along) and UV1 (0..1 across/lip-to-landing) for `PR_GardenFallSheet`; spray bands UV0 for `PR_GardenSpray`. New roles: tank piers and centre spout = box; trees, bushes, flowers, sheets, spray = none. Shaders were syntax-checked with glslang only.

## v22 (R278)

Unity loads `RoyalWaterGarden_v22.fbx` / `_Motion.json` (456 meshes, 15 tracks; the robot pivot/elbow tracks now carry the IK sweep). Zone version 13. Rebuild: `build_v22.py` (v21 → v22 .blend), `export_unity_v22.py`, `check_unity_export_v22.py`. New roles: `V22 | reservoir … spout` = box; knuckles, shoulder hinges and tank water = none. Unity clay covers `V22` names except water. Water uses `Assets/Art/PawnRushMap/Shaders/PR_GardenClearWater.shader` through `Resources/PR_GardenWater.mat` (needs the URP depth and opaque textures, both on); `PR_GardenWaterfall` now refracts too. Shaders were not compiled here.

## v21 (R277)

R277 replaces the v20 export with `RoyalWaterGarden_v21.fbx` and `RoyalWaterGarden_v21_Motion.json` (444 meshes, same 15 tracks); zone version 12. Rebuild: `blender --background --python build_v21.py` (v20 → v21 .blend), then `export_unity_v21.py` and `check_unity_export_v21.py`. Collider roles: the decorative plaza and repaired pavement are `none`; `V21 | plaza collision proxy` is `proxy` (MeshCollider, renderer disabled in Unity); entry piers/coping/posts are `box`; trees are decoration only. Unity clay applies to `V1*`, `V20*` and `V21*` except the trees, which keep their trunk/leaf material colours. Unity was not connected: rendering, collision feel and performance remain unverified.

The v20 notes below are historical; the v20 FBX/motion files were removed from Resources (the v20 `.blend` remains).

## v20 (R276)

Pull `seoungtest` including Git LFS files. Open `Assets/Scenes/SeoungTest/SeoungTest_PawnRush.unity`, run **ChessFight > SeoungTest > Build Pawn Rush Test Scene**, then Play. Zone G is the royal garden beside the library; `]` selects the next zone. Zone version 11 also rebuilds an older saved layout on Play.

The course loads `Resources/PawnRushGarden/RoyalWaterGarden_v20.fbx` and `RoyalWaterGarden_v20_Motion.json`: 418 visible mesh objects and 15 sampled motion tracks, 721 samples at 30 Hz over a 24-second loop. `SampledGardenMotion` interpolates poses from `ObstacleClock.Now` in the physics step. Kinematic moving roots expose `IMovingSurface` point velocity and delta rotation for riders. Source rest poses and references are serialized, so an editor-built scene retains the setup after reload. Fixed pillars and decorative meshes do not receive animation.

Blender (x,y,z) maps to zone (x,z,y), using the existing 180-degree model pivot. Sampled rotation is applied as a reflected world-space delta to the FBX rest pose, preserving imported mesh-axis transforms. The supplied assets and derived structures use untextured clay; water/falls use the existing URP water and garden waterfall shaders. Ground modules get box colliders; the sloped ramp, open arch, plaza, rotor and moving detailed models use mesh colliders. The upper reservoir fall trigger follows the raised water level.

The Blender sky, lighting/compositor finish, distant mountains/clouds and curve-only foam strands are not exported into the shared multi-zone test scene. Unity uses the test scene's lighting and sky; water geometry is static and its shader animates the surface. This is a Unity view/play-test integration, not final collision or performance tuning. Test boarding, rotor/arm contacts, robot mechanical clearances and frame rate in Unity before treating this as gameplay-ready.

Checks: Core 133 passed (.NET 10); Blender FBX reimport recovered all 418 mesh IDs and 15 motion IDs, normalized quaternions, continuous loop endpoints. Non-water bounds differ by at most about 0.000009 m; water differs by up to 0.1 m because Blender morph waves are replaced by Unity shader animation. Shared-mesh FBX material-slot warnings are covered by the explicit Unity clay override. No Unity Editor was connected here: Unity C#/shader compilation, scene import, rendering, player interaction and Steam tests remain unverified.

Re-export with Blender 5.2: `blender --background --python ArtSource/PawnRush/Garden/export_unity_v20.py`; run `check_unity_export.py` with the same method for the FBX/data audit. Do not enable imported FBX clips over the sampled motion driver.
