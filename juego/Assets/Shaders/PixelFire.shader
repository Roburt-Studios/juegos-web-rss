Shader "Stylized/Pixel Fire"
{
    Properties
    {
        _Darkest ("01 Ember", Color) = (0.09, 0.02, 0.06, 1)
        _Dark ("02 Red", Color) = (0.36, 0.06, 0.07, 1)
        _Light ("03 Orange", Color) = (0.78, 0.23, 0.06, 1)
        _Lightest ("04 Core", Color) = (1, 0.72, 0.38, 1)
        _Width ("Flame Width", Float) = 1.5
        _Height ("Flame Height", Float) = 2.5
        _FramesPerSecond ("Animation Steps Per Second", Range(2, 20)) = 8
        _DitherScale ("Dither Pixel Size", Range(1, 8)) = 2
    }

    SubShader
    {
        Tags { "RenderType" = "TransparentCutout" "Queue" = "AlphaTest" "RenderPipeline" = "UniversalPipeline" "DisableBatching" = "True" }

        Pass
        {
            Name "Fire"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off
            ZWrite On

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Darkest;
                half4 _Dark;
                half4 _Light;
                half4 _Lightest;
                float _Width;
                float _Height;
                float _FramesPerSecond;
                float _DitherScale;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                half fogFactor : TEXCOORD1;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                float3 originWS = TransformObjectToWorld(float3(0, 0, 0));
                float3 toCamera = GetCameraPositionWS() - originWS;
                toCamera.y = 0;
                float3 forwardWS = dot(toCamera, toCamera) > 0.0001
                    ? normalize(toCamera) : float3(0, 0, 1);
                float3 rightWS = cross(float3(0, 1, 0), forwardWS);
                float width = _Width * length(TransformObjectToWorldDir(float3(1, 0, 0), false));
                float height = _Height * length(TransformObjectToWorldDir(float3(0, 1, 0), false));

                float3 positionWS = originWS + rightWS * ((input.uv.x - 0.5) * width)
                    + float3(0, (input.uv.y - 0.5) * height, 0);

                output.positionCS = TransformWorldToHClip(positionWS);
                output.uv = input.uv;
                output.fogFactor = ComputeFogFactor(output.positionCS.z);
                return output;
            }

            float Hash(float2 p)
            {
                return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453);
            }

            float ValueNoise(float2 p)
            {
                float2 cell = floor(p);
                float2 blend = frac(p);
                blend = blend * blend * (3.0 - 2.0 * blend);
                return lerp(lerp(Hash(cell), Hash(cell + float2(1, 0)), blend.x),
                    lerp(Hash(cell + float2(0, 1)), Hash(cell + float2(1, 1)), blend.x), blend.y);
            }

            float Bayer2(float2 bits)
            {
                return 2.0 * abs(bits.x - bits.y) + bits.y;
            }

            float DitherThreshold(float2 screenPosition)
            {
                float2 pixel = floor(screenPosition / max(_DitherScale, 1.0));
                float2 lowBits = frac(pixel * 0.5) * 2.0;
                float2 highBits = frac(floor(pixel * 0.5) * 0.5) * 2.0;
                float order = 4.0 * Bayer2(lowBits) + Bayer2(highBits);
                return (order + 0.5) / 16.0;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                // Pixel-sized shape changes at a fixed frame rate, like the rest of the dithered art.
                float2 uv = floor(input.uv * float2(32, 48)) / float2(32, 48);
                float frame = floor(_Time.y * _FramesPerSecond);
                float noise = ValueNoise(float2(uv.x * 4 + frame * 0.23, uv.y * 6 - frame * 0.35));
                // Warp the horizontal UV more at the tip, then cut out a tapered flame.
                float2 flameUV = uv;
                flameUV.x -= (noise - 0.5) * (0.08 + 0.18 * uv.y);
                float width = 0.43 * pow(saturate(1.0 - flameUV.y), 0.8) + 0.025;
                float distanceToEdge = width - abs(flameUV.x - 0.5);
                float coverage = smoothstep(-0.035, 0.035, distanceToEdge)
                    * (1.0 - smoothstep(0.87, 1.0, flameUV.y));
                float threshold = DitherThreshold(input.positionCS.xy);
                clip(coverage - threshold);

                float core = saturate(1.0 - abs(flameUV.x - 0.5) / max(width, 0.001));
                float heat = saturate((1.0 - flameUV.y) * 0.58 + core * 0.52 + (noise - 0.5) * 0.22);
                float level = heat * 3.0;
                int index = min((int)floor(level) + (frac(level) > threshold ? 1 : 0), 3);
                half3 color = index == 0 ? _Darkest.rgb :
                              index == 1 ? _Dark.rgb :
                              index == 2 ? _Light.rgb : _Lightest.rgb;
                return half4(MixFog(color, input.fogFactor), 1.0);
            }
            ENDHLSL
        }
    }

    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
