# R1178: gives the obstacle-section prefabs their SectionCourt component (the court at the section's end the round's
# mini-game is played in). Safe to run again: a prefab that has it only gets its court id written anew.
#
# Run from anywhere:  python3 attach_courts.py [prefab name ...]
import hashlib
import os
import re
import sys

REPO = os.path.normpath(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", ".."))
PREFABS = os.path.join(REPO, "Assets", "Prefabs", "PawnRushSections")
SCRIPT = hashlib.md5(b"chessfight:Assets/Scripts/PawnRush/SectionCourt.cs").hexdigest()
SECTION = "622fdb55513c2b2da37f7d58a616ba00"          # PawnRushSection
FILE_ID = 1178000001

COURTS = {
    "Early_1-1_RoyalWaterGarden": "C11_Garden",
    "Early_1-2_RoyalCarriageYard": "C12_CarriageYard",
    "Early_1-3_FlagDrillYard": "C13_FlagYard",
    "Early_1-4_KnightStables": "C14_Stables",
    "Early_1-5_RookRampart": "C15_Rampart",
    "Mid_2-1_GrandStairHall": "C21_StairHall",
    "Mid_2-2_RoyalClockTower": "C22_ClockTower",
    "Mid_2-4_GrandBanquetHall": "C24_Banquet",
    "Mid_2-5_RoyalKitchen": "C25_Kitchen",
    "Mid_2-6_PortraitGallery": "C26_Gallery",
}

BODY = """--- !u!114 &%d
MonoBehaviour:
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {fileID: 0}
  m_PrefabInstance: {fileID: 0}
  m_PrefabAsset: {fileID: 0}
  m_GameObject: {fileID: %s}
  m_Enabled: 1
  m_EditorHideFlags: 0
  m_Script: {fileID: 11500000, guid: %s, type: 3}
  m_Name:
  m_EditorClassIdentifier:
  courtId: %s
"""


def attach(name, court):
    path = os.path.join(PREFABS, name + ".prefab")
    text = open(path, encoding="utf-8", newline="").read()
    if SCRIPT in text:
        new = re.sub(r"(guid: %s, type: 3\}\n(?:  .*\n)*?  courtId: ).*\n" % SCRIPT, r"\g<1>%s\n" % court, text)
    else:
        docs = re.split(r"(?m)^(?=--- )", text)
        owner = next(re.search(r"m_GameObject: \{fileID: (-?\d+)\}", d).group(1) for d in docs if SECTION in d)
        for i, d in enumerate(docs):
            if re.match(r"--- !u!1 &%s\b" % owner, d):
                lines = d.split("\n")
                last = max(k for k, l in enumerate(lines) if l.startswith("  - component: "))
                lines.insert(last + 1, "  - component: {fileID: %d}" % FILE_ID)
                docs[i] = "\n".join(lines)
        new = "".join(docs)
        new += ("" if new.endswith("\n") else "\n") + BODY % (FILE_ID, owner, SCRIPT, court)
    if new != text:
        open(path, "w", encoding="utf-8", newline="").write(new)
        print("court", court, "on", name)


if __name__ == "__main__":
    for n in sys.argv[1:] or COURTS:
        attach(n, COURTS[n])
