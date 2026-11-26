// Brillo de los pickups (almas de XP y pergaminos) para URP.
// - Sin luces ni sombras: un color base que se aclara hacia el centro (efecto "llama") con un borde que se apaga.
// - El vaivén y el giro se hacen en el vertex shader con una fase que sale de la posición del objeto:
//   los pickups quietos no escriben su Transform y cada uno se mueve desfasado del resto.
// - Compatible con SRP Batcher (propiedades en UnityPerMaterial) y con GPU Instancing.
// - Con _SrcBlend = One y _DstBlend = One (y _ZWrite = 0) sirve de halo aditivo.
Shader "Opti/PickupGlow"
{
    Properties
    {
        _BaseColor ("Color", Color) = (0.25, 0.5, 1, 1)
        _CoreColor ("Color del centro", Color) = (1, 1, 1, 1)
        _CorePower ("Concentración del centro", Range(0.5, 16)) = 3
        _EdgePower ("Caída del borde (0 = sólido)", Range(0, 8)) = 0
        _Intensity ("Intensidad", Range(0, 8)) = 1.5
        _BobHeight ("Altura del vaivén", Range(0, 0.5)) = 0.08
        _BobSpeed ("Velocidad del vaivén", Range(0, 10)) = 2
        _SpinSpeed ("Giro (rad/s)", Range(-6, 6)) = 0
        [Enum(UnityEngine.Rendering.BlendMode)] _SrcBlend ("Src Blend", Float) = 1
        [Enum(UnityEngine.Rendering.BlendMode)] _DstBlend ("Dst Blend", Float) = 0
        [Enum(Off, 0, On, 1)] _ZWrite ("ZWrite", Float) = 1
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "IgnoreProjector" = "True" }

        Pass
        {
            Name "PickupGlow"
            Tags { "LightMode" = "UniversalForward" }
            Blend [_SrcBlend] [_DstBlend]
            ZWrite [_ZWrite]
            Cull Back

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half4 _CoreColor;
                half _CorePower;
                half _EdgePower;
                half _Intensity;
                float _BobHeight;
                float _BobSpeed;
                float _SpinSpeed;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 normalWS : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

                // Fase por objeto: el origen del objeto en el mundo.
                float3 origin = TransformObjectToWorld(float3(0, 0, 0));
                float phase = origin.x * 1.37 + origin.z * 0.71;

                // Giro alrededor del eje Y del objeto.
                float angle = _Time.y * _SpinSpeed + phase;
                float s = sin(angle);
                float c = cos(angle);
                float3 positionOS = float3(input.positionOS.x * c - input.positionOS.z * s, input.positionOS.y,
                    input.positionOS.x * s + input.positionOS.z * c);
                float3 normalOS = float3(input.normalOS.x * c - input.normalOS.z * s, input.normalOS.y,
                    input.normalOS.x * s + input.normalOS.z * c);

                float3 positionWS = TransformObjectToWorld(positionOS);
                positionWS.y += sin(_Time.y * _BobSpeed + phase) * _BobHeight;

                output.positionWS = positionWS;
                output.normalWS = TransformObjectToWorldNormal(normalOS);
                output.positionCS = TransformWorldToHClip(positionWS);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                float3 viewWS = normalize(_WorldSpaceCameraPos - input.positionWS);
                half facing = saturate(dot(normalize(input.normalWS), viewWS));
                half3 color = lerp(_BaseColor.rgb, _CoreColor.rgb, pow(facing, _CorePower));
                half edge = _EdgePower > 0 ? pow(facing, _EdgePower) : 1;
                return half4(color * _Intensity * edge, _BaseColor.a * edge);
            }
            ENDHLSL
        }
    }

    FallBack Off
}
