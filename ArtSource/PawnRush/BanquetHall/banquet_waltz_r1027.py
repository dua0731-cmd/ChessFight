"""R1027 waltz numbers (BanquetWaltz in Assets/Scripts/PawnRush/BanquetMovers.cs copies them).

The user 12-09: "왈츠는 여왕 옷깃이나 어깨를 잡는 걸로 해줘. 그리고 계단보단 왈츠를 추는 여왕들의 사이즈를 키우던, 원래
있던 복도의 높이를 낮추던 해서 높이를 맞춰줘." Every couple is the figurines Grow times bigger, so a queen's shoulders
are as high as the dais's gallery, and the track is as far out as the floor lets it be:

  north  a queen standing still at the boarding has her shoulder plate 0.75 m from the dais's edge (the step across)
  west   the drawn gown's widest, flared on the beat, 0.05 m from the stage's drawn front
  south  the drawn hem clear of the screens at ScreenZ by 0.2 m
  east   the pedestal 0.1 m from the long table's chairs

and the corners take what is left: the way round is exactly Couples stops long, so the dance repeats every lap.
The drawn faces are the models' (bh_dais.fbx, bh_stage.fbx's "stage front E", measured in Blender at the gown's
height); the gown's widest is bh_couple.fbx's queen gown round her axis times Grow and the show's flare (1.09).

    python3 banquet_waltz_r1027.py
"""
import math

# GrandBanquetHallBuilder
STAGE_Y, DAIS_Y, DAIS_Z, SCREEN_Z, STAGE_X1 = 7.4, 10.4, 56.0, 6.0, -20.0
DAIS_DRAWN, STAGE_DRAWN = 55.82, -19.70        # the models' faces at the gown's widest (dais 6.9..7.7 m, stage 6.9..7.45 m)
CHAIRS_X = 11.46                               # the long table's chairs' west side
BOARD_X = -4.25                                # the boarding opening in the gallery's balustrade

# BanquetWaltz
COUPLES, SPEED = 7, 2.5
GROW = DAIS_Y / STAGE_Y
PAIR = 1.9 * GROW
SHOULDER_R = 1.3 * GROW                        # the shoulder plate (the gown's collider)
HEM_R = 1.61 * GROW * 1.09                     # the drawn hem's widest
GOWN_WIDEST = 2.28                             # the drawn gown's widest round her axis, flared (7.3 m up)
PEDESTAL_R = 1.32 * GROW

N = DAIS_Z - .75 - SHOULDER_R - PAIR
W = STAGE_DRAWN + .05 + GOWN_WIDEST + PAIR
S = SCREEN_Z + .2 + PAIR + HEM_R
E = CHAIRS_X - .1 - PAIR - PEDESTAL_R
# BanquetMovers.cs keeps them to the centimetre
TRACK_W, TRACK_E, TRACK_S, TRACK_N = round(W, 2), round(E, 2), round(S, 2), round(N, 2)


