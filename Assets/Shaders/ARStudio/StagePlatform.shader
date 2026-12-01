// AR Stüdyo — Holografik Podyum (Stage Platform)
// Düz bir quad üzerinde UV tabanlı prosedürel podyum: halkalar, kenar tikleri,
// dönen tarama ışığı, kenar parlaması ve radyal "açılış" (reveal) animasyonu.
// _Reveal: 0 = gizli, 1 = tamamen açık (ARStageBase tarafından MaterialPropertyBlock ile sürülür).
Shader "MuzafferHoca/ARStudio/StagePlatform"
{
    Properties
    {
        _Color          ("Ana Renk", Color) = (0.04, 0.09, 0.18, 1.0)
        _BaseAlpha      ("Cam Dolgu Opaklığı", Range(0, 1)) = 0.42
        _GridColor      ("Izgara Rengi", Color) = (0.35, 0.84, 1.0, 1.0)
        _GridAlpha      ("Izgara Opaklığı", Range(0, 1)) = 0.07
        _RingCount      ("Halka Sayısı", Range(1, 16)) = 2
        _TickCount      ("Kenar Tik Sayısı", Range(8, 180)) = 36
        _RimColor       ("Kenar Rengi", Color) = (0.28, 0.86, 1.0, 1.0)
        _RimWidth       ("Kenar Kalınlığı", Range(0.002, 0.2)) = 0.011
        _RimIntensity   ("Kenar Parlaklığı", Range(0, 4)) = 0.85
        _SweepSpeed     ("Tarama Hızı (tur/sn)", Range(-2, 2)) = 0.10
        _SweepAlpha     ("Tarama Opaklığı", Range(0, 1)) = 0.06
        _PulseSpeed     ("Nabız Hızı", Range(0, 4)) = 0.4
        _Reveal         ("Açılış (0-1)", Range(0, 1)) = 1
        _RevealEdge     ("Açılış Kenar Parlaklığı", Range(0, 4)) = 1.4
    }

    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent-20" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }

        Pass
        {
            Name "StagePlatform"
            Tags { "LightMode"="UniversalForward" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half  _BaseAlpha;
                half4 _GridColor;
                half  _GridAlpha;
                half  _RingCount;
                half  _TickCount;
                half4 _RimColor;
                half  _RimWidth;
                half  _RimIntensity;
                half  _SweepSpeed;
                half  _SweepAlpha;
                half  _PulseSpeed;
                half  _Reveal;
                half  _RevealEdge;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings   { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO };

            Varyings vert (Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.uv = v.uv;
                return o;
            }

            // Ekran-uzayı türevleriyle kenar yumuşatılmış ince çizgi
            half AALine(float d, float width)
            {
                float w = max(fwidth(d), 1e-5);
                return 1.0 - smoothstep(width, width + w * 1.5, abs(d));
            }

            half4 frag (Varyings i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);

                float2 p = i.uv * 2.0 - 1.0;
                float r = length(p);
                float aaR = max(fwidth(r), 1e-5);

                // Disk dışını kırp (yumuşak kenar)
                half disk = 1.0 - smoothstep(1.0 - aaR, 1.0, r);
                if (disk <= 0.0) discard;

                float reveal = saturate(_Reveal);
                float revealR = reveal * 1.12;                       // kenar parlaması dışarı taşabilsin
                half revealMask = 1.0 - smoothstep(revealR - 0.06, revealR, r);
                half revealEdge = (1.0 - saturate(abs(r - revealR + 0.03) / 0.05)) * step(0.001, reveal) * (1.0 - reveal * reveal);

                float angle = atan2(p.y, p.x) / TWO_PI + 0.5;        // 0..1
                float t = _Time.y;

                // Cam dolgu: merkezde şeffaf, kenara doğru yoğunlaşır
                half fill = _BaseAlpha * (0.35 + 0.65 * r * r);

                // Eş merkezli halkalar (dış bant hariç)
                float ringCoord = r * _RingCount;
                half rings = AALine(frac(ringCoord + 0.5) - 0.5, 0.012 * _RingCount) * step(r, 0.86);

                // Kenar tikleri (0.88–0.96 bandı)
                float tickCoord = frac(angle * _TickCount + 0.5) - 0.5;
                half tickBand = step(0.885, r) * step(r, 0.955);
                half majorTick = step(frac(angle * _TickCount / 6.0 + 0.5 / 6.0), 1.0 / 6.0); // her 6'da bir uzun tik
                half ticks = AALine(tickCoord, 0.06) * tickBand * lerp(0.45, 1.0, majorTick);

                // Kenar halkası
                half rim = AALine(r - (1.0 - _RimWidth), _RimWidth * 0.5) ;
                half innerRim = AALine(r - 0.87, 0.004);

                // Dönen tarama (radar) ışığı
                float sweepPhase = frac(angle - t * _SweepSpeed);
                half sweep = pow(saturate(1.0 - sweepPhase), 10.0) * smoothstep(0.1, 0.85, r) * _SweepAlpha;

                // Yavaş nabız
                half pulse = 0.85 + 0.15 * sin(t * _PulseSpeed * TWO_PI);

                half grid = (rings + ticks + innerRim * 0.8) * _GridAlpha * pulse;
                half rimA = rim * _RimIntensity;

                half3 col = _Color.rgb * fill
                          + _GridColor.rgb * grid
                          + _RimColor.rgb * rimA
                          + _GridColor.rgb * sweep
                          + _RimColor.rgb * revealEdge * _RevealEdge;

                half mask = disk * revealMask * _Color.a;
                half alpha = saturate(fill + grid + rimA * 0.8 + sweep + revealEdge * _RevealEdge) * mask;

                // Ön-çarpılmış (premultiplied) çıktı: katkılar kendi ağırlıklarını zaten taşıyor
                return half4(col * mask, alpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
