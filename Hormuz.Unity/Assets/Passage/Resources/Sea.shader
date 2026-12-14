Shader "Passage/Sea" {
SubShader {
Pass {
Cull Off
CGPROGRAM
#pragma vertex vert
#pragma fragment frag
#pragma target 3.0
#include "Passage.cginc"
sampler2D _Reflection;
struct V {float4 screen:TEXCOORD1;float4 pos:SV_POSITION;float3 p:TEXCOORD0;};
V vert(float4 v:POSITION)
{
    V o;o.pos=UnityObjectToClipPos(v);o.screen=ComputeScreenPos(o.pos);o.p=mul(unity_ObjectToWorld,v).xyz;return o;
}
float swell(float2 uv, float t)
{
    float2 a=uv*float2(.06,.18)+float2(t*.35,-t*.8);
    float2 b=float2(uv.x+uv.y,uv.y-uv.x)*float2(.27,.09)+t*.61;
    return noise2(a)+.52*noise2(b)+.22*noise2(a*3.9-t);
}
float4 frag(V i):SV_Target
{
    float3 view=i.p-_WorldSpaceCameraPos;
    float range=length(view);
    view/=range;
    float2 p=i.p.xz+_EastNorth.xy;
    float t=_Time.y;
    float wave=swell(p,t);
    float2 gradient=float2(swell(p+float2(.65,0),t),swell(p+float2(0,.65),t))-wave;
    gradient*=lerp(1,.08,smoothstep(400,4200,range));
    float3 n=normalize(float3(gradient.x,1,gradient.y));
    float3 mirror=reflect(view,n);
    float glint=saturate(dot(mirror,sun));
    float fresnel=pow(saturate(1-dot(n,-view)),4);
    float3 water=lerp(float3(.022,.18,.26),float3(.075,.43,.48),saturate(lerp(wave,.86,smoothstep(600,4200,range))*.43+noise2(p*.002)*.37));
    water*=lerp(float3(.13,.17,.29),float3(1,1,1),daylight());
    float3 reflectedSky=lerp(horizon(mirror),float3(.16,.42,.68)*(.12+.88*daylight()),saturate(mirror.y*2));
    water=lerp(water,reflectedSky,.08+.79*fresnel);
    float2 uv=i.screen.xy/i.screen.w;
    uv.y=1-uv.y;
    float2 warp=gradient*float2(.036,.085);
    float4 shore=tex2D(_Reflection,uv+warp);
    float strength=.43+.35*fresnel;
    water=water*(1-shore.a*strength)+shore.rgb*strength;
    water+=(1-shore.a)*sunlight()*(.26*pow(glint,32)+1.8*pow(glint,480));

    // Local bow wash only. The trail follows the simulated stern in a separate strip.
    float2 h=_Ship.xy;
    float x=dot(i.p.xz,float2(h.y,-h.x));
    float z=dot(i.p.xz,h);
    float shadow=1-smoothstep(.81,1.32,length(float2((x-9)/30,(z-4)/164)));
    water*=1-shadow*.5;
    if(abs(x)<70 && abs(z)<165 && _Ship.z>0)
    {
        float power=saturate(_Ship.z);
        float chop=noise2(float2(x*.13,z*.09+t*3))+wave*.4;
        float bow=abs(abs(x)-min(26,2+max(0,149-z)*.68)-chop*(2+power*6));
        float wash=exp(-bow/(1+power*5))*smoothstep(-145,90,z)*smoothstep(-156,-145,-z);
        float bubbles=noise2(float2(x*1.2,(z+t*7)*.63));
        water=lerp(water,float3(.85,.99,1)*(.24+.76*daylight()),saturate(wash*(.4+chop)*power*(.45+1.6*bubbles)));
    }
    float haze=1-exp(-range/27000);
    return float4(lerp(water,horizon(view),max(haze,smoothstep(28000,45000,range))),1);
}
ENDCG
}
}
}
