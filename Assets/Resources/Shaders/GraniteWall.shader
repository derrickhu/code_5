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

                // Crisp carved miniature stone masonry joints (horizontal courses + staggered vertical mortar)
                float row = floor(i.wp.y * 14.0);
                float hJoint = smoothstep(0.06, 0.14, frac(i.wp.y * 14.0));
                float colCoord = (i.wp.x + i.wp.z) * 7.5 + row * 0.5;
                float vJoint = smoothstep(0.05, 0.12, frac(colCoord));
                float stoneHue = 0.94 + 0.08 * frac(sin(floor(colCoord) * 12.9898 + row * 78.233) * 43758.5453);
                float masonry = lerp(0.84, 1.0, min(hJoint, vJoint)) * stoneHue;

                fixed3 col = lerp(_ShadowColor.rgb, _Color.rgb, smoothstep(0.0, 0.88, ndl * 0.78 + 0.22));
                // Subtle warm sunlight crisp rim on top stone faces
                float topFace = smoothstep(0.65, 0.92, N.y);
                col *= lerp(1.0, 1.08, topFace);
                col *= i.vc.rgb * masonry;

                // Grounded contact AO where wall meets porcelain hex tile
                col *= lerp(0.68, 1.0, saturate((i.wp.y - 0.18) * 3.8));

                // Warm amber paper-lantern grazing light along upper crenellations
                float upperMask = smoothstep(0.32, 0.66, i.wp.y);
                col += _LanternTint.rgb * (_LanternStrength * upperMask * 0.24);

                return fixed4(col, 1.0);
            }
            ENDCG
        }
    }
}
