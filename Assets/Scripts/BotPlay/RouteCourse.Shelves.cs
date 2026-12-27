using System;
using ChessFight.PawnRush;
using UnityEngine;
using H = ChessFight.PawnRush.KingsCabinetHall;

namespace ChessFight.BotPlay
{
    // The king's cabinet's rolling shelves on the prepared ways (R1152): two banks of them right behind the door, each with one
    // aisle, 4 m wide and 5 m deep, that is somewhere else every six seconds; whoever is in it as it closes is thrown back out.
    // The pieces fit one step of both banks each. All twelve bots stood before the first one for fourteen to forty-four seconds,
    // where people take two to eight (12-25). So they go by the shelves' own clock (RoutePilot.Shelves.cs).
    public sealed partial class RouteCourse
    {
        public sealed class Shelves
        {
            readonly Transform cabinet;               // (KingsCabinetHall's measures are from there)

            Shelves(Transform cabinet) => this.cabinet = cabinet;

            public static Shelves Find(PawnRushSection section)
            {
                var bank = section.GetComponentInChildren<FilingBank>(false);
                return bank != null ? new Shelves(bank.transform) : null;
            }

            public Vector3 In(Vector3 world) => cabinet.InverseTransformPoint(world);
            public Vector3 Out(Vector3 own) => cabinet.TransformPoint(own);
            public Vector3 Way(Vector3 own) => cabinet.TransformDirection(own);

            public int Count => H.BankZ0.Length;
            public float Front(int bank) => H.BankZ0[bank];
            public float Back(int bank) => H.BankZ0[bank] + H.BankD;
            public float Side => H.BankX1;
            public float Door => H.VestHalf;          // half the width of the way in, as far as DoorEnd
            public float DoorEnd => H.VestZ1;
            public float Wide => H.ShelfGap;

            // Step by step: where its aisle is (the west edge), from when on, and when it begins to close.
            public long Step(int bank, double t) => H.ShelfStep(bank, t);
            public float Aisle(int bank, long step) => H.GapX(H.GapOf(bank, step));
            public double Opens(int bank, long step) => H.BankPhase[bank] + step * (double)H.ShelfCycle;
            public double Shuts(int bank, long step)
            {
                while (H.GapOf(bank, step + 1) == H.GapOf(bank, step)) step++;
                return Opens(bank, step) + H.ShelfHold + H.ShelfCue;
            }
        }

        public Shelves Files { get; private set; }    // (null: this course has none)
    }
}
