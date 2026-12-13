Shader "Passage/Chart"
{
    Properties { _MainTex("Coast",2D)="black" {} }
    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            float4 _Frame, _Scope, _Crop, _Arrow;
            float4 _Lines[16];
            int _Count;
            float4 _Finish, _Return;
            float _Lost;

            float segment(float2 p, float4 seg)
            {
                float2 d = seg.zw - seg.xy;
                float t = saturate(dot(p - seg.xy,d) / max(dot(d,d),.00001));
                return length(p - (seg.xy + d*t));
            }

            float stroke(float d, float w)
            {
                return 1 - smoothstep(w-.35,w+.35,abs(d));
            }

            float4 frag(v2f_img i):SV_Target
            {
                float2 screen = float2(i.uv.x, 1-i.uv.y)*_Frame.xy;
                float2 p = screen - _Scope.xy;
                float r = length(p);
                float edge = length(max(abs(screen-_Frame.xy*.5)-_Frame.xy*.5+12,0));
                float3 ink = float3(.035,.086,.118);
                float3 aqua = float3(.32,.93,.86);
                float3 amber = float3(1,.72,.24);
                float3 col = ink + (1-screen.y/_Frame.y)*.025;
                col = lerp(col,float3(.24,.34,.37),stroke(edge-11,.65));
                if (screen.x>264 && screen.x<_Frame.x-20)
                {
                    float rule = min(abs(screen.y-54),min(abs(screen.y-143),abs(screen.y-207)));
                    col = lerp(col,float3(.18,.31,.34),stroke(rule,.42));
                    if (screen.x<269 && screen.y>20 && screen.y<39) col = lerp(aqua,amber,_Lost);
                }
                float radius = _Scope.z;
                if (r <= radius)
                {
                    // The chart, lines and their full stroke widths share this single mask.
                    float2 uv = _Crop.xy + _Crop.zw*(.5 + p*float2(1,-1)*_Scope.w);
                    float land = smoothstep(.18,.64,tex2D(_MainTex,uv).r);
                    col = lerp(float3(.026,.155,.191),float3(.63,.54,.38),land);
                    col += float3(.22,.21,.17)*4*land*(1-land);
                    float rings = min(abs(r-radius/3),abs(r-2*radius/3));
                    col = lerp(col,float3(.72,.91,.84),stroke(rings,.47)*.55);
                    col = lerp(col,float3(.64,.83,.78),stroke(min(abs(p.x),abs(p.y)),.35)*.32);
                    float d=10000, node=10000;
                    for (int j=0; j<_Count; ++j)
                    {
                        d=min(d,segment(p,_Lines[j]));
                        node=min(node,length(p-_Lines[j].zw));
                    }
                    col=lerp(col,ink,stroke(d,1.9)*.7);
                    col=lerp(col,aqua,stroke(d,.94));
                    col=lerp(col,ink,stroke(node,3.3));
                    col=lerp(col,aqua,stroke(node-3,1));
                    col=lerp(col,amber,stroke(segment(p,_Finish),1.15));
                    if (_Lost>.5 && frac(r/7)<.61)
                        col=lerp(col,amber,stroke(segment(p,_Return),1.1));
                    float2 f=_Arrow.xy;
                    float h=dot(p,f), side=abs(dot(p,float2(f.y,-f.x)));
                    float shape=max(side-(12-h)*.39,-4-h+side*.49);
                    col=lerp(col,ink,stroke(r,10)*.82);
                    col=lerp(col,ink,1-smoothstep(.9,1.45,shape));
                    col=lerp(col,amber,1-smoothstep(-.28,.28,shape));
                    col=lerp(col,float3(1,.91,.65),stroke(r,1.55));
                }
                else if (r<radius+8)
                {
                    float a=atan2(p.y,p.x);
                    float tick=abs(sin(a*36))*r/36;
                    float major=abs(sin(a*6))*r/6;
                    if (r<radius+4 || major<1)
                        col=lerp(col,float3(.56,.72,.73),stroke(tick,major<1?.78:.4));
                }
                col=lerp(col,float3(.53,.74,.73),stroke(r-radius,.7));
                return float4(col,1-smoothstep(11.5,12.0,edge));
            }
            ENDCG
        }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _Glyphs;
            struct Vertex { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; float4 c:COLOR; };
            Vertex vert(float4 pos:POSITION, float2 uv:TEXCOORD0, float4 c:COLOR)
            {
                Vertex v; v.pos=UnityObjectToClipPos(pos); v.uv=uv; v.c=c; return v;
            }
            float4 frag(Vertex v):SV_Target {return float4(v.c.rgb, v.c.a*tex2D(_Glyphs,v.uv).a);}
            ENDCG
        }
    }
}
