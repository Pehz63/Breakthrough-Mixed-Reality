#ifndef BREAKTHROUGH_OCCLUSION_INCLUDED
#define BREAKTHROUGH_OCCLUSION_INCLUDED

// Depth occlusion on top of Meta's Depth API: how much of a virtual pixel is visible past the real world.
// The board rests on a real table whose measured depth is nearly the same as the board's own, and noisy. So a real
// surface only counts when it stands higher above the board than the margin: a hand or a cup does, the table does not.

#include "Packages/com.meta.xr.sdk.core/Shaders/EnvironmentDepth/URP/EnvironmentOcclusionURP.hlsl"

float4 _BreakthroughBoardPlane; // xyz: the board's up direction, w: minus its height along that direction
float _BreakthroughOcclusionMargin; // meters

float BreakthroughVisibility(float3 positionWS)
{
#if defined(HARD_OCCLUSION) || defined(SOFT_OCCLUSION)
    float height = dot(_BreakthroughBoardPlane.xyz, positionWS) + _BreakthroughBoardPlane.w;
    float eye = dot(_BreakthroughBoardPlane.xyz, _WorldSpaceCameraPos) + _BreakthroughBoardPlane.w;
    // A pixel lower than the margin is tested where the line of sight to it crosses the margin height, which
    // ignores everything real below that height while keeping the Depth API's soft edges.
    if (height < _BreakthroughOcclusionMargin && eye > _BreakthroughOcclusionMargin)
        positionWS += (_WorldSpaceCameraPos - positionWS) * ((_BreakthroughOcclusionMargin - height) / (eye - height));
#if defined(SOFT_OCCLUSION)
    // Meta's soft edge starts to hide a pixel while the real surface is still up to 4% of the distance behind it,
    // which faded the whole board into the table. Testing 4% nearer ends the fade at the virtual surface.
    positionWS = lerp(positionWS, _WorldSpaceCameraPos, 0.04);
#endif
    return CalculateEnvironmentDepthOcclusion(positionWS, 0);
#else
    return 1;
#endif
}

#endif
