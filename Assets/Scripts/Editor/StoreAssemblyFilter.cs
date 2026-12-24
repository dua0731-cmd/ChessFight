using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;

namespace ChessFight.Editor
{
    /// <summary>
    /// R1190: Unity puts every assembly of the project into every player, used or not. The build for Steam (NetworkSetup.BuildStore)
    /// goes without the ones the game never asks for; the first one made on a PC (12-25) had them all. The test builds keep them.
    /// </summary>
    sealed class StoreAssemblyFilter : IFilterBuildAssemblies
    {
        // The AI tools' bridge into the Editor (the package com.coplaydev.unity-mcp), the JSON library that only it uses (it comes
        // with the package), and the chess boxing prototype. Nothing in a shipped scene has a component from them.
        // StoreBuildCheck looks for each in the finished build.
        internal static readonly string[] LeftOut = { "MCPForUnity.Runtime.dll", "Newtonsoft.Json.dll", "ChessFight.ChessBoxingPrototype.dll" };

        public int callbackOrder => 0;

        public string[] OnFilterAssemblies(BuildOptions buildOptions, string[] assemblies) =>
            !NetworkSetup.BuildingStore ? assemblies
                : assemblies.Where(path => !LeftOut.Contains(Path.GetFileName(path), StringComparer.OrdinalIgnoreCase)).ToArray();
    }
}
