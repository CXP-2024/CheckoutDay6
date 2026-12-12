// Film grain laid over the whole interface, so the type sits in the same stock as the picture.
// Twice-multiply blend: mid grey leaves the screen alone, the grain pushes it either way.
// A new frame of grain every 1/24 s, from _CkUiTime (unscaled, so it runs while paused).
Shader "CheckoutDay6/UIGrain"
{
    Properties
    {
        [PerRendererData] _MainTex ("Grain", 2D) = "gray" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _Intensity ("Intensity", Range(0, 1)) = 0.2
        _GrainSize ("Grain size (screen pixels per texel)", Float) = 1
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" "PreviewType"="Plane" }
        Cull Off
        Lighting Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend DstColor SrcColor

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
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                fixed4 color : COLOR;
                float4 screen : TEXCOORD0;
            };

            sampler2D _MainTex;
            float4 _MainTex_TexelSize;
            fixed4 _Color;
            float _Intensity, _GrainSize, _CkUiTime;

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.color = v.color * _Color;
                o.screen = ComputeScreenPos(o.pos);
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float2 px = i.screen.xy / i.screen.w * _ScreenParams.xy;
                float frame = floor(_CkUiTime * 24.0);
                float2 jump = frac(float2(frame * 0.61803, frame * 0.75488));
                float g = tex2D(_MainTex, px * _MainTex_TexelSize.xy / max(_GrainSize, 0.25) + jump).r;
                float v = 0.5 + (g - 0.5) * _Intensity * i.color.a;
                return fixed4(v, v, v, 1.0);
            }
            ENDCG
        }
    }
}
