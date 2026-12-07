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
                float halfLambert = ndl * 0.50 + 0.50;
                // Velvety Song-celadon glaze highlight (soft satin sheen, zero harsh plastic)
                float spec = pow(saturate(dot(N, H)), 18.0) * 0.18;
                float fresnel = pow(1.0 - saturate(dot(N, V)), 2.8) * 0.20;

                // Subtle porcelain glaze crackle / warm ceramic depth gradient
                float ceramicVar = sin(i.worldPos.x * 1.9 + i.worldPos.z * 1.4) * 0.022;
                float isTop = smoothstep(0.55, 0.88, N.y);

                // Museum carved celadon inner-bevel rim + subtle recessed frame groove
                float innerGroove = smoothstep(0.68, 0.74, i.uv.y) * (1.0 - smoothstep(0.75, 0.80, i.uv.y));
                float bevelHighlight = smoothstep(0.76, 0.85, i.uv.y) * (1.0 - smoothstep(0.87, 0.95, i.uv.y));
                // Subtle center domed sheen (like real fired celadon tile)
                float domeSheen = (1.0 - smoothstep(0.0, 0.62, i.uv.y)) * 0.06;

                fixed3 baseCol = (_Color.rgb + ceramicVar) * i.vcol.rgb;
                fixed3 topCol = baseCol * fixed3(1.03, 1.02, 0.99);
                fixed3 sideCol = baseCol * _SideTint.rgb;
                fixed3 lit = lerp(sideCol, topCol, isTop) * halfLambert;

                // Warm rim highlight on bevel + carved celadon groove shadow
                lit += _RimColor.rgb * ((bevelHighlight * 0.20 + fresnel + spec + domeSheen) * isTop);
                lit *= (1.0 - innerGroove * 0.11 * isTop);

                // Rich ceramic contact shadow toward water line (gives chunky museum weight)
                float skirtAO = lerp(0.58, 1.0, smoothstep(-0.36, 0.04, i.worldPos.y));
                lit *= skirtAO;

                // Refined buildable frontier highlight: crisp luminous jade-gold rim ONLY (keeps center serene & readable!)
                if (_BuildableGlow > 0.001)
                {
                    float rimOnly = smoothstep(0.62, 0.84, i.uv.y) * isTop;
                    lit = lerp(lit, fixed3(0.96, 0.94, 0.70), rimOnly * _BuildableGlow * 0.72);
                    lit += fixed3(0.05, 0.08, 0.06) * _BuildableGlow * isTop;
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
