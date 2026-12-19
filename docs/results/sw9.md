# sw9 (sword): measured, not verified

- Queue note: Sword Fight round 4: backing off when outnumbered or hurt, circling; 3 a side; copy sword_report whole
- Bot code: bot-cloud 9f6afc262649; game build main 8a3d849c.
- Args: --seed 57000 --instances 6 --matches 2 --extra=-botWayPartial
- Run tag on the PC: cq_sw9

**Not run: the bot code did not compile.**

```
ChessFight.BotPlay for the player: 121 sources, exit 1, errors 4, warnings 0
    PawnRushBotRunner.Human.cs(45,21): error CS0173: Type of conditional expression cannot be determined because there is no implicit conversion between 'BotPersona' and '<null>'
    PawnRushBotRunner.Human.cs(101,36): error CS0019: Operator '==' cannot be applied to operands of type 'BotPersona' and '<null>'
    PawnRushBotRunner.Human.cs(218,100): error CS0019: Operator '!=' cannot be applied to operands of type 'BotPersona' and '<null>'
    PawnRushBotRunner.Human.cs(219,57): error CS0019: Operator '!=' cannot be applied to operands of type 'BotPersona' and '<null>'
```
