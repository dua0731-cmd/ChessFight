export const meta = {
  name: 'royal-vault-v4-design-review',
  description: 'Three read-only reviewers check the Royal Vault v4 harder-level design: fun and flow, rules and physics, build fit',
  phases: [{ title: 'Review', detail: 'fun and flow, rules and physics, build fit' }],
}

const COMMON = `You are reviewing a level-design proposal for ChessFight's Pawn Rush (Unity 6000.3.11f1; a 6v6 ragdoll race of chess pawns; repo C:\\유니티\\ChessFight). The section is the Royal Vault (왕실 금고실), a late-obstacle draft. The user said the current vault is far too easy and asked for a deeper level design that raises difficulty, borrowing good ideas from a course plan PDF but keeping the project's own generation rules.

Read:
- The proposal: Docs/PawnRush/PAWN_RUSH_ROYAL_VAULT_LEVEL_v4.md (Korean). It builds on the current spec Docs/PawnRush/PAWN_RUSH_ROYAL_VAULT_SPEC_v3.md and on a planned layout change called c4 described in Docs/PawnRush/PAWN_RUSH_ROYAL_VAULT_REWORK_NOTES.md section 7 (read sections 3-7 of that notes file for measured bot results and known review findings).
- The PDF's text (extracted): Docs/PawnRush/Checks/RoyalVaultRework_2026-11-25/v4/course_plan_pdf_text.txt (only its course concepts matter; its numbers are NOT our rules).
- Numbers and movement: Assets/Scripts/Core/RoyalVaultRules.cs (jump up 4.9 m/s, rise gravity x1.4, fall x1.61, apex 0.874 m, +0.5 m rise reachable at a run over 1.44 m; climbing 1.2 m/s, 8 s stamina, rook x0.7; belts at most 1.5 m/s backward, R518), the feasibility script Docs/PawnRush/Checks/RoyalVaultRework_2026-11-25/v4/v4_check.py, and Docs/Environment/PITFALLS.md (#90-#107 for this kind of work).
- Existing components the proposal relies on: Assets/Scripts/PawnRush/VaultMover.cs, VaultPlate.cs, VaultBeltSurface.cs, VaultDrawerPunch.cs, YardImpact.cs (incl. shoveThrough, ghost/let-through), RollingSpawner.cs, Assets/Scripts/Core/SeededSchedule.cs, Assets/Scripts/Gameplay/Obstacles/Pendulum.cs, Oscillator.cs, Obstacle.cs (IMovingSurface), and the builder partials Assets/Scripts/PawnRush/RoyalVaultBuilder*.cs.

Rules: read-only. Do not edit, create or delete anything under C:\\유니티\\ChessFight; no git commands that change anything; do not run Unity or the Tools/*.ps1 scripts. You may run small Python or C# calculations in a folder of your own under %TEMP%\\RoyalVaultReview\\<your label>\\ (create it).

Return at most 10 issues, most important first. Each issue: the proposal section (e.g. 4.1), severity (must-fix / should-fix / idea), what is wrong or risky with a concrete reason or number, and the fix. Then 2-4 sentences of overall verdict. Be concrete and short; no praise.`

const LENSES = [
  { key: 'fun', prompt: `

YOUR LENS: fun, flow and the user's taste. Does every section read at a glance and fit a royal vault and chess? Is the difficulty curve right for a late, hard slot (tension and rest alternating, a climax at the end)? Where would 12 ragdolls at once make it frustrating rather than funny (bottlenecks, unavoidable chains of falls, waiting with nothing to do)? Is any section a near-copy of another (the same decision twice)? Are there better ideas in the PDF's six courses for the same goal that the proposal missed or rejected too quickly? Is the safe/risky character of each fork kept (risky = short and hard, safe = long and reliable)? The user's principles are summarised in Docs/PawnRush/Checks/RoyalVaultRework_2026-11-25/design/08_read_concept-and-taste.md (part B).` },
  { key: 'physics', prompt: `

YOUR LENS: rules and physics. Recompute what you can. Hydraulic coin stacks: are the hop windows and the 'next stack too high' cases right with the moving take-off and landing (the take-off stack's velocity, the 0.57 s flight), and can a body be crushed or flung between a rising stack and anything? The gold key pendulum: speed, sweep geometry against the stacks and lanes, hit shell lead time at 120 Hz, fling risk. The conveyor under the lifting bars: pins under a bar, a waiting body drifting into a bar or a door leaf. The hammer knock-off: does a sideways push actually clear a 6 m unrailed walkway from any position, and what about bodies in the rest cell? The chess trap board: is there always a crossing path, can a body be trapped (standing on a closing tile's hinge, falling bodies caught by a closing tile), are rank 1/8 safe, is 1.5 m the right tile size for the jump numbers, fall detection under the board. Also: every new pit has a kill volume, motion stays a pure function of ObstacleClock (no state-driven parts), checkpoints and stuck-back (D12) still behave.` },
  { key: 'build', prompt: `

YOUR LENS: build fit and cost in this codebase. For each new or changed device, which existing component carries it (and does it really support what is needed: vertical VaultMover travel carrying riders, a Pendulum or VaultMover rotation with a YardImpact shell, VaultBeltSurface on the low path under bars that are VaultMovers, RollingSpawner on a flat 12 m gallery with two lanes and its schedule rules, 48 hinged board tiles as VaultMovers driven by a pattern function)? What must change in RoyalVaultRules, the Core tests, the builder partials, RoyalVaultValidation (E/P checks) and RoyalVaultBotTest (controllers, acceptance lines)? What is missing from the proposal's build order, what is risky to build, and what would you cut or simplify to get most of the difficulty for the least risk? Estimate the relative size of each piece of work.` },
]

phase('Review')
const results = await parallel(LENSES.map(l => () => agent(COMMON + l.prompt, { label: 'review:' + l.key, phase: 'Review' })))
return LENSES.map((l, i) => ({ lens: l.key, text: results[i] }))
