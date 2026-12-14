Shader "Passage/Solid" {
Properties {
    _Rock("Terrain",Float)=0
    [HideInInspector] _Coast("Coast proximity", 2D) = "black" {}
}
SubShader {
Pass {
Cull Off
CGPROGRAM
#pragma vertex vert
#pragma fragment frag
#pragma target 3.0
#include "Passage.cginc"
float _Rock;
sampler2D _Coast;
float4 _CoastFrame;
float4 _Streets[8]; // centre.xy, seaward axis.zw
int _DistrictCount;
// Regional palettes in projected km. Blending at vertices keeps these
// coordinates stable when the player origin or terrain LOD changes.
float region(float2 p, float2 centre, float2 radius)
{
    float2 d=(p-centre)/radius;
    return 1-smoothstep(.25,1,dot(d,d));
}
float3 limestone(float2 p)
{
    float3 rock=lerp(float3(.67,.52,.39),float3(.51,.41,.37),smoothstep(-240,140,p.y));
    float kharg=region(p,float2(-583,330),float2(22,24));
    float qeshm=region(p,float2(-66,45),float2(106,39));
    float musandam=region(p,float2(-7,-45),float2(55,65));
    float hormuz=region(p,float2(14,73),float2(10,10));
    rock=lerp(rock,float3(.79,.70,.54),kharg);
    rock=lerp(rock,float3(.82,.66,.45),qeshm);
    rock=lerp(rock,float3(.48,.385,.32),musandam);
    return lerp(rock,float3(.73,.305,.19),hormuz);
}
struct V {float4 pos:SV_POSITION;float3 p:TEXCOORD0;float3 n:TEXCOORD1;float4 paint:COLOR;float3 local:TEXCOORD2;};
V vert(float4 v:POSITION,float3 n:NORMAL,float4 c:COLOR)
{
    V o; o.pos=UnityObjectToClipPos(v);o.p=mul(unity_ObjectToWorld,v).xyz;
    o.n=UnityObjectToWorldNormal(n);o.paint=c;o.local=v.xyz;
    if(_Rock>.5) o.paint.rgb=limestone((o.p.xz+_EastNorth.xy)*.001);
    return o;
}
float4 frag(V i):SV_Target
{
    clip(i.p.y+0.02);
    float3 dir=normalize(i.p-_WorldSpaceCameraPos);
    float3 normal=normalize(i.n);
    float3 col=i.paint.rgb;
    float3 streetLight=0;
    float distanceM=length(i.p-_WorldSpaceCameraPos);
    if(_Rock>.5)
    {
        float2 p=i.p.xz+_EastNorth.xy;
        float3 facet=normalize(cross(ddy(i.p),ddx(i.p)));
        normal=normalize(lerp(normal,facet*sign(facet.y),.31));
        float height=i.p.y;
        float cliff=smoothstep(.018,.18,1-normal.y);
        float detail=1-smoothstep(1100,8500,distanceM);
        float stone=noise2(p*.0027);
        float bed=height*.057+sin(p.x*.003+p.y*.005)*1.5+p.y*.004+stone*2;
        float layers=noise2(float2((p.x+p.y)*.008,bed));
        float fault=abs(noise2(p*float2(.022,.008)+stone)*2-1);
        float grit=(noise2(p*.17)-.5)*detail;
        float3 rock=col*(.64+.37*stone+.28*layers+.13*fault+.17*grit);
        rock=lerp(rock,rock.bgr*.85,.21*cliff);
        float beach=(1-cliff)*(1-smoothstep(3,14+5*stone,height));
        float sandbars=noise2(p*float2(.005,.023)+stone*2);
        float3 sand=lerp(float3(.705,.54,.355),float3(.944,.854,.68),.64*stone+.36*sandbars);
        sand*=.89+.18*noise2(p*.024)+.12*grit;
        col=lerp(rock,sand,beach);
        // The DEM contains flat inland areas at 1 m. Only darken the water's edge.
        float2 uv=(i.p.xz+_CoastFrame.xy)*_CoastFrame.z+.5;
        float mask=tex2D(_Coast,uv).r*(1-smoothstep(6200,8100,length(i.p.xz)));
        float wet=smoothstep(.935,.99,mask)*(1-smoothstep(.7,3.5+grit,height));
        col*=1-wet*float3(.34,.28,.20);
        // Inverse of Site.Point. Keep the pavement aligned with building rows
        // across changes of terrain detail and the floating player origin.
        if(distanceM<12000)
        {
            [loop] for(int j=0;j<_DistrictCount;++j)
            {
                float4 site=_Streets[j];
                float2 d=p-site.xy;
                if(dot(d,d)>1100*1100) continue;
                float2 q=float2(dot(d,float2(site.w,-site.z)),dot(d,site.zw));
                float2 edge=smoothstep(float2(742,270),float2(792,307),abs(q+float2(0,325)));
                float yard=(1-edge.x)*(1-edge.y)*(1-cliff)*(1-wet)*(1-smoothstep(5000,12000,distanceM));
                float2 cell=float2(73,77);
                float2 road=abs(frac((q+float2(0,100))/cell)-.5)*cell;
                float street=1-smoothstep(4,7,min(abs(q.y+46),min(road.x,road.y)));
                float3 paving=lerp(float3(.63,.56,.47),float3(.31,.30,.29),street);
                col=lerp(col,paving*(.87+.21*stone+.12*grit),yard);
                float2 lamp=float2(frac(q.x/62+.5)*62-31,q.y+46);
                streetLight=yard*float3(.32,.14,.04)*exp2(-.003*dot(lamp,lamp))*(1-daylight());
                break;
            }
        }
        float3 rough=float3(fault-.4,.16*(layers-.5),layers-.5);
        normal=normalize(normal+rough*(.15+.32*detail)*(1-.85*beach));
    }
    float lit=saturate(dot(normal,sun));
    float3 ambient=lerp(float3(.14,.19,.31),float3(.48,.55,.65),daylight());
    col*=ambient*(1+.27*max(normal.y,0))+sunlight()*.71*lit;
    col+=streetLight;
    if(_Rock<.5)
    {
        float2 plate=float2(i.local.z+i.local.x,i.local.y);
        float streak=noise2(plate*float2(2,.15));
        float salt=1-smoothstep(1,5,i.local.y+streak);
        col*=.88+.16*streak+.08*noise2(plate*.7)-salt*.17;
        float spec=pow(saturate(dot(reflect(dir,normal),sun)),35);
        col+=sunlight()*(.22+.38*salt)*spec;
        float windows=1-i.paint.a;
        col+=windows*(1-daylight())*float3(.86,.59,.27);
    }
    return float4(aerial(col,dir,distanceM,i.p.y),1);
}
ENDCG
}
}
}
