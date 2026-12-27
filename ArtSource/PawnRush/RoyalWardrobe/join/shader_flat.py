"""One variant of the room's shader as one flat text, every include and macro carried out, for pc/shader_time.ps1 (how long the DirectX 11 compiler takes for it).

    python3 shader_flat.py <shader> <folder that holds Packages/com.unity.render-pipelines.*> <out.hlsl> [KEYWORD …] [--without "old text=>new text" …]

Without keywords: all that this game's lights, shadows and probes can switch on at once, on a material with a normal picture, a metal picture and a stone's clear skin.
--without changes the shader's text first: so one sees what a part of it costs. Needs cpp (any C compiler brings it).
"""
import re
import subprocess
import sys

EVERYTHING = ("_NORMALMAP _METALLICSPECGLOSSMAP _CLEARCOAT _ADDITIONAL_LIGHTS _ADDITIONAL_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _SHADOWS_SOFT _REFLECTION_PROBE_BLENDING "
              "_REFLECTION_PROBE_BOX_PROJECTION _REFLECTION_PROBE_ATLAS _CLUSTER_LIGHT_LOOP _SCREEN_SPACE_OCCLUSION _LIGHT_COOKIES _LIGHT_LAYERS FOG_LINEAR").split()
UNITY = ["SHADER_API_D3D11", "SHADER_TARGET=50", "UNITY_VERSION=60000311", "UNITY_UV_STARTS_AT_TOP", "UNITY_REVERSED_Z", "SHADER_STAGE_FRAGMENT"]


def flat(shader, includes, keywords=(), changes=()):
    text = open(shader, encoding="utf-8").read()
    code = re.search(r'Name "ForwardLit".*?HLSLPROGRAM(.*?)ENDHLSL', text, re.S).group(1)
    for change in changes:
        old, new = change.split("=>", 1)
        if code.count(old) != 1:
            raise SystemExit(f"{code.count(old)} times in the shader: {old}")
        code = code.replace(old, new)
    code = re.sub(r"#pragma[^\n]*", "", code.replace("#include_with_pragmas", "#include"))
    defines = [d if "=" in d else d + "=1" for d in UNITY + list(keywords or EVERYTHING)]
    done = subprocess.run(["cpp", "-P", "-undef", "-nostdinc", "-w", "-I", includes, *("-D" + d for d in defines), "-"], input=code, capture_output=True, text=True)
    if done.returncode:
        raise SystemExit(done.stderr[:2000])
    return done.stdout


if __name__ == "__main__":
    shader, includes, out, *rest = sys.argv[1:]
    changes = []
    while "--without" in rest:
        i = rest.index("--without")
        changes.append(rest[i + 1])
        del rest[i:i + 2]
    with open(out, "w", encoding="utf-8", newline="\n") as f:
        f.write(flat(shader, includes, rest, changes))
