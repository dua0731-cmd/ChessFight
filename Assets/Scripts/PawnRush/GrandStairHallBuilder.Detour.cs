using ChessFight.Gameplay;
using ChessFight.Network;
using UnityEngine;

namespace ChessFight.PawnRush
{
    public static partial class GrandStairHallBuilder
    {
        // R1177 (the user, 12-24: "대계단의 샹들리에 떨어지는 구간의 왼쪽 공간이 의미가 없어. 샹들리에가 떨어지긴 하지만, 길도 없는
        // 곳이라 사실상 버려지는 공간이야."): the stair comes up in the landing's middle and the spiral's foot is at its
        // north-east corner, so everyone cut across the right half. A podium beside the stair's head and a wall from it
        // across the landing (StairHallVault.Podium, Wall: 1.7 m, too high to jump or climb) leave the west end alone open:
        // the way goes left round the wall and back past the queen, and the falling chandeliers cover all of it.
        //
        // Laid when the hall wakes, over a prefab baked before it too (GrandStairHall.Awake), with the route and the
        // chandeliers' places that go with it.
        public const string DetourName = "Landing detour (R1177)";

        // The landing's way, floor points (section frame): the stair's head, round the wall's west end, past the queen's
        // front, the spiral's foot.
        public static readonly Vector3[] LandingWay =
        {
            V(0f, 8f, 53.6f), V(-7.7f, 8f, 55.2f), V(-7.7f, 8f, 59.4f), V(0f, 8f, 60.3f), V(8f, 8f, 64f), V(11.5f, 8f, 67.5f),
        };

        public static void LandingDetour(GrandStairHall hall)
        {
            var content = hall.transform.Find(GrandStairHall.ContentName);
            if (content == null || content.Find(DetourName) != null) return;
            var root = new GameObject(DetourName).transform;
            root.SetParent(content, false);
            var b = new CourseBuilder(hall.Kit, root);
            double[] p = StairHallVault.Podium, w = StairHallVault.Wall;
            const float floor = (float)StairHallVault.LandingFloor, top = floor + (float)StairHallVault.ParapetHeight;
            Solid(b, "Landing podium", V((float)p[0], floor, (float)p[2]), V((float)p[1], top, (float)p[3]));
            Solid(b, "Landing wall", V((float)w[0], floor, (float)w[2]), V((float)w[1], top, (float)w[3]));

            foreach (var rain in content.GetComponentsInChildren<ChandelierRain>(true)) rain.Configure(ChandelierSchedule.Landing());
            // The route: a prefab baked before R1177 holds the straight one.
            var old = content.Find("ProgressPath");
            if (old == null) return;
            old.name = "ProgressPath (before R1177)";
            Object.DestroyImmediate(old.gameObject);
            Path(new CourseBuilder(hall.Kit, content));
        }
    }
}
