Shader "Passage/Shoreline" {
SubShader {
Pass {
Cull Off ZWrite Off ZTest Always
// Overlapping segment capsules contribute the nearest shore only.
Blend One One
BlendOp Max
CGPROGRAM
#pragma vertex vert
#pragma fragment frag
#include "UnityCG.cginc"
struct V { float4 pos:SV_POSITION; float3 segment:TEXCOORD0; };
V vert(float4 p:POSITION, float3 s:TEXCOORD0)
{
    V o;
    o.pos=UnityObjectToClipPos(p);
    o.segment=s;
    return o;
}
float4 frag(V i):SV_Target
{
    float3 s=i.segment;
    float2 delta=float2(s.x-clamp(s.x,0,s.z),s.y);
    return saturate(1-length(delta));
}
ENDCG
}
}
}
