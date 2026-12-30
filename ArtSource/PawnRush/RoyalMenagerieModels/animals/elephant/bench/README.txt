The elephants outside Unity (2026-12-25, R1121). The game's own three sources - RoyalMenagerieTimes / Movers / Dressing
.Elephants.cs - compiled with a small stand-in for UnityEngine (Shim.cs) and a scene of the board with stand-in pawns (Main.cs),
the model and its clips read from RM_A_Elephant.fbx. Seconds instead of the minutes a Unity run takes: feet, bones, rests and the
catch rate measured, contact sheets drawn. It is not Unity: no physics, no real pawn, no crowd skinning. What it says is checked
again by Tools/Run-RoyalMenagerie.ps1 -Play (RM_ELE_FILM=<pictures a second>).

Work in a copy of this folder outside the repository (it writes ele.bin, *.dll, o/).
  blender -b -P export.py -- <RM_A_Elephant.fbx> <its base colour .png> ele.bin
  bash build.sh new [<repository>]           compiles into new.dll (Unity's own Roslyn and .NET; the paths are in build.sh)
  bash all.sh new 1                          rest, follow, behind, across, miss, each from three clocks: metres, slides, bones
  bash xc.sh new                             1,800 pawns across the board, six at a time: how many are caught
  bash run.sh new cross rounds=300 unity=1 window=14 clock=.33   as Unity's crossing check starts and stops (its clock is always 0)
  bash six.sh new 24                         six pawns crossing, posed, 24 times: the worst of every number and where it was
  bash w.sh old new                          the same at 120 Hz and 120 frames a second: one-frame steps that 60 frames hide
  bash run.sh new s=behind clock=1511.3 dur=16 out=o/F film=10 t0=5 t1=9 cols=8 rows=5 w=240 h=170 view=side
      s= rest | follow | behind | across | empty | miss | six (seed=)      view= over | fix | side | low | top (az= dist=)
  python jump.py o/<run>.csv 120 8           the feet's sharpest changes of speed
  bash var.sh h15 HomeIn=1.5 DodgeT=3        the same with other numbers, built as h15 (2026-12-28)
  bash sweep.sh 300 new h15                  how many of each kind of player are caught, build by build: seconds for several
      kinds= sprint run good | late (reacts late) jump (hops all the way) dive ldive (dives aside from a red ring, late) spam
      (dives on end, straight across) fence (along the fence)

NetStub.cs stands in for what the game's HuntingElephant has from RoyalMenagerieNet.Elephants.cs since 2026-12-26 (the host's
word, another PC's slip): without it the bench no longer compiled.

It writes only the bones some clip of the graph moves, as Unity does (an unchanging curve is dropped on import). It did not at
first: the shoulders and spine_01, which no clip left in the graph turns, kept every frame's turn in Unity and the body folded up
in seconds, while the bench showed it standing (ElephantMotion.added puts those bones back now). CURVES=1 lists such bones.

The five calm scenes looked right while six real pawns in Unity still threw the trunk's tip to 20 m/s: it changed its mind between
two of them. Look at six.sh and w.sh before saying a motion is smooth.
The bench has no ragdolls: a caught pawn's neck hangs still in the coil here and swings 25 cm in Unity (ElephantMotion.Follow...).
