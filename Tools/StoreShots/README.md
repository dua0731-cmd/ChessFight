# 스팀 상점용 게임 사진 (R1264)

완성된 빌드를 창 없이, Steam 없이, 소리 없이 켜서 봇들의 경기를 찍는다. 게임 안의 카메라가 좋은 자리를 스스로 찾고, 사람은 번호가 붙은 모음 그림에서 고르기만 한다. 게임 코드에는 들어가지 않는다.

- 나오는 것: 3840x2160 JPG, 스물다섯 장씩 모은 그림(`sheet_*.jpg`), 찍은 때와 자리(`pictures.csv`), 마지막 줄이 `done`인 `notes.txt`.
- 사진은 공개 저장소에 올리지 않는다.

## 쓰는 법

Unity 6000.3.11f1이 깔린 Windows PC에서, 이미 만들어진 빌드로 한다. 빌드는 읽기만 하고, 같은 디스크에 하드링크 사본을 만들어 거기에 찍는 코드를 넣는다(자리를 거의 쓰지 않는다).

```powershell
# 찍기: 이미 찍은 것은 건너뛰므로 멈췄다가 다시 시작해도 된다
powershell -ExecutionPolicy Bypass -File Tools\StoreShots\store-shots.ps1 -Build "<완성된 빌드 폴더>" -Root C:\cf-aitxma\store -Jobs Tools\StoreShots\jobs2.txt -Only "garden2_*,sword2_*"
# 고른 것만 2560x1440으로 꺼내기
powershell -ExecutionPolicy Bypass -File Tools\StoreShots\store-shots.ps1 -Root C:\cf-aitxma\store -Pick Tools\StoreShots\picks_0102.txt -PickOut C:\cf-aitxma\store\final
```

- `jobs.txt`는 짧은 시험 촬영, `jobs2.txt`는 01-02에 쓴 53가지, `picks_0102.txt`는 그날 고른 31장이다.
- 한 줄이 한 경기다. `-botPilotFrom`은 시작할 체크포인트, `-storePieces mix`는 승격한 기물을 섞는 것, `-storeSee`는 화면에 꼭 넣을 자리, `-storeTries`는 한 순간에 견줄 카메라 수, `-storeKeep`은 남길 장수. 나머지 스위치는 `StoreShots.cs` 맨 위에 있다.
- 같은 빌드와 같은 씨앗이면 거의 같은 장면이 나온다. 그래서 고친 뒤 같은 사진을 다시 찍을 수 있다.
- `-Root`를 다르게 하면 여러 벌을 함께 돌릴 수 있다. 세 벌로 53가지가 25분쯤 걸렸다.
- PC 주인이 게임을 하는 중이면 시작하지 않고, 찍는 중에 게임을 켜면 스스로 멈춘다. 끝나기를 기다렸다가 이어 찍게 하려면 `-WaitMinutes 60`처럼 준다(기본은 0분이라 바로 끝난다). 이 도구가 켠 것만 끈다.

## 알아 둘 것

- **찍을 맵:** 개발 중인 맵도 웬만하면 상점에 써도 된다(dy 01-02). 스팀 심사판에 든 여섯 코스(1-1, 1-2, 2-1, 2-4, 3-2, 3-4, `SteamEdition.Maps`)는 심사를 빨리 통과하려고 줄인 것이고, 나올 게임에는 더 많이 들어간다. 그림이 다 된 맵만 찍는다.
- **빌드:** 찍은 판의 모습이 그대로 나온다. 01-02의 사진은 v148(`seoungtest` 5ad6eeb4)이라 소드 파이트의 새 스킬과 대계단의 새 색감이 보인다.
- **스팀의 규칙:** 다섯 장 이상, 1920x1080 이상, 16:9, 실제 게임 화면만. 컨셉 그림이나 홍보 글은 안 된다. 네 장 이상에 "모든 연령에 적합"을 표시한다.
- **밝은 곳이 회색으로 찍히면** 카메라가 8비트 텍스처에 그리고 있는 것이다([PITFALLS 51](../../Docs/Environment/PITFALLS.md)). 이 도구는 `ARGBHalf`에 그린 뒤 sRGB로 옮긴다. 고치기 전 대계단의 가장 밝은 1 %는 218, 고친 뒤는 252였다.
- **Direct3D 12로 켜면** 배포용 빌드가 몇 초 뒤 스스로 닫힌다. `-force-d3d11`로 켠다.
- **경기 화면의 글자와 버튼은 찍히지 않는다.** 이 방식에서는 카메라가 그린 것만 남는다.
- **기물 위의 글**("헤롱헤롱", "납작이" 같은 것)은 모든 언어에서 한국어로 나온다. 세 언어로 쓸 상점 사진이면 그 글이 없는 것을 고른다.
