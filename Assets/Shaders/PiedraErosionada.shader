// =====================================================================================
//  Giza/PiedraErosionada  -  Shader propio (URP, HLSL)
//
//  Qué hace (explicación para el informe y la defensa):
//   1. MAPEO TRIPLANAR en espacio mundo: la textura de piedra se proyecta desde los 3 ejes (X, Y, Z)
//      y se mezcla según la normal. Así no hace falta mapeo UV para superficies enormes
//      (pirámides de 230 m) y el tamaño de los bloques es constante en metros (_TileSize).
//   2. NORMAL MAP triplanar con el método "whiteout blend".
//   2b. PERALTE: usando UV1 de la malla (posición dentro de cada hilera), dibuja juntas oscuras,
//      un bisel que capta la luz y un tono distinto por hilera. Se desvanece con la distancia.
//   3. EROSIÓN procedural: ruido fractal (FBM de value-noise) que oscurece / aclara el albedo.
//   4. ARENA ACUMULADA: mezcla hacia el color de arena según la altura sobre la base y la
//      inclinación de la superficie (se acumula en la base y sobre las repisas).
//   5. ILUMINACIÓN PBR de URP (UniversalFragmentPBR): sol con sombras, luces adicionales,
//      ambiente y niebla. Pasadas propias: ForwardLit, ShadowCaster y DepthOnly.
// =====================================================================================
Shader "Giza/PiedraErosionada"
{
    Properties
    {
        [MainTexture] _BaseMap("Albedo (piedra)", 2D) = "white" {}
        [MainColor]   _BaseColor("Tinte", Color) = (1,1,1,1)
        [Normal]      _BumpMap("Normal map", 2D) = "bump" {}
        _BumpScale("Fuerza del normal", Range(0, 2)) = 1
        _TileSize("Tamaño del tile (metros)", Float) = 6
        _Smoothness("Smoothness (roca)", Range(0, 1)) = 0.12

        [Header(Arena acumulada)]
        _SandColor("Color de arena", Color) = (0.80, 0.64, 0.40, 1)
        _SandAmount("Cantidad de arena", Range(0, 1)) = 0.6
        _SandHeight("Altura de acumulacion (m)", Float) = 14
        _BaseY("Altura Y de la base (m)", Float) = 0
        _SandSlope("Umbral de pendiente (normal.y)", Range(0, 1)) = 0.9

        [Header(Erosion)]
        _WeatherScale("Escala de erosion", Float) = 0.35
        _WeatherStrength("Fuerza de erosion", Range(0, 1)) = 0.6

        [Header(Peralte de las hileras)]
        _FuerzaHileras("Fuerza del peralte", Range(0, 1)) = 0.7
        _DistanciaHileras("Desvanecer a (m)", Float) = 500
    }

    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }

        // Declarado una sola vez: mismo CBUFFER en todas las pasadas => compatible con SRP Batcher.
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        TEXTURE2D(_BaseMap);  SAMPLER(sampler_BaseMap);
        TEXTURE2D(_BumpMap);  SAMPLER(sampler_BumpMap);

        CBUFFER_START(UnityPerMaterial)
            half4  _BaseColor;
            half   _BumpScale;
            float  _TileSize;
            half   _Smoothness;
            half4  _SandColor;
            half   _SandAmount;
            float  _SandHeight;
            float  _BaseY;
            half   _SandSlope;
            float  _WeatherScale;
            half   _WeatherStrength;
            half   _FuerzaHileras;
            float  _DistanciaHileras;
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
                float2 uv1        : TEXCOORD1;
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
                float2 hilera     : TEXCOORD4;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            // ---------- ruido procedural (value noise + FBM) ----------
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
                [unroll] for (int k = 0; k < 4; k++)
                {
                    v += a * ValueNoise(p);
                    p *= 2.03;
                    a *= 0.5;
                }
                return v / 0.9375; // normaliza a 0..1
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
                o.hilera = v.uv1;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);

                float3 posWS = i.positionWS;
                float3 nGeo  = normalize(i.normalWS);

                // 1) Pesos del mapeo triplanar
                float3 w = pow(abs(nGeo), 4.0);
                w /= (w.x + w.y + w.z);

                float2 uvX = posWS.zy / _TileSize;
                float2 uvY = posWS.xz / _TileSize;
                float2 uvZ = posWS.xy / _TileSize;

                half3 albedo =
                    SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uvX).rgb * w.x +
                    SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uvY).rgb * w.y +
                    SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uvZ).rgb * w.z;
                albedo *= _BaseColor.rgb;

                // 2) Normal map triplanar (whiteout blend)
                half3 tnX = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, uvX), _BumpScale);
                half3 tnY = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, uvY), _BumpScale);
                half3 tnZ = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, uvZ), _BumpScale);
                tnX = half3(tnX.xy + nGeo.zy, abs(tnX.z) * nGeo.x);
                tnY = half3(tnY.xy + nGeo.xz, abs(tnY.z) * nGeo.y);
                tnZ = half3(tnZ.xy + nGeo.xy, abs(tnZ.z) * nGeo.z);
                float3 N = normalize(tnX.zyx * w.x + tnY.xzy * w.y + tnZ.xyz * w.z);

                // 2b) Peralte: junta oscura y bisel entre hileras (uv1.x = posición en la hilera, uv1.y = número; 0 = sin hileras)
                if (i.hilera.y > 0.5)
                {
                    float f = i.hilera.x;
                    float lateral = 1.0 - abs(nGeo.y);                                   // solo caras inclinadas
                    float distancia = distance(_WorldSpaceCameraPos, posWS);
                    float fuerza = _FuerzaHileras * lateral * saturate(1.0 - distancia / _DistanciaHileras);

                    float juntaAbajo = smoothstep(0.0, 0.12, f);
                    float juntaArriba = 1.0 - smoothstep(0.88, 1.0, f);
                    albedo *= lerp(1.0, 0.45 + 0.55 * juntaAbajo * juntaArriba, fuerza);                    // junta oscura
                    albedo *= 1.0 + (Hash21(float2(floor(i.hilera.y + 0.5), 7.31)) - 0.5) * 0.3 * fuerza;   // cada hilera con su tono

                    float bisel = (1.0 - juntaAbajo) - (1.0 - juntaArriba);              // sube el borde bajo, baja el alto
                    N = normalize(N + float3(0, 1, 0) * bisel * fuerza * 0.9);
                }

                // 3) Erosión procedural
                float erosion = Fbm(float2(posWS.x + posWS.z, posWS.y * 3.0) * _WeatherScale);
                albedo *= lerp(1.0, 0.65 + 0.7 * erosion, _WeatherStrength);

                // 4) Arena acumulada (base + superficies que miran hacia arriba)
                float hMask = saturate(1.0 - (posWS.y - _BaseY) / max(_SandHeight, 0.01));
                hMask *= hMask;
                float topMask = smoothstep(_SandSlope, 1.0, nGeo.y);
                float grain = Fbm(posWS.xz * 0.8);
                float sandMask = saturate((hMask * 0.9 + topMask * 0.8) * _SandAmount * (0.45 + erosion));
                sandMask = smoothstep(0.2, 0.7, sandMask);
                half3 sand = _SandColor.rgb * (0.85 + 0.3 * grain);
                albedo = lerp(albedo, sand, sandMask);
                half smoothness = lerp(_Smoothness, 0.03, sandMask);

                // 5) Iluminación PBR de URP
                SurfaceData sd = (SurfaceData)0;
                sd.albedo     = albedo;
                sd.metallic   = 0.0;
                sd.specular   = half3(0, 0, 0);
                sd.smoothness = smoothness;
                sd.occlusion  = lerp(1.0, 0.55 + 0.45 * erosion, 0.6);
                sd.emission   = 0;
                sd.alpha      = 1.0;
                sd.normalTS   = half3(0, 0, 1);

                InputData id = (InputData)0;
                id.positionWS = posWS;
                id.normalWS = N;
                id.viewDirectionWS = GetWorldSpaceNormalizeViewDir(posWS);
            #if defined(REQUIRES_VERTEX_SHADOW_COORD_INTERPOLATOR)
                id.shadowCoord = i.shadowCoord;
            #elif defined(MAIN_LIGHT_CALCULATE_SHADOWS)
                id.shadowCoord = TransformWorldToShadowCoord(posWS);
            #else
                id.shadowCoord = float4(0, 0, 0, 0);
            #endif
                id.fogCoord = InitializeInputDataFog(float4(posWS, 1.0), i.fogFactor);
                id.vertexLighting = half3(0, 0, 0);
                id.bakedGI = SampleSH(N);
                id.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
                id.shadowMask = half4(1, 1, 1, 1);

                half4 color = UniversalFragmentPBR(id, sd);
                color.rgb = MixFog(color.rgb, id.fogCoord);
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