using System;
using UnityEngine;

namespace ChessFight.RagdollLab
{
    /// <summary>R1251: the numbers of the bishop's prayer and of its twenty-seven results (PawnRushPrayer, RagdollPawn.Prayer*.cs).
    /// All of them starting values (dy 2026-12-30: "숫자는 전부 시작값이다. 실행 중에 바꿀 수 있게"): changed in the Inspector while
    /// playing, on the course's "Pawn Rush skills (course)" object. Those of steps 2 and 3 are far stronger since 21:38 that day
    /// (dy: "거의 20초, 30초 기다려야 얻을 수 있는 스케일들인데 좀 강력하고 세게 해야 되고"): they take the whole enemy team where they can.</summary>
    [Serializable]
    public sealed class PrayerNumbers
    {
        [Header("기도")]
        [Tooltip("키를 누르고 있는 동안 돗자리를 깔고 기도할 자리를 차리는 시간 (초). 다 차리면 손을 떼도 저절로 찬다")]
        public float lay = 1f;
        [Tooltip("자리를 차린 뒤 1단계 · 2단계 · 3단계까지 걸리는 시간 (초)")]
        public float one = 5f, two = 15f, three = 25f;
        [Tooltip("기도가 통한 뒤 '아멘' 하고 일어나는 시간 (초): 1 · 2단계(짧게), 3단계(뜸을 들이고)")]
        public float rise = 1.05f, riseThree = 1.95f;
        /// <summary>When he says "아멘", and when he gets up in the light (s after the prayer has ended).</summary>
        public float AmenAt(int step) => step >= 3 ? 0.38f : 0.08f;
        public float UpAt(int step) => step >= 3 ? riseThree - 0.45f : rise - 0.35f;
        [Tooltip("얻은 것을 써야 하는 시간 (초), 쓴 뒤 쿨타임 (초), 기어가며 기도할 때 빠르기 (몫)")]
        public float keep = 20f, cooldown = 15f, crawl = 0.3f;
        [Tooltip("골라 쓰기(시제품)일 때 쿨타임 (초)")]
        public float pickCooldown = 5f;

        /// <summary>The cooldown after a result: short while they are picked to be tried (PawnRushLoadout.prayDraw off).</summary>
        public float CooldownNow(ChessFight.Network.PawnRushLoadout rules) => rules != null && !rules.prayDraw ? pickCooldown : cooldown;

        [Tooltip("하늘에서 고르는 시간 (초), 고른 뒤 지켜보는 시간 (초), 마우스를 이만큼 돌리면 옆의 적 (도)")]
        public float skyPick = 3f, skyWatch = 2.4f, skyTurn = 14f;
        [Tooltip("하늘 화면의 높이 (m), 뒤로 (m)")]
        public float skyHigh = 6.8f, skyBack = 5.2f;
        [Tooltip("앞선 적 위에서 자리를 골라 떨어뜨리기 (대종 · 성가대 · 성당 문): 고르는 시간 (초), 떨어뜨린 뒤 지켜보는 시간 (초), 처음 자리 · 가장 먼 자리 · 옆으로 (적보다 앞 m)")]
        public float placePick = 6f, placeWatch = 4f, placeAhead = 9f, placeFar = 24f, placeAside = 7f;
        [Tooltip("마우스를 1도 돌리면 자리가 옆으로 · 앞으로 (m), 이동 키로 옮기는 빠르기 (m/s)")]
        public float placeTurn = 0.14f, placeTilt = 0.42f, placeMove = 9f;

        [Header("비둘기 떼")]
        [Tooltip("앞선 적 몇 명에게, 거기까지 날아가는 빠르기 (m/s)")]
        public int doveMany = 3;
        public float doveSpeed = 34f;
        [Tooltip("적어도 날아가는 시간 (초), 앉아 있는 시간 (초), 적의 빠르기 (몫), 쪼는 간격 (초), 쪼일 때 밀리는 빠르기 (m/s)")]
        public float doveFly = 0.9f, doveSeconds = 6f, doveSlow = 0.72f, dovePeck = 0.75f, dovePush = 1.5f;

        [Header("욕심의 벌")]
        // (As dy first saw it, 2026-12-30: "욕심 부리는 거는 이전이 더 웃겼는데 왜 더 세게 한답시고 더 볼품없게 바뀌었는지 모르겠어", 12-31 06:24.)
        [Tooltip("앞선 적 몇 명에게, 예고 (초), 떠오르는 높이 (m), 떠오르는 시간 (초), 묶여 있는 시간 (초)")]
        public int greedMany = 1;
        public float greedWarn = 5f, greedHigh = 2.6f, greedRise = 1.2f, greedBind = 5f;

