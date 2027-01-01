Shader "Hidden/Bloom"
{
    Properties
    {
        _MainTex ("Base (RGB)", 2D) = "white" {}
        _BloomTex ("Bloom (RGB)", 2D) = "black" {}
        _Threshold ("Threshold", Float) = 0.55
        _Intensity ("Intensity", Float) = 1.25
        _BlurSpread ("Blur Spread", Float) = 1.5
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }
        Cull Off ZWrite Off ZTest Always

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

        TEXTURE2D(_BloomTex);
        SAMPLER(sampler_BloomTex);

        float _Threshold;
        float _Intensity;
        float _BlurSpread;

        // 5-tap separable Gaussian weights (symmetric = 9 effective samples)
        static const float w0 = 0.227027;
        static const float w1 = 0.1945946;
        static const float w2 = 0.1216216;
        static const float w3 = 0.054054;
        static const float w4 = 0.016216;

        half4 Blur1D(float2 uv, float2 dir)
        {
            float2 step = dir * _BlitTexture_TexelSize.xy * _BlurSpread;
            half3 col = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv).rgb * w0;

            col += SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv + step * 1.0).rgb * w1;
            col += SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv - step * 1.0).rgb * w1;
            col += SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv + step * 2.0).rgb * w2;
            col += SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv - step * 2.0).rgb * w2;
            col += SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv + step * 3.0).rgb * w3;
            col += SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv - step * 3.0).rgb * w3;
            col += SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv + step * 4.0).rgb * w4;
            col += SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv - step * 4.0).rgb * w4;

            return half4(col, 1.0);
        }
        ENDHLSL

        // Pass 0: Bright-Pass Threshold Extraction
        Pass
        {
            Name "BloomBrightPass"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment FragBright

            half4 FragBright(Varyings i) : SV_Target
            {
                half3 c = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, i.texcoord).rgb;
                float brightness = max(c.r, max(c.g, c.b));
                float contribution = max(0.0, brightness - _Threshold) / max(brightness, 0.0001);
                return half4(c * contribution, 1.0);
            }
            ENDHLSL
        }

        // Pass 1: Horizontal Gaussian Blur
        Pass
        {
            Name "BloomBlurH"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment FragBlurH

            half4 FragBlurH(Varyings i) : SV_Target
            {
                return Blur1D(i.texcoord, float2(1.0, 0.0));
            }
            ENDHLSL
        }

        // Pass 2: Vertical Gaussian Blur
        Pass
        {
            Name "BloomBlurV"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment FragBlurV

            half4 FragBlurV(Varyings i) : SV_Target
            {
                return Blur1D(i.texcoord, float2(0.0, 1.0));
            }
            ENDHLSL
        }

        // Pass 3: Additive Composite onto Main Frame
        Pass
        {
            Name "BloomComposite"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment FragComposite

            half4 FragComposite(Varyings i) : SV_Target
            {
                half4 baseCol = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, i.texcoord);
                half3 bloomCol = SAMPLE_TEXTURE2D(_BloomTex, sampler_LinearClamp, i.texcoord).rgb * _Intensity;
                return half4(baseCol.rgb + bloomCol, baseCol.a);
            }
            ENDHLSL
        }
    }
}