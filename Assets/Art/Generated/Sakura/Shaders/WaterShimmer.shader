// Additive lake caustics for Sakura Falls. Two value-noise layers scroll in different directions in world space
// (with a small noise-driven distortion); where they are close a bright caustic line appears:
// caustic = pow(saturate(1 - abs(n1 - n2)), _Sharpness). The sprite's alpha is the lake mask, so the effect stays on
// the water. Blend One One with alpha 0: it can only brighten, which keeps the painted petals visible.
// Structure follows Assets/Art/Boss/Shaders/SpriteFlash.shader (URP 2D unlit, SRP-batcher safe).
Shader "Demo/WaterShimmer"
{
    Properties
    {
        _MainTex ("Mask (alpha)", 2D) = "white" {}
        _Color ("Color", Color) = (0.8,0.95,1,1)
        _Intensity ("Intensity", Range(0,1)) = 0.18
        _Scale ("Noise Scale (per unit)", Float) = 0.6
        _Speed ("Scroll Speed", Float) = 0.25
        _Distort ("Distortion", Range(0,1)) = 0.15
        _Sharpness ("Line Sharpness", Range(1,32)) = 8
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
            #pragma vertex ShimmerVertex
            #pragma fragment ShimmerFragment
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
                float2 worldXY : TEXCOORD4;
            };
            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/2DCommon.hlsl"
            // GPU Instancing
            #pragma multi_compile_instancing
            #pragma multi_compile _ DEBUG_DISPLAY SKINNED_SPRITE
            // NOTE: Do not ifdef the properties here as SRP batcher can not handle different layouts.
            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half _Intensity;
                float _Scale;
                float _Speed;
                half _Distort;
                half _Sharpness;
            CBUFFER_END

            float Hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float ValueNoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                float2 u = f * f * (3.0 - 2.0 * f);
                float a = Hash21(i);
                float b = Hash21(i + float2(1, 0));
                float c = Hash21(i + float2(0, 1));
                float d = Hash21(i + float2(1, 1));
                return lerp(lerp(a, b, u.x), lerp(c, d, u.x), u.y);
            }

            Varyings ShimmerVertex(Attributes input)
            {
                UNITY_SKINNED_VERTEX_COMPUTE(input);
                SetUpSpriteInstanceProperties();
                input.positionOS = UnityFlipSprite(input.positionOS, unity_SpriteProps.xy);
                Varyings o = CommonUnlitVertex(input);
                o.color = input.color * unity_SpriteColor;
                o.worldXY = TransformObjectToWorld(input.positionOS).xy;
                return o;
            }

            half4 ShimmerFragment(Varyings input) : SV_Target
            {
                half mask = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv).a;
                float t = _Time.y * _Speed;
                float2 p = input.worldXY * _Scale;
                float2 warp = float2(ValueNoise(p * 0.5 + float2(t * 0.3, 0)), ValueNoise(p * 0.5 + float2(17.3, -t * 0.3))) - 0.5;
                p += warp * _Distort * 2.0;
                float n1 = ValueNoise(p + float2(t, t * 0.6));
                float n2 = ValueNoise(p * 1.3 + float2(5.2 - t * 0.7, 3.1 + t * 0.4));
                float caustic = pow(saturate(1.0 - abs(n1 - n2)), _Sharpness);
                half3 rgb = caustic * _Color.rgb * _Intensity * mask * input.color.a;
                return half4(rgb, 0);
            }
            ENDHLSL
        }
    }
}
