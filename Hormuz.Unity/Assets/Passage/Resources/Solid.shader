Shader "Passage/Solid" {
Properties { _Rock("Terrain",Float)=0 }
SubShader {
Pass {
Cull Off
CGPROGRAM
#pragma vertex vert
#pragma fragment frag
#pragma target 3.0
#include "Passage.cginc"
float _Rock;
struct V {float4 pos:SV_POSITION;float3 p:TEXCOORD0;float3 n:TEXCOORD1;float4 paint:COLOR;};
V vert(float4 v:POSITION,float3 n:NORMAL,float4 c:COLOR)
{
    V o; o.pos=UnityObjectToClipPos(v);o.p=mul(unity_ObjectToWorld,v).xyz;
    o.n=UnityObjectToWorldNormal(n);o.paint=c;return o;
}
float4 frag(V i):SV_Target
{
    clip(i.p.y+0.02);
    float3 dir=normalize(i.p-_WorldSpaceCameraPos);
    float3 normal=normalize(i.n);
    float3 col=i.paint.rgb;
    if(_Rock>.5)
    {
        float2 p=i.p.xz+_EastNorth.xy;
        float3 facet=normalize(cross(ddy(i.p),ddx(i.p)));
        normal=normalize(lerp(normal,facet*sign(facet.y),.31));
        float crack=noise2(p*.003)*3+noise2(p*.018)*.71;
        float bed=i.p.y*.045+sin(p.x*.002+p.y*.003)*2.2+p.y*.006+crack;
        float layers=noise2(float2((p.x+p.y)*.015,bed*2.4));
        float grit=noise2(p*.26)*.6+noise2(p*.63)*.4;
        float fault=abs(noise2(p*float2(.028,.009)+crack*.32)*2-1);
        normal=normalize(normal+float3(fault-.32,.18*(layers-.5),layers-.5)*.39);
        float stone=noise2(p*.007)+.55*noise2(p*.029)+.18*noise2(p*.19);
        float strata=noise2(float2(p.x*.003,bed))*.14+.04*sin(bed*3);
        col=lerp(float3(.42,.25,.20),float3(.89,.67,.44),saturate(stone*.32+strata+(layers+fault)*.32));
        col*=.77+.22*layers+.14*fault+.25*grit;
        col=lerp(float3(.92,.78,.58),col,smoothstep(4,65,i.p.y));
        col=lerp(float3(.44,.36,.26),col,smoothstep(-2,4,i.p.y));
    }
    float lit=saturate(dot(normal,sun));
    col*=float3(.47,.54,.64)+.18*max(normal.y,0)+float3(.70,.59,.44)*lit;
    if(_Rock<.5) col+=float3(.22,.18,.12)*pow(saturate(dot(reflect(dir,normal),sun)),20);
    float distanceM=length(i.p-_WorldSpaceCameraPos);
    float haze=1-exp(-distanceM/21500);
    haze=lerp(haze,1,smoothstep(31000,45700,distanceM));
    return float4(lerp(col,horizon(dir),haze),1);
}
ENDCG
}
}
}
