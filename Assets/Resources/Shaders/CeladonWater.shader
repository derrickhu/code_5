Shader "SanGuo/CeladonWater"
{
    Properties
    {
        _DeepColor ("Deep Celadon River", Color) = (0.19, 0.37, 0.36, 1)
        _MidColor ("Mid Song Celadon", Color) = (0.28, 0.50, 0.47, 1)
        _ShallowColor ("Sunlit Channel Jade", Color) = (0.40, 0.65, 0.60, 1)
        _CausticColor ("Silk Caustic Shimmer", Color) = (0.76, 0.92, 0.87, 1)
        _SwirlColor ("Painted Cloud Swirl", Color) = (0.58, 0.78, 0.73, 1)
        _SunColor ("Top-Left Studio Sun", Color) = (0.94, 0.92, 0.82, 1)
        _Speed ("Flow Speed", Float) = 0.16
    }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Opaque" }
        LOD 100
        Cull Off
        ZWrite On

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            struct appdata { float4 vertex : POSITION; float2 uv : TEXCOORD0; };
            struct v2f { float4 pos : SV_POSITION; float3 worldPos : TEXCOORD0; float2 uv : TEXCOORD1; };

            fixed4 _DeepColor, _MidColor, _ShallowColor, _CausticColor, _SwirlColor, _SunColor;
            float _Speed;

            float hash21(float2 p)
            {
                p = frac(p * float2(127.1, 311.7));
                p += dot(p, p + 34.5);
                return frac(p.x * p.y);
            }

            float vnoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float a = hash21(i);
                float b = hash21(i + float2(1.0, 0.0));
                float c = hash21(i + float2(0.0, 1.0));
                float d = hash21(i + float2(1.0, 1.0));
                return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
            }

            float fbm(float2 p)
            {
                float v = 0.0;
                float a = 0.5;
                for (int k = 0; k < 4; k++)
                {
                    v += a * vnoise(p);
                    p = p * 2.03 + float2(11.7, 5.3);
                    a *= 0.5;
                }
                return v;
            }

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.worldPos = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.uv = v.uv;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float t = _Time.y * _Speed;
                float2 wp = i.worldPos.xz;

                // 1. Calm Song-dynasty celadon river depth gradient:
                //    Brighter translucent jade-turquoise along the central river strait (z near 0),
                //    deeper serene celadon-teal around outer perimeter so porcelain islands pop!
                float riverBelt = exp(-wp.y * wp.y * 0.055);
                float radial = saturate(length(wp * float2(0.11, 0.068)));
                fixed3 baseCol = lerp(_MidColor.rgb, _DeepColor.rgb, smoothstep(0.30, 1.15, radial));
                baseCol = lerp(baseCol, _ShallowColor.rgb, riverBelt * 0.62 * (1.0 - radial * 0.45));

                // 2. Fine, delicate water caustics ONLY in the sunlit river channel (never blotchy clouds!)
                float2 cp = wp * 0.52;
                float warp1 = fbm(cp * 0.75 + float2(t * 0.55, -t * 0.30));
                float warp2 = fbm(cp * 1.15 + float2(-t * 0.40, t * 0.45) + warp1 * 0.9);
                float ridge = 1.0 - abs(warp1 - warp2) * 3.8;
                float fineCaustic = pow(saturate(ridge), 4.0);

                // Secondary crisp diamond-net caustic ripples in river channel
                float netA = sin(wp.x * 2.6 + warp1 * 4.5 + t * 1.4) * sin(wp.y * 2.9 - warp2 * 4.2 - t * 1.1);
                float netLine = smoothstep(0.62, 0.96, abs(netA)) * 0.35;

                float causticMask = saturate(riverBelt * 0.95 + (1.0 - radial) * 0.22);
                baseCol += _CausticColor.rgb * (fineCaustic * 0.24 + netLine * 0.10) * causticMask;

                // 3. Subtle Song-dynasty silk-painted concentric water swirls in the outer calm bays
                float2 sw = wp * 0.22 + float2(warp1 * 0.75, warp2 * 0.75);
                float swirlWave = sin(length(sw * float2(1.0, 1.3)) * 5.2 - t * 0.8 + atan2(sw.y, sw.x) * 2.0);
                float silkRibbon = smoothstep(0.72, 0.96, swirlWave) * (1.0 - smoothstep(0.96, 1.0, swirlWave));
                float outerMask = smoothstep(0.22, 0.72, radial) * (1.0 - smoothstep(0.95, 1.35, radial));
                baseCol = lerp(baseCol, _SwirlColor.rgb, silkRibbon * 0.22 * outerMask);

                // 4. Gentle warm studio key-light wash from upper-left + subtle top/bottom museum vignette
                float sun = saturate(1.0 - length(wp - float2(-4.5, 4.0)) * 0.068);
                baseCol = lerp(baseCol, _SunColor.rgb, sun * 0.14);

                float edgeVig = smoothstep(7.5, 14.5, abs(wp.y)) * 0.24 + smoothstep(4.2, 8.5, abs(wp.x)) * 0.14;
                baseCol *= (1.0 - edgeVig);

                return fixed4(baseCol, 1.0);
            }
            ENDCG
        }
    }
}
