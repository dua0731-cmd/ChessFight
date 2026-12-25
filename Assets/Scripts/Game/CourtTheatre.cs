using System;
using UnityEngine;

namespace ChessFight.Game
{
    // Something 꾸미기 has (CourtInventory), drawn as the game itself draws it: a sword, a ride, or a piece doing its emote.
    public interface ICourtGood : IDisposable
    {
        Transform Root { get; }
        // Seconds an emote takes, after which it starts over; 0 for what does not move by itself.
        float Length { get; }
        // An emote that goes on by itself after that (a dance): its time only rises.
        bool Loops { get; }
        // Whether an emote's sounds are heard (R1164); not unless asked for.
        bool Aloud { get; set; }
        // How tall an emote's actor is (metres).
        float Tall { get; }
        // An emote at that second, wherever and however big its root is by now; its effects face the camera.
        void Pose(float time, Camera view);
    }

    // RagdollLab, which this assembly cannot see, says at start-up how they are made (CourtGoods). The lobby stands them on its
    // stage (LobbyStage.Goods.cs), the Editor pictures them for the cards (GoodsBake): no painted pictures of things that look
    // otherwise in the game (R1135, the user 2026-12-22: "인 게임 이미지가 아닌 화면에 안그려지는 이미지").
    public static class CourtTheatre
    {
        // The item, what it hangs under, where its feet stand and which way it faces (both in the world).
        public static Func<int, Transform, Vector3, Vector3, ICourtGood> Create;
        // The Resources path of its model, "" for what is built in code: loaded ahead, so that making it does not stop a frame.
        public static Func<int, string> Source;
    }
}
