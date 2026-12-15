Shader "SanGuo/DioramaSprite"
{
    Properties
    {
        _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1, 1, 1, 1)
        _UvRect ("UV Frame Rect (x,y,w,h)", Vector) = (0, 0, 1, 1)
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
            float4 _UvRect;
            float _Flash, _GoldRim;

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                // 支持 4x2 真实兵团帧动画零 GC UV 切片（默认 0,0,1,1 兼容全部单帧建筑/令牌）
                o.uv = v.uv * _UvRect.zw + _UvRect.xy;
                o.color = v.color * _Color;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                fixed4 c = tex2D(_MainTex, i.uv) * i.color;
                if (c.a < 0.04) discard;

                // 2★/3★ 金龙合营暖金光辉脉动（保建筑精细屋檐纹理不过曝）
                if (_GoldRim > 0.001)
                {
                    float pulse = 0.50 + 0.50 * sin(_Time.y * 4.2 + i.uv.y * 10.0);
                    c.rgb += fixed3(0.20, 0.15, 0.03) * (_GoldRim * pulse);
                }

                // 半透明保纹理暖金受击闪（绝不糊白成纸片）
                c.rgb = lerp(c.rgb, fixed3(1.0, 0.86, 0.56), _Flash * 0.48) + fixed3(0.16, 0.10, 0.03) * _Flash;
                return c;
            }
            ENDCG
        }
    }
}
