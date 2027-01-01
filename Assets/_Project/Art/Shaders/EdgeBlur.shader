Shader "Unbounded/Edge Blur"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }
        ZWrite Off
        ZTest Always
        Cull Off

        Pass
        {
            Name "Edge Blur"

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

            // Where the Road disappears, a little above the middle of the picture.
            static const float2 VanishingPoint = float2(0.5, 0.58);
            static const int Samples = 10;

            // How far the furthest corner smears, as a share of its way to that point.
            static const float Reach = 0.16;

            float _EdgeBlurStrength;

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                float2 uv = input.texcoord;
                float2 away = uv - VanishingPoint;

                // Clear over the car and the Road, and full only near the edges.
                float amount = _EdgeBlurStrength * smoothstep(0.22, 0.62, length(away));
                float2 stride = -away * amount * Reach / Samples;

                // Each pixel starts at its own place along the smear, or the
                // samples would show as separate copies.
                float2 place = uv + stride * InterleavedGradientNoise(input.positionCS.xy, 0);
                half4 sum = 0;
                for (int i = 0; i < Samples; i++)
                {
                    sum += SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_LinearClamp, place, 0);
                    place += stride;
                }

                return sum / Samples;
            }
            ENDHLSL
        }
    }
}
