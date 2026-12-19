# The way planner (bots, 2026-12-17): the spec

Step 1 of the plan in `reports/approach_check_1217.md`: a general platform-to-platform planner in time, for every race map.
Flag `-botWay` (needs `-botEyes`). Off: everything as before. Bot files only; no game code, nothing keyed to a map's name.

Pass bar: the garden at 90 % or more of the bots crossing by themselves (`unaided.py`; a runner rescue is a failure) and at
most 2 boat falls a practised bot; two of the other four maps at 50 % or more by themselves.

## The idea: a timetable

People cross moving platforms the way they change buses: which one comes when, where does it go, what do I change to. The
eyes (`BotEyes`) already know where every exact mover will be. The planner turns that into a shared timetable once, and each
bot only looks up its next change.

1. **The map** (`WayMap.cs`, one a section, shared by the bots). The course's own floor as nodes 0.25 m apart (several levels
   at one place are several nodes), found by flooding from the route and the checkpoints; which have no room to stand; how far
   each is from a drop; how to get from one to the next: walk, step off, jump up, jump or jump-and-dive over a gap.
2. **Decks** (`WayDecks.cs`). Every mover with a top that is level at least a fifth of the time is a deck: a small floor map in
   the mover's own frame, read with rays off its own colliders. Take-off spots near its edges.
3. **The timetable** (`WayDecks.cs`). For every 0.1 s of the next 40 s: which hop works (from a floor spot or a deck spot, to
   which deck or floor spot, by a step, a jump or a dive), from the exact poses. Extended by 0.1 s every 0.1 s.
4. **Time to go** . For every floor node the seconds to the section's end (Dijkstra backwards); for every deck spot and moment
   the seconds to the end from there (backwards through the timetable). So a platform off the route - the observatory's orbit
   rings - is found by itself.
5. **Dangers on the floor** (`WayOcc.cs`). For every node a 128-bit mask of the next 12.8 s: would a standing pawn be hit in
   that 0.1 s? One mask for things a jump clears, one for the rest. Filled from the movers' poses and from the danger
   adapters (`WayDanger.cs`).
6. **A bot's plan** (`WayPilot.cs`, every 0.2 s or so): a search over nodes and their safe intervals (SIPP) from where it
   stands, towards falling time-to-go, with the timetable's boardings as goals; on a deck, the best next change. Then it
   walks the path on its schedule, waits where the path waits, takes the run-up, jumps, steers in the air, settles, plans
   again.

## Dangers (`WayDanger.cs`, adapters in `WayDangers.*.cs`)

The eyes follow every `Obstacle` and `ObstacleMotion` exactly. What they cannot see: things with no collider (a wind, a shock
ring, a hot spot, a meteor), and scripts that are neither class though their law is a plain function of the obstacle clock
(`PendulumSwing`, `KnightCavalryCharge`, `RoamingCarriage`...). Each such kind gets one adapter, for the obstacle kind, never for a map.

- `Mark(into, t, half)`: what is dangerous at some moment of [t - half, t + half], for a rhythm anyone can learn.
- `Fresh(now)` / `MarkFresh` / `FreshUntil`: what nobody can know before its warning. An adapter must not tell a bot about a
  meteor before its ring shows.
- The marks are the danger's own size; the taker adds the pawn's body.
- `low = true` only when a pawn in a jump (feet 0.6 m or more up) is really safe in the game's own test.
- The law is read from the game's code (public methods, or reflection into private fields) - never typed in again as numbers
  when the component holds them.

## Verbs (`WayVerb.cs`, later)

What walking, jumping, diving and riding cannot do: climbing a wall, holding a wheel's handle, swinging on a rope, pushing a
gate open. Each is a link in the map (from a floor spot to a floor spot, so many seconds) and a small controller that carries it out.

## Person limits (step 2)

Nothing here is tuned to people yet: the reaction, the timing noise, the margin and the lookahead are the persona's and are
used as before (`people_fit.txt`).
