// AR Stüdyo — Hologram / X-Ray
// Vücut dış hatları, iskelet kabuklar, "içini göster" görünümleri için yarı saydam hologram.
// Fresnel kenar parlaması + dünya-uzayı tarama çizgileri + hafif titreşim + yükseklik tabanlı açılış.
// _Reveal: nesne-uzayı Y ekseninde aşağıdan yukarı "inşa olma" efekti (_RevealMinY.._RevealMaxY).
Shader "MuzafferHoca/ARStudio/HologramXRay"
{
    Properties
    {
        _BaseMap            ("Doku (isteğe bağlı)", 2D) = "white" {}
        _Color              ("Ana Renk", Color) = (0.30, 0.80, 1.0, 1.0)
        _InnerAlpha         ("İç Opaklık", Range(0, 1)) = 0.06
        _FresnelColor       ("Fresnel Rengi", Color) = (0.55, 0.95, 1.0, 1.0)
        _FresnelPower       ("Fresnel Üssü", Range(0.5, 8)) = 2.5
        _FresnelIntensity   ("Fresnel Parlaklığı", Range(0, 4)) = 1.4
        _ScanlineDensity    ("Tarama Çizgisi Yoğunluğu (/m)", Range(0, 600)) = 220
        _ScanlineSpeed      ("Tarama Hızı (m/sn)", Range(-0.5, 0.5)) = 0.02
        _ScanlineAlpha      ("Tarama Opaklığı", Range(0, 1)) = 0.18
        _FlickerAmount      ("Titreşim", Range(0, 0.5)) = 0.03
        _Reveal             ("Açılış (0-1)", Range(0, 1)) = 1
        _RevealMinY         ("Açılış Min Y (nesne)", Float) = -0.5
        _RevealMaxY         ("Açılış Max Y (nesne)", Float) = 0.5
        _RevealEdgeColor    ("Açılış Kenar Rengi", Color) = (0.7, 1.0, 1.0, 1.0)
        _RevealEdgeWidth    ("Açılış Kenar Genişliği", Range(0.001, 0.2)) = 0.03
        _Highlight          ("Vurgu (0-1)", Range(0, 1)) = 0
        _HighlightColor     ("Vurgu Rengi", Color) = (1.0, 0.75, 0.3, 1.0)
        [Enum(UnityEngine.Rendering.BlendMode)] _SrcBlend ("Kaynak Karışım", Float) = 5   // SrcAlpha
        [Enum(UnityEngine.Rendering.BlendMode)] _DstBlend ("Hedef Karışım", Float) = 1    // One (additive)
        [Enum(UnityEngine.Rendering.CullMode)]  _Cull     ("Yüz Kırpma", Float) = 2       // Back
    }

    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent+10" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }

        Pass
        {
            Name "Hologram"
            Tags { "LightMode"="UniversalForward" }
            Blend [_SrcBlend] [_DstBlend]
            ZWrite Off
            Cull [_Cull]

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4  _Color;
                half   _InnerAlpha;
                half4  _FresnelColor;
                half   _FresnelPower;
                half   _FresnelIntensity;
                half   _ScanlineDensity;
                half   _ScanlineSpeed;
                half   _ScanlineAlpha;
                half   _FlickerAmount;
                half   _Reveal;
                float  _RevealMinY;
                float  _RevealMaxY;
                half4  _RevealEdgeColor;
                half   _RevealEdgeWidth;
                half   _Highlight;
                half4  _HighlightColor;
                half   _SrcBlend;
                half   _DstBlend;
                half   _Cull;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv         : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float3 normalWS   : TEXCOORD2;
                float  objY       : TEXCOORD3;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert (Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                VertexPositionInputs vpi = GetVertexPositionInputs(v.positionOS.xyz);
                o.positionCS = vpi.positionCS;
                o.positionWS = vpi.positionWS;
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.uv = TRANSFORM_TEX(v.uv, _BaseMap);
                o.objY = v.positionOS.y;
                return o;
            }

            float Hash11(float n) { return frac(sin(n) * 43758.5453); }

            half4 frag (Varyings i, bool isFrontFace : SV_IsFrontFace) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);

                // Açılış (aşağıdan yukarı)
                float h = saturate((i.objY - _RevealMinY) / max(_RevealMaxY - _RevealMinY, 1e-4));
                float revealH = _Reveal * (1.0 + _RevealEdgeWidth);
                clip(revealH - h);
                half revealEdge = (1.0 - saturate((revealH - h) / _RevealEdgeWidth)) * step(_Reveal, 0.999);

                float3 N = normalize(i.normalWS) * (isFrontFace ? 1.0 : -1.0);
                float3 V = normalize(GetWorldSpaceViewDir(i.positionWS));
                half fresnel = pow(1.0 - saturate(dot(N, V)), _FresnelPower);

                half scan = 0.5 + 0.5 * sin((i.positionWS.y - _Time.y * _ScanlineSpeed) * _ScanlineDensity * TWO_PI);
                scan = scan * scan * _ScanlineAlpha;

                float tq = floor(_Time.y * 24.0);
                half flicker = 1.0 - _FlickerAmount * Hash11(tq);

                half4 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv);

                half3 baseCol = lerp(_Color.rgb, _HighlightColor.rgb, _Highlight);
                half3 fresCol = lerp(_FresnelColor.rgb, _HighlightColor.rgb, _Highlight);
                half fresI = _FresnelIntensity * (1.0 + _Highlight * 1.5);

                half3 col = baseCol * tex.rgb * (_InnerAlpha + scan)
                          + fresCol * fresnel * fresI
                          + _RevealEdgeColor.rgb * revealEdge * 2.0;

                half alpha = saturate(_InnerAlpha + scan + fresnel * fresI + revealEdge) * tex.a * _Color.a * flicker;
                return half4(col, alpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
