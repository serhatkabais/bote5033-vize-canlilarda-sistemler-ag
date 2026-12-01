// AR Stüdyo — Gölge Yakalayıcı (Shadow Catcher)
// Görünmez bir zemin: sadece 3D modelin gerçek kitap sayfasına düşürdüğü gölgeyi
// ve yumuşak temas gölgesini (contact shadow) çizer. Çarpımsal (multiply) karışım
// kullandığı için AR kamera görüntüsünü doğal biçimde karartır.
// Gereksinim: Sahnede gölge açık bir Directional Light + URP Asset'te Main Light Shadows açık.
Shader "MuzafferHoca/ARStudio/ShadowCatcher"
{
    Properties
    {
        _ShadowColor      ("Gölge Rengi", Color) = (0.05, 0.06, 0.09, 1)
        _ShadowStrength   ("Işık Gölgesi Gücü", Range(0, 1)) = 0.6
        _ContactStrength  ("Temas Gölgesi Gücü", Range(0, 1)) = 0.35
        _ContactRadius    ("Temas Gölgesi Yarıçapı (UV)", Range(0.05, 1)) = 0.55
        _EdgeFade         ("Kenar Sönümü Başlangıcı", Range(0, 1)) = 0.6
        _Reveal           ("Açılış (0-1)", Range(0, 1)) = 1
    }

    SubShader
    {
        // Opak modellerden sonra, şeffaf efektlerden önce çizilir
        Tags { "RenderType"="Transparent" "Queue"="Transparent-30" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }

        Pass
        {
            Name "ShadowCatcher"
            Tags { "LightMode"="UniversalForward" }
            Blend DstColor Zero
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _ShadowColor;
                half  _ShadowStrength;
                half  _ContactStrength;
                half  _ContactRadius;
                half  _EdgeFade;
                half  _Reveal;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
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
                o.uv = v.uv;
                return o;
            }

            half4 frag (Varyings i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);

                float2 p = i.uv * 2.0 - 1.0;
                float r = length(p);

                // Gerçek zamanlı ana ışık gölgesi
                half lightShadow = 0;
                #if defined(_MAIN_LIGHT_SHADOWS) || defined(_MAIN_LIGHT_SHADOWS_CASCADE)
                    float4 shadowCoord = TransformWorldToShadowCoord(i.positionWS);
                    Light mainLight = GetMainLight(shadowCoord);
                    lightShadow = (1.0 - mainLight.shadowAttenuation) * _ShadowStrength;
                #endif

                // Yumuşak temas gölgesi (modelin altındaki ortam kapanması hissi)
                half contact = (1.0 - smoothstep(0.0, _ContactRadius, r));
                contact = contact * contact * _ContactStrength;

                half edge = 1.0 - smoothstep(_EdgeFade, 1.0, r);
                half amount = saturate(max(lightShadow, contact) + lightShadow * contact) * edge * saturate(_Reveal);

                // Çarpımsal: 1 = değişiklik yok, gölge rengine doğru karartır
                half3 col = lerp(half3(1, 1, 1), _ShadowColor.rgb, amount);
                return half4(col, 1);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
