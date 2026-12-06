# 12-06 Sword Fight board drop sounds — takes

User 12-06: "소드파이트에서 2분 후에 판이 떨어지는 효과를 교체하고 사운드를 넣어줘" → asked: "지금 있는 시스템에서 더 잘보이게
효과를 넣어줘"; sounds at "예고(유령 등장·흔들림)" and "칸이 떨어지는 순간". Nothing sounded with the ghost passes before.

ElevenLabs flow "소드 파이트 판 낙하 소리 시안 (예고 · 낙하)" (`lyiuv6loSvLWvZTC3Qr8`), model `eleven_text_to_sound_v2`,
prompt influence 0.3 (default), 4 takes per direction, 16 takes ≈ 267 credits. Takes: `raw/<WA|WB|DA|DB>_<1-4>.mp3`.
`measure.py` → `report.json` (peak, onset, hit, tail, length); `page.py` + `page_template.html` → the listening page
https://claude.ai/artifact/VwRPjhQKi6FN7obNsZ6xFi (a strip of the board plays one pass with the game's timing; pick a
warning and a drop and hear them in sequence). The AI cannot listen: the user picks.

| | moment | direction | prompt |
|---|---|---|---|
| WA | 예고 | 유령 휙 + 낮은 울림 | Eerie ghostly whoosh swelling in, a low airy rising hum with a faint magical shimmer, building tension for 1.5 seconds, no voice, no music |
| WB | 예고 | 나무 삐걱 · 덜덜 | Thick wooden board trembling and creaking under strain, wooden groan with rattling and a rising low rumble, 1.5 seconds, close-mic, no voice, no music |
| DA | 낙하 | 나무 딱 + 휙 | Heavy wooden block cracking loose and dropping away, sharp wooden snap followed by a short falling whoosh, punchy game sound, short tail, no voice, no music |
| DB | 낙하 | 나무 쿵 + 와르르 | Chunky wooden floor tiles giving way all at once, deep hollow wooden thunk with a clattering rattle, playful party game impact, short tail, no voice, no music |

Numbers: the warning sound starts as the ghost fades in, 1.85 s before the drop. WB_1 (2.0 s, builds to 1.38 s) and WB_2
(3.0 s, peaks at 1.6 s, quiet) rise into the drop; the WA takes are 1 s or less (WA_1 0.48 s and quiet). The drop sound
must hit at once: DA_1 (25 ms) and DA_4 (50 ms) do; DA_2 hits at 1.7 s, DA_3 at 0.5 s; the DB takes have 0.3–0.7 s of
lead-in (the game cuts quiet lead-ins, Prepare) and DB_2 is 5 s long and quiet.

**User pick 12-06: WB_2 + DB_2** ("유령 기물은 빼주고 소리랑 나무 삐꺽 wb2랑 db2로 넣어줘") → `bake.py` →
`Assets/Resources/SwordFightSkillSfx/BoardWarn.wav`, `BoardDrop.wav`. DB_2's quiet first 0.669 s is cut (as the game's
loading would) and waited instead (`SwordFightMatch.DropLead` 0.67): its big thunk lands with the squares on the desk, as
on the page. (Before the pick the game had WB_1 + DA_1, chosen by the numbers only.)

## 2차 (12-06)

User: "음 뭔가 덜덜 떨리는 소리가 아쉬워 좀 더 크고 떨어질 때 멋있는 소리가 있었으면 좋겠어" → BoardWarn Level 0.75 → 1.2,
and 16 more takes in the same flow (≈ 267 credits), on the same page above the first round:

| | moment | direction | prompt |
|---|---|---|---|
| WC | 예고 | 나무판 격하게 덜덜 + 땅울림 | Heavy wooden platform violently shaking and rattling, loud intense wooden clatter and creaking over a deep rising earthquake rumble, building for 2 seconds, no voice, no music |
| WD | 예고 | 나무 블록 빠르게 덜덜덜 | Thick wooden blocks rattling hard in their frame, loud fast wooden knocking and chattering getting faster and louder, tense build-up, 2 seconds, close-mic, no voice, no music |
| DC | 낙하 | 쩍 갈라짐 + 묵직한 쾅 | Massive wooden floor section breaking away, loud splintering crack into a deep booming impact, debris whoosh falling away, epic game impact, short tail, no voice, no music |
| DD | 낙하 | 시네마틱 쾅 + 저음 | Cinematic trailer hit, a heavy wooden slab snapping and collapsing with a huge bass boom and rumbling debris, powerful and dramatic, short tail, no voice, no music |

Numbers: every warning take but WC_3 (2 s) is 1 s long, so it would end before the drop: the page starts a take shorter
than 1.85 s late so it ends at the drop, and the game must do the same (`WarnLead` = the take's length). DC_1, DC_4 and
DD_4 are 0.48 s; DD_4 is very quiet (−21.8 dB); DC_3 is 6 s; DD_1 has 0.31 s of lead-in.

**User pick 12-06: WC_3 + DC_2** ("wc3 dc2 해서 사운드를 좀 크게 해서 자연스럽게 해") → `bake.py` (now its defaults; the
warning eases in over 60 ms: WC_3 starts at full rattle). Neither has a quiet lead-in. WC_3 is loudest for its first 0.9 s
and dies away by 1.5 s, so it starts as the squares start to glow (`WarnLead` 1.5) and fades into the drop; DC_2's crack
and boom hit within 25 ms, so it plays as the squares give way (`DropLead` 0). Louder: both clips are matched 6 dB over
the others (`SwordFightSkillSfx.Hotter`; both are dense: peaks 6.5 and 9.4 dB over their loudest 0.3 s) and Level 1.25.
