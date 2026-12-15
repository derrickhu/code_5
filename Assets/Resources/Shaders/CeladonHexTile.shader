Shader "SanGuo/CeladonHexTile"
{
    Properties
    {
        _Color ("Base Glaze Color", Color) = (0.61, 0.74, 0.66, 1)
        _RimColor ("Porcelain Rim Sheen", Color) = (0.94, 0.98, 0.94, 1)
        _SideTint ("Bevel & Skirt Tint", Color) = (0.68, 0.73, 0.71, 1)
        _CaptureGlow ("Capture Jade Pulse", Range(0, 1)) = 0
        _BuildableGlow ("Frontier Pulse", Range(0, 1)) = 0
        _HighlightColor ("Glow Accent", Color) = (0.44, 0.98, 0.74, 1)
    }
    SubShader
    {
        Tags { "Queue"="Geometry" "RenderType"="Opaque" }
        LOD 150

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            struct appdata
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                float2 uv : TEXCOORD0;
                fixed4 color : COLOR;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 worldNormal : TEXCOORD0;
                float3 worldPos : TEXCOORD1;
                float2 uv : TEXCOORD2;
                fixed4 vcol : COLOR;
            };

            fixed4 _Color, _RimColor, _SideTint, _HighlightColor;
            float _CaptureGlow, _BuildableGlow;

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.worldNormal = UnityObjectToWorldNormal(v.normal);
                o.worldPos = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.uv = v.uv;
                o.vcol = v.color;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float3 N = normalize(i.worldNormal);
                // Warm studio directional key light from top-left matching style_A_battle.png
                float3 L = normalize(float3(-0.56, 0.80, 0.34));
                float3 V = normalize(_WorldSpaceCameraPos - i.worldPos);
                float3 H = normalize(L + V);

                float ndl = saturate(dot(N, L));
                // Soft sunlit ambient fill so bevel edges stay delicate same-hue porcelain (zero dark charcoal seams!)
                float halfLambert = ndl * 0.28 + 0.72;
                // Velvety Song-celadon glaze highlight (soft satin sheen, zero harsh plastic)
                float spec = pow(saturate(dot(N, H)), 20.0) * 0.12;
                float fresnel = pow(1.0 - saturate(dot(N, V)), 3.0) * 0.14;

                // Subtle porcelain glaze depth variation
                float ceramicVar = sin(i.worldPos.x * 1.9 + i.worldPos.z * 1.4) * 0.014;
                float isTop = smoothstep(0.45, 0.85, N.y);

                // Ultra-delicate same-hue porcelain hairline crease (recedes cleanly behind buildings & units!)
                float innerGroove = smoothstep(0.75, 0.79, i.uv.y) * (1.0 - smoothstep(0.80, 0.84, i.uv.y));
                float bevelHighlight = smoothstep(0.79, 0.87, i.uv.y) * (1.0 - smoothstep(0.88, 0.94, i.uv.y));
                float domeSheen = (1.0 - smoothstep(0.0, 0.65, i.uv.y)) * 0.045;

                fixed3 baseCol = (_Color.rgb + ceramicVar) * i.vcol.rgb;
                fixed3 topCol = baseCol * fixed3(1.02, 1.01, 0.99);
                fixed3 sideCol = baseCol * fixed3(0.85, 0.87, 0.88);
                fixed3 lit = lerp(sideCol, topCol, isTop) * halfLambert;

                // Warm rim highlight on bevel + whisper-light celadon groove
                lit += _RimColor.rgb * ((bevelHighlight * 0.16 + fresnel + spec + domeSheen) * isTop);
                lit *= (1.0 - innerGroove * 0.045 * isTop);

                // Clean ceramic skirt depth at water line (never black cracks between interior hexes!)
                float skirtAO = lerp(0.76, 1.0, smoothstep(-0.38, 0.02, i.worldPos.y));
                lit *= skirtAO;

                // Refined buildable frontier highlight: crisp luminous warm-gold hairline rim
                if (_BuildableGlow > 0.001)
                {
                    float rimOnly = smoothstep(0.70, 0.86, i.uv.y) * isTop;
                    lit = lerp(lit, fixed3(1.0, 0.96, 0.72), rimOnly * _BuildableGlow * 0.76);
                    lit += fixed3(0.06, 0.08, 0.05) * _BuildableGlow * isTop;
                }

                // Live 3D emerald jade capture flash (1:1 homage to style_A_battle.png glowing flipped hexes!)
                if (_CaptureGlow > 0.001)
                {
                    float rim = smoothstep(0.32, 0.84, i.uv.y);
                    lit = lerp(lit, _HighlightColor.rgb, _CaptureGlow * (0.48 + 0.46 * rim));
                    lit += _HighlightColor.rgb * (_CaptureGlow * 0.22 * isTop);
                }

                return fixed4(lit, 1.0);
            }
            ENDCG
        }
    }
}
