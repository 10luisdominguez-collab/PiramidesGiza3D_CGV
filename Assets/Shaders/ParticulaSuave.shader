// Shader de partículas "suaves" sin iluminación (URP, HLSL).
// Se usa para el polvo de arena y las estrellas. Color final = textura * color del vértice
// (color de la partícula) * _Tint (lo controlan CampoEstrellas / TormentaArena por script).
// Con _AlCielo activado se dibuja en el plano lejano (estrellas).
Shader "Giza/ParticulaSuave"
{
    Properties
    {
        _MainTex("Textura (alfa = forma)", 2D) = "white" {}
        _Tint("Tint", Color) = (1,1,1,1)
        [Toggle] _AlCielo("Dibujar al fondo (estrellas)", Float) = 0
    }

    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent" "RenderPipeline"="UniversalPipeline" }

        Pass
        {
            Name "Unlit"
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                half4  _Tint;
                float  _AlCielo;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                half4  color      : COLOR;
                float2 uv         : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half4  color      : COLOR;
                float2 uv         : TEXCOORD0;
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                if (_AlCielo > 0.5)
                {
            #if UNITY_REVERSED_Z
                    o.positionCS.z = 0.0;
            #else
                    o.positionCS.z = o.positionCS.w * 0.99999;
            #endif
                }
                o.color = v.color;
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                half4 t = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv);
                return t * i.color * _Tint;
            }
            ENDHLSL
        }
    }
}