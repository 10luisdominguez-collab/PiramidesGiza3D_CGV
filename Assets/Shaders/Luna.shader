// Shader de la luna (URP, sin iluminación): mares y cráteres procedurales con ruido,
// oscurecimiento en el borde y brillo HDR controlado por LunaVisible.cs.
// Se dibuja al fondo del cielo: z = plano lejano, después del skybox y detrás de todo lo demás.
Shader "Giza/Luna"
{
    Properties
    {
        _ColorClaro("Color claro", Color) = (0.88, 0.88, 0.84, 1)
        _ColorMares("Color de los mares", Color) = (0.46, 0.47, 0.5, 1)
        _Brillo("Brillo (HDR)", Float) = 3
    }

    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" }

        Pass
        {
            Name "Unlit"
            Tags { "LightMode"="UniversalForward" }
            ZWrite Off
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _ColorClaro;
                half4 _ColorMares;
                float _Brillo;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 normalOS   : TEXCOORD0;
            };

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
                float a = Hash21(i);
                float b = Hash21(i + float2(1, 0));
                float c = Hash21(i + float2(0, 1));
                float d = Hash21(i + float2(1, 1));
                float2 u = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(a, b, u.x), lerp(c, d, u.x), u.y);
            }

            float Fbm(float2 p)
            {
                float v = 0.0;
                float a = 0.5;
                [unroll] for (int k = 0; k < 5; k++)
                {
                    v += a * ValueNoise(p);
                    p *= 2.03;
                    a *= 0.5;
                }
                return v / 0.96875;
            }

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
            #if UNITY_REVERSED_Z
                o.positionCS.z = 0.0;                          // al fondo, detrás de todo
            #else
                o.positionCS.z = o.positionCS.w * 0.99999;
            #endif
                o.normalOS = v.normalOS;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float3 n = normalize(i.normalOS);
                float2 p = n.xy;                                  // disco visible (la cámara mira el lado +Z)

                float mares = smoothstep(0.45, 0.62, Fbm(p * 2.2 + 3.0));
                float detalle = Fbm(p * 14.0);
                half3 color = lerp(_ColorClaro.rgb, _ColorMares.rgb, mares);
                color *= 0.85 + 0.3 * detalle;

                float centro = saturate(n.z);                     // oscurecimiento en el borde
                color *= lerp(0.65, 1.0, pow(centro, 0.4));

                return half4(color * _Brillo, 1.0);
            }
            ENDHLSL
        }
    }
}