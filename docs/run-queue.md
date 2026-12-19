# Run queue

This file is owned by the cloud task; the Windows PC only reads it. The protocol is in `docs/bot-status.md`
section 7.

## How a line works

- Format: `- <id> | sweep or match | <args> | <note>`.
- Batches run top to bottom.
- A batch is done when `docs/results/<id>.md` exists.
- To run a batch again, give it a new id.

## Queue

- r11-mr16 | match | --batches 2 --seed 46000 | round 11 check (7786db6c): banquet rope-early, wardrobe trunk doors and robes, net_rebase
- r11-s20 | sweep | --drafts --seed 22000 | round 11, every section and mini-game; copy the scoreboard's new last section "Why bots stood still" into the results file whole
- r11-mr17 | match | --batches 1 --seed 47000 | rescue causes for the carriage yard plaza, kitchen and banquet: copy the report's new last section "Why bots stood still" (Tools/BotPlay/why_stuck.py, now printed by gametest_report.py and scoreboard.py) into the results file whole
