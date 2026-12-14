Shader "Passage/Waterfront" {
SubShader {
Pass {
Cull Off
CGPROGRAM
#pragma vertex vert
#pragma fragment frag
#pragma target 3.0
#include "Passage.cginc"
struct V {
    float4 pos:SV_POSITION;
    float3 world:TEXCOORD0;
    float3 normal:TEXCOORD1;
    float3 local:TEXCOORD2;
    float4 paint:COLOR;
};
V vert(float4 v:POSITION, float3 normal:NORMAL, float4 colour:COLOR)
{
    V o;
    o.pos=UnityObjectToClipPos(v);
    o.world=mul(unity_ObjectToWorld,v).xyz;
    o.normal=UnityObjectToWorldNormal(normal);
    o.local=v.xyz;
    o.paint=colour;
    return o;
}

float4 frag(V i):SV_Target
{
    clip(i.world.y);
    float3 eye=i.world-_WorldSpaceCameraPos;
    float range=length(eye);
    float night=1-smoothstep(-.11,.06,sun.y);
    float3 n=normalize(i.normal);
    float3 colour=i.paint.rgb;
    float3 emission=0;
    // Vertex alpha distinguishes lamps, building walls and ordinary painted parts.
    if(i.paint.a<.25)
    {
        emission=colour*lerp(2.5,1,smoothstep(1800,6300,range));
    }
    else if(i.paint.a<.75 && abs(n.y)<.5)
    {
        float2 uv=float2(i.local.x+i.local.z,i.local.y)/float2(5.6,3.7);
        float random=hash(floor(uv));
        float2 pane=abs(frac(uv)-.5);
        float window=step(pane.x,.26)*step(pane.y,.25);
        float distanceFade=smoothstep(1600,5800,range);
        colour=lerp(colour,float3(.12,.21,.26),lerp(window,.26,distanceFade));
        float3 tint=lerp(float3(1,.51,.19),float3(1,.86,.62),random);
        // At long range blend to block averages instead of shimmering sub-pixel windows.
        float block=hash(floor(i.local.xz/80));
        emission=lerp(tint*window*step(.42,random),float3(.26,.16,.083)*(.35+block),distanceFade);
    }
    float3 ambient=lerp(float3(.13,.18,.3),float3(.47,.54,.63),daylight());
    colour*=ambient*(1+.18*max(n.y,0))+.64*sunlight()*saturate(dot(n,sun));
    colour*=lerp(.73,1,smoothstep(0,16,i.world.y));
    colour+=emission*night;
    float3 ray=eye/range;
    colour=aerial(colour,ray,range,i.world.y);
    return float4(lerp(colour,horizon(ray),smoothstep(24500,31000,range)),1);
}
ENDCG
}
}
}
