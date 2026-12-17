# Notes on "Make the best AI stylized 3D MAPS for Roblox or any game" (YorusDevs, 2026-11-24, 10:26)

https://www.youtube.com/watch?v=uwIY2SN4zoI (JY sent it on 2026-11-25: "유용해 보이는데 우리 프로젝트에 활용 가능한지는 모르겠어").
Source of these notes: the video's own transcript panel and its 127 preview frames (C:\cf-art\ref_video\yorus). My summary, not a copy.

## What they did
A whole FPS map (a desert town, 15 buildings, every room enterable) in a soft anime watercolour look, made by an AI
(Fable 5.2, Opus 5.5) through Blender Python, then moved into Roblox.
1. **Concept art first.** One AI-generated concept picture; everything after is measured against it.
2. **Plan before pretty.** The map on a grid, built as grey boxes, played by bots; routes timed and lanes moved until fair.
3. **Every piece is a recipe.** A small program per wall, window, door, roof or prop: one half builds the shape in Blender,
   the other half paints it. Two to four minutes a piece; out come the shape, its painting and a lighter version for low
   graphics. If it looks off, fix the recipe and run it again. 183 pieces, all closed solids.
4. **Buildings are recipes too.** They place kit pieces on the grid, storey by storey. Each building has a job and its own
   footprint (an L, a U, an H, a ring, a broken corner). Three passes: first try, maximum effort, match the concept.
5. **The look, as written rules ("paint kit").** The AI measured the concept's colours and matched them, then:
   - one colour family per material;
   - each wall starts as one flat colour;
   - a few long, wide strokes on top, soft at both ends, all leaning the same way, each only one small step lighter or
     darker than what is under it (never a big jump);
   - each wall gets its own mix, so a street reads as one painting and not as one picture repeated;
   - the accent colour lives mostly in one place (a band at the wall's foot);
   - shadows are never painted (the game's sun makes them); only where light cannot reach, a touch of lavender, never grey;
   - two glazes over everything: a pale one that stays on edges that stick out, a dark one that settles in corners.
6. **Light set to match.** Shade outdoors is lavender blue, shade under a roof a warm lavender; the sun a little dimmer than
   normal so pale walls do not burn to white; lamps really light and cast shadows; everything matte ("zero shine": shine
   reads as plastic).
7. **The test.** Put the piece beside the concept art: could the same artist have painted both on the same day?
8. **Brushing.** Textures are painted by a brush engine of their own: the AI writes every stroke as numbers (start, length,
   angle, width, colour) and the engine lays it like a flat brush with bristle strands. Thousands of strokes a wall.
   Their rule: no noise, no gradients, no generated textures.
9. **Dressing.** Each room by what it is for; a rug, a lantern, groups of three to five things; always a clear lane to run;
   cover the same for both teams; small things vanish on low graphics.
10. **The edge of the map.** A wall round the town, a sky painted as one picture and cut into six cube faces, twelve painted
    backdrops standing like theatre flats, and moving sand in front of the empty space.
11. **Everything breaks.** A box map under the paint; each painted piece is tied to a box with health. (Not for us.)

## What applies to ChessFight
- **The paint rules answer what JY rejected before.** Our fake brush shader, the filtered textures and the noise tricks
  were thrown out (see memory graphics-no-modeling-material-first). Here the paint is real strokes in the texture, under
  strict rules, with physical light left alone. The principles fit our concept art too, even where we want no visible
  strokes: measured palette, one colour family a material, variation in small steps, edge and corner glazes, no painted
  shadows, coloured shade (our concept's shade measured blue-violet, #6e6877), matte surfaces, a sun dim enough to keep
  pale stone from burning out.
- **It fits "upgrade the existing game".** The game's maps are already built by code from a small family of materials
  (the PR_Mid_/PR_Late_ swatches). Repainting those materials by such rules changes the look of every map without
  touching a layout: a candidate for the "cartoon, a little real" style JY is weighing, and the opposite of the
  realism layers being rolled back (surface detail sets, relief, gloss, reflections).
- **Recipes for architecture, generators for props.** Our test showed picture-to-3D gives charming props (the statue) but
  no walls, arches or floors. Their kit of code-built wall pieces with painted textures is the missing half. Hybrid:
  Tripo for hero and organic props, recipes for the modular architecture (exact sizes, low-poly, collision-friendly).
- **Painted sky and flat backdrops** for far castle towers and hills: cheap, and right for a cartoon look.
- **Lighting**: lavender shade instead of grey, a dimmer sun, matte floors. Worth trying on the halls too (our hall rigs
  polish the floors to 0.75-0.85 gloss, which may be part of what reads as too real).
- **Dressing rules** (groups of three to five, a clear lane, the same cover for both teams) fit our two-lane halls.

## What does not carry over as is
- Their look is flat watercolour anime; our concept art is a soft 3D-animation render with smooth shading. Visible brush
  strokes would move our style; whether JY wants that is a look decision (test both on one wall).
- Their brush engine is their own tool. We would need our own stroke painter (a small Python rasteriser) or prompt-painted
  textures; they advise against generated textures because they do not stay consistent.
- "No 3D generator" was their choice; ours gave good hero props in minutes.
- The grey-box and bot testing and the destruction are level design and gameplay, not our graphics question.
