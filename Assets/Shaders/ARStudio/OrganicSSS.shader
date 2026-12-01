// AR Stüdyo — Organik Doku (Subsurface Scattering yaklaşımı)
// Yaprak, taç yaprak, beyin, iç organ, hücre gibi ışığı hafifçe geçiren canlı dokular için.
// - Wrap diffuse + terminatörde SSS renk kayması
// - Arkadan gelen ışık geçirgenliği (translucency, Barré-Brisebois yaklaşımı)
// - Normalize Blinn-Phong ıslak/nemli parlaklık
// - Fresnel rim + dokunma vurgusu (_Highlight, nabızlı parlama)
// URP 17 Forward / Forward+ (cluster) uyumlu, gölge alır ve gölge düşürür, SRP Batcher uyumlu.
Shader "MuzafferHoca/ARStudio/OrganicSSS"
{
    Properties
    {
        _BaseMap                ("Albedo", 2D) = "white" {}
        _BaseColor              ("Ana Renk", Color) = (0.95, 0.62, 0.66, 1)
        [Normal] _BumpMap       ("Normal Map", 2D) = "bump" {}
        _BumpScale              ("Normal Gücü", Range(0, 2)) = 1
        _Smoothness             ("Pürüzsüzlük", Range(0, 1)) = 0.5
        _SpecularStrength       ("Parlama Gücü", Range(0, 2)) = 0.35

        _Wrap                   ("Işık Sarma (Wrap)", Range(0, 1)) = 0.45
        _SubsurfaceColor        ("Yüzey Altı Rengi", Color) = (0.95, 0.25, 0.22, 1)
        _TranslucencyMap        ("Geçirgenlik Haritası (beyaz=ince)", 2D) = "white" {}
        _TranslucencyStrength   ("Geçirgenlik Gücü", Range(0, 4)) = 1.0
        _TranslucencyDistortion ("Geçirgenlik Sapması", Range(0, 1)) = 0.25
        _TranslucencyPower      ("Geçirgenlik Keskinliği", Range(1, 16)) = 4
        _TranslucencyAmbient    ("Geçirgenlik Ortam", Range(0, 1)) = 0.08

        _RimColor               ("Kenar Işığı Rengi", Color) = (1, 0.9, 0.9, 1)
        _RimPower               ("Kenar Işığı Üssü", Range(0.5, 8)) = 3
        _RimStrength            ("Kenar Işığı Gücü", Range(0, 2)) = 0.25

        [HDR] _EmissionColor    ("Işıma", Color) = (0, 0, 0, 1)
        _HighlightColor         ("Vurgu Rengi", Color) = (0.2, 0.9, 1.0, 1)
        _Highlight              ("Vurgu (0-1)", Range(0, 1)) = 0
        _HighlightPulse         ("Vurgu Nabız Hızı", Range(0, 6)) = 2.2
        _Dim                    ("Soluklaştır (0-1)", Range(0, 1)) = 0
        _Cutoff                 ("Alfa Kesim (0=Kapalı)", Range(0, 1)) = 0
        _UseVertexColor         ("Vertex Rengi Kullan", Range(0, 1)) = 0
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Yüzey Kırpma (Cull)", Float) = 2
    }

    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" "RenderPipeline"="UniversalPipeline" "UniversalMaterialType"="Lit" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        TEXTURE2D(_BaseMap);         SAMPLER(sampler_BaseMap);
        TEXTURE2D(_BumpMap);         SAMPLER(sampler_BumpMap);
        TEXTURE2D(_TranslucencyMap); SAMPLER(sampler_TranslucencyMap);

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4  _BaseColor;
            half   _BumpScale;
            half   _Smoothness;
            half   _SpecularStrength;
            half   _Wrap;
            half4  _SubsurfaceColor;
            half   _TranslucencyStrength;
            half   _TranslucencyDistortion;
            half   _TranslucencyPower;
            half   _TranslucencyAmbient;
            half4  _RimColor;
            half   _RimPower;
            half   _RimStrength;
            half4  _EmissionColor;
            half4  _HighlightColor;
            half   _Highlight;
            half   _HighlightPulse;
            half   _Dim;
            half   _Cutoff;
            half   _UseVertexColor;
            half   _Cull;
        CBUFFER_END
        ENDHLSL

        // ---------------------------------------------------------------- Forward
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }
            Cull [_Cull]
            ZWrite On

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float4 tangentOS  : TANGENT;
                float2 uv         : TEXCOORD0;
                half4  color      : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float3 normalWS   : TEXCOORD2;
                float4 tangentWS  : TEXCOORD3;
                half   fogFactor  : TEXCOORD4;
                half4  vertColor  : TEXCOORD5;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert (Attributes v)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_TRANSFER_INSTANCE_ID(v, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);

                VertexPositionInputs vpi = GetVertexPositionInputs(v.positionOS.xyz);
                VertexNormalInputs   vni = GetVertexNormalInputs(v.normalOS, v.tangentOS);
                o.positionCS = vpi.positionCS;
                o.positionWS = vpi.positionWS;
                o.normalWS   = vni.normalWS;
                o.tangentWS  = float4(vni.tangentWS, v.tangentOS.w * GetOddNegativeScale());
                o.uv = TRANSFORM_TEX(v.uv, _BaseMap);
                o.fogFactor = ComputeFogFactor(vpi.positionCS.z);
                o.vertColor = v.color;
                return o;
            }

            struct OrganicSurface
            {
                half3 albedo;
                half  translucency;
                half  specPower;
                half  specNorm;
            };

            half3 OrganicLight(Light light, OrganicSurface s, float3 N, float3 V)
            {
                half3 L = light.direction;
                half NdotL = dot(N, L);
                half atten = light.distanceAttenuation;
                half shadow = light.shadowAttenuation;

                // Wrap diffuse + terminatörde yüzey altı renk kayması
                half wrapped = saturate((NdotL + _Wrap) / (1.0 + _Wrap));
                half lambert = saturate(NdotL);
                half3 scatter = _SubsurfaceColor.rgb * saturate(wrapped - lambert) * 0.85;
                half3 diffuse = s.albedo * (lambert * shadow + scatter * lerp(0.5, 1.0, shadow));
                diffuse += s.albedo * (wrapped - lambert) * 0.35 * shadow;

                // Normalize Blinn-Phong
                half3 H = SafeNormalize(L + V);
                half NdotH = saturate(dot(N, H));
                half spec = pow(NdotH, s.specPower) * s.specNorm * _SpecularStrength * lambert * shadow;

                // Arkadan geçen ışık
                half3 Lt = normalize(L + N * _TranslucencyDistortion);
                half VdotLt = pow(saturate(dot(V, -Lt)), _TranslucencyPower) * _TranslucencyStrength;
                half3 trans = _SubsurfaceColor.rgb * s.albedo * (VdotLt + _TranslucencyAmbient) * s.translucency * lerp(0.35, 1.0, shadow);

                return (diffuse + spec.xxx + trans) * light.color * atten;
            }

            half4 frag (Varyings i, half facing : VFACE) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);

                half4 baseTex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv);
                if (_Cutoff > 0.01 && (baseTex.a * _BaseColor.a) < _Cutoff)
                    discard;

                half3 vCol = lerp(half3(1, 1, 1), i.vertColor.rgb, _UseVertexColor);
                half3 albedo = baseTex.rgb * _BaseColor.rgb * vCol;

                half3 nTS = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, i.uv), _BumpScale);
                float3 bitangent = i.tangentWS.w * cross(i.normalWS, i.tangentWS.xyz);
                float3 N = normalize(TransformTangentToWorld(nTS, half3x3(i.tangentWS.xyz, bitangent, i.normalWS)));
                if (facing < 0) N = -N;
                float3 V = normalize(GetWorldSpaceViewDir(i.positionWS));

                OrganicSurface s;
                s.albedo = albedo;
                s.translucency = SAMPLE_TEXTURE2D(_TranslucencyMap, sampler_TranslucencyMap, i.uv).r;
                s.specPower = exp2(_Smoothness * 10.0 + 1.0);
                s.specNorm = (s.specPower + 8.0) / (8.0 * PI);

                InputData inputData = (InputData)0;
                inputData.positionWS = i.positionWS;
                inputData.normalWS = N;
                inputData.viewDirectionWS = V;
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
                inputData.shadowMask = half4(1, 1, 1, 1);
                #if defined(_MAIN_LIGHT_SHADOWS_SCREEN)
                    inputData.shadowCoord = float4(inputData.normalizedScreenSpaceUV, 0, 1);
                #else
                    inputData.shadowCoord = TransformWorldToShadowCoord(i.positionWS);
                #endif

                // Ortam (SH + Stüdyo HDR Softbox Yansıması)
                half3 color = SampleSH(N) * albedo;
                half3 reflDir = reflect(-V, N);
                half perceptualRoughness = saturate(1.0 - _Smoothness);
                color += GlossyEnvironmentReflection(reflDir, perceptualRoughness, 1.0) * (_SpecularStrength * 0.38 * saturate(_Smoothness));

                // Ana ışık
                Light mainLight = GetMainLight(inputData.shadowCoord, i.positionWS, inputData.shadowMask);
                color += OrganicLight(mainLight, s, N, V);

                // Ek ışıklar
                #if defined(_ADDITIONAL_LIGHTS)
                    uint lightCount = GetAdditionalLightsCount();
                    #if USE_CLUSTER_LIGHT_LOOP
                    [loop] for (uint li = 0; li < min(URP_FP_DIRECTIONAL_LIGHTS_COUNT, MAX_VISIBLE_LIGHTS); li++)
                    {
                        Light dl = GetAdditionalLight(li, i.positionWS, inputData.shadowMask);
                        color += OrganicLight(dl, s, N, V);
                    }
                    #endif
                    LIGHT_LOOP_BEGIN(lightCount)
                        Light al = GetAdditionalLight(lightIndex, i.positionWS, inputData.shadowMask);
                        color += OrganicLight(al, s, N, V);
                    LIGHT_LOOP_END
                #endif

                // Kenar ışığı
                half fres = pow(1.0 - saturate(dot(N, V)), _RimPower);
                color += _RimColor.rgb * fres * _RimStrength;

                // Dokunma vurgusu: nabızlı fresnel parlama + hafif ışıma
                half pulse = 0.65 + 0.35 * sin(_Time.y * _HighlightPulse * TWO_PI);
                half hl = _Highlight * pulse;
                color += _HighlightColor.rgb * (fres * 1.6 + 0.18) * hl;
                color += _EmissionColor.rgb;

                // Soluklaştırma (seçili olmayan parçaları geri plana itmek için)
                half lum = dot(color, half3(0.299, 0.587, 0.114));
                color = lerp(color, lum.xxx * 0.55, _Dim);

                color = MixFog(color, i.fogFactor);
                return half4(color, 1);
            }
            ENDHLSL
        }

        // ---------------------------------------------------------------- ShadowCaster
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull Back

            HLSLPROGRAM
            #pragma vertex vertShadow
            #pragma fragment fragShadow
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;
            float3 _LightPosition;

            struct A { float4 positionOS : POSITION; float3 normalOS : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 positionCS : SV_POSITION; };

            V vertShadow (A v)
            {
                V o;
                UNITY_SETUP_INSTANCE_ID(v);
                float3 posWS = TransformObjectToWorld(v.positionOS.xyz);
                float3 nWS = TransformObjectToWorldNormal(v.normalOS);
                #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                    float3 lightDir = normalize(_LightPosition - posWS);
                #else
                    float3 lightDir = _LightDirection;
                #endif
                float4 cs = TransformWorldToHClip(ApplyShadowBias(posWS, nWS, lightDir));
                #if UNITY_REVERSED_Z
                    cs.z = min(cs.z, UNITY_NEAR_CLIP_VALUE);
                #else
                    cs.z = max(cs.z, UNITY_NEAR_CLIP_VALUE);
                #endif
                o.positionCS = cs;
                return o;
            }

            half4 fragShadow (V i) : SV_Target { return 0; }
            ENDHLSL
        }

        // ---------------------------------------------------------------- DepthOnly
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ZWrite On
            ColorMask R
            Cull Back

            HLSLPROGRAM
            #pragma vertex vertDepth
            #pragma fragment fragDepth
            #pragma multi_compile_instancing

            struct A { float4 positionOS : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 positionCS : SV_POSITION; UNITY_VERTEX_OUTPUT_STEREO };

            V vertDepth (A v)
            {
                V o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                return o;
            }
            half4 fragDepth (V i) : SV_Target { return i.positionCS.z; }
            ENDHLSL
        }

        // ---------------------------------------------------------------- DepthNormals (SSAO vb.)
        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode"="DepthNormals" }
            ZWrite On
            Cull Back

            HLSLPROGRAM
            #pragma vertex vertDN
            #pragma fragment fragDN
            #pragma multi_compile_instancing

            struct A { float4 positionOS : POSITION; float3 normalOS : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 positionCS : SV_POSITION; float3 normalWS : TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO };

            V vertDN (A v)
            {
                V o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                return o;
            }
            half4 fragDN (V i) : SV_Target { return half4(normalize(i.normalWS), 0); }
            ENDHLSL
        }
    }
    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
