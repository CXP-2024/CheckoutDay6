// Printed ink for the interface: type and marks that did not quite take on the paper.
// Works for UI Text (alpha-only font atlas) and for Images.
//   _Wear      share of the ink that is missing, eaten away in blotches
//   _Breath    how far the opacity sinks on its slow breathing cycle
// Time comes from _CkUiTime (set from unscaled time), so it keeps moving while paused.
Shader "CheckoutDay6/UIInk"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _WearTex ("Wear", 2D) = "white" {}
        _Wear ("Ink missing", Range(0, 1)) = 0
        _WearScale ("Wear tile size (canvas units)", Float) = 512
        _WearOffset ("Wear offset", Vector) = (0,0,0,0)
        _Breath ("Breathing depth", Range(0, 1)) = 0
        _BreathRate ("Breathing rate", Float) = 1.1

        _StencilComp ("Stencil Comparison", Float) = 8
        _Stencil ("Stencil ID", Float) = 0
        _StencilOp ("Stencil Operation", Float) = 0
        _StencilWriteMask ("Stencil Write Mask", Float) = 255
        _StencilReadMask ("Stencil Read Mask", Float) = 255
        _ColorMask ("Color Mask", Float) = 15
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" "PreviewType"="Plane" "CanUseSpriteAtlas"="True" }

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

            struct appdata
            {
                float4 vertex : POSITION;
                float4 color : COLOR;
                float2 texcoord : TEXCOORD0;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                fixed4 color : COLOR;
                float2 uv : TEXCOORD0;
                float2 wearUv : TEXCOORD1;
            };

            sampler2D _MainTex;
            float4 _MainTex_ST;
            fixed4 _Color;
            fixed4 _TextureSampleAdd;
            sampler2D _WearTex;
            float _Wear, _WearScale, _Breath, _BreathRate;
            float4 _WearOffset;
            float _CkUiTime;

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = TRANSFORM_TEX(v.texcoord, _MainTex);
                o.color = v.color * _Color;
                // The wear is pinned to the page, not to the glyphs.
                o.wearUv = v.vertex.xy / max(_WearScale, 1.0) + _WearOffset.xy;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                fixed4 c = (tex2D(_MainTex, i.uv) + _TextureSampleAdd) * i.color;
                float w = tex2D(_WearTex, i.wearUv).r;
                float taken = smoothstep(_Wear - 0.05, _Wear + 0.05, w);
                float worn = step(0.001, _Wear);
                c.a *= lerp(1.0, taken, worn);
                // Where it did take, it took unevenly.
                c.rgb *= lerp(1.0, 0.84 + 0.16 * w, worn);
                c.a *= 1.0 - _Breath * (0.5 + 0.5 * sin(_CkUiTime * _BreathRate + i.wearUv.x * 2.1));
                return c;
            }
            ENDCG
        }
    }
}
