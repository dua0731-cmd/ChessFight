using System.Collections.Generic;
using UnityEditor.Build;
using UnityEditor.Rendering;
using UnityEngine;

namespace ChessFight.RagdollLab.Editor
{
    // The bench draws nothing (-nographics): one variant a pass keeps every shader findable and the build short.
    sealed class SwordBenchStrip : IPreprocessShaders
    {
        public int callbackOrder => 10000;
        public void OnProcessShader(Shader shader, ShaderSnippetData snippet, IList<ShaderCompilerData> data)
        { for (int i = data.Count - 1; i > 0; i--) data.RemoveAt(i); }
    }
}
