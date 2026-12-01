using System;
using R = ChessFight.Network.RoyalVaultRules;
public static class H8
{
    static void Main()
    {
        var g = H7.C3();
        int bad = 0;
        for (int k = 0; k < H1.N; k += 2)
        {
            double t0 = H1.Origin + H1.Step * k;
            double r = Blind.Risky(g, 2.2, 49.3, t0, out var st);
            if (r > 200) { bad++; if (bad < 4) Console.WriteLine($"k {k} t {r:F1} sweeps {st.Sweeps} punches {st.Punches} downs {st.HammerDowns}"); }
        }
        Console.WriteLine("bad " + bad + " of " + H1.N / 2);
    }
}