        [Header("화형")]
        [Tooltip("장작더미에 묶여 있는 시간 (초), 장작더미 높이 (m), 불이 붙어 튀어 오르는 빠르기 (m/s), 불붙은 채 뛰어다니는 시간 (초), 옮겨붙는 거리 (m), 옮겨붙은 불의 시간 (초)")]
        public float stakeHold = 1.9f, stakeHigh = 0.75f, stakeJump = 9f, stakeBurn = 6f, stakeCatch = 1.25f, stakeNext = 4f;

        [Header("파문 선고")]
        [Tooltip("종이 울리는 예고 (초), 큰 발에 차여 날아가는 거리 (m) · 높이 (m), 파문당해 있는 시간 (초), 같은 편과 서로 튕기는 거리 (m) · 빠르기 (m/s)")]
        public float banWarn = 2.4f, banKick = 17f, banHigh = 6f, banSeconds = 14f, banReach = 3.6f, banPush = 8f;

        [Header("십일조 걷기 (F)")]
        [Tooltip("장대가 닿는 거리 (m), 앞쪽 각도 (좌우 도), 위아래로 닿는 높이 (m), 내밀기 전 · 나가는 · 거두는 시간 (초), 쿨타임 (초)")]
        public float walkReach = 4.8f, walkFront = 26f, walkHigh = 3.2f, walkWind = 0.16f, walkOut = 0.14f, walkBack = 0.3f, walkCooldown = 0.9f;
        [Tooltip("동전 하나가 스태미나의 얼마 (몫), 적 · 같은 편에게서 한 번에 몇 닢, 자루에 드는 만큼")]
        public float coinWorth = 0.1f;
        public int coinFoe = 2, coinMate = 1, coinMost = 12;
        [Tooltip("혼자 달려도 하늘에서 한 닢씩 떨어지는 간격 (초): 뒤처졌을 때, 앞서 있을 때 · 쏟은 동전이 바닥에 있는 시간 (초)")]
        public float coinDrip = 4f, coinDripAhead = 8f, coinLies = 14f;

        [Tooltip("영대(F)에 걸린 적에게서 튀어나오는 동전: 몸에 감긴 순간, 뿅 끌려올 때마다, 패대기 한 번, 낚아채기 · 우리가 턴 적의 스태미나를 이 밑으로는 안 깎는다 (몫)")]
        public int stoleCaught = 1, stoleHopped = 1, stoleSlammed = 2, stoleYanked = 2;
        public float stoleLeaves = 0.12f;

        [Header("룰렛 (E)")]
        [Tooltip("동 · 은 · 금 룰렛에 드는 동전, 도는 시간 (초), 돌 때 맞으면 더 도는 시간 (초), 나온 것을 쓴 뒤 쿨타임 (초)")]
        public int wheelBronze = 3;
        public int wheelSilver = 6, wheelGold = 10;
        public float wheelSpin = 2.6f, wheelJolt = 0.7f, wheelCooldown = 1f;

        /// <summary>The wheel so many coins turn (0: none yet), and what it costs.</summary>
        public int WheelFor(int coins) => coins >= wheelGold ? 3 : coins >= wheelSilver ? 2 : coins >= wheelBronze ? 1 : 0;
        public int WheelCost(int wheel) => wheel >= 3 ? wheelGold : wheel == 2 ? wheelSilver : wheelBronze;

        [Header("대종 굴리기")]
        [Tooltip("종 반지름 (m), 구르는 빠르기 (m/s), 조종 (m/s), 구르는 시간 (초), 적보다 앞에 떨어지는 거리 (m), 날리는 거리 · 높이 (m)")]
        public float bellRadius = 1.7f, bellSpeed = 10.5f, bellSteer = 7.5f, bellSeconds = 13f, bellAhead = 14f, bellThrow = 14f, bellThrowHigh = 6f;
        [Tooltip("치인 뒤 헤롱헤롱 (초), 몇 초마다 울리나, 그 울림이 닿는 거리 (m), 울림에 튀어 오르는 빠르기 (m/s)")]
        public float bellDizzy = 5f, bellToll = 1.3f, bellTollReach = 9f, bellTollHop = 3.6f;

        [Header("성가대")]
        [Tooltip("노래하는 시간 (초), 반경 (m), 적이 따라 부르는 시간 (초), 다시 걸리기까지 (초), 다 부르고 숨이 찬 시간 (초)")]
        public float choirSeconds = 20f, choirRadius = 8f, choirSing = 5f, choirAgain = 2.5f, choirTired = 2.5f;

