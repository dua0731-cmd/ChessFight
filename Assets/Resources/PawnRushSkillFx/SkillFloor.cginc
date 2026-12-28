// R1211: a skill's flat marks (rings, squares, bands, cracks, puddles) are laid 1.5 - 10 cm over the floor's COLLIDER. A
// map's carpets, rugs, paving and stair treads are pictures with no collider of their own, standing a few cm higher, and
// they hid the marks ("스킬을 쓸 때 카펫이나 뭔가 구조물이 있으면 안보이는 현상", the user 2026-12-27). Rather than find the
// height of every map's dressing, the marks reach up through it:
//
//   vertex    SkillFloorClip: the picture stays where it is on the screen, but its depth is that of the point
//             SKILL_FLOOR_LIFT m higher on the eye's ray, so whatever lies lower than that over the mark does not hide it.
//             The same bias for a whole level plane (it is one number in clip z), so the marks keep their order.
//   fragment  SkillFloorCut: where the scene's own depth says something IS over the mark, it is drawn only if both are
//             flat: the mark lying down and the thing over it facing up (a carpet, paving, a tread). A piece's foot, a
//             wall, a rock standing on the mark hides it as before, and so does anything over a mark that stands up.
//
// Solid props lying flat (a puddle, a horseshoe: Skill Gloss, Skill Ink) do the same where _FloorLift is 1: SkillInkKit's
// Prop.onFloor, which also draws them after the scene's depth is copied (the vertex half alone put them over the feet
// standing in them). _SkillFloorLift (global): metres, 0 = the default below, less than 0 = off (as before R1211).
#ifndef CHESSFIGHT_SKILL_FLOOR_INCLUDED
#define CHESSFIGHT_SKILL_FLOOR_INCLUDED

// The carpets, rugs and paving stand 2 - 5 cm over their colliders, the folds of the king's robe (3-4) up to 20 and more
// (Tools/Run-SkillFloors.ps1). On a bare floor 20 cm tints a foot's top at most.
#define SKILL_FLOOR_LIFT 0.2

float _SkillFloorLift;

float SkillFloorHeight()
{
    return _SkillFloorLift < 0 ? 0 : (_SkillFloorLift > 0 ? _SkillFloorLift : SKILL_FLOOR_LIFT);
}

// The clip position of a point with its depth raised by lift m along the eye's ray. The raised point is w + (eye - w) * k
// with k = lift / (eye.y - w.y); in clip space that is (1 - k) * clip + k * clip(eye), and the eye's own clip position is
// (0, 0, near-ish, 0): so only z changes, by the same amount all over a level plane (also behind the camera).
float4 SkillFloorRaise(float4 pos, float3 world, float lift)
{
    float over = _WorldSpaceCameraPos.y - world.y;
    if (lift > 0 && over > 0 && unity_OrthoParams.w < 0.5)
    {
        float k = min(lift / max(over, 1e-3), 0.5);
        pos.z += mul(UNITY_MATRIX_VP, float4(_WorldSpaceCameraPos, 1)).z * k / (1 - k);
    }
    return pos;
}

// For a mark's vertex stage. at: hand it to SkillFloorCut (world position, eye depth).
float4 SkillFloorClip(float3 world, out float4 at)
{
    float4 pos = mul(UNITY_MATRIX_VP, float4(world, 1));
    at = float4(world, pos.w);
    return SkillFloorRaise(pos, world, SkillFloorHeight());
}

UNITY_DECLARE_DEPTH_TEXTURE(_CameraDepthTexture);
float4 _CameraDepthTexture_TexelSize;

float SkillFloorScene(float2 pixel)
{
    return LinearEyeDepth(tex2Dlod(_CameraDepthTexture, float4(pixel * _CameraDepthTexture_TexelSize.xy, 0, 0)).r);
}

// For a mark's fragment stage, first thing. Throws the pixel away where something that is not a floor stands over it;
// true where the mark is seen through what covers the floor. lies: it is known to lie flat (a prop: its rounded edges do not).
bool SkillFloorCut(float4 at, float2 pixel, bool lies)
{
    float3 wx = ddx(at.xyz), wy = ddy(at.xyz);
    float ex = ddx(at.w), ey = ddy(at.w);
    if (_SkillFloorLift < 0 || unity_OrthoParams.w > 0.5) return false;
    float scene = SkillFloorScene(pixel);
    if (scene >= at.w * 0.9995 - 0.002) return false;

    float3 lie = cross(wx, wy);
    if (!lies) clip(abs(lie.y) - 0.6 * length(lie));

    // The scene's surface here, from the eye's rays through this pixel and those a little way round it (the nearer in depth
    // of each two, so a carpet's edge does not count): a few pixels off, or the narrow ledges of a piece standing on the
    // mark would pass for floor.
    float apart = max(1, round(_CameraDepthTexture_TexelSize.w / 270));
    float3 ray = at.xyz - _WorldSpaceCameraPos;
    float3 here = ray * (scene / at.w);
    float3 r = (ray + wx * apart) * (SkillFloorScene(pixel + float2(apart, 0)) / max(at.w + ex * apart, 1e-3)) - here;
    float3 l = here - (ray - wx * apart) * (SkillFloorScene(pixel - float2(apart, 0)) / max(at.w - ex * apart, 1e-3));
    float3 u = (ray + wy * apart) * (SkillFloorScene(pixel + float2(0, apart)) / max(at.w + ey * apart, 1e-3)) - here;
    float3 d = here - (ray - wy * apart) * (SkillFloorScene(pixel - float2(0, apart)) / max(at.w - ey * apart, 1e-3));
    float3 up = cross(dot(r, r) < dot(l, l) ? r : l, dot(u, u) < dot(d, d) ? u : d);
    // ... and it lies as the mark does (the floor's own slope). Within 2 cm of the mark it may be rough (straw, grass);
    // from 7 cm on it has to be level: up there it is more likely a shoe or a skirt than a carpet.
    float3 level = lies ? float3(0, 1, 0) : lie / max(length(lie), 1e-12);
    float over = abs(dot(here - ray, level));
    clip(abs(dot(up, level)) - lerp(0.5, 0.85, saturate((over - 0.02) / 0.05)) * length(up));
    return true;
}

bool SkillFloorCut(float4 at, float2 pixel) { return SkillFloorCut(at, pixel, false); }

#endif
