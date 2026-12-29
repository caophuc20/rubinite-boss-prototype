// Additive falling streaks for the Sakura Falls waterfall. The sprite is split into _Columns vertical columns, each
// with a hashed phase and rate; a soft streak scrolls down every column. The sprite's alpha is the waterfall mask.
// Blend One One with alpha 0 (brightens only). Structure follows Assets/Art/Boss/Shaders/SpriteFlash.shader.
Shader "Demo/WaterfallStreaks"
{
    Properties
    {
        _MainTex ("Mask (alpha)", 2D) = "white" {}
        _Color ("Color", Color) = (0.9,0.97,1,1)
        _Intensity ("Intensity", Range(0,1)) = 0.35
        _Columns ("Columns", Float) = 24
        _Speed ("Scroll Speed", Float) = 1.6
        [HideInInspector] _RendererColor ("RendererColor", Color) = (1,1,1,1)
        [HideInInspector] _AlphaTex ("External Alpha", 2D) = "white" {}
        [HideInInspector] _EnableExternalAlpha ("Enable External Alpha", Float) = 0
    }
    SubShader
    {
        Tags {"Queue" = "Transparent" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" }
        Blend One One
        Cull Off
        ZWrite Off
        Pass
        {
            HLSLPROGRAM
            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/Core2D.hlsl"
            #pragma vertex StreakVertex
            #pragma fragment StreakFragment
            struct Attributes
            {
                COMMON_2D_INPUTS
                half4 color : COLOR;
                UNITY_SKINNED_VERTEX_INPUTS
            };
            struct Varyings
            {
                COMMON_2D_OUTPUTS
                half4 color : COLOR;
            };
            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/2DCommon.hlsl"
            // GPU Instancing
            #pragma multi_compile_instancing
            #pragma multi_compile _ DEBUG_DISPLAY SKINNED_SPRITE
            // NOTE: Do not ifdef the properties here as SRP batcher can not handle different layouts.
            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half _Intensity;
                float _Columns;
                float _Speed;
            CBUFFER_END

            float Hash11(float x)
            {
                return frac(sin(x * 127.1 + 311.7) * 43758.5453);
            }

            Varyings StreakVertex(Attributes input)
            {
                UNITY_SKINNED_VERTEX_COMPUTE(input);
                SetUpSpriteInstanceProperties();
                input.positionOS = UnityFlipSprite(input.positionOS, unity_SpriteProps.xy);
                Varyings o = CommonUnlitVertex(input);
                o.color = input.color * unity_SpriteColor;
                return o;
            }

            half4 StreakFragment(Varyings input) : SV_Target
            {
                half mask = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv).a;
                float cx = input.uv.x * _Columns;
                float col = floor(cx);
                float phase = Hash11(col);
                float k = 2.0 + phase * 3.0;                  // streaks per sprite height in this column
                float rate = _Speed * (0.7 + 0.6 * Hash11(col + 19.7));
                // f grows with time at a fixed uv, so each streak moves toward lower uv.y (down the fall).
                float f = frac(input.uv.y * k + _Time.y * rate + phase * 10.0);
                float streak = smoothstep(0.55, 0.9, f) * (1.0 - smoothstep(0.9, 1.0, f));
                float across = sin(frac(cx) * 3.14159265);    // darker gaps between columns
                half3 rgb = _Color.rgb * _Intensity * streak * across * mask * input.color.a;
                return half4(rgb, 0);
            }
            ENDHLSL
        }
    }
}
