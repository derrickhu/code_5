Shader "SanGuo/UiGoldSheen"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _SheenColor ("Sheen Color", Color) = (1.0, 0.95, 0.72, 1.0)
        _SheenSpeed ("Sheen Speed", Float) = 0.55
        _SheenWidth ("Sheen Width", Float) = 0.16
        _SheenStrength ("Sheen Strength", Range(0, 1)) = 0.42

        _StencilComp ("Stencil Comparison", Float) = 8
        _Stencil ("Stencil ID", Float) = 0
        _StencilOp ("Stencil Operation", Float) = 0
        _StencilWriteMask ("Stencil Write Mask", Float) = 255
        _StencilReadMask ("Stencil Read Mask", Float) = 255
        _ColorMask ("Color Mask", Float) = 15
    }

    SubShader
    {
        Tags
        {
            "Queue"="Transparent"
            "IgnoreProjector"="True"
            "RenderType"="Transparent"
            "PreviewType"="Plane"
            "CanUseSpriteAtlas"="True"
        }

        Stencil
        {
            Ref [_Stencil]
            Comp [_StencilComp]
            Pass [_StencilOp]
            ReadMask [_StencilReadMask]
            WriteMask [_StencilWriteMask]
        }

        Cull Off
        Lighting Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha
        ColorMask [_ColorMask]

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            struct appdata_t
            {
                float4 vertex   : POSITION;
                float4 color    : COLOR;
                float2 texcoord : TEXCOORD0;
            };

            struct v2f
            {
                float4 vertex   : SV_POSITION;
                fixed4 color    : COLOR;
                float2 texcoord : TEXCOORD0;
            };

            sampler2D _MainTex;
            fixed4 _Color;
            fixed4 _SheenColor;
            float _SheenSpeed;
            float _SheenWidth;
            float _SheenStrength;

            v2f vert(appdata_t v)
            {
                v2f o;
                o.vertex = UnityObjectToClipPos(v.vertex);
                o.texcoord = v.texcoord;
                o.color = v.color * _Color;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                fixed4 c = tex2D(_MainTex, i.texcoord) * i.color;
                // 周期性斜向鎏金高光扫光（停顿 2.2s -> 优雅扫过，赋予金按钮与传奇卡大厂活景生命力！）
                float cycle = frac(_Time.y * _SheenSpeed);
                float sweepPos = cycle * 3.4 - 0.7;
                float diag = i.texcoord.x + i.texcoord.y * 0.42;
                float band = 1.0 - smoothstep(0.0, _SheenWidth, abs(diag - sweepPos));
                float sheen = band * band * _SheenStrength;
                c.rgb += _SheenColor.rgb * sheen * c.a;
                return c;
            }
            ENDCG
        }
    }
}
