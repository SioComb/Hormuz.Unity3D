Shader "Passage/HarbourLights" {
SubShader {
Tags {"Queue"="Transparent" "RenderType"="Transparent"}
Pass {
Cull Off ZWrite Off Blend One One
ColorMask RGB
CGPROGRAM
#pragma vertex vert
#pragma fragment frag
#include "Passage.cginc"
struct V { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; float3 light:COLOR; };
V vert(float4 p:POSITION, float3 corner:TEXCOORD0, float4 tint:COLOR)
{
    V o;
    float3 eye=UnityObjectToViewPos(p);
    float range=length(eye);
    // Keep a small core visible far from shore. Depth-test against opaque
    // geometry, with enough offset to clear the lamp housing itself.
    eye.xy+=corner.xy*(corner.z+.0012*range);
    eye.z+=3;
    o.pos=mul(UNITY_MATRIX_P,float4(eye,1));
    o.uv=corner.xy;
    // A row of additive halos viewed end-on can overlap into one bright bar.
    // Let distant lamps keep their solid cores without stacking full halos.
    float falloff=1-smoothstep(1500,5600,range);
    o.light=tint.rgb*(1-smoothstep(-.11,.06,sun.y))*falloff*falloff;
    return o;
}
float4 frag(V i):SV_Target
{
    float r=dot(i.uv,i.uv);
    float intensity=.42*exp2(-6*r)+.96*exp2(-64*r);
    return float4(i.light*intensity,0);
}
ENDCG
}
}
}
