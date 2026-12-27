# 체스파이트 글꼴 만들기

> 이 글꼴은 R1203부터 게임에서 쓰지 않는다(파일은 `ArtSource/Fonts/ChessFightRound`). 지금 게임의 글자 표는 `Tools/Generators/title_font.py`가 만든다. 아래 `glyph_table.py`를 `Assets/Scripts/Core`로 뽑으면 그것과 부딪치니 하지 않는다.

디자인과 쓰는 곳은 [Docs/Project/TYPEFACE.md](../../Docs/Project/TYPEFACE.md)에 있다. 여기는 글꼴 파일을 만드는 도구다.

준비: `pip install fonttools skia-pathops numpy pillow scipy`. 한자와 가나의 밑 글꼴은 npm의 `@expo-google-fonts/noto-sans-sc`, `-tc`, `-jp`에 든 700 Bold TTF를 한 폴더에 모은다(저장소에는 넣지 않는다. 파일 이름은 `build.py`를 본다). KR만 만들 때는 밑 글꼴이 필요 없다.

```
python3 build.py --base <밑 글꼴 폴더> --out <나올 폴더> --strings ../../Assets/Resources/Localization/Strings.txt [--only "KR SC"]
python3 check.py --fonts <나올 폴더> --base <밑 글꼴 폴더>
python3 glyph_table.py --fonts <나올 폴더> --out ../../Assets/Scripts/Core/DisplayGlyphs.Table.cs
```

파일 하나에 20 ~ 30초가 걸린다. 다 되면 ttf를 `Assets/Resources/Fonts/`에 덮어쓴다(`.meta`는 그대로 둔다).

| 파일 | 하는 일 |
|---|---|
| `draw.py` | 둥근 펜(`line`, `bend`, `loop`, `pawn`)과 그리기 재료 |
| `latin.py` · `cyrillic.py` | 라틴, 숫자, 기호 · 키릴 |
| `hangul.py` | 자모를 써서 11,172자로 모은다 |
| `han.py` | Noto의 한자와 가나를 크기와 자리에 맞춘다 |
| `finish.py` | 모서리를 둥글린다. 모든 글자가 지나간다 |
| `check.py` | 획이 붙거나 구멍이 막힌 글자, 줄을 벗어난 글자 찾기 |
| `glyph_table.py` | 게임이 읽는 글자 표 뽑기 |

검사에 남는 넷(번체 踐 · 鶯, 일본어 戔 · 踐)은 눈에 보이지 않는 작은 점이다.
