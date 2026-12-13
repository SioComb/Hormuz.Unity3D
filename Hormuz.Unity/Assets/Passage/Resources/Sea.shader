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
    water=lerp(water,lerp(float3(.42,.67,.79),horizon(view),.43),.04+.67*fresnel);
    float2 uv=i.screen.xy/i.screen.w;
    uv.y=1-uv.y;
    float4 shore=tex2D(_Reflection,uv+gradient*float2(.042,.104));
    water=lerp(water,shore.rgb,saturate(shore.a)*(.38+.2*fresnel));
    water+=(1-shore.a)*float3(1,.78,.49)*(.23*pow(glint,32)+1.52*pow(glint,480));

    // A bow wave and diverging turbulent wake, oriented in ship space.
    float2 h=_Ship.xy;
    float x=dot(i.p.xz,float2(h.y,-h.x));
    float z=dot(i.p.xz,h)*(_Ship.z<0?-1:1);
    float aft=max(0,-z-120);
    float dist=abs(x-_Ship.w*min(90,aft*aft*.00018));
    float power=smoothstep(0,.85,abs(_Ship.z));
    float chop=noise2(float2(x*.13,z*.09+t*3))+wave*.4;
    float track=exp(-dist/(14+aft*.089))*smoothstep(0,55,aft)*exp(-aft/(130+power*600));
    float v=abs(dist-(19+aft*.235+wave*6));
    float fan=exp(-v/(3+aft*.017))*exp(-aft/490)*step(z,-115);
    float bow=abs(abs(x)-min(26,1.5+max(0,149-z)*.57)-chop*3);
    float wash=exp(-bow/4)*smoothstep(-145,90,z)*smoothstep(-156,-145,-z);
    float shadow=1-smoothstep(.81,1.32,length(float2((x-9)/30,(z-4)/164)));
    water*=1-shadow*.5;
    float bubbles=noise2(float2(x*1.2,(z+t*7)*.63));
    float foam=(track*1.25+fan*.76+wash*1.3)*(.42+chop)*sqrt(power)*(.28+1.12*bubbles);
    water=lerp(water,float3(.85,.99,1),saturate(foam*(.32+chop*.58)));
    float haze=1-exp(-range/27000);
    return float4(lerp(water,horizon(view),max(haze,smoothstep(28000,45000,range))),1);
}
ENDCG
}
}
}