        [Header("고해성사책")]
        [Tooltip("휘두르기 전 (초), 닿는 거리 (m), 앞쪽 각도 (도), 설교하는 시간 (초)")]
        public float bookSwing = 0.28f, bookReach = 2.5f, bookFront = 140f, bookSeconds = 8f;
        [Tooltip("설교가 들려 같이 무릎 꿇는 거리 (m), 마지막 \"왈!!\"이 닿는 거리 (m), 날리는 거리 (m), 그 뒤 헤롱헤롱 (초)")]
        public float bookCrowd = 5f, bookBlow = 6f, bookThrow = 11f, bookDizzy = 4f;

        [Header("봉")]
        [Tooltip("들고 있는 시간 (초), 몇 번 맞히면 부러지나, 막는 거리 (m), 밀어내는 빠르기 (m/s), 때리는 거리 (m), 멍한 시간 (초)")]
        public float poleSeconds = 20f;
        public int poleHits = 6;
        public float poleReach = 1.5f, polePush = 5f, poleBonkReach = 2.3f, poleDizzy = 0.7f;

        [Header("나머지: 뒤처졌을 때")]
        [Tooltip("꼬마 폰 길막: 시간 (초), 앞에 서는 거리 (m), 따라가는 빠르기 (m/s)")]
        public float pawnsSeconds = 8f, pawnsAhead = 1.3f, pawnsSpeed = 7.5f;
        [Tooltip("성자의 샌들: 날아가는 시간 (초), 신고 있는 시간 (초), 뒤로 걷는 빠르기 (몫)")]
        public float sandalFly = 0.7f, sandalSeconds = 6f, sandalBack = 0.7f;
        [Tooltip("죄의 무게: 시간 (초), 사슬 길이 (m), 끌 때 빠르기 (몫), 쇠공 무게 (kg)")]
        public float sinSeconds = 15f, sinChain = 1.7f, sinSlow = 0.38f, sinMass = 42f;
        [Tooltip("핀: 시간 (초), 움직여도 되는 거리 (m), 날아가는 거리 (m), 한 번 날린 뒤 다시 걸리기까지 (초)")]
        public float pinSeconds = 9f, pinMove = 0.9f, pinThrow = 14f, pinAgain = 2.4f;
        [Tooltip("등 뒤의 종: 매달린 시간 (초), 갇히는 시간 (초), 동료가 떼어 주는 거리 (m) · 시간 (초), 덮칠 때 옆 사람이 날아가는 거리 (m)")]
        public float backWait = 8f, backHold = 6f, backMate = 1.3f, backMateTime = 1f, backWave = 3f;
        [Tooltip("성자의 손가락뼈: 뛰는 시간 (초), 빠르기 (몫), 같이 뛰는 옆 사람까지의 거리 (m)")]
        public float fingerSeconds = 5f, fingerSpeed = 1.6f, fingerCrowd = 6f;
        [Tooltip("성당 문: 앞에 떨어지는 거리 (m), 폭 · 높이 (m), 혼자 · 둘이 미는 시간 (초), 서 있는 시간 (초), 깔리면 튕겨 나가는 거리 (m) · 헤롱헤롱 (초)")]
        public float gateAhead = 6f, gateWide = 9f, gateHigh = 5.5f, gateAlone = 14f, gateTwo = 6f, gateSeconds = 30f, gateThrow = 8f, gateDizzy = 3f;
        [Tooltip("축하합니다!: 몇 명까지, 기다리는 시간 (초), 두 팔 드는 시간 (초), 뒤로 (m)")]
        public int winMany = 3;
        public float winWait = 60f, winCheer = 1.5f, winBack = 25f;
        [Tooltip("스큐어: 몇 명까지, 길이 (m), 꿰는 폭 (m), 위아래로 꿰는 높이 (m), 묶이는 시간 (초), 빠르기 (몫), 풀릴 때 날아가는 거리 (m)")]
        public int skewerMany = 6;
        public float skewerLong = 30f, skewerWide = 1.5f, skewerHigh = 3.5f, skewerSeconds = 7f, skewerSpeed = 0.5f, skewerThrow = 8f;
        [Tooltip("물어뜯는 해골: 구르는 빠르기 (m/s), 터지기까지 (초), 물린 적의 빠르기 (몫), 옮겨 가는 거리 (m), 터질 때 닿는 거리 · 날리는 거리 (m)")]
        public float skullSpeed = 13f, skullFuse = 8f, skullSlow = 0.6f, skullPass = 1.1f, skullBlast = 5f, skullThrow = 13f;

