using ChessFight.Gameplay;

namespace ChessFight.RagdollLab
{
    // An eagle in the snowball fight (R1159 ②; user 12-25: "너 알아서 더 재밌게 해줘"): hit by a ball it starts and cries out. It
    // is not harmed, and flies on as it did.
    public sealed partial class YardEagle
    {
        /// <summary>Times a snowball hit it (for the check).</summary>
        public int SnowHits { get; private set; }

        /// <summary>A snowball hit it. Every screen shows the start on its face by itself; the cry is told to the others by the PC
        /// that simulates it (StartCry).</summary>
        public void HitBySnow(bool simulated)
        {
            SnowHits++;
            rig?.Show(EagleMood.Surprised, 1.5f);
            if (simulated && !Crying) StartCry();
        }
    }
}
