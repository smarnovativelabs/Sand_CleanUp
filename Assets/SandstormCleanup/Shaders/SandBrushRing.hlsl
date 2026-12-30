#ifndef SAND_BRUSH_RING_INCLUDED
#define SAND_BRUSH_RING_INCLUDED
float4 _MinerCampBounds;
float4 _MinerApproachBounds;
half DigAllowed(float3 world)
{
    bool inCamp=_MinerCampBounds.w>0 && world.z>=_MinerCampBounds.z &&
        world.x>=_MinerCampBounds.x && world.x<=_MinerCampBounds.y;
    bool inApproach=_MinerApproachBounds.w>0 && world.z<_MinerApproachBounds.z &&
        world.x>=_MinerApproachBounds.x && world.x<=_MinerApproachBounds.y;
    return (inCamp && !inApproach) ? 0.h : 1.h;
}
// xyz is the brush centre. Signed squared radius, negative when full, zero when hidden.
float4 _VacuumBrushAxis;
half SandBrushOpacity(float3 delta, float4 brush)
{
    float depth = dot(delta, _VacuumBrushAxis.xyz);
    float d2 = dot(delta, delta) + depth * depth;
    float radiusSq = abs(brush.w);
    float aa = max(fwidth(d2), 0.0001);
    float width = max(radiusSq * 0.036, aa * 1.35);
    float outer = saturate((width - abs(d2 - radiusSq)) / aa + 0.5);
    // At arm's length the real perimeter extends outside the view. Add a faint
    // contact guide only while close, without moving the actual brush boundary.
    float3 toAim = brush.xyz - _WorldSpaceCameraPos;
    float guideSq = dot(toAim,toAim)*0.075;
    float fade = saturate(1.0 - guideSq * 3.0 / radiusSq);
    float guide = saturate((guideSq * 0.047 - abs(d2 - guideSq)) / aa + 0.5);
    return (half)max(outer,guide * fade * 0.72);
}
half3 SandBrushTint(half3 color, half opacity, float radiusSq)
{
    half3 tint = radiusSq < 0 ? half3(1.0,0.045,0.018) : half3(1.0,1.0,1.0);
    return lerp(color,tint,opacity * 0.93h);
}
#endif
