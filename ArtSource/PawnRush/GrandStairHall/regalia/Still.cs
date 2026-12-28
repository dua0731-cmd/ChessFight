using System;
using System.IO;
using System.Text;
using ChessFight.Network;

/// <summary>Writes the still parts of the reception (StairHallRegalia.Still) as plain numbers for bake.py: Still.exe still.bin</summary>
static class Still
{
    static void Main(string[] args)
    {
        using (var file = new BinaryWriter(File.Create(args[0])))
        {
            var all = StairHallRegalia.Still();
            file.Write(all.Count);
            foreach (var one in all)
            {
                var part = one.Value;
                Word(file, one.Key);
                Word(file, part.Name);
                Word(file, part.Kind.ToString());
                file.Write(part.Points.Count);
                file.Write(part.Triangles.Count);
                foreach (var p in part.Points) Place(file, p);
                foreach (var n in part.Normals) Place(file, n);
                foreach (int corner in part.Triangles) file.Write(corner);
                Console.WriteLine("{0,-14}{1,-34}{2,-10}{3,8} triangles", one.Key, part.Name, part.Kind, part.Triangles.Count / 3);
            }
        }
    }

    static void Word(BinaryWriter file, string s)
    {
        var bytes = Encoding.UTF8.GetBytes(s);
        file.Write(bytes.Length);
        file.Write(bytes);
    }

    static void Place(BinaryWriter file, StairHallVault.V3 v)
    {
        file.Write((float)v.X);
        file.Write((float)v.Y);
        file.Write((float)v.Z);
    }
}
