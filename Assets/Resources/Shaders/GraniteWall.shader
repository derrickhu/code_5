Shader "SanGuo/GraniteWall"
{
    Properties
    {
        _Color ("Sunlit Granite", Color) = (0.76, 0.75, 0.71, 1)
        _ShadowColor ("Cool Slate Shadow", Color) = (0.37, 0.41, 0.44, 1)
        _LanternTint ("Warm Lantern Wash", Color) = (1.0, 0.76, 0.30, 1)
        _LanternStrength ("Lantern Glow", Range(0, 1)) = 0.28
    }
    SubShader
    {
        Tags { "Queue"="Geometry+5" "RenderType"="Opaque" }
        LOD 120

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            struct appdata { float4 vertex : POSITION; float3 normal : NORMAL; fixed4 color : COLOR; };
            struct v2f { float4 pos : SV_POSITION; float3 wn : TEXCOORD0; float3 wp : TEXCOORD1; fixed4 vc : COLOR; };

            fixed4 _Color, _ShadowColor, _LanternTint;
            float _LanternStrength;

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.wn = UnityObjectToWorldNormal(v.normal);
                o.wp = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.vc = v.color;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float3 N = normalize(i.wn);
                float3 L = normalize(float3(-0.56, 0.80, 0.34));
                float ndl = saturate(dot(N, L));

                // Crisp carved miniature stone masonry joints scaled for sleek low-profile ramparts
                float row = floor(i.wp.y * 20.0);
                float hJoint = smoothstep(0.05, 0.13, frac(i.wp.y * 20.0));
                float colCoord = (i.wp.x + i.wp.z) * 8.5 + row * 0.5;
                float vJoint = smoothstep(0.05, 0.12, frac(colCoord));
                float stoneHue = 0.96 + 0.05 * frac(sin(floor(colCoord) * 12.9898 + row * 78.233) * 43758.5453);
                float masonry = lerp(0.88, 1.0, min(hJoint, vJoint)) * stoneHue;

                fixed3 col = lerp(_ShadowColor.rgb, _Color.rgb, smoothstep(0.0, 0.88, ndl * 0.70 + 0.30));
                // Subtle warm sunlight crisp rim on top stone faces
                float topFace = smoothstep(0.62, 0.90, N.y);
                col *= lerp(1.0, 1.10, topFace);
                col *= i.vc.rgb * masonry;

                // Clean subtle contact AO where wall meets porcelain hex tile (never muddy black)
                col *= lerp(0.82, 1.0, saturate((i.wp.y - 0.16) * 4.5));

                // Delicate warm lantern grazing along crenellations
                float upperMask = smoothstep(0.28, 0.52, i.wp.y);
                col += _LanternTint.rgb * (_LanternStrength * upperMask * 0.12);

                return fixed4(col, 1.0);
            }
            ENDCG
        }
    }
}
