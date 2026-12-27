"""The game's own pose code cut out of what a match needs round it: python cut.py <folder>. Writes Yard.cs (YardEagle.Anim without the wind's streaks), Intro.cs
(the tutorial's opening) and Course.cs (the course eagle's Fly) for the harness. A marker that is gone stops it: then the game's file changed, look there."""

import os
import re
import sys

REPO = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), *[".."] * 5))
YARD, INTRO, COURSE = "Assets/Scripts/RagdollLab/PracticeYard/", "Assets/Scripts/RagdollLab/Tutorial/TutorialIntro.cs", "Assets/Scripts/PawnRush/CourseEagleBird.cs"


def read(path):
    return open(os.path.join(REPO, path), encoding="utf-8-sig").read()


def between(s, a, b, last=False):
    """From the line that holds a to the end of the line before the one that holds b (last: with it)."""
    assert s.count(a) >= 1, a
    i = s.rindex("\n", 0, s.index(a)) + 1
    j = s.index(b, i + len(a))
    return s[i : s.index("\n", j) + 1] if last else s[i : s.rindex("\n", 0, j) + 1]


def yard():
    s = read(YARD + "YardEagle.Anim.cs")
    wind = between(s, "// ------------------------------------------------------------------ the wind off the wing tips", "// ------------------------------------------------------------------ for the automatic check")
    n = "\n".join(x for x in read(YARD + "PracticeYardLayout.cs").splitlines() if re.match(r"\s*public (const float|static readonly Vector3 Skim)[^/]*;", x) and "Layout." not in x)
    return s.replace(wind, "") + "\nnamespace ChessFight.RagdollLab { public static class PracticeYardLayout {\n" + n + "\n} }\n"


def intro():
    s = read(INTRO)
    parts = [
        between(s, "const float Approach = ", "EagleBody eagle; "),
        between(s, "        void Add(Vector3 p)", "        void OnDestroy()"),
        between(s, "        static Vector3 Curve(Vector3[] p, float u)", "        // The eagle at t seconds into the opening."),
        between(s, "        void Pose(float t)", "eagle.Apply(pos, Quaternion.LookRotation(dir", True) + "        }\n",
        "        void Way()\n        {\n" + between(s, "            // The landing runs along the yard's middle line", "            Playing = Riding = true;") + "        }\n",
    ]
    head = "using System.Collections.Generic; using ChessFight.Gameplay; using UnityEngine; using static ChessFight.Gameplay.EagleBody;\nnamespace ChessFight.RagdollLab {\npartial class TutorialIntro {\n"
    return head + "\n".join(parts) + "} }\n"


def course():
    s = read(COURSE)
    parts = [
        between(s, "static Vector3 talonL = ", "        CourseEagleRig rig;"),
        between(s, "static readonly Vector3 Hanging = ", "        public static CourseEagleBird Make("),
        between(s, "        void ReadTalons()", "        Rigidbody MakeLeg("),
        between(s, "float yawNow, yawVel, bankNow2", "            // A beat heard on each stroke down") + "        }\n",
    ]
    return "using ChessFight.Gameplay; using UnityEngine;\nnamespace ChessFight.PawnRush {\npartial class CourseEagleBird {\n" + "\n".join(parts) + "} }\n"


if __name__ == "__main__":
    os.makedirs(sys.argv[1], exist_ok=True)
    for name, text in (("Yard.cs", yard()), ("Intro.cs", intro()), ("Course.cs", course())):
        open(os.path.join(sys.argv[1], name), "w", encoding="utf-8").write(text)