class Waltz:
    def __init__(self, couples, pair, speed, w, e, s, n, board_x):
        self.C, self.Pair, self.Speed = couples, pair, speed
        self.W, self.E, self.S, self.N = w, e, s, n
        self.Stop = 2 * math.pi * pair
        self.Spin = speed / pair
        self.R = (2 * (e - w) + 2 * (n - s) - couples * self.Stop) / (8 - 2 * math.pi)
        self.Length = couples * self.Stop
        self.Lap = self.Length / speed
        self.BoardS = e - self.R - board_x

    def track(self, sv):
        r, w, e, so, n = self.R, self.W, self.E, self.S, self.N
        d = sv % self.Length
        q = .5 * math.pi * r
        north, side = (e - r) - (w + r), (n - r) - (so + r)

        def line(a, b, k):
            return a[0] + (b[0] - a[0]) * k, a[1] + (b[1] - a[1]) * k

        def arc(c, start, along):
            a = math.radians(start) + along / r
            return c[0] + r * math.cos(a), c[1] + r * math.sin(a)

        if d <= north: return line((e - r, n), (w + r, n), d / north)
        d -= north
        if d <= q: return arc((w + r, n - r), 90, d)
        d -= q
        if d <= side: return line((w, n - r), (w, so + r), d / side)
        d -= side
        if d <= q: return arc((w + r, so + r), 180, d)
        d -= q
        if d <= north: return line((w + r, so), (e - r, so), d / north)
        d -= north
        if d <= q: return arc((e - r, so + r), 270, d)
        d -= q
        if d <= side: return line((e, so + r), (e, n - r), d / side)
        d -= side
        return arc((e - r, n - r), 0, min(d, q))

    def pose(self, c, t):
        t %= self.Lap
        m = self.track(self.BoardS + c * self.Stop + self.Speed * t)
        return m, .5 * math.pi - self.Spin * t

    def queen(self, c, t):
        m, b = self.pose(c, t)
        return m[0] + self.Pair * math.cos(b), m[1] + self.Pair * math.sin(b)

    def king(self, c, t):
        m, b = self.pose(c, t)
        return m[0] - self.Pair * math.cos(b), m[1] - self.Pair * math.sin(b)


def main():
    w = Waltz(COUPLES, PAIR, SPEED, TRACK_W, TRACK_E, TRACK_S, TRACK_N, BOARD_X)
    print("Grow %.4f  Pair %.4f  ShoulderR %.3f  HemR %.3f" % (GROW, PAIR, SHOULDER_R, HEM_R))
    print("limits (exact)   W %.3f  E %.3f  S %.3f  N %.3f" % (W, E, S, N))
    print("limits (C#)      W %.2f  E %.2f  S %.2f  N %.2f" % (TRACK_W, TRACK_E, TRACK_S, TRACK_N))
    print("Stop %.3f m  every %.3f s  Lap %.3f s  corner Radius %.3f" % (w.Stop, w.Stop / w.Speed, w.Lap, w.R))
    board = w.queen(0, 0)
    print("boarding queen (%.3f, %.3f): shoulder %.3f m from the dais's edge, gown %.3f m from its drawn face"
          % (board[0], board[1], DAIS_Z - board[1] - SHOULDER_R, DAIS_DRAWN - board[1] - GOWN_WIDEST))
    alight_at = .75 * w.Stop / w.Speed
    a = w.queen(0, alight_at)
    print("AlightAt %.3f s  AlightQueen (%.3f, %.3f): gown %.3f m from the stage's drawn front, shoulder %.3f m from its edge"
          % (alight_at, a[0], a[1], a[0] - GOWN_WIDEST - STAGE_DRAWN, a[0] - SHOULDER_R - STAGE_X1))
    # couple 0's queen standing still over a lap (her speed through zero)
    dt, stops, prev = .002, [], w.queen(0, 0)
    speeds = []
    t = dt
    while t < w.Lap:
        q = w.queen(0, t)
        speeds.append((t, math.dist(q, prev) / dt, q))
        prev, t = q, t + dt
    for i in range(1, len(speeds) - 1):
        if speeds[i][1] < speeds[i - 1][1] and speeds[i][1] <= speeds[i + 1][1] and speeds[i][1] < .05:
            stops.append("t %.2f (%.2f, %.2f)" % (speeds[i][0], speeds[i][2][0], speeds[i][2][1]))
    print("queen 0 stands still at:", ", ".join(stops))
    # the closest two figures of different couples come
    md, t = 99.0, 0.0
    while t < w.Lap:
        figures = [f for c in range(w.C) for f in (w.queen(c, t), w.king(c, t))]
        for i in range(len(figures)):
            for j in range(i + 1, len(figures)):
                if i // 2 != j // 2:
                    md = min(md, math.dist(figures[i], figures[j]))
        t += .05
    print("closest figures of different couples: %.2f m apart (two drawn gowns at their widest: %.2f)" % (md, 2 * GOWN_WIDEST))


if __name__ == "__main__":
    main()
