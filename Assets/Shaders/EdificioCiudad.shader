// =====================================================================================
//  Giza/EdificioCiudad  -  Shader de edificios y lámparas de la ciudad (URP, HLSL)
//
//  Qué hace (para el informe y la defensa):
//   1. FACHADA PROCEDURAL en espacio mundo: divide cada pared en celdas (ventana x piso)
//      usando la posición del mundo, sin UV ni texturas.
//   2. VENTANAS ENCENDIDAS AL AZAR: un hash por celda decide qué ventanas tienen luz
//      (_Encendidas = probabilidad).
//   3. EMISIÓN CONTROLADA POR SCRIPT: la variable global _LucesCiudad (0 = de día, 1 = de noche)
//      la fija LucesCiudad.cs con Shader.SetGlobalFloat. La emisión es HDR, así que el Bloom
//      del postprocesado hace brillar las ventanas.
//   4. MODO LÁMPARA (_EsLampara): toda la superficie emite luz cálida de noche.
//   5. Iluminación PBR de URP (sol, sombras, niebla) con pasadas ForwardLit, ShadowCaster y DepthOnly.
// =====================================================================================
Shader "Giza/EdificioCiudad"
{
    Properties
    {
        _ColorMuro("Color del muro", Color) = (0.78, 0.70, 0.58, 1)
        _ColorVidrio("Color del vidrio (de dia)", Color) = (0.12, 0.17, 0.22, 1)
        _ColorLuz("Color de las luces", Color) = (1.0, 0.72, 0.38, 1)
        _AnchoVentana("Ancho de ventana (m)", Float) = 3
        _AltoPiso("Alto de piso (m)", Float) = 3.4
        _Encendidas("Probabilidad de ventana encendida", Range(0, 1)) = 0.45
        _IntensidadLuz("Intensidad de emision (HDR)", Float) = 3
        [Toggle] _EsLampara("Es lampara (todo emisivo)", Float) = 0
    }

    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        // Variable global: la fija LucesCiudad.cs (0 = luces apagadas, 1 = encendidas)
        float _LucesCiudad;

        CBUFFER_START(UnityPerMaterial)
            half4  _ColorMuro;
            half4  _ColorVidrio;
            half4  _ColorLuz;
            float  _AnchoVentana;
            float  _AltoPiso;
            half   _Encendidas;
            float  _IntensidadLuz;
            float  _EsLampara;
        CBUFFER_END
        ENDHLSL

        // ------------------------------------------------------------------ ForwardLit
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex vert
            #pragma fragment frag

            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _FORWARD_PLUS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
                half   fogFactor  : TEXCOORD2;
            #if defined(REQUIRES_VERTEX_SHADOW_COORD_INTERPOLATOR)
                float4 shadowCoord : TEXCOORD3;
            #endif
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            float Hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            Varyings vert(Attributes v)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_TRANSFER_INSTANCE_ID(v, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);

                VertexPositionInputs vp = GetVertexPositionInputs(v.positionOS.xyz);
                o.positionCS = vp.positionCS;
                o.positionWS = vp.positionWS;
                o.normalWS   = TransformObjectToWorldNormal(v.normalOS);
                o.fogFactor  = ComputeFogFactor(vp.positionCS.z);
            #if defined(REQUIRES_VERTEX_SHADOW_COORD_INTERPOLATOR)
                o.shadowCoord = GetShadowCoord(vp);
            #endif
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);

                float3 posWS = i.positionWS;
                float3 N = normalize(i.normalWS);

                // 1) Celdas de fachada (ventana x piso) en espacio mundo
                bool paredEnX = abs(N.x) > abs(N.z);
                float horizontal = paredEnX ? posWS.z : posWS.x;   // coordenada a lo largo de la pared
                float fija       = paredEnX ? posWS.x : posWS.z;   // coordenada constante de la pared
                float2 celda = float2(horizontal / _AnchoVentana, posWS.y / _AltoPiso);
                float2 id = floor(celda);
                float2 f = frac(celda);

                float vertical = step(abs(N.y), 0.5);               // 1 solo en paredes
                float ventana = step(0.18, f.x) * step(f.x, 0.82) * step(0.22, f.y) * step(f.y, 0.78) * vertical;

                // 2) Ventanas encendidas al azar (el azar cambia por pared)
                float azar = Hash21(float2(id.x + id.y * 31.0, floor(fija * 0.37)));
                float encendida = step(azar, _Encendidas) * ventana;
                float tono = Hash21(id + 7.3);

                // 3) Colores
                float variacion = Hash21(floor(posWS.xz / 30.0));
                half3 muro = _ColorMuro.rgb * (0.8 + 0.4 * variacion);
                if (N.y > 0.5) muro *= 0.55;                          // techos más oscuros
                half3 albedo = lerp(muro, _ColorVidrio.rgb, ventana);

                half3 colorLuz = lerp(_ColorLuz.rgb, half3(0.85, 0.92, 1.0), tono * 0.35);
                half3 emision = encendida * colorLuz * _IntensidadLuz * _LucesCiudad;
                half smoothness = lerp(0.08, 0.85, ventana);

                // 4) Modo lámpara: toda la superficie emite
                if (_EsLampara > 0.5)
                {
                    albedo = _ColorLuz.rgb * 0.3;
                    emision = _ColorLuz.rgb * _IntensidadLuz * 1.5 * _LucesCiudad;
                    smoothness = 0.3;
                }

                // 5) Iluminación PBR de URP
                SurfaceData sd = (SurfaceData)0;
                sd.albedo     = albedo;
                sd.metallic   = 0.0;
                sd.specular   = half3(0, 0, 0);
                sd.smoothness = smoothness;
                sd.occlusion  = 1.0;
                sd.emission   = emision;
                sd.alpha      = 1.0;
                sd.normalTS   = half3(0, 0, 1);

                InputData idat = (InputData)0;
                idat.positionWS = posWS;
                idat.normalWS = N;
                idat.viewDirectionWS = GetWorldSpaceNormalizeViewDir(posWS);
            #if defined(REQUIRES_VERTEX_SHADOW_COORD_INTERPOLATOR)
                idat.shadowCoord = i.shadowCoord;
            #elif defined(MAIN_LIGHT_CALCULATE_SHADOWS)
                idat.shadowCoord = TransformWorldToShadowCoord(posWS);
            #else
                idat.shadowCoord = float4(0, 0, 0, 0);
            #endif
                idat.fogCoord = InitializeInputDataFog(float4(posWS, 1.0), i.fogFactor);
                idat.vertexLighting = half3(0, 0, 0);
                idat.bakedGI = SampleSH(N);
                idat.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
                idat.shadowMask = half4(1, 1, 1, 1);

                half4 color = UniversalFragmentPBR(idat, sd);
                color.rgb = MixFog(color.rgb, idat.fogCoord);
                color.a = 1.0;
                return color;
            }
            ENDHLSL
        }

        // ------------------------------------------------------------------ ShadowCaster
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull Back

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex ShadowVert
            #pragma fragment ShadowFrag
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;
            float3 _LightPosition;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
            };

            Varyings ShadowVert(Attributes v)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(v);

                float3 positionWS = TransformObjectToWorld(v.positionOS.xyz);
                float3 normalWS   = TransformObjectToWorldNormal(v.normalOS);

            #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                float3 lightDirectionWS = normalize(_LightPosition - positionWS);
            #else
                float3 lightDirectionWS = _LightDirection;
            #endif

                float4 positionCS = TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, lightDirectionWS));
            #if UNITY_REVERSED_Z
                positionCS.z = min(positionCS.z, UNITY_NEAR_CLIP_VALUE);
            #else
                positionCS.z = max(positionCS.z, UNITY_NEAR_CLIP_VALUE);
            #endif
                o.positionCS = positionCS;
                return o;
            }

            half4 ShadowFrag(Varyings i) : SV_Target
            {
                return 0;
            }
            ENDHLSL
        }

        // ------------------------------------------------------------------ DepthOnly
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ZWrite On
            ColorMask R
            Cull Back

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex DepthVert
            #pragma fragment DepthFrag
            #pragma multi_compile_instancing

            struct Attributes
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
            };

            Varyings DepthVert(Attributes v)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                return o;
            }

            half DepthFrag(Varyings i) : SV_Target
            {
                return 0;
            }
            ENDHLSL
        }
    }

    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
