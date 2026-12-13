Shader "Passage/Atmosphere" {
SubShader { Tags {"Queue"="Background"}
Pass {
Cull Off ZWrite Off
CGPROGRAM
#pragma vertex vert
#pragma fragment frag
#include "Passage.cginc"
struct V {float4 pos:SV_POSITION;float3 ray:TEXCOORD0;};
V vert(float4 v:POSITION)
{
    V o; o.pos=UnityObjectToClipPos(v);
    o.ray=mul(unity_ObjectToWorld,v).xyz-_WorldSpaceCameraPos;
    return o;
}
float4 frag(V i):SV_Target {return float4(sky(normalize(i.ray)),1);}
ENDCG
}
}
}
