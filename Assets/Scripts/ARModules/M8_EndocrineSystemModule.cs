using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace MuzafferHoca.AR
{
    /// <summary>
    /// Modül 8 — İç Salgı Bezleri ve Canlı Hormon Simülatörü
    /// Kitap Sayfaları: S. 115 (PDF 38, İç Salgı Bezleri ve Görevleri Tablosu)
    ///                  S. 116 (PDF 39, Etkinlik İstasyonu-21: 1..5 Numaralı Bezler Posteri)
    ///
    /// 4 Anlatım Evresi + 0..1 Timeline + Dokunmatik Etkileşim:
    ///  1. İç Salgı Bezleri Haritası (0.00–0.25): Saydam insan vücudu üzerinde 1..5 numaralı 5 temel bez
    ///     (1: Hipofiz, 2: Tiroit, 3: Pankreas, 4: Böbrek Üstü, 5: Eşeysel Bezler — Yumurtalık & Testis) ve kan yoluyla hormon taşınımı.
    ///  2. Hipofiz ve Tiroit Bezi (0.25–0.50): Yönetici bez Hipofiz (Büyüme Hormonu, sinir sistemi-iç salgı uyumu) ve
    ///     kelebek biçimli Tiroit Bezi (Tiroksin Hormonu, kimyasal olayların düzenlenmesi ve büyüme).
    ///  3. Korku ve Heyecan Anı — Adrenalin Simülatörü (0.50–0.75): Böbrek Üstü Bezi'nden salgılanan Adrenalin hormonunun
    ///     kalp atışını, solunumu, kan dolaşımını ve kan basıncını hızlandırması (Dokununca Korku/Heyecan Uyaranı!).
    ///  4. Kan Şekeri Dengesi — Pankreas (İnsülin vs. Glukagon) (0.75–1.00): Pankreasın İnsülin (kan şekerini azaltır) ve
    ///     Glukagon (kan şekerini artırır) hormonlarıyla kandaki glikoz kristallerini dengelemesi (Dokununca Tokluk/Açlık Değişimi!).
    /// </summary>
    public class M8_EndocrineSystemModule : ARModuleBase
    {
        [Header("Stüdyo Shader / Materyal Şablonları")]
        [SerializeField] Material organicTemplate;
        [SerializeField] Material hologramTemplate;
        [SerializeField] Material impulseTemplate;
        [SerializeField] Material calloutLineMaterial;

        static readonly int s_BaseColorId      = Shader.PropertyToID("_BaseColor");
        static readonly int s_SubsurfaceColId  = Shader.PropertyToID("_SubsurfaceColor");
        static readonly int s_SmoothnessId     = Shader.PropertyToID("_Smoothness");
        static readonly int s_HighlightId      = Shader.PropertyToID("_Highlight");
        static readonly int s_HighlightColId   = Shader.PropertyToID("_HighlightColor");
        static readonly int s_DimId            = Shader.PropertyToID("_Dim");
        static readonly int s_ColorId          = Shader.PropertyToID("_Color");
        static readonly int s_CoreColorId      = Shader.PropertyToID("_CoreColor");
        static readonly int s_FresnelColId     = Shader.PropertyToID("_FresnelColor");
        static readonly int s_ModeId           = Shader.PropertyToID("_Mode");
        static readonly int s_ProgressId       = Shader.PropertyToID("_Progress");
        static readonly int s_PulseCountId     = Shader.PropertyToID("_PulseCount");
        static readonly int s_SpeedId          = Shader.PropertyToID("_Speed");

        // 4 Alt Sahne Kökü
        Transform m_Stage1_BodyMapRoot;
        Transform m_Stage2_PituitaryThyroidRoot;
        Transform m_Stage3_AdrenalineRoot;
        Transform m_Stage4_PancreasGlucoseRoot;
        ARCalloutSystem callouts;

        // Evre 1: 5 İç Salgı Bezi Haritası (Etkinlik İstasyonu-21: 1..5)
        readonly List<GlandNode> m_Stage1Glands = new List<GlandNode>();
        int m_SelectedGlandIndex = -1;
        Material m_BloodHighwayMat;

        sealed class GlandNode
        {
            public int number;
            public Transform root;
            public List<Material> materials = new List<Material>();
            public ARCalloutPin pin;
        }

        // Evre 2: Hipofiz (Büyüme Hormonu) + Tiroit (Tiroksin)
        Transform m_PituitaryGlandS2;
        Transform m_ThyroidGlandS2;
        Transform m_GrowthBodyIndicatorS2;
        Material m_PituitaryToThyroidFlowMat;
        Material m_GrowthWaveFlowMat;

        // Evre 3: Böbrek Üstü Bezi + Adrenalin + Kalp & Akciğer Simülatörü
        Transform m_AdrenalLeftS3;
        Transform m_AdrenalRightS3;
        Transform m_HeartModelS3;
        Transform m_LungLeftS3;
        Transform m_LungRightS3;
        Vector3 m_AdrenalBaseScaleS3;
        Vector3 m_LungBaseScaleS3;
        Material m_AdrenalineStreamMat;
        TextMeshPro m_AdrenalineStatusLabel;
        bool m_AdrenalineTriggered = true;
        float m_HeartPhase;
        float m_BreathPhase;

        // Evre 4: Pankreas (İnsülin vs Glukagon) Kan Şekeri Simülatörü
        Transform m_PancreasModelS4;
        readonly List<Transform> m_GlucoseCrystals = new List<Transform>();
        readonly List<Vector3> m_GlucoseBasePositions = new List<Vector3>();
        Material m_HormoneReleaseMatS4;
        TextMeshPro m_GlucoseStatusLabel;
        // true = Yemek Sonrası (Yüksek Şeker -> İnsülin Salgılanır -> Şeker Azalır)
        // false = Açlık Anı (Düşük Şeker -> Glukagon Salgılanır -> Şeker Artar)
        bool m_IsInsulinMode = true;
        float m_GlucoseModeBlend = 1f;

        bool m_Built;

        sealed class TapProxy : MonoBehaviour, IARTappable
        {
            public Action onTap;
            public void OnARTap(RaycastHit hit) => onTap?.Invoke();
        }

        void Awake()
        {
            EnsureStepsConfigured();
            EnsureBuilt();
        }

        void EnsureStepsConfigured()
        {
            useTimeline = true;
            playDuration = 22f;
            stepSeekDuration = 0.75f;

            if (steps != null && steps.Count == 4) return;
            steps = new List<ARModuleStep>
            {
                new ARModuleStep
                {
                    title = "İç Salgı Bezleri Haritası (Etkinlik İstasyonu-21)",
                    description = "İç salgı bezlerinin ürettiği 'hormon' adı verilen salgılar kan yoluyla taşınır. 1'den 5'e kadar numaralandırılmış bezlere dokunarak görevlerini inceleyin!",
                    timelineStart = 0.00f
                },
                new ARModuleStep
                {
                    title = "Hipofiz (Büyüme Hormonu) ve Tiroit Bezi (Tiroksin)",
                    description = "Hipofiz bezi büyümeyi düzenler ve sinir sistemi ile iç salgı bezleri arasındaki uyumu sağlar. Tiroit bezi ise tiroksin hormonuyla kimyasal olayları düzenler.",
                    timelineStart = 0.25f
                },
                new ARModuleStep
                {
                    title = "Korku ve Heyecan Anı: Böbrek Üstü Bezi (Adrenalin)",
                    description = "Korku, öfke, coşku ve stres anında Böbrek Üstü Bezi 'Adrenalin' salgılar; kalp atışı, solunum ve kan dolaşımı hızlanır. Dokunarak uyaran verin!",
                    timelineStart = 0.50f
                },
                new ARModuleStep
                {
                    title = "Kan Şekeri Dengesi: Pankreas (İnsülin ve Glukagon)",
                    description = "Pankreas kan şekerini dengeler: İnsülin kandaki şekeri azaltır, Glukagon ise kandaki şekeri artırır. Pankreasa dokunarak mod değiştirin!",
                    timelineStart = 0.75f
                }
            };
        }

        protected override void OnModuleShown()
        {
            EnsureStepsConfigured();
            EnsureBuilt();
            // GoToStep burada çağrılmaz: ARModuleBase.InternalShow hemen ardından defaultStep'e gider
            // (çift StepChanged / yanlış anlatım klibi oynamasını önler).
        }

        protected override void OnStepEntered(int index, bool instant)
        {
            EnsureBuilt();
            bool s1 = index == 0;
            bool s2 = index == 1;
            bool s3 = index == 2;
            bool s4 = index == 3;

            if (m_Stage1_BodyMapRoot != null)          m_Stage1_BodyMapRoot.gameObject.SetActive(s1);
            if (m_Stage2_PituitaryThyroidRoot != null) m_Stage2_PituitaryThyroidRoot.gameObject.SetActive(s2);
            if (m_Stage3_AdrenalineRoot != null)       m_Stage3_AdrenalineRoot.gameObject.SetActive(s3);
            if (m_Stage4_PancreasGlucoseRoot != null)  m_Stage4_PancreasGlucoseRoot.gameObject.SetActive(s4);

            if (callouts != null) callouts.CollapseAll();
        }

        protected override void OnTimelineChanged(float t, bool instant)
        {
            EnsureBuilt();

            // Evre 2 (0.25..0.50): Hipofiz -> Tiroit -> Büyüme Hormonu ölçek animasyonu
            float u2 = Mathf.Clamp01((t - 0.25f) / 0.25f);
            if (m_GrowthBodyIndicatorS2 != null)
            {
                float growScale = Mathf.Lerp(0.84f, 1.14f, 0.5f + 0.5f * Mathf.Sin(u2 * Mathf.PI));
                m_GrowthBodyIndicatorS2.localScale = new Vector3(growScale, growScale, growScale);
            }
            if (m_PituitaryToThyroidFlowMat != null)
            {
                m_PituitaryToThyroidFlowMat.SetFloat(s_ProgressId, Mathf.Clamp01(u2 * 1.4f));
            }

            // Evre 4 (0.75..1.00): Timeline otomatik ilerlerken 0.88 civarında İnsülin / Glukagon geçişini göster
            if (IsPlaying && t >= 0.75f)
            {
                bool shouldBeInsulin = t < 0.88f;
                if (shouldBeInsulin != m_IsInsulinMode)
                {
                    SetGlucoseMode(shouldBeInsulin);
                }
            }
        }

        protected override void Update()
        {
            base.Update();
            if (!m_Built || !IsShown) return;

            float time = Time.time;

            // Evre 1: Seçili bezin hafif nabız parlaması
            if (m_Stage1_BodyMapRoot != null && m_Stage1_BodyMapRoot.gameObject.activeSelf)
            {
                for (int i = 0; i < m_Stage1Glands.Count; i++)
                {
                    var g = m_Stage1Glands[i];
                    if (g.root == null) continue;
                    float pulse = 1f + 0.06f * Mathf.Sin(time * 3.5f + i * 1.1f);
                    if (m_SelectedGlandIndex == i) pulse *= 1.14f;
                    g.root.localScale = Vector3.one * pulse;
                }
            }

            // Evre 2: Hipofiz ve Tiroit hormon dalgaları
            if (m_Stage2_PituitaryThyroidRoot != null && m_Stage2_PituitaryThyroidRoot.gameObject.activeSelf)
            {
                if (m_PituitaryGlandS2 != null)
                {
                    float p = 1f + 0.10f * Mathf.Sin(time * 4.2f);
                    m_PituitaryGlandS2.localScale = Vector3.one * p;
                }
                if (m_ThyroidGlandS2 != null)
                {
                    float p = 1f + 0.07f * Mathf.Sin(time * 3.4f - 0.8f);
                    m_ThyroidGlandS2.localScale = Vector3.one * p;
                }
                if (m_GrowthBodyIndicatorS2 != null && !IsPlaying && !IsUserScrubbing)
                {
                    float grow = Mathf.Lerp(0.88f, 1.12f, 0.5f + 0.5f * Mathf.Sin(time * 2.0f));
                    m_GrowthBodyIndicatorS2.localScale = new Vector3(grow, grow, grow);
                }
            }

            // Evre 3: Adrenalin Simülatörü (Kalp Atışı + Akciğer Solunumu + Böbrek Üstü Bezi Deşarjı)
            if (m_Stage3_AdrenalineRoot != null && m_Stage3_AdrenalineRoot.gameObject.activeSelf)
            {
                float heartFreq = m_AdrenalineTriggered ? 11.5f : 5.2f; // 138 BPM vs 68 BPM
                float breathFreq = m_AdrenalineTriggered ? 5.8f : 2.4f;

                m_HeartPhase += Time.deltaTime * heartFreq;
                m_BreathPhase += Time.deltaTime * breathFreq;

                if (m_HeartModelS3 != null)
                {
                    float beat = Mathf.Pow(Mathf.Max(0f, Mathf.Sin(m_HeartPhase)), 3f);
                    float amp = m_AdrenalineTriggered ? 0.22f : 0.09f;
                    m_HeartModelS3.localScale = Vector3.one * (1f + amp * beat);
                }

                float lungExpand = 0.5f + 0.5f * Mathf.Sin(m_BreathPhase);
                float lungAmp = m_AdrenalineTriggered ? 0.16f : 0.07f;
                Vector3 lungMul = new Vector3(1f + lungAmp * lungExpand, 1f + lungAmp * 0.6f * lungExpand, 1f + lungAmp * lungExpand);
                if (m_LungLeftS3 != null)  m_LungLeftS3.localScale = Vector3.Scale(m_LungBaseScaleS3, lungMul);
                if (m_LungRightS3 != null) m_LungRightS3.localScale = Vector3.Scale(m_LungBaseScaleS3, lungMul);

                float adrenalGlow = m_AdrenalineTriggered ? (0.55f + 0.45f * Mathf.Sin(time * 7f)) : 0.12f;
                if (m_AdrenalLeftS3 != null)  m_AdrenalLeftS3.localScale = m_AdrenalBaseScaleS3 * (1f + 0.12f * adrenalGlow);
                if (m_AdrenalRightS3 != null) m_AdrenalRightS3.localScale = m_AdrenalBaseScaleS3 * (1f + 0.12f * adrenalGlow);
            }

            // Evre 4: Pankreas (İnsülin vs. Glukagon) ve Kan Damarındaki Glikoz Kristalleri
            if (m_Stage4_PancreasGlucoseRoot != null && m_Stage4_PancreasGlucoseRoot.gameObject.activeSelf)
            {
                float targetBlend = m_IsInsulinMode ? 1f : 0f;
                m_GlucoseModeBlend = Mathf.MoveTowards(m_GlucoseModeBlend, targetBlend, Time.deltaTime * 1.6f);

                // İnsülin modunda kandaki fazla şeker hücrelere geçer (damar içindeki kristal sayısı/ölçeği azalır),
                // Glukagon modunda karaciğerden kana şeker verilir (damardaki kristaller artar/büyür)
                float wave = 0.5f + 0.5f * Mathf.Sin(time * 2.1f);
                for (int i = 0; i < m_GlucoseCrystals.Count; i++)
                {
                    var tr = m_GlucoseCrystals[i];
                    if (tr == null) continue;

                    Vector3 basePos = m_GlucoseBasePositions[i];
                    float driftX = Mathf.Repeat(basePos.x + time * 0.035f + 0.11f, 0.22f) - 0.11f;
                    float bobY = basePos.y + 0.004f * Mathf.Sin(time * 3.0f + i * 0.9f);
                    tr.localPosition = new Vector3(driftX, bobY, basePos.z);
                    tr.localRotation = Quaternion.Euler(time * 45f + i * 30f, time * 60f + i * 25f, 0f);

                    // İlk 5 kristal her zaman görünür (normal kan şekeri),
                    // Sonraki 7 kristal İnsülin salgılandıkça küçülüp hücrelere emilir, Glukagon salgılandıkça büyür
                    float crystalScale = 1f;
                    if (i >= 5)
                    {
                        float absorb = Mathf.Lerp(1.05f, 0.25f + 0.35f * (1f - wave), m_GlucoseModeBlend);
                        crystalScale = absorb;
                    }
                    tr.localScale = Vector3.one * (0.011f * crystalScale);
                }

                if (m_PancreasModelS4 != null)
                {
                    float p = 1f + 0.06f * Mathf.Sin(time * 3.8f);
                    m_PancreasModelS4.localScale = Vector3.one * p;
                }
            }
        }

        // =====================================================================
        // İNŞA (BUILD) — 4 SAHNE EVRESİ
        // =====================================================================

        void EnsureBuilt()
        {
            if (m_Built) return;
            m_Built = true;

            if (callouts == null)
            {
                var cGo = new GameObject("Callouts");
                cGo.transform.SetParent(transform, false);
                callouts = cGo.AddComponent<ARCalloutSystem>();
            }

            BuildStage1_BodyEndocrineMap();
            BuildStage2_PituitaryAndThyroid();
            BuildStage3_AdrenalineSimulator();
            BuildStage4_PancreasGlucoseBalance();
            BuildAllStageCallouts();
        }

        // ---------------------------------------------------------------------
        // EVRE 1: İÇ SALGI BEZLERİ HARİTASI (Etkinlik İstasyonu-21: 1..5)
        // ---------------------------------------------------------------------
        void BuildStage1_BodyEndocrineMap()
        {
            m_Stage1_BodyMapRoot = new GameObject("Stage1_BodyEndocrineMap").transform;
            m_Stage1_BodyMapRoot.SetParent(transform, false);
            m_Stage1_BodyMapRoot.localPosition = new Vector3(0f, -0.012f, 0f);
            m_Stage1_BodyMapRoot.localScale = Vector3.one * 0.88f;

            m_Stage1Glands.Clear();

            var bodyMat = MakeHologramMat(new Color(0.22f, 0.78f, 1.0f, 0.34f), new Color(0.55f, 0.94f, 1.0f, 0.96f));
            var tracheaMat = MakeOrganicMat(new Color(0.74f, 0.84f, 0.92f), new Color(0.90f, 0.96f, 1.0f), 0.58f);
            var matG1 = MakeOrganicMat(new Color(0.75f, 0.32f, 0.98f), new Color(0.95f, 0.65f, 1.0f), 0.82f);
            var matG2 = MakeOrganicMat(new Color(0.15f, 0.82f, 0.88f), new Color(0.55f, 0.98f, 1.0f), 0.78f);
            var matG3 = MakeOrganicMat(new Color(0.98f, 0.76f, 0.18f), new Color(1.0f, 0.92f, 0.50f), 0.75f);
            var matKidney = MakeOrganicMat(new Color(0.58f, 0.18f, 0.22f), new Color(0.82f, 0.35f, 0.38f), 0.68f);
            var matG4 = MakeOrganicMat(new Color(0.98f, 0.42f, 0.14f), new Color(1.0f, 0.72f, 0.35f), 0.80f);
            var matOvary = MakeOrganicMat(new Color(0.96f, 0.36f, 0.68f), new Color(1.0f, 0.68f, 0.88f), 0.78f);
            var matTestis = MakeOrganicMat(new Color(0.24f, 0.56f, 0.98f), new Color(0.58f, 0.82f, 1.0f), 0.78f);

            var bodyRoot = new GameObject("HumanSilhouette").transform;
            bodyRoot.SetParent(m_Stage1_BodyMapRoot, false);

            // NIH Visible Human Saydam Vücut Kabuğu + Referans Koordinatlar (Y=180° ile ön yüz kameraya dönük)
            var vhAssembly = ARStudioModelLibrary.SpawnAlignedAssembly(
                "M8_EndocrineOrgans",
                new[] { "BodyShell", "AirwayTrachea", "Pancreas", "KidneyLeft", "KidneyRight" },
                bodyRoot,
                new Vector3(0f, 0.015f, 0f),
                Quaternion.Euler(0f, 180f, 0f),
                0.245f,
                partName =>
                {
                    if (partName.Equals("BodyShell", System.StringComparison.OrdinalIgnoreCase)) return bodyMat;
                    if (partName.Equals("AirwayTrachea", System.StringComparison.OrdinalIgnoreCase)) return tracheaMat;
                    if (partName.Equals("Pancreas", System.StringComparison.OrdinalIgnoreCase)) return matG3;
                    return matKidney;
                },
                out var vhParts,
                bottomAlignY: true);

            Vector3 tracheaCenter = new(0f, 0.205f, 0f);
            Vector3 pancreasCenter = new(0.005f, 0.162f, -0.004f);
            Vector3 kLeftCenter = new(0.012f, 0.158f, 0.004f);
            Vector3 kRightCenter = new(-0.010f, 0.158f, 0.004f);

            if (vhAssembly != null && vhParts.Count > 0)
            {
                if (vhParts.TryGetValue("BodyShell", out var bodyShellGo) && bodyShellGo != null)
                {
                    // Tam bacak silueti dikey sinirlari sisirip bezleri kucultmesin; sadece bas-govde bolgesi gosterilir.
                    bodyShellGo.SetActive(false);
                }
                if (vhParts.TryGetValue("AirwayTrachea", out var trGo))
                    tracheaCenter = ARStudioModelLibrary.GetBoundsCenterInSpace(trGo, m_Stage1_BodyMapRoot);
                if (vhParts.TryGetValue("Pancreas", out var rawPanc))
                {
                    pancreasCenter = ARStudioModelLibrary.GetBoundsCenterInSpace(rawPanc, m_Stage1_BodyMapRoot);
                    rawPanc.SetActive(false); // Yerine yüksek detaylı PBR SF_Pancreas yerleştiriliyor
                }
                if (vhParts.TryGetValue("KidneyLeft", out var klGo))
                {
                    kLeftCenter = ARStudioModelLibrary.GetBoundsCenterInSpace(klGo, m_Stage1_BodyMapRoot);
                    klGo.SetActive(false); // Yerine yüksek detaylı PBR SF_KidneysAdrenal yerleştiriliyor
                }
                if (vhParts.TryGetValue("KidneyRight", out var krGo))
                {
                    kRightCenter = ARStudioModelLibrary.GetBoundsCenterInSpace(krGo, m_Stage1_BodyMapRoot);
                    krGo.SetActive(false);
                }
            }

            Vector3 pituitaryPos = new(0f, tracheaCenter.y + 0.028f, -0.004f);
            Vector3 thyroidPos   = new(tracheaCenter.x, tracheaCenter.y - 0.003f, tracheaCenter.z - 0.008f);
            Vector3 adrenalMid   = new(0f, (kLeftCenter.y + kRightCenter.y) * 0.5f + 0.004f, (kLeftCenter.z + kRightCenter.z) * 0.5f);
            Vector3 gonadPos     = new(0f, pancreasCenter.y - 0.036f, -0.006f);

            // Bas-boyun ve ust govdeye kirpilmis X-Ray uyumlu referans siluet (alt ekstremite boslugu yok)
            float torsoTopY = thyroidPos.y - 0.006f;
            float torsoBotY = gonadPos.y - 0.004f;
            float torsoMidY = (torsoTopY + torsoBotY) * 0.5f;
            float torsoH = Mathf.Max(0.062f, torsoTopY - torsoBotY + 0.016f);
            CreateSmoothSphere(bodyRoot, "HeadShell", pituitaryPos + new Vector3(0f, 0.005f, 0.005f), new Vector3(0.036f, 0.042f, 0.038f), bodyMat, 18, 14);
            CreateSmoothSphere(bodyRoot, "NeckShell", Vector3.Lerp(pituitaryPos, thyroidPos, 0.52f) + new Vector3(0f, 0f, 0.006f), new Vector3(0.020f, 0.024f, 0.020f), bodyMat, 14, 10);
            CreateSmoothSphere(bodyRoot, "UpperBodyShell", new Vector3(0f, torsoMidY, 0.006f), new Vector3(0.068f, torsoH, 0.036f), bodyMat, 20, 14);

            // Kan Dolaşımı / Hormon Otoyolu (Hormonlar kan yoluyla taşınır!)
            m_BloodHighwayMat = MakeImpulseMat(new Color(0.95f, 0.22f, 0.32f, 0.9f), new Color(1.0f, 0.78f, 0.35f, 1f), 4.5f, 2.2f);
            CreateTubeAlongPoints(bodyRoot, "MainAortaHormoneHighway", new[]
            {
                pituitaryPos,
                thyroidPos,
                pancreasCenter,
                gonadPos
            }, 0.0032f, m_BloodHighwayMat);

            // 1. HİPOFİZ BEZİ (PBR Beyin referansı + Hipofiz lobları)
            var g1Root = new GameObject("Gland1_Pituitary").transform;
            g1Root.SetParent(m_Stage1_BodyMapRoot, false);
            g1Root.localPosition = pituitaryPos;
            ARStudioModelLibrary.SpawnSketchfabPBR("SF_BrainVascular", g1Root, new Vector3(0f, 0.010f, 0.002f), Quaternion.Euler(0f, 180f, 0f), 0.026f);
            CreateCylinderBetween(g1Root, "Stalk", new Vector3(0f, 0.006f, 0f), Vector3.zero, 0.0020f, matG1, 10);
            var g1LobeA = CreateSmoothSphere(g1Root, "AnteriorLobe", new Vector3(-0.003f, -0.001f, 0f), new Vector3(0.009f, 0.008f, 0.008f), matG1, 14, 12);
            CreateSmoothSphere(g1Root, "PosteriorLobe", new Vector3(0.003f, -0.001f, 0f), new Vector3(0.007f, 0.007f, 0.007f), matG1, 14, 12);
            RegisterGlandNode(1, g1Root, matG1, g1LobeA);

            // 2. TİROİT BEZİ (PBR Gırtlak & Tiroit Bezi)
            var g2Root = new GameObject("Gland2_Thyroid").transform;
            g2Root.SetParent(m_Stage1_BodyMapRoot, false);
            g2Root.localPosition = thyroidPos;
            var pbrThyS1 = ARStudioModelLibrary.SpawnSketchfabPBR("SF_Thyroid", g2Root, Vector3.zero, Quaternion.Euler(0f, 95f, 0f), 0.024f, addBoxCollider: true);
            if (pbrThyS1 != null)
            {
                RegisterGlandNode(2, g2Root, matG2, pbrThyS1);
            }
            else
            {
                BuildButterflyThyroidMesh(g2Root, matG2, 0.62f);
                RegisterGlandNode(2, g2Root, matG2, g2Root.GetChild(0).gameObject);
            }

            // 3. PANKREAS (PBR Pankreas & Onikiparmak Bağırsağı Modeli!)
            var g3Root = new GameObject("Gland3_Pancreas").transform;
            g3Root.SetParent(m_Stage1_BodyMapRoot, false);
            g3Root.localPosition = pancreasCenter;
            var pbrPancS1 = ARStudioModelLibrary.SpawnSketchfabPBR("SF_Pancreas", g3Root, Vector3.zero, Quaternion.Euler(0f, 180f, 0f), 0.038f, addBoxCollider: true);
            if (pbrPancS1 != null)
            {
                RegisterGlandNode(3, g3Root, matG3, pbrPancS1);
            }
            else
            {
                BuildPancreasOrgan(g3Root, matG3, 0.65f);
                RegisterGlandNode(3, g3Root, matG3, g3Root.GetChild(0).gameObject);
            }

            // 4. BÖBREK ÜSTÜ BEZİ (PBR Böbrekler ve Böbrek Üstü Bezleri!)
            var g4Root = new GameObject("Gland4_Adrenal").transform;
            g4Root.SetParent(m_Stage1_BodyMapRoot, false);
            g4Root.localPosition = adrenalMid;
            var pbrKidneysS1 = ARStudioModelLibrary.SpawnSketchfabPBR("SF_KidneysAdrenal", g4Root, new Vector3(0f, -0.004f, 0f), Quaternion.Euler(0f, 180f, 0f), 0.044f, addBoxCollider: true);
            if (pbrKidneysS1 != null)
            {
                RegisterGlandNode(4, g4Root, matG4, pbrKidneysS1);
            }
            else
            {
                var adrL = CreateSmoothSphere(g4Root, "AdrenalCapL", kLeftCenter - adrenalMid + new Vector3(0f, 0.009f, 0f), new Vector3(0.011f, 0.008f, 0.009f), matG4, 14, 10);
                var adrR = CreateSmoothSphere(g4Root, "AdrenalCapR", kRightCenter - adrenalMid + new Vector3(0f, 0.009f, 0f), new Vector3(0.011f, 0.008f, 0.009f), matG4, 14, 10);
                RegisterGlandNode(4, g4Root, matG4, adrL, adrR);
            }

            // 5. EŞEYSEL BEZLER (Dişide Yumurtalık — Östrojen; Erkekte Testis — Testosteron)
            var g5Root = new GameObject("Gland5_Gonads").transform;
            g5Root.SetParent(m_Stage1_BodyMapRoot, false);
            g5Root.localPosition = gonadPos;
            var ovaryL = ARStudioModelLibrary.SpawnFitted("M6_ReproductiveAtlas", "OvaryLeft", g5Root, new Vector3(-0.014f, 0.004f, 0f), Quaternion.Euler(0f, 180f, 0f), 0.012f, matOvary, true)
                ?? CreateSmoothSphere(g5Root, "Ovary_Estrogen", new Vector3(-0.014f, 0.004f, 0f), new Vector3(0.011f, 0.009f, 0.009f), matOvary, 14, 12);
            var testisR = CreateSmoothSphere(g5Root, "Testis_Testosterone", new Vector3(0.014f, -0.004f, 0f), new Vector3(0.010f, 0.013f, 0.009f), matTestis, 14, 12);
            var node5 = new GlandNode { number = 5, root = g5Root };
            node5.materials.Add(matOvary);
            node5.materials.Add(matTestis);
            m_Stage1Glands.Add(node5);
            AttachTapTrigger(ovaryL, () => OnStage1GlandTapped(4));
            AttachTapTrigger(testisR, () => OnStage1GlandTapped(4));
        }

        void RegisterGlandNode(int number, Transform root, Material mat, params GameObject[] tapTargets)
        {
            var node = new GlandNode { number = number, root = root };
            node.materials.Add(mat);
            int idx = m_Stage1Glands.Count;
            m_Stage1Glands.Add(node);
            if (tapTargets != null)
            {
                foreach (var go in tapTargets)
                {
                    if (go != null) AttachTapTrigger(go, () => OnStage1GlandTapped(idx));
                }
            }
        }

        void OnStage1GlandTapped(int index)
        {
            if (m_SelectedGlandIndex == index)
                m_SelectedGlandIndex = -1;
            else
                m_SelectedGlandIndex = index;

            for (int i = 0; i < m_Stage1Glands.Count; i++)
            {
                bool isSel = (m_SelectedGlandIndex == i);
                bool isDim = (m_SelectedGlandIndex >= 0 && !isSel);
                foreach (var m in m_Stage1Glands[i].materials)
                {
                    if (m == null) continue;
                    m.SetFloat(s_HighlightId, isSel ? 1f : 0f);
                    m.SetColor(s_HighlightColId, new Color(1f, 0.92f, 0.45f, 1f));
                    m.SetFloat(s_DimId, isDim ? 0.55f : 0f);
                }
                if (m_Stage1Glands[i].pin != null)
                {
                    m_Stage1Glands[i].pin.SetExpanded(isSel);
                }
            }
        }

        // ---------------------------------------------------------------------
        // EVRE 2: HİPOFİZ (BÜYÜME HORMONU) VE TİROİT BEZİ (TİROKSİN)
        // ---------------------------------------------------------------------
        void BuildStage2_PituitaryAndThyroid()
        {
            m_Stage2_PituitaryThyroidRoot = new GameObject("Stage2_PituitaryAndThyroid").transform;
            m_Stage2_PituitaryThyroidRoot.SetParent(transform, false);
            m_Stage2_PituitaryThyroidRoot.localPosition = new Vector3(0f, -0.025f, 0f);
            m_Stage2_PituitaryThyroidRoot.localScale = Vector3.one * 0.85f;

            // Sol-Üst: Gerçek PBR Sketchfab Beyin Modeli (SF_BrainVascular) + Hipofiz Bezi (Yönetici Bez)
            var pbrBrainS2 = ARStudioModelLibrary.SpawnSketchfabPBR(
                "SF_BrainVascular",
                m_Stage2_PituitaryThyroidRoot,
                new Vector3(-0.042f, 0.214f, 0f),
                Quaternion.Euler(0f, 118f, 0f),
                0.082f);
            if (pbrBrainS2 == null)
            {
                var brainMat = MakeHologramMat(new Color(0.58f, 0.36f, 0.95f, 0.28f), new Color(0.82f, 0.65f, 1.0f, 0.90f));
                CreateSmoothSphere(m_Stage2_PituitaryThyroidRoot, "BrainBase", new Vector3(-0.042f, 0.215f, 0f), new Vector3(0.075f, 0.052f, 0.065f), brainMat, 18, 14);
            }

            m_PituitaryGlandS2 = new GameObject("PituitaryMasterGland").transform;
            m_PituitaryGlandS2.SetParent(m_Stage2_PituitaryThyroidRoot, false);
            m_PituitaryGlandS2.localPosition = new Vector3(-0.042f, 0.172f, 0.008f);
            var pitMat = MakeOrganicMat(new Color(0.80f, 0.30f, 0.98f), new Color(0.98f, 0.68f, 1.0f), 0.85f);
            CreateCylinderBetween(m_PituitaryGlandS2, "Infundibulum", new Vector3(0f, 0.022f, 0f), Vector3.zero, 0.0040f, pitMat, 12);
            CreateSmoothSphere(m_PituitaryGlandS2, "AnteriorPituitary", new Vector3(-0.008f, -0.003f, 0f), new Vector3(0.020f, 0.017f, 0.017f), pitMat, 16, 14);
            CreateSmoothSphere(m_PituitaryGlandS2, "PosteriorPituitary", new Vector3(0.008f, -0.002f, 0f), new Vector3(0.016f, 0.014f, 0.014f), pitMat, 16, 14);

            // Sol-Alt: Gerçek PBR Sketchfab Gırtlak, Soluk Borusu & Tiroit Bezi Anatomisi (SF_Thyroid)
            m_ThyroidGlandS2 = new GameObject("ThyroidButterflyGland").transform;
            m_ThyroidGlandS2.SetParent(m_Stage2_PituitaryThyroidRoot, false);
            m_ThyroidGlandS2.localPosition = new Vector3(-0.042f, 0.092f, -0.006f);
            var pbrThyroidS2 = ARStudioModelLibrary.SpawnSketchfabPBR(
                "SF_Thyroid",
                m_ThyroidGlandS2,
                Vector3.zero,
                Quaternion.Euler(0f, 122f, 0f),
                0.092f);
            if (pbrThyroidS2 == null)
            {
                var tracheaMat = MakeOrganicMat(new Color(0.72f, 0.82f, 0.90f), new Color(0.88f, 0.95f, 1.0f), 0.60f);
                CreateCylinderBetween(m_Stage2_PituitaryThyroidRoot, "Trachea", new Vector3(-0.042f, 0.045f, -0.006f), new Vector3(-0.042f, 0.130f, -0.006f), 0.012f, tracheaMat, 14);
                var thyMat = MakeOrganicMat(new Color(0.14f, 0.84f, 0.90f), new Color(0.55f, 0.98f, 1.0f), 0.82f);
                BuildButterflyThyroidMesh(m_ThyroidGlandS2, thyMat, 1.55f);
            }

            // Hipofiz -> Tiroit Denetim Sinyali Akışı
            m_PituitaryToThyroidFlowMat = MakeImpulseMat(new Color(0.80f, 0.35f, 1.0f, 0.95f), new Color(0.45f, 0.95f, 1.0f, 1f), 4.0f, 2.5f);
            CreateTubeAlongPoints(m_Stage2_PituitaryThyroidRoot, "PituitaryToThyroidSignal", new[]
            {
                new Vector3(-0.042f, 0.165f, 0.008f),
                new Vector3(-0.042f, 0.130f, 0.000f),
                new Vector3(-0.042f, 0.098f, -0.008f)
            }, 0.004f, m_PituitaryToThyroidFlowMat);

            // Sağ Taraf: Büyüme Hormonu ve Tiroksin Etkisiyle Büyüyen Gerçek 3B İnsan Vücudu
            var growthStageRoot = new GameObject("GrowthEffectStage").transform;
            growthStageRoot.SetParent(m_Stage2_PituitaryThyroidRoot, false);
            growthStageRoot.localPosition = new Vector3(0.045f, 0.058f, 0f);

            m_GrowthBodyIndicatorS2 = new GameObject("GrowingChildAvatar").transform;
            m_GrowthBodyIndicatorS2.SetParent(growthStageRoot, false);
            var avatarMat = MakeHologramMat(new Color(0.24f, 0.92f, 0.62f, 0.38f), new Color(0.68f, 1.0f, 0.86f, 0.96f));
            var pbrAvatarS2 = ARStudioModelLibrary.SpawnSketchfabPBR(
                "SF_NervousBody",
                m_GrowthBodyIndicatorS2,
                Vector3.zero,
                Quaternion.Euler(0f, 180f, 0f),
                0.138f,
                bottomAlignY: true);
            if (pbrAvatarS2 == null)
            {
                var realAvatar = ARStudioModelLibrary.SpawnAlignedAssembly(
                    "HumanBodyShell",
                    null,
                    m_GrowthBodyIndicatorS2,
                    Vector3.zero,
                    Quaternion.Euler(0f, 180f, 0f),
                    0.138f,
                    _ => avatarMat,
                    out _,
                    bottomAlignY: true);
                if (realAvatar == null)
                {
                    CreateSmoothSphere(m_GrowthBodyIndicatorS2, "AvatarHead", new Vector3(0f, 0.120f, 0f), new Vector3(0.032f, 0.035f, 0.032f), avatarMat, 14, 12);
                    CreateCylinderBetween(m_GrowthBodyIndicatorS2, "AvatarTorso", new Vector3(0f, 0.045f, 0f), new Vector3(0f, 0.102f, 0f), 0.016f, avatarMat, 14);
                }
            }

            // Hipofiz & Tiroit -> Büyüme Avatarına Hormon Akışı
            m_GrowthWaveFlowMat = MakeImpulseMat(new Color(0.25f, 0.92f, 0.58f, 0.95f), new Color(0.95f, 1.0f, 0.55f, 1f), 5.0f, 2.8f);
            CreateTubeAlongPoints(m_Stage2_PituitaryThyroidRoot, "GrowthHormoneStream", new[]
            {
                new Vector3(-0.034f, 0.168f, 0.008f),
                new Vector3(0.004f, 0.150f, 0.012f),
                new Vector3(0.040f, 0.136f, 0.006f)
            }, 0.004f, m_GrowthWaveFlowMat);
        }

        // ---------------------------------------------------------------------
        // EVRE 3: BÖBREK ÜSTÜ BEZİ VE ADRENALİN SİMÜLATÖRÜ (KORKU / HEYECAN)
        // ---------------------------------------------------------------------
        void BuildStage3_AdrenalineSimulator()
        {
            m_Stage3_AdrenalineRoot = new GameObject("Stage3_AdrenalineSimulator").transform;
            m_Stage3_AdrenalineRoot.SetParent(transform, false);
            m_Stage3_AdrenalineRoot.localPosition = new Vector3(0f, -0.022f, 0f);
            m_Stage3_AdrenalineRoot.localScale = Vector3.one * 0.86f;

            // Alt Kısım: Gerçek PBR Sketchfab Böbrekler + Böbrek Üstü Bezleri + Damar Ağacı (SF_KidneysAdrenal)
            var kidneyMat = MakeOrganicMat(new Color(0.62f, 0.18f, 0.24f), new Color(0.86f, 0.36f, 0.42f), 0.72f);
            var adrenalGlowMat = MakeHologramMat(new Color(1.0f, 0.48f, 0.12f, 0.28f), new Color(1.0f, 0.84f, 0.35f, 0.92f));

            var pbrKidneysS3 = ARStudioModelLibrary.SpawnSketchfabPBR(
                "SF_KidneysAdrenal",
                m_Stage3_AdrenalineRoot,
                new Vector3(0f, 0.068f, 0f),
                Quaternion.Euler(0f, 180f, 0f),
                0.112f,
                addBoxCollider: true);

            GameObject kL = null, kR = null;
            if (pbrKidneysS3 == null)
            {
                kL = CreateSmoothSphere(m_Stage3_AdrenalineRoot, "KidneyLeft", new Vector3(-0.048f, 0.068f, 0f), new Vector3(0.032f, 0.046f, 0.024f), kidneyMat, 16, 14);
                kR = CreateSmoothSphere(m_Stage3_AdrenalineRoot, "KidneyRight", new Vector3(0.048f, 0.068f, 0f), new Vector3(0.032f, 0.046f, 0.024f), kidneyMat, 16, 14);
            }

            m_AdrenalBaseScaleS3 = new Vector3(0.018f, 0.012f, 0.014f);
            m_AdrenalLeftS3 = CreateSmoothSphere(m_Stage3_AdrenalineRoot, "AdrenalGlandLeft", new Vector3(-0.024f, 0.095f, -0.004f), m_AdrenalBaseScaleS3, adrenalGlowMat, 16, 12).transform;
            m_AdrenalRightS3 = CreateSmoothSphere(m_Stage3_AdrenalineRoot, "AdrenalGlandRight", new Vector3(0.024f, 0.095f, -0.004f), m_AdrenalBaseScaleS3, adrenalGlowMat, 16, 12).transform;

            // Üst Kısım: Gerçek PBR Çarpan İnsan Kalbi (SF_Heart) + Bulut Yapay Zekâ PBR Çift Akciğer & Soluk Borusu (AI_Lungs)!
            var lungMat = MakeHologramMat(new Color(0.94f, 0.48f, 0.56f, 0.28f), new Color(1.0f, 0.72f, 0.80f, 0.82f));
            var heartMat = MakeOrganicMat(new Color(0.88f, 0.12f, 0.20f), new Color(1.0f, 0.38f, 0.44f), 0.85f);

            var pbrLungs = ARStudioModelLibrary.SpawnSketchfabPBR(
                "AI_Lungs",
                m_Stage3_AdrenalineRoot,
                new Vector3(0f, 0.176f, 0.014f),
                Quaternion.Euler(0f, 180f, 0f),
                0.130f,
                addBoxCollider: true);

            if (pbrLungs != null)
            {
                m_LungBaseScaleS3 = Vector3.one;
                m_LungLeftS3 = pbrLungs.transform;
                m_LungRightS3 = null;
            }
            else
            {
                m_LungBaseScaleS3 = new Vector3(0.044f, 0.068f, 0.036f);
                m_LungLeftS3 = CreateSmoothSphere(m_Stage3_AdrenalineRoot, "LungLeft", new Vector3(-0.052f, 0.172f, 0.004f), m_LungBaseScaleS3, lungMat, 20, 16).transform;
                m_LungRightS3 = CreateSmoothSphere(m_Stage3_AdrenalineRoot, "LungRight", new Vector3(0.052f, 0.172f, 0.004f), m_LungBaseScaleS3, lungMat, 20, 16).transform;
            }

            m_HeartModelS3 = new GameObject("BeatingHeart").transform;
            m_HeartModelS3.SetParent(m_Stage3_AdrenalineRoot, false);
            m_HeartModelS3.localPosition = new Vector3(0.005f, 0.162f, -0.014f);
            var hMain = ARStudioModelLibrary.SpawnSketchfabPBR(
                "SF_Heart",
                m_HeartModelS3,
                Vector3.zero,
                Quaternion.Euler(0f, 180f, 0f),
                0.066f,
                addBoxCollider: true);
            if (hMain == null)
            {
                hMain = CreateSmoothSphere(m_HeartModelS3, "HeartVentricle", Vector3.zero, new Vector3(0.036f, 0.044f, 0.032f), heartMat, 18, 14);
                CreateSmoothSphere(m_HeartModelS3, "HeartAtrium", new Vector3(-0.008f, 0.016f, 0f), new Vector3(0.024f, 0.022f, 0.022f), heartMat, 14, 12);
            }

            // Böbrek Üstü Bezlerinden Kalp ve Akciğerlere Adrenalin Hormonu Akışı
            m_AdrenalineStreamMat = MakeImpulseMat(new Color(1.0f, 0.45f, 0.12f, 0.95f), new Color(1.0f, 0.92f, 0.35f, 1f), 6.0f, 3.8f);
            CreateTubeAlongPoints(m_Stage3_AdrenalineRoot, "AdrenalineStreamL", new[]
            {
                new Vector3(-0.024f, 0.098f, 0.004f),
                new Vector3(-0.016f, 0.135f, 0.010f),
                new Vector3(0.000f, 0.165f, 0.014f)
            }, 0.0042f, m_AdrenalineStreamMat);
            CreateTubeAlongPoints(m_Stage3_AdrenalineRoot, "AdrenalineStreamR", new[]
            {
                new Vector3(0.024f, 0.098f, 0.004f),
                new Vector3(0.018f, 0.135f, 0.010f),
                new Vector3(0.006f, 0.165f, 0.014f)
            }, 0.0042f, m_AdrenalineStreamMat);

            // Canlı Durum Göstergesi (3D WorldSpace Etiket)
            m_AdrenalineStatusLabel = CreateWorldBanner(
                m_Stage3_AdrenalineRoot,
                new Vector3(0f, 0.264f, 0f),
                "HEYECAN / KORKU ANI: ADRENALİN YÜKSEK!\nKalp Atışı: 138 BPM | Solunum & Kan Basıncı: HIZLANDI",
                new Color(1.0f, 0.72f, 0.28f));
            RefreshAdrenalineLabel();

            // Dokununca "Korku/Heyecan Anı" ile "Dinlenme Anı" arasında geçiş
            AttachTapTrigger(m_AdrenalLeftS3.gameObject, ToggleAdrenalineState);
            AttachTapTrigger(m_AdrenalRightS3.gameObject, ToggleAdrenalineState);
            AttachTapTrigger(hMain, ToggleAdrenalineState);
            if (pbrLungs != null) AttachTapTrigger(pbrLungs, ToggleAdrenalineState);
            if (pbrKidneysS3 != null) AttachTapTrigger(pbrKidneysS3, ToggleAdrenalineState);
            if (kL != null) AttachTapTrigger(kL, ToggleAdrenalineState);
            if (kR != null) AttachTapTrigger(kR, ToggleAdrenalineState);
        }

        void ToggleAdrenalineState()
        {
            m_AdrenalineTriggered = !m_AdrenalineTriggered;
            if (m_AdrenalineStreamMat != null)
            {
                m_AdrenalineStreamMat.SetFloat(s_SpeedId, m_AdrenalineTriggered ? 3.8f : 1.1f);
            }
            if (m_AdrenalineStatusLabel != null)
            {
                RefreshAdrenalineLabel();
            }
        }

        void RefreshAdrenalineLabel()
        {
            if (m_AdrenalineStatusLabel == null) return;
            if (m_AdrenalineTriggered)
            {
                m_AdrenalineStatusLabel.text = ARLocalization.GetUI(
                    "HEYECAN / KORKU ANI: ADRENALİN SALGILANDI!\nKalp Atışı: 138 BPM | Solunum & Kan Basıncı: HIZLANDI",
                    "EXCITEMENT / FEAR MOMENT: ADRENALINE RELEASED!\nHeart Rate: 138 BPM | Breathing & Blood Pressure: INCREASED");
                m_AdrenalineStatusLabel.color = new Color(1.0f, 0.72f, 0.28f);
            }
            else
            {
                m_AdrenalineStatusLabel.text = ARLocalization.GetUI(
                    "SAKİN DİNLENME ANI: ADRENALİN NORMAL\nKalp Atışı: 70 BPM | Solunum & Kan Basıncı: DENGEDE",
                    "CALM RESTING MOMENT: ADRENALINE NORMAL\nHeart Rate: 70 BPM | Breathing & Blood Pressure: BALANCED");
                m_AdrenalineStatusLabel.color = new Color(0.55f, 0.92f, 1.0f);
            }
        }

        void RefreshGlucoseLabel()
        {
            if (m_GlucoseStatusLabel == null) return;
            if (m_IsInsulinMode)
            {
                m_GlucoseStatusLabel.text = ARLocalization.GetUI(
                    "İNSÜLİN HORMONU AKTİF: Kandaki Şeker Oranını AZALTIR\n(Yemek sonrası yükselen kan şekerini normal değere indirir)",
                    "INSULIN HORMONE ACTIVE: LOWERS Blood Sugar Level\n(Brings high blood sugar after a meal back to normal)");
                m_GlucoseStatusLabel.color = new Color(0.38f, 0.94f, 1.0f);
            }
            else
            {
                m_GlucoseStatusLabel.text = ARLocalization.GetUI(
                    "GLUKAGON HORMONU AKTİF: Kandaki Şeker Oranını ARTIRIR\n(Açlık anında düşen kan şekerini normal değere yükseltir)",
                    "GLUCAGON HORMONE ACTIVE: RAISES Blood Sugar Level\n(Brings low blood sugar during hunger back to normal)");
                m_GlucoseStatusLabel.color = new Color(1.0f, 0.76f, 0.32f);
            }
        }

        void OnEnable()
        {
            ARLocalization.LanguageChanged += OnBannerLanguageChanged;
        }

        void OnDisable()
        {
            ARLocalization.LanguageChanged -= OnBannerLanguageChanged;
        }

        void OnBannerLanguageChanged(ARLanguage lang)
        {
            RefreshAdrenalineLabel();
            RefreshGlucoseLabel();
        }

        // ---------------------------------------------------------------------
        // EVRE 4: KAN ŞEKERİ DENGESİ — PANKREAS (İNSÜLİN vs. GLUKAGON)
        // ---------------------------------------------------------------------
        void BuildStage4_PancreasGlucoseBalance()
        {
            m_Stage4_PancreasGlucoseRoot = new GameObject("Stage4_PancreasGlucoseBalance").transform;
            m_Stage4_PancreasGlucoseRoot.SetParent(transform, false);
            m_Stage4_PancreasGlucoseRoot.localPosition = new Vector3(0f, -0.018f, 0f);
            m_Stage4_PancreasGlucoseRoot.localScale = Vector3.one * 0.88f;

            // Üstte: Gerçek PBR Dokulu Sketchfab Pankreas, Onikiparmak Bağırsağı, Dalak & Damarlar (SF_Pancreas)
            m_PancreasModelS4 = new GameObject("PancreasOrganS4").transform;
            m_PancreasModelS4.SetParent(m_Stage4_PancreasGlucoseRoot, false);
            m_PancreasModelS4.localPosition = new Vector3(0f, 0.160f, 0f);
            var pancMat = MakeOrganicMat(new Color(0.98f, 0.76f, 0.18f), new Color(1.0f, 0.92f, 0.52f), 0.80f);
            var realPancreasS4 = ARStudioModelLibrary.SpawnSketchfabPBR(
                "SF_Pancreas",
                m_PancreasModelS4,
                Vector3.zero,
                Quaternion.Euler(0f, 180f, 0f),
                0.140f,
                addBoxCollider: true);
            if (realPancreasS4 == null)
                BuildPancreasOrgan(m_PancreasModelS4, pancMat, 1.45f);

            // Altta: Yatay Kesitli Saydam Kan Damarı (İçinde Glikoz Kristalleri Taşınır)
            var vesselMat = MakeHologramMat(new Color(0.92f, 0.18f, 0.28f, 0.26f), new Color(1.0f, 0.48f, 0.55f, 0.88f));
            var vesselGo = CreateCylinderBetween(
                m_Stage4_PancreasGlucoseRoot,
                "BloodVesselTube",
                new Vector3(-0.115f, 0.075f, 0f),
                new Vector3(0.115f, 0.075f, 0f),
                0.028f,
                vesselMat,
                20);

            // Pankreas -> Kan Damarı Hormon Kanalı
            m_HormoneReleaseMatS4 = MakeImpulseMat(new Color(0.18f, 0.88f, 0.96f, 0.95f), new Color(0.75f, 0.98f, 1.0f, 1f), 5.0f, 3.0f);
            CreateTubeAlongPoints(m_Stage4_PancreasGlucoseRoot, "HormoneReleaseDuct", new[]
            {
                new Vector3(-0.015f, 0.155f, 0.005f),
                new Vector3(-0.005f, 0.118f, 0.008f),
                new Vector3(0.000f, 0.082f, 0.005f)
            }, 0.005f, m_HormoneReleaseMatS4);

            // Kan Damarı İçindeki 12 Glikoz (Kan Şekeri) Kristali
            m_GlucoseCrystals.Clear();
            m_GlucoseBasePositions.Clear();
            var glucoseMat = MakeOrganicMat(new Color(1.0f, 0.96f, 0.82f), new Color(0.65f, 0.95f, 1.0f), 0.92f);

            var vesselInterior = new GameObject("GlucoseCrystalsContainer").transform;
            vesselInterior.SetParent(m_Stage4_PancreasGlucoseRoot, false);
            vesselInterior.localPosition = new Vector3(0f, 0.075f, 0f);

            for (int i = 0; i < 12; i++)
            {
                float x = Mathf.Lerp(-0.095f, 0.095f, i / 11f);
                float y = ((i % 3) - 1) * 0.009f;
                float z = (((i + 1) % 3) - 1) * 0.008f;
                Vector3 pos = new Vector3(x, y, z);

                var crystal = GameObject.CreatePrimitive(PrimitiveType.Cube);
                crystal.name = $"GlucoseCrystal_{i + 1}";
                crystal.transform.SetParent(vesselInterior, false);
                crystal.transform.localPosition = pos;
                crystal.transform.localScale = Vector3.one * 0.011f;
                var col = crystal.GetComponent<Collider>();
                if (col != null) Destroy(col);
                var mr = crystal.GetComponent<MeshRenderer>();
                if (mr != null) mr.sharedMaterial = glucoseMat;

                m_GlucoseCrystals.Add(crystal.transform);
                m_GlucoseBasePositions.Add(pos);
            }

            // Canlı Kan Şekeri Durum Banner'ı
            m_GlucoseStatusLabel = CreateWorldBanner(
                m_Stage4_PancreasGlucoseRoot,
                new Vector3(0f, 0.215f, 0f),
                "İNSÜLİN HORMONU AKTİF: Kandaki Yüksek Şekeri AZALTIR (Normal Seviyeye İndirir)",
                new Color(0.38f, 0.94f, 1.0f));
            RefreshGlucoseLabel();

            // Dokununca İnsülin <-> Glukagon geçişi
            for (int i = 0; i < m_PancreasModelS4.childCount; i++)
            {
                AttachTapTrigger(m_PancreasModelS4.GetChild(i).gameObject, () => SetGlucoseMode(!m_IsInsulinMode));
            }
            AttachTapTrigger(vesselGo, () => SetGlucoseMode(!m_IsInsulinMode));
        }

        void SetGlucoseMode(bool insulinMode)
        {
            m_IsInsulinMode = insulinMode;
            if (m_HormoneReleaseMatS4 != null)
            {
                if (m_IsInsulinMode)
                {
                    m_HormoneReleaseMatS4.SetColor(s_ColorId, new Color(0.18f, 0.88f, 0.96f, 0.95f));
                    m_HormoneReleaseMatS4.SetColor(s_CoreColorId, new Color(0.75f, 0.98f, 1.0f, 1f));
                }
                else
                {
                    m_HormoneReleaseMatS4.SetColor(s_ColorId, new Color(1.0f, 0.55f, 0.18f, 0.95f));
                    m_HormoneReleaseMatS4.SetColor(s_CoreColorId, new Color(1.0f, 0.92f, 0.45f, 1f));
                }
            }

            if (m_GlucoseStatusLabel != null)
            {
                RefreshGlucoseLabel();
            }
        }

        // =====================================================================
        // CALLOUT KARTLARI (KİTAP SAYFA 115–116 İLE %100 UYUMLU)
        // =====================================================================

        void BuildAllStageCallouts()
        {
            if (callouts == null) return;

            // EVRE 1: Kitap S. 116 Etkinlik İstasyonu-21 Numaralandırması (1..5)
            var p1 = callouts.AddPin(
                m_Stage1Glands[0].root,
                Vector3.zero,
                new Vector3(-0.145f, 0.025f, 0f),
                "1. Hipofiz Bezi",
                "Salgısı: Büyüme Hormonu. Büyümeyi düzenler; iç salgı bezleri ile sinir sistemi arasındaki uyumu sağlar.",
                new Color(0.80f, 0.40f, 1.0f));

            var p2 = callouts.AddPin(
                m_Stage1Glands[1].root,
                Vector3.zero,
                new Vector3(0.145f, 0.020f, 0f),
                "2. Tiroit Bezi",
                "Salgısı: Tiroksin Hormonu. Vücuttaki bazı kimyasal olayları düzenler ve büyümeye etki eder.",
                new Color(0.20f, 0.88f, 0.95f));

            var p3 = callouts.AddPin(
                m_Stage1Glands[2].root,
                Vector3.zero,
                new Vector3(-0.150f, -0.005f, 0f),
                "3. Pankreas",
                "Salgısı: İnsülin (kan şekerini azaltır) ve Glukagon (kan şekerini artırır).",
                new Color(1.0f, 0.80f, 0.22f));

            var p4 = callouts.AddPin(
                m_Stage1Glands[3].root,
                Vector3.zero,
                new Vector3(0.150f, 0.005f, 0f),
                "4. Böbrek Üstü Bezi",
                "Salgısı: Adrenalin Hormonu. Korku, öfke, coşku ve streste kalp atışı ve solunumu hızlandırır.",
                new Color(1.0f, 0.48f, 0.18f));

            var p5 = callouts.AddPin(
                m_Stage1Glands[4].root,
                Vector3.zero,
                new Vector3(0.0f, -0.052f, 0.03f),
                "5. Eşeysel Bezler",
                "Dişilerde Yumurtalık (Östrojen), Erkeklerde Testis (Testosteron): Ergenlikte dişi ve erkeğe özgü özellikleri oluşturur.",
                new Color(0.96f, 0.42f, 0.72f));

            m_Stage1Glands[0].pin = p1;
            m_Stage1Glands[1].pin = p2;
            m_Stage1Glands[2].pin = p3;
            m_Stage1Glands[3].pin = p4;
            m_Stage1Glands[4].pin = p5;

            // EVRE 2: Hipofiz ve Tiroit Bezi
            callouts.AddPin(
                m_PituitaryGlandS2,
                Vector3.zero,
                new Vector3(-0.110f, 0.038f, 0f),
                "Hipofiz Bezi (Yönetici Bez)",
                "Büyüme hormonu salgılar; diğer iç salgı bezlerini denetler ve sinir sistemi ile uyumu sağlar.",
                new Color(0.82f, 0.42f, 1.0f));

            callouts.AddPin(
                m_ThyroidGlandS2,
                Vector3.zero,
                new Vector3(-0.110f, -0.032f, 0f),
                "Tiroit Bezi (Tiroksin)",
                "Salgıladığı Tiroksin hormonu ile vücuttaki kimyasal olayları (metabolizmayı) ve büyümeyi düzenler.",
                new Color(0.20f, 0.88f, 0.95f));

            callouts.AddPin(
                m_GrowthBodyIndicatorS2,
                new Vector3(0f, 0.078f, 0f),
                new Vector3(0.105f, 0.032f, 0f),
                "Büyüme Hormonu Etkisi",
                "Büyüme çağında kemiklerin ve vücudun dengeli büyümesini sağlar.",
                new Color(0.32f, 0.92f, 0.58f));

            // EVRE 3: Böbrek Üstü Bezi ve Adrenalin
            callouts.AddPin(
                m_AdrenalLeftS3,
                Vector3.zero,
                new Vector3(-0.120f, -0.020f, 0f),
                "Böbrek Üstü Bezi",
                "Böbreklerin üst kısmında yer alır; korku, heyecan ve stres anında kana Adrenalin salgılar.",
                new Color(1.0f, 0.48f, 0.16f));

            callouts.AddPin(
                m_HeartModelS3,
                Vector3.zero,
                new Vector3(0.130f, 0.025f, 0f),
                "Adrenalin Etkisi (Kalp & Akciğer)",
                "Kan dolaşımı, kalp atışı ve solunum hızlanır; kan basıncı artar. (Değiştirmek için dokunun!)",
                new Color(0.98f, 0.25f, 0.32f));

            // EVRE 4: Pankreas (İnsülin vs Glukagon)
            callouts.AddPin(
                m_PancreasModelS4,
                Vector3.zero,
                new Vector3(-0.130f, 0.035f, 0f),
                "Pankreas (Kan Şekeri Dengesi)",
                "Hem İnsülin hem Glukagon hormonu üreterek kandaki şeker oranını dengede tutar.",
                new Color(1.0f, 0.80f, 0.22f));

            callouts.AddPin(
                m_Stage4_PancreasGlucoseRoot,
                new Vector3(-0.045f, 0.075f, 0f),
                new Vector3(-0.125f, -0.045f, 0f),
                "İnsülin Hormonu",
                "Yemek sonrasında yükselen kandaki şeker oranını AZALTIR (normal seviyeye indirir).",
                new Color(0.24f, 0.90f, 0.98f));

            callouts.AddPin(
                m_Stage4_PancreasGlucoseRoot,
                new Vector3(0.045f, 0.075f, 0f),
                new Vector3(0.125f, -0.045f, 0f),
                "Glukagon Hormonu",
                "Açlık durumunda düşen kandaki şeker oranını ARTIRIR (normal seviyeye yükseltir).",
                new Color(1.0f, 0.60f, 0.20f));
        }

        // =====================================================================
        // PROSEDÜREL 3B ORGAN VE YARDIMCI METOTLAR
        // =====================================================================

        static void BuildButterflyThyroidMesh(Transform parent, Material mat, float scaleMul)
        {
            // Sol kanat (lob), Sağ kanat (lob) ve ortada bağlayıcı İstmus
            CreateSmoothSphere(parent, "LeftThyroidLobe", new Vector3(-0.011f * scaleMul, 0.002f * scaleMul, 0f), new Vector3(0.012f, 0.022f, 0.010f) * scaleMul, mat, 14, 12);
            CreateSmoothSphere(parent, "RightThyroidLobe", new Vector3(0.011f * scaleMul, 0.002f * scaleMul, 0f), new Vector3(0.012f, 0.022f, 0.010f) * scaleMul, mat, 14, 12);
            CreateSmoothSphere(parent, "ThyroidIsthmus", new Vector3(0f, -0.002f * scaleMul, 0.002f * scaleMul), new Vector3(0.016f, 0.008f, 0.008f) * scaleMul, mat, 12, 10);
        }

        static void BuildPancreasOrgan(Transform parent, Material mat, float scaleMul)
        {
            // Pankreas: Baş, Gövde ve Kuyruk kısımlarından oluşan boğumlu yaprak/mısır koçanı görünümü
            Vector3[] lobeOffsets =
            {
                new Vector3(-0.026f, -0.006f, 0.002f),
                new Vector3(-0.014f, -0.002f, 0.001f),
                new Vector3(-0.002f,  0.002f, 0.000f),
                new Vector3( 0.011f,  0.005f, -0.001f),
                new Vector3( 0.024f,  0.008f, -0.002f),
                new Vector3( 0.035f,  0.010f, -0.003f)
            };
            float[] radii = { 0.019f, 0.017f, 0.015f, 0.013f, 0.011f, 0.008f };

            for (int i = 0; i < lobeOffsets.Length; i++)
            {
                float r = radii[i] * scaleMul;
                CreateSmoothSphere(
                    parent,
                    $"PancreasSegment_{i}",
                    lobeOffsets[i] * scaleMul,
                    new Vector3(r * 1.35f, r, r * 0.82f),
                    mat,
                    14,
                    12);
            }
        }

        static TextMeshPro CreateWorldBanner(Transform parent, Vector3 localPos, string text, Color color)
        {
            var go = new GameObject("WorldStatusBanner");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = Vector3.one * 0.0022f;

            var tmp = go.AddComponent<TextMeshPro>();
            tmp.text = text;
            tmp.fontSize = 34f;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.color = color;
            tmp.textWrappingMode = TextWrappingModes.NoWrap;
            tmp.overflowMode = TextOverflowModes.Overflow;
            var rt = tmp.GetComponent<RectTransform>();
            if (rt != null) rt.sizeDelta = new Vector2(120f, 22f);
            return tmp;
        }

        static void AttachTapTrigger(GameObject go, Action callback)
        {
            if (go == null) return;
            if (go.GetComponent<Collider>() == null)
            {
                var sc = go.AddComponent<SphereCollider>();
                sc.radius = 0.65f;
            }
            var proxy = go.AddComponent<TapProxy>();
            proxy.onTap = callback;
        }

        Material MakeOrganicMat(Color baseCol, Color sssCol, float smoothness = 0.72f)
        {
            Shader sh = organicTemplate != null ? organicTemplate.shader : Shader.Find("MuzafferHoca/ARStudio/OrganicSSS");
            if (sh == null) sh = Shader.Find("Universal Render Pipeline/Lit");
            var m = organicTemplate != null ? new Material(organicTemplate) : new Material(sh);
            m.SetColor(s_BaseColorId, baseCol);
            m.SetColor(s_SubsurfaceColId, sssCol);
            m.SetFloat(s_SmoothnessId, smoothness);
            return m;
        }

        Material MakeHologramMat(Color baseCol, Color fresnelCol)
        {
            Shader sh = hologramTemplate != null ? hologramTemplate.shader : Shader.Find("MuzafferHoca/ARStudio/HologramXRay");
            if (sh == null) sh = Shader.Find("Universal Render Pipeline/Unlit");
            var m = hologramTemplate != null ? new Material(hologramTemplate) : new Material(sh);
            m.SetColor(s_ColorId, baseCol);
            m.SetColor(s_FresnelColId, fresnelCol);
            return m;
        }

        Material MakeImpulseMat(Color col, Color coreCol, float pulseCount = 4f, float speed = 2.2f)
        {
            Shader sh = impulseTemplate != null ? impulseTemplate.shader : Shader.Find("MuzafferHoca/ARStudio/ImpulseFlow");
            if (sh == null) sh = Shader.Find("Universal Render Pipeline/Unlit");
            var m = impulseTemplate != null ? new Material(impulseTemplate) : new Material(sh);
            m.SetColor(s_ColorId, col);
            m.SetColor(s_CoreColorId, coreCol);
            m.SetFloat(s_ModeId, 0f);
            m.SetFloat(s_ProgressId, 1f);
            m.SetFloat(s_PulseCountId, pulseCount);
            m.SetFloat(s_SpeedId, speed);
            return m;
        }

        static GameObject CreateSmoothSphere(Transform parent, string name, Vector3 localPos, Vector3 scale, Material mat, int lon = 16, int lat = 12)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = scale;

            var mf = go.AddComponent<MeshFilter>();
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;

            var mesh = new Mesh { name = name + "_Mesh" };
            var verts = new List<Vector3>();
            var norms = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();

            for (int y = 0; y <= lat; y++)
            {
                float v = (float)y / lat;
                float phi = v * Mathf.PI;
                for (int x = 0; x <= lon; x++)
                {
                    float u = (float)x / lon;
                    float theta = u * Mathf.PI * 2f;
                    Vector3 n = new Vector3(
                        Mathf.Sin(phi) * Mathf.Cos(theta),
                        Mathf.Cos(phi),
                        Mathf.Sin(phi) * Mathf.Sin(theta));
                    verts.Add(n * 0.5f);
                    norms.Add(n);
                    uvs.Add(new Vector2(u, v));
                }
            }

            int stride = lon + 1;
            for (int y = 0; y < lat; y++)
            {
                for (int x = 0; x < lon; x++)
                {
                    int i0 = y * stride + x;
                    int i1 = i0 + 1;
                    int i2 = i0 + stride;
                    int i3 = i2 + 1;
                    tris.Add(i0); tris.Add(i2); tris.Add(i1);
                    tris.Add(i1); tris.Add(i2); tris.Add(i3);
                }
            }

            mesh.SetVertices(verts);
            mesh.SetNormals(norms);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mf.sharedMesh = mesh;
            return go;
        }

        static GameObject CreateCylinderBetween(Transform parent, string name, Vector3 a, Vector3 b, float radius, Material mat, int sides = 12)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            Vector3 mid = (a + b) * 0.5f;
            Vector3 dir = b - a;
            float len = dir.magnitude;
            go.transform.localPosition = mid;
            if (len > 1e-5f)
                go.transform.localRotation = Quaternion.FromToRotation(Vector3.up, dir.normalized);
            go.transform.localScale = new Vector3(radius * 2f, len * 0.5f, radius * 2f);

            var prim = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            var sharedMesh = prim.GetComponent<MeshFilter>().sharedMesh;
            DestroyImmediate(prim);

            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = sharedMesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            return go;
        }

        static GameObject CreateTubeAlongPoints(Transform parent, string name, Vector3[] pts, float radius, Material mat, int radialSegments = 10)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var mf = go.AddComponent<MeshFilter>();
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;

            var mesh = new Mesh { name = name + "_Tube" };
            var verts = new List<Vector3>();
            var norms = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();

            int rings = pts.Length;
            int stride = radialSegments + 1;

            for (int i = 0; i < rings; i++)
            {
                Vector3 fwd = i < rings - 1 ? (pts[i + 1] - pts[i]).normalized : (pts[i] - pts[i - 1]).normalized;
                if (fwd.sqrMagnitude < 1e-6f) fwd = Vector3.up;
                Vector3 up = Mathf.Abs(Vector3.Dot(fwd, Vector3.up)) > 0.9f ? Vector3.right : Vector3.up;
                Vector3 side = Vector3.Cross(fwd, up).normalized;
                Vector3 binorm = Vector3.Cross(side, fwd).normalized;

                float v = rings > 1 ? (float)i / (rings - 1) : 0f;
                for (int j = 0; j <= radialSegments; j++)
                {
                    float u = (float)j / radialSegments;
                    float ang = u * Mathf.PI * 2f;
                    Vector3 n = Mathf.Cos(ang) * side + Mathf.Sin(ang) * binorm;
                    verts.Add(pts[i] + n * radius);
                    norms.Add(n);
                    uvs.Add(new Vector2(u, v));
                }
            }

            for (int i = 0; i < rings - 1; i++)
            {
                for (int j = 0; j < radialSegments; j++)
                {
                    int i0 = i * stride + j;
                    int i1 = i0 + 1;
                    int i2 = i0 + stride;
                    int i3 = i2 + 1;
                    tris.Add(i0); tris.Add(i2); tris.Add(i1);
                    tris.Add(i1); tris.Add(i2); tris.Add(i3);
                }
            }

            mesh.SetVertices(verts);
            mesh.SetNormals(norms);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mf.sharedMesh = mesh;
            return go;
        }
    }
}
