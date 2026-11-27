// Media luna del Tajo para URP.
// - La malla es un arco de 180° con UV.x a lo largo del arco (0 = inicio del barrido, 1 = final)
//   y UV.y a lo ancho (0 = borde interno, 1 = filo externo).
// - _Progress "dibuja" el arco de punta a punta: lo que está por delante del barrido no se ve y lo que quedó
//   atrás se apaga de a poco (estela). _Fade desvanece todo al terminar. El código los cambia con un
//   MaterialPropertyBlock en el único renderer del tajo: no hay TrailRenderer ni vértices que se rearmen.
// - Sin luces ni sombras, transparente y de dos caras.
Shader "Opti/SlashArc"
{
    Properties
    {
        _BaseColor ("Color del filo", Color) = (0.92, 0.95, 1, 1)
        _EdgeColor ("Color del borde interno", Color) = (0.36, 0.55, 1, 1)
        _Intensity ("Intensidad", Range(0, 4)) = 1.4
        _Progress ("Avance del barrido", Range(0, 1)) = 1
        _Fade ("Opacidad", Range(0, 1)) = 1
        _TrailLength ("Caída de la estela", Range(0.5, 8)) = 2.5
        _TrailMin ("Opacidad mínima de la estela", Range(0, 1)) = 0.3
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent" "IgnoreProjector" = "True" }

        Pass
        {
            Name "SlashArc"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half4 _EdgeColor;
                half _Intensity;
                half _Progress;
                half _Fade;
                half _TrailLength;
                half _TrailMin;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = input.uv;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half behind = _Progress - input.uv.x;
                clip(behind);

                // 1 en la punta del barrido; hacia atrás cae hasta _TrailMin.
                half trail = lerp(_TrailMin, 1, saturate(1 - behind * _TrailLength));
                // El borde interno se esfuma; el filo externo queda nítido y más claro.
                half inner = smoothstep(0, 0.35, input.uv.y);
                half3 color = lerp(_EdgeColor.rgb, _BaseColor.rgb, smoothstep(0.2, 0.9, input.uv.y)) * _Intensity;
                return half4(color, inner * trail * _Fade * _BaseColor.a);
            }
            ENDHLSL
        }
    }

    FallBack Off
}