        [Header("제네시스 (점점 다가오며 내려찍는 빛기둥)")]
        [Tooltip("하늘이 열리는 시간 (초), 쫓아다니는 시간 (초), 바닥과 하늘에 자리가 먼저 보이는 시간 (초), 한 기둥이 서 있는 시간 (초), 하늘의 높이 (m)")]
        public float genOpen = 1.5f, genSeconds = 15f, genWarn = 0.6f, genStand = 0.5f, genHigh = 9f;
        [Tooltip("첫 기둥이 떨어지는 거리 (m, 여기서부터 점점 다가옴), 기둥과 기둥 사이 (초, 다가올수록 절반까지 빨라짐), 한 번 다가온 뒤 다음까지 (초), 맞고 일어선 뒤 다시 쫓아오기까지 (초), 한 무리로 보는 거리 (m)")]
        public float genFar = 15f, genBeat = 0.27f, genPause = 0.5f, genRest = 0.8f, genPack = 6f;
        [Tooltip("기둥 반지름 (m), 달리는 앞을 노리는 정도 (0..1), 맞고 날아가는 거리 (m) · 높이 (m)")]
        public float genRadius = 1.7f, genLead = 1f, genBack = 16f, genHop = 5f;
        [Tooltip("마지막에 모두에게 한꺼번에: 예고 (초), 둘레 여섯 기둥까지의 거리 (m), 반지름 (m), 날아가는 거리 (m) · 높이 (m), 헤롱헤롱 (초), 땅에 떨어진 뒤 누워 있는 시간 (초)")]
        public float genLastWarn = 1.3f, genLastRound = 4.4f, genLastRadius = 2f, genLastBack = 20f, genLastHop = 7f, genDizzy = 3f, genDown = 0.35f;

        [Header("십일조")]
        [Tooltip("시간 (초), 몇 초마다, 한 번에 적의 스태미나를 얼마나 (가득 찬 것의 몫), 떼는 동안 적의 빠르기 (몫)")]
        public float titheSeconds = 12f, titheEvery = 0.8f, titheTake = 0.1f, titheSlow = 0.85f;

        [Header("나머지: 앞서 있을 때")]
        [Tooltip("성유: 지름 (m), 시간 (초), 이만큼 급히 돌면 넘어짐 (도)")]
        public float oilWide = 4f, oilSeconds = 15f, oilTurn = 70f;
        [Tooltip("천사의 깃털: 닿는 거리 (m), 재채기 횟수, 간격 (초), 뒤로 (m/s)")]
        public float featherReach = 2.4f;
        public int featherSneezes = 3;
        public float featherEvery = 1.1f, featherBack = 5.5f;
        [Tooltip("마지막 촛불: 시간 (초), 길목의 폭 (m), 지날 때마다 날아가는 거리 (m), 마지막에 터지는 거리 · 날리는 거리 (m)")]
        public float candleSeconds = 60f, candleWide = 6f, candleThrow = 7f, candleBlast = 5f, candleLast = 14f;
        [Tooltip("양 떼: 마리, 시간 (초), 퍼지는 반경 (m), 튕기는 빠르기 (m/s)")]
        public int sheepCount = 8;
        public float sheepSeconds = 20f, sheepRoam = 4.2f, sheepBounce = 9.5f;
        [Tooltip("천국의 열쇠: 몇 명까지, 기다리는 시간 (초), 문 반폭 (m), 갇히는 시간 (초), 뱉어 내는 높이 (m) · 뒤로 (m)")]
        public int keyMany = 3;
        public float keySeconds = 40f, keyHalf = 1.5f, keyHold = 4f, keyThrow = 5f, keyBack = 11f;
        [Tooltip("딸랑이 종: 울리는 횟수, 들고 있는 시간 (초), 다시 울리기까지 (초), 들리는 거리 (m)")]
        public int ringMany = 6;
        public float ringSeconds = 25f, ringEvery = 0.8f, ringReach = 6.5f;
        [Tooltip("딸랑이 종: 첫 번째 멈칫 (초), 두 번째 비틀비틀 (초), 세 번째 꾸벅 (초), 안 들으면 처음부터 (초)")]
        public float ringFlinch = 0.7f, ringDizzy = 3.2f, ringDoze = 3.6f, ringForget = 6f;
        [Tooltip("가짜 천국문: 시간 (초), 옆으로 (m), 뒤로 (m), 떨어지는 높이 (m), 빨아들이는 거리 (m) · 힘 (m/s²)")]
        public float heavenSeconds = 25f, heavenSide = 2.6f, heavenBack = 45f, heavenHigh = 9f, heavenPull = 5f, heavenSuck = 26f;
        [Tooltip("파이프 오르간: 길이 (m), 폭 (m), 시간 (초), 튀어 오르는 높이 (m), 뒤로 (m/s)")]
        public float organLong = 12f, organWide = 6f, organSeconds = 20f, organHigh = 3.6f, organBack = 3.4f;
        [Tooltip("성물함: 몇 명까지, 빨아들이는 거리 (m), 들고 다니는 시간 (초), 쏟는 거리 (m)")]
        public int boxMany = 3;
        public float boxReach = 4.5f, boxSeconds = 12f, boxThrow = 14f;
    }
}
