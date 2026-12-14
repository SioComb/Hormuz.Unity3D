#include "UnityCG.cginc"
float4 _EastNorth;
float4 _Ship; // east, north unit heading, signed speed fraction
float3 _Sun;
#define sun _Sun
float daylight() { return smoothstep(-.13,.19,sun.y); }
float twilight() { return 1-smoothstep(.015,.30,abs(sun.y)); }
float3 sunlight() { return lerp(float3(1,.47,.21),float3(1,.93,.80),smoothstep(0,.48,sun.y))*smoothstep(-.06,.08,sun.y); }
float hash(float2 p)
{
    float3 q=frac(p.xyx*float3(.1031,.1030,.0973));
    q+=dot(q,q.yzx+33.33);
    return frac((q.x+q.y)*q.z);
}
float noise2(float2 p)
{
    float2 i=floor(p),f=frac(p);
    f=f*f*(3-2*f);
    return lerp(lerp(hash(i),hash(i+float2(1,0)),f.x),
                lerp(hash(i+float2(0,1)),hash(i+1),f.x),f.y);
}
float3 horizon(float3 ray)
{
    float facing=saturate(dot(ray,sun));
    facing*=facing;
    float3 base=lerp(float3(.078,.125,.206),float3(.71,.815,.875),daylight());
    base=lerp(base,float3(.85,.48,.37),twilight()*.52);
    return lerp(base,float3(1,.81,.60),facing*facing*(.48*daylight()+.50*twilight()));
}
// Low haze builds faster over water than along the high ridges.
float3 aerial(float3 colour, float3 ray, float distanceM, float elevation)
{
    float low=exp2(-max(elevation,0)*.0022);
    float density=(.70+.42*low)*(1+.36*twilight());
    float fog=1-exp2(-distanceM*density*.000049);
    float3 veil=horizon(ray);
    float blue=daylight()*(1-twilight())*(1-saturate(dot(ray,sun)));
    veil*=1-float3(.21,.10,.018)*blue*(1-smoothstep(17000,45000,distanceM));
    return lerp(colour,veil,lerp(fog,1,smoothstep(30000,45000,distanceM)));
}
float3 sky(float3 ray)
{
    float light=saturate(dot(ray,sun));
    float3 zenith=lerp(float3(.012,.024,.08),float3(.12,.39,.68),daylight());
    float3 base=lerp(horizon(ray),zenith,1-exp(-max(0,ray.y)*4.6));
    base+=float3(.06,.034,.012)*daylight()*exp2(-abs(ray.y-.018)*55);
    float2 uv=ray.xz/max(.06,ray.y)*float2(.8,2.3);
    float wisps=noise2(uv)*.55+noise2(uv*2.5)*.29+noise2(uv*7)*.16;
    float3 clouds=lerp(float3(.09,.13,.21),float3(1,.96,.89),daylight())+twilight()*float3(.28,.09,.04);
    base=lerp(base,clouds,smoothstep(.45,.8,wisps)*smoothstep(.05,.33,ray.y)*.69);
    if(sun.y<.19)
    {
        float stars=step(.998,hash(floor(ray.xz/max(.1,ray.y)*410)));
        base+=stars*(1-daylight())*smoothstep(.1,.45,ray.y)*.52;
    }
    return base+sunlight()*(.36*pow(light,40)+.37*pow(light,450)+1.9*smoothstep(.99982,.99995,light));
}
