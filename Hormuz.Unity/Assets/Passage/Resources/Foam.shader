Shader "Passage/Foam" {
SubShader {
Tags { "Queue"="Transparent" "RenderType"="Transparent" }
Pass {
Cull Off ZWrite Off Blend SrcAlpha OneMinusSrcAlpha
CGPROGRAM
#pragma vertex vert
#pragma fragment frag
#include "Passage.cginc"
float _Spray;
struct V { float4 pos:SV_POSITION; float3 uv:TEXCOORD0; float2 world:TEXCOORD1; };
V vert(float4 v:POSITION, float3 uv:TEXCOORD0)
{
    V o;
    o.pos=UnityObjectToClipPos(v);
    o.uv=uv;
    o.world=mul(unity_ObjectToWorld,v).xz;
    return o;
}
float4 frag(V i):SV_Target
{
    float2 p=i.world;
    float t=_Time.y;
    float noise=noise2(p*.32+t*.45)*.65+noise2(p*1.17-t)*.35;
    float alpha;
    if (_Spray > .5)
    {
        float2 r=i.uv.xy*2-1;
        alpha=saturate(1-dot(r,r))*(.22+.55*noise);
    }
    else
    {
        float x=abs(i.uv.x);
        float track=exp(-x*4);
        float fan=exp(-abs(x-.68+.15*noise)*11);
        alpha=(track+fan*.72)*i.uv.z*smoothstep(.19,.82,noise)*1.5;
    }
    return float4(float3(.84,.97,1)*(.24+.76*daylight()),saturate(alpha));
}
ENDCG
}
}
}
