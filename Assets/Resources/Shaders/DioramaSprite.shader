Shader "SanGuo/DioramaSprite"
{
    Properties
    {
        _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1, 1, 1, 1)
        _Flash ("Hit Flash", Range(0, 1)) = 0
        _GoldRim ("2-Star Gold Sheen", Range(0, 1)) = 0
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Cull Off
        Lighting Off
        ZWrite Off
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            struct appdata { float4 vertex : POSITION; float2 uv : TEXCOORD0; fixed4 color : COLOR; };
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; fixed4 color : COLOR; };

            sampler2D _MainTex;
            fixed4 _Color;
            float _Flash, _GoldRim;

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                o.color = v.color * _Color;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                fixed4 c = tex2D(_MainTex, i.uv) * i.color;
                if (c.a < 0.02) discard;

                // Subtle warm golden shimmer for 2-star merged elite barracks/champions
                if (_GoldRim > 0.001)
                {
                    float pulse = 0.55 + 0.45 * sin(_Time.y * 4.5 + i.uv.y * 6.0);
                    c.rgb += fixed3(0.32, 0.24, 0.06) * (_GoldRim * pulse);
                }

                // Crisp translucent hit flash (preserves rich architectural & figurine detail — never solid white cutout!)
                c.rgb = lerp(c.rgb, fixed3(1.0, 0.86, 0.56), _Flash * 0.48) + fixed3(0.16, 0.10, 0.03) * _Flash;
                return c;
            }
            ENDCG
        }
    }
}
