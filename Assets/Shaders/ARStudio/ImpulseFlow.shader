// AR Stüdyo — Enerji / İmpuls Akışı (Impulse Flow)
// Sinir iletimi, polen tüpü, damarda hormon akışı, callout çizgileri için.
// UV.x = hat boyunca (0 → 1), UV.y = hat genişliği boyunca.
// LineRenderer'da Texture Mode = Stretch kullanın. Vertex rengi ile çarpılır.
//  Mod 0 (Döngü)   : Sürekli akan çoklu darbeler.
//  Mod 1 (İlerleme): Script'in sürdüğü tek bir darbe (_Progress 0→1). Refleks yayı gibi anlatımlar için.
Shader "MuzafferHoca/ARStudio/ImpulseFlow"
{
    Properties
    {
        _Color          ("Akış Rengi", Color) = (0.3, 0.85, 1.0, 1.0)
        _CoreColor      ("Çekirdek Rengi", Color) = (1, 1, 1, 1)
        _Intensity      ("Parlaklık", Range(0, 8)) = 2.0
        _BaseAlpha      ("Hat Taban Opaklığı", Range(0, 1)) = 0.12
        _EdgeSoftness   ("Kenar Yumuşaklığı", Range(0.01, 1)) = 0.6
        [Enum(Loop,0,Progress,1)] _Mode ("Mod", Float) = 0
        _PulseCount     ("Darbe Sayısı (Döngü)", Range(1, 20)) = 3
        _PulseLength    ("Darbe Uzunluğu", Range(0.01, 1)) = 0.12
        _Speed          ("Hız (Döngü)", Range(-5, 5)) = 0.6
        _Progress       ("İlerleme (Mod 1)", Range(0, 1)) = 0
        _TrailLength    ("İz Uzunluğu (Mod 1)", Range(0.01, 1)) = 0.25
        _FillBehind     ("Geride Kalan Dolgu (Mod 1)", Range(0, 1)) = 0.0
        _HeadGlow       ("Baş Parlaması", Range(0, 4)) = 1.5
        _Reveal         ("Görünürlük", Range(0, 1)) = 1
    }

    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }

        Pass
        {
            Name "ImpulseFlow"
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha One
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half4 _CoreColor;
                half  _Intensity;
                half  _BaseAlpha;
                half  _EdgeSoftness;
                half  _Mode;
                half  _PulseCount;
                half  _PulseLength;
                half  _Speed;
                half  _Progress;
                half  _TrailLength;
                half  _FillBehind;
                half  _HeadGlow;
                half  _Reveal;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings   { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; UNITY_VERTEX_OUTPUT_STEREO };

            Varyings vert (Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.uv = v.uv;
                o.color = v.color;
                return o;
            }

            half4 frag (Varyings i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);

                float x = i.uv.x;
                float across = 1.0 - abs(i.uv.y * 2.0 - 1.0);           // merkezde 1, kenarlarda 0
                half acrossMask = smoothstep(0.0, _EdgeSoftness, across);
                half core = smoothstep(0.55, 1.0, across);

                half pulse;
                half head;
                if (_Mode < 0.5)
                {
                    // Döngü: hat boyunca ilerleyen, başı keskin kuyruğu yumuşak darbeler
                    float L = saturate(_PulseLength * _PulseCount);
                    float t = frac((x - _Time.y * _Speed) * _PulseCount);
                    pulse = pow(saturate((t - (1.0 - L)) / max(L, 1e-3)), 2.0);
                    head = pow(pulse, 8.0);
                }
                else
                {
                    // İlerleme: script kontrollü tek darbe (baş + iz + isteğe bağlı dolgu)
                    float headPos = _Progress * (1.0 + _TrailLength);
                    float d = headPos - x;                                // >0: başın gerisi
                    half behind = step(0.0, d);
                    pulse = behind * pow(saturate(1.0 - d / _TrailLength), 2.0);
                    pulse = max(pulse, behind * _FillBehind * step(headPos, 1.0 + _TrailLength) * step(x, 1.0));
                    head = exp(-abs(d) * 60.0);
                }

                half energy = pulse + head * _HeadGlow;
                half3 col = lerp(_Color.rgb, _CoreColor.rgb, saturate(core * energy)) * _Intensity;
                half alpha = acrossMask * saturate(energy + _BaseAlpha) * _Color.a * i.color.a * saturate(_Reveal);
                return half4(col * i.color.rgb, alpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
