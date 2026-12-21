Shader "CaveGame/VectorRope"
{
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "DisableBatching"="True" }
        Pass
        {
            Cull Off
            ZWrite Off
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"

            struct Input
            {
                float4 vertex : POSITION;
                float4 color : COLOR;
                float4 uv : TEXCOORD0;
                float2 ends : TEXCOORD1;
                float4 pattern : TEXCOORD2;
            };
            struct Output
            {
                float4 vertex : SV_POSITION;
                float4 color : COLOR;
                float4 uv : TEXCOORD0;
                float2 ends : TEXCOORD1;
                float4 pattern : TEXCOORD2;
            };
            Output vert(Input v)
            {
                Output o;
                o.vertex = UnityObjectToClipPos(v.vertex);
                o.color = v.color;
                o.uv = v.uv;
                o.ends = v.ends;
                o.pattern = v.pattern;
                return o;
            }

            float4 paint(float3 rgb, float alpha)
            {
                #ifndef UNITY_COLORSPACE_GAMMA
                rgb = GammaToLinearSpace(saturate(rgb));
                #endif
                return float4(rgb, alpha);
            }

            float4 frag(Output i) : SV_Target
            {
                float x = i.uv.x, y = i.uv.y;
                float end = min(x, i.uv.z - x);
                float r = length(float2(y, min(end, 0.0)));
                float aa = max(.001, .58 * fwidth(r));
                float light = dot(i.pattern.zw, float2(-.45, .89));
                float top = i.pattern.y;
                float fade = lerp(1, smoothstep(0, min(.36, i.uv.z * .2), end), top);
                float3 ink = float3(.19, .12, .10);

                if (i.uv.w < .5)
                {
                    float edge = 1 - smoothstep(.60-aa, .60+aa, r);
                    float shadow = length(float2(y + light * .31, min(end, 0.0)));
                    float shade = .31 * (1 - smoothstep(.54, .78, shadow));
                    shade *= lerp(1, smoothstep(0, .74, end), top);
                    return paint(ink, max(edge, shade) * fade * i.color.a);
                }

                // Шевроны вдоль касательной. Сглаживание зависит от размера пикселя.
                float u = (x + i.pattern.x + .54 * abs(y)) / .62;
                float dx = max(.002, .5 * fwidth(u));
                float seam = abs(frac(u + .5) - .5);
                float ridge = abs(frac(u + .34) - .5);
                float tracer = abs(frac((u + 2.5) / 5) - .5) * 5;
                float strength = 1 - smoothstep(.19, .49, dx);
                float3 c = i.color.rgb;
                float side = r - .065 * light * y;
                c *= lerp(float3(1,1,1), float3(.67,.52,.56), smoothstep(.27,.53,side));
                c *= 1 - strength * (.26 * (1 - smoothstep(.055-dx,.055+dx,seam))
                    + .25 * (1 - smoothstep(.11-dx,.11+dx,tracer)));
                float shine = .36 * strength * (1 - smoothstep(.055-dx,.055+dx,ridge));
                shine += .25 * (1 - smoothstep(.012,.10+aa,abs(y - .23 * light)));
                c = lerp(c, float3(1,.97,.81), shine);
                // Тёмная термоусадка и золотая метка только у открытых концов.
                float tip = min(x + (1-i.ends.x)*10, i.uv.z - x + (1-i.ends.y)*10);
                float ax = max(.001, .55*fwidth(x));
                float sleeve = 1 - smoothstep(.65-ax,.65+ax,tip);
                float3 cap = float3(.21,.26,.32) * (1 - .5 * smoothstep(.25,.5,r));
                cap += .34 * (1 - smoothstep(.025,.10+aa,abs(y - .24*light)));
                cap = lerp(cap, float3(.99,.82,.46), 1 - smoothstep(.083-ax,.083+ax,abs(tip-.32)));
                cap = lerp(cap, ink, smoothstep(.54-ax,.54+ax,tip));
                c = lerp(c, cap, sleeve);
                return paint(c, (1 - smoothstep(.51-aa,.51+aa,r)) * fade * i.color.a);
            }
            ENDHLSL
        }
    }
}
