#include "UnityCG.cginc"
float4 _EastNorth;
float4 _Ship; // east, north unit heading, speed fraction, yaw
static const float3 sun = float3(0.738,0.272,-0.618);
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
    return lerp(float3(.80,.84,.83),float3(1,.82,.60),pow(saturate(dot(ray,sun)),4));
}
float3 sky(float3 ray)
{
    float light=saturate(dot(ray,sun));
    float3 base=lerp(horizon(ray),float3(.16,.44,.67),1-exp(-max(0,ray.y)*3.9));
    float2 uv=ray.xz/max(.06,ray.y)*float2(.8,2.3);
    float wisps=noise2(uv)*.55+noise2(uv*2.5)*.29+noise2(uv*7)*.16;
    base=lerp(base,float3(1,.95,.85),smoothstep(.5,.82,wisps)*smoothstep(.05,.33,ray.y)*.53);
    return base+float3(1,.78,.46)*(.4*pow(light,40)+.35*pow(light,450)+1.9*smoothstep(.99982,.99995,light));
}
