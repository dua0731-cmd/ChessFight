using System;
using UnityEngine;

namespace ChessFight.RagdollLab
{
    /// <summary>R1251: the numbers of the bishop's prayer and of its twenty-four results (PawnRushPrayer, RagdollPawn.Prayer*.cs).
    /// All of them starting values (dy 2026-12-30: "숫자는 전부 시작값이다. 실행 중에 바꿀 수 있게"): changed in the Inspector while
    /// playing, on the course's "Pawn Rush skills (course)" object.</summary>
    [Serializable]
    public sealed class PrayerNumbers
    {
        [Header("기도")]
        [Tooltip("키를 누르고 있는 동안 돗자리를 깔고 기도할 자리를 차리는 시간 (초). 다 차리면 손을 떼도 저절로 찬다")]
        public float lay = 1f;
        [Tooltip("자리를 차린 뒤 1단계 · 2단계 · 3단계까지 걸리는 시간 (초)")]
        public float one = 5f, two = 15f, three = 25f;
        [Tooltip("기도가 통한 뒤 빛 속에서 일어나는 시간 (초): 1 · 2단계, 3단계")]
        public float rise = 0.7f, riseThree = 1.6f;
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

        [Header("비둘기 떼")]
        [Tooltip("날아오는 시간 (초), 앉아 있는 시간 (초), 적의 빠르기 (몫), 쪼는 간격 (초), 쪼일 때 밀리는 빠르기 (m/s)")]
        public float doveFly = 0.9f, doveSeconds = 6f, doveSlow = 0.72f, dovePeck = 0.75f, dovePush = 1.5f;

        [Header("욕심의 벌")]
        [Tooltip("예고 (초), 떠오르는 높이 (m), 떠오르는 시간 (초), 묶여 있는 시간 (초)")]
        public float greedWarn = 5f, greedHigh = 2.6f, greedRise = 1.2f, greedBind = 5f;

        [Header("대종 굴리기")]
        [Tooltip("종 반지름 (m), 구르는 빠르기 (m/s), 조종 (m/s), 구르는 시간 (초), 적보다 앞에 떨어지는 거리 (m), 날리는 거리 · 높이 (m)")]
        public float bellRadius = 1.7f, bellSpeed = 8.5f, bellSteer = 6f, bellSeconds = 8f, bellAhead = 14f, bellThrow = 9f, bellThrowHigh = 4f;

        [Header("성가대")]
        [Tooltip("노래하는 시간 (초), 반경 (m), 적이 따라 부르는 시간 (초)")]
        public float choirSeconds = 15f, choirRadius = 6f, choirSing = 3f;

        [Header("고해성사책")]
        [Tooltip("휘두르기 전 (초), 닿는 거리 (m), 앞쪽 각도 (도), 설교하는 시간 (초)")]
        public float bookSwing = 0.28f, bookReach = 2.2f, bookFront = 130f, bookSeconds = 5f;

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
        [Tooltip("죄의 무게: 시간 (초), 사슬 길이 (m), 끌 때 빠르기 (몫)")]
        public float sinSeconds = 10f, sinChain = 1.7f, sinSlow = 0.5f;
        [Tooltip("핀: 시간 (초), 움직여도 되는 거리 (m)")]
        public float pinSeconds = 5f, pinMove = 1f;
        [Tooltip("등 뒤의 종: 매달린 시간 (초), 갇히는 시간 (초), 동료가 떼어 주는 거리 (m) · 시간 (초)")]
        public float backWait = 20f, backHold = 3f, backMate = 1.3f, backMateTime = 0.8f;
        [Tooltip("성자의 손가락뼈: 뛰는 시간 (초), 빠르기 (몫)")]
        public float fingerSeconds = 3f, fingerSpeed = 1.5f;
        [Tooltip("성당 문: 앞에 떨어지는 거리 (m), 폭 · 높이 (m), 혼자 · 둘이 미는 시간 (초), 서 있는 시간 (초)")]
        public float gateAhead = 6f, gateWide = 9f, gateHigh = 5.5f, gateAlone = 8f, gateTwo = 2f, gateSeconds = 20f;
        [Tooltip("축하합니다!: 기다리는 시간 (초), 두 팔 드는 시간 (초), 뒤로 (m)")]
        public float winWait = 60f, winCheer = 1.5f, winBack = 10f;
        [Tooltip("스큐어: 길이 (m), 꿰는 폭 (m), 위아래로 꿰는 높이 (m), 묶이는 시간 (초), 빠르기 (몫)")]
        public float skewerLong = 26f, skewerWide = 0.9f, skewerHigh = 3.5f, skewerSeconds = 4f, skewerSpeed = 0.6f;
        [Tooltip("물어뜯는 해골: 구르는 빠르기 (m/s), 터지기까지 (초), 물린 적의 빠르기 (몫), 옮겨 가는 거리 (m)")]
        public float skullSpeed = 11f, skullFuse = 10f, skullSlow = 0.7f, skullPass = 1f;

        [Header("나머지: 앞서 있을 때")]
        [Tooltip("성유: 지름 (m), 시간 (초), 이만큼 급히 돌면 넘어짐 (도)")]
        public float oilWide = 4f, oilSeconds = 15f, oilTurn = 70f;
        [Tooltip("천사의 깃털: 닿는 거리 (m), 재채기 횟수, 간격 (초), 뒤로 (m/s)")]
        public float featherReach = 2.4f;
        public int featherSneezes = 3;
        public float featherEvery = 1.1f, featherBack = 5.5f;
        [Tooltip("마지막 촛불: 시간 (초), 길목의 폭 (m)")]
        public float candleSeconds = 60f, candleWide = 5f;
        [Tooltip("양 떼: 마리, 시간 (초), 퍼지는 반경 (m), 튕기는 빠르기 (m/s)")]
        public int sheepCount = 8;
        public float sheepSeconds = 15f, sheepRoam = 3.4f, sheepBounce = 5.5f;
        [Tooltip("천국의 열쇠: 기다리는 시간 (초), 문 반폭 (m), 갇히는 시간 (초), 뱉어 내는 높이 (m)")]
        public float keySeconds = 30f, keyHalf = 1.3f, keyHold = 2f, keyThrow = 4f;
        [Tooltip("가짜 천국문: 시간 (초), 옆으로 (m), 뒤로 (m), 떨어지는 높이 (m)")]
        public float heavenSeconds = 20f, heavenSide = 3f, heavenBack = 20f, heavenHigh = 9f;
        [Tooltip("파이프 오르간: 길이 (m), 폭 (m), 시간 (초), 튀어 오르는 높이 (m)")]
        public float organLong = 8f, organWide = 5f, organSeconds = 15f, organHigh = 2.2f;
        [Tooltip("성물함: 빨아들이는 거리 (m), 들고 다니는 시간 (초), 쏟는 거리 (m)")]
        public float boxReach = 4f, boxSeconds = 8f, boxThrow = 5f;
    }
}
