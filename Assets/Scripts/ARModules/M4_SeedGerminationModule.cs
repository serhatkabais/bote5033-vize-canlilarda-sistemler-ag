using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MuzafferHoca.AR
{
    /// <summary>
    /// Modül 4 — Tohumun Uyanışı: İnteraktif Çimlenme Deneyi ve Tohumun Yapısı
    /// Kitap Sayfaları: S. 94 (PDF 17, Etkinlik İstasyonu 9–10) ve S. 96 (PDF 19, Etkinlik İstasyonu 11 & Görsel 3.1.8)
    ///
    /// 4 Anlatım Evresi + 0..1 Timeline + Dokunmatik Etkileşim:
    ///  1. Tohumun İç Yapısı (0.00–0.25): Tohum Kabuğu, Çenek (Besin Dokusu) ve Embriyo (dokununca 3D fasulye tohumu ikiye açılır).
    ///  2. Bir Tohumun Çimlenme Süreci (0.25–0.50): Görsel 3.1.8'deki 4 aşamalı toprak teraryumu (Şişme -> Embriyonik Kök -> Embriyonik Gövde -> İlk Yapraklar).
    ///  3. İnteraktif Çimlenme Deney Seti (0.50–0.75): Su + Oksijen + Uygun Sıcaklık + Işık anahtarları!
    ///     Öğrenci Işığı kapatsa bile "Su + Oksijen + Sıcaklık" açıkken tohumun çimlendiğini bizzat dener.
    ///  4. Çimlenme vs. Fotosentez Karşılaştırması (0.75–1.00): Toprak altında Çenek besini kullanılırken (CO2 ve Işık gerekmez),
    ///     toprak üstüne çıkıp ilk yeşil yapraklar açıldığında Işık ve CO2 ile Fotosentezin başlaması.
    /// </summary>
    public class M4_SeedGerminationModule : ARModuleBase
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
        static readonly int s_ColorId          = Shader.PropertyToID("_Color");
        static readonly int s_CoreColorId      = Shader.PropertyToID("_CoreColor");
        static readonly int s_FresnelColId     = Shader.PropertyToID("_FresnelColor");
        static readonly int s_ModeId           = Shader.PropertyToID("_Mode");
        static readonly int s_PulseCountId     = Shader.PropertyToID("_PulseCount");
        static readonly int s_SpeedId          = Shader.PropertyToID("_Speed");

        // 4 Alt Sahne Kökü
        Transform m_Stage1_SeedAnatomyRoot;
        Transform m_Stage2_ProgressionRoot;
        Transform m_Stage3_LabExperimentRoot;
        Transform m_Stage4_PhotosynthesisRoot;

        // Evre 1: Tohum İç Yapısı (Açılır Sağ-Sol Çenek)
        Transform m_SeedHalfLeft;
        Transform m_SeedHalfRight;
        Transform m_EmbryoGroup;
        bool m_SeedManualToggle;

        // Evre 2: Görsel 3.1.8 (4 Aşamalı Toprak Kesiti)
        readonly List<Transform> m_Stage2Seeds = new();

        // Evre 3: İnteraktif Çimlenme Deney Seti (Su, Oksijen, Sıcaklık, Işık)
        bool m_HasWater = true;
        bool m_HasOxygen = true;
        bool m_HasWarmth = true;
        bool m_HasLight = false; // Varsayılan kapalı: Işık olmadan da çimlendiğini hemen kanıtlar!

        MeshRenderer m_SoilBlockRenderer;
        Material m_SoilMat;
        Transform m_WaterDropsGroup;
        Transform m_OxygenBubblesGroup;
        Transform m_SunLampGroup;
        MeshRenderer m_ThermoBulbRenderer;
        Material m_ThermoMat;

        Transform m_LabSeedBody;
        Transform m_LabRootSystem;
        Transform m_LabShootStem;
        Transform m_LabFirstLeaves;
        float m_LabGrowthProgress = 1f;

        readonly List<FactorSwitchUI> m_FactorSwitches = new();
        TextMeshProUGUI m_LabStatusTitle;
        TextMeshProUGUI m_LabStatusDetail;
        Image m_LabStatusBannerBg;

        // Evre 4: Çimlenme (Çenek) vs. Büyüme (Fotosentez)
        Transform m_SunRaysLineGroup;

        bool m_Built;

        sealed class FactorSwitchUI
        {
            public int index;
            public Transform button3D;
            public Transform orbTransform;
            public MeshRenderer orbRenderer;
            public Material orbMat;
            public Color themeColor;
            public Image cardBg;
            public Image borderImg;
            public TextMeshProUGUI stateText;
        }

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
            playDuration = 20f;
            stepSeekDuration = 0.75f;

            if (steps != null && steps.Count == 4) return;
            steps = new List<ARModuleStep>
            {
                new ARModuleStep
                {
                    title = "Tohumun Yapısı: Kabuk, Çenek ve Embriyo",
                    description = "Tohum; dışta koruyucu tohum kabuğu, ortada embriyo (genç bitki taslağı) ve embriyoyu çimlenme sırasında besleyen çenekten (besin dokusu) oluşur.",
                    timelineStart = 0.00f
                },
                new ARModuleStep
                {
                    title = "Görsel 3.1.8: Bir Tohumun Çimlenme Süreci",
                    description = "Su alan tohum şişer ve kabuğu çatlar. Önce embriyonik kök toprağa doğru, ardından embriyonik gövde yukarı doğru büyüyerek genç bitkiyi oluşturur.",
                    timelineStart = 0.25f
                },
                new ARModuleStep
                {
                    title = "İnteraktif Deney: Su, Oksijen, Sıcaklık ve Işık",
                    description = "3D anahtarlara dokunarak faktörleri açıp kapatın! Çimlenme için Su, Oksijen ve Uygun Sıcaklık şarttır; IŞIĞA İHTİYAÇ YOKTUR!",
                    timelineStart = 0.50f
                },
                new ARModuleStep
                {
                    title = "Çimlenme vs. Fotosentez: Işık Ne Zaman Gerekir?",
                    description = "Tohum toprak altındayken çeneklerdeki besini kullanır. Toprak üstüne çıkıp ilk yeşil yapraklar oluştuğunda ise ışık ve CO2 ile fotosentez başlar.",
                    timelineStart = 0.75f
                }
            };
        }

        protected override void OnModuleShown()
        {
            EnsureStepsConfigured();
            EnsureBuilt();
            SetActiveStage(0);
            OnTimelineChanged(0f, true);
            if (m_LabStatusTitle != null && m_FactorSwitches != null && m_FactorSwitches.Count > 0)
                RefreshLabStateUI();
        }

        protected override void OnStepEntered(int index, bool instant)
        {
            EnsureBuilt();
            SetActiveStage(index);
            if (m_LabStatusTitle != null && m_FactorSwitches != null && m_FactorSwitches.Count > 0)
                RefreshLabStateUI();
        }

        void SetActiveStage(int activeIdx)
        {
            Transform[] roots =
            {
                m_Stage1_SeedAnatomyRoot,
                m_Stage2_ProgressionRoot,
                m_Stage3_LabExperimentRoot,
                m_Stage4_PhotosynthesisRoot
            };

            for (int i = 0; i < roots.Length; i++)
            {
                if (roots[i] == null) continue;
                bool active = (i == activeIdx);
                if (roots[i].gameObject.activeSelf != active)
                {
                    if (active)
                    {
                        var r = roots[i];
                        r.gameObject.SetActive(true);
                        r.localScale = Vector3.one * 0.86f;
                        ARTween.Float(0.86f, 1.0f, 0.35f, s =>
                        {
                            if (r != null) r.localScale = Vector3.one * s;
                        }, ARE.OutBack, owner: this);
                    }
                    else
                    {
                        roots[i].gameObject.SetActive(false);
                    }
                }
            }
        }

        protected override void OnTimelineChanged(float normalizedTime, bool instant)
        {
            EnsureBuilt();

            int targetStage = CurrentStep;

            // Evre 1 (0.00..0.25): Tohumun ikiye açılıp embriyo ve çeneği göstermesi
            if (targetStage == 0)
            {
                float subT = Mathf.Clamp01(normalizedTime / 0.25f);
                float openAmount = m_SeedManualToggle ? 0.15f : Mathf.SmoothStep(0.25f, 1f, subT);
                UpdateSeedAnatomySplit(openAmount);
            }
        }

        protected override void Update()
        {
            base.Update();
            if (!IsShown || !m_Built) return;
            float dt = Time.deltaTime;

            // Evre 1: Duraklatılmışken tohum açık dursun ve embriyo hafif parlasın
            if (m_Stage1_SeedAnatomyRoot != null && m_Stage1_SeedAnatomyRoot.gameObject.activeSelf && !IsPlaying && !IsUserScrubbing)
            {
                float openAmount = m_SeedManualToggle ? 0.15f : 0.92f;
                UpdateSeedAnatomySplit(openAmount);
                if (m_EmbryoGroup != null)
                {
                    float pulse = 1f + 0.06f * Mathf.Sin(Time.time * 3.5f);
                    m_EmbryoGroup.localScale = Vector3.one * pulse;
                }
            }

            // Evre 3: İnteraktif Deney Seti canlı animasyonları
            if (m_Stage3_LabExperimentRoot != null && m_Stage3_LabExperimentRoot.gameObject.activeSelf)
            {
                bool canGerminate = m_HasWater && m_HasOxygen && m_HasWarmth;
                float targetGrowth = canGerminate ? 1f : 0f;
                m_LabGrowthProgress = Mathf.MoveTowards(m_LabGrowthProgress, targetGrowth, dt * 0.65f);
                ApplyLabSeedGrowth(m_LabGrowthProgress);

                // Su damlaları ve Oksijen kabarcıkları hareketi
                if (m_WaterDropsGroup != null && m_WaterDropsGroup.gameObject.activeSelf)
                {
                    for (int i = 0; i < m_WaterDropsGroup.childCount; i++)
                    {
                        var drop = m_WaterDropsGroup.GetChild(i);
                        float y = 0.095f - Mathf.Repeat(Time.time * 0.055f + i * 0.022f, 0.055f);
                        Vector3 lp = drop.localPosition;
                        drop.localPosition = new Vector3(lp.x, y, lp.z);
                    }
                }

                if (m_OxygenBubblesGroup != null && m_OxygenBubblesGroup.gameObject.activeSelf)
                {
                    for (int i = 0; i < m_OxygenBubblesGroup.childCount; i++)
                    {
                        var bub = m_OxygenBubblesGroup.GetChild(i);
                        float y = 0.022f + Mathf.Repeat(Time.time * 0.028f + i * 0.015f, 0.036f);
                        Vector3 lp = bub.localPosition;
                        bub.localPosition = new Vector3(lp.x, y, lp.z);
                    }
                }
            }
        }

        void EnsureBuilt()
        {
            if (m_Built) return;
            m_Built = true;

            if (organicTemplate == null)
            {
                var sh = Shader.Find("MuzafferHoca/ARStudio/OrganicSSS") ?? Shader.Find("Universal Render Pipeline/Lit");
                if (sh != null) organicTemplate = new Material(sh);
            }
            if (hologramTemplate == null)
            {
                var sh = Shader.Find("MuzafferHoca/ARStudio/HologramXRay") ?? Shader.Find("Sprites/Default");
                if (sh != null) hologramTemplate = new Material(sh);
            }
            if (impulseTemplate == null)
            {
                var sh = Shader.Find("MuzafferHoca/ARStudio/ImpulseFlow") ?? Shader.Find("Sprites/Default");
                if (sh != null) impulseTemplate = new Material(sh);
            }
            if (calloutLineMaterial == null)
                calloutLineMaterial = new Material(Shader.Find("Sprites/Default"));

            BuildStage1_SeedAnatomy();
            BuildStage2_GerminationProgression();
            BuildStage3_InteractiveLab();
            BuildStage4_GerminationVsPhotosynthesis();
        }

        // =====================================================================
        // EVRE 1: TOHUMUN İÇ YAPISI (KABUK, ÇENEK VE EMBRİYO)
        // =====================================================================

        void BuildStage1_SeedAnatomy()
        {
            m_Stage1_SeedAnatomyRoot = new GameObject("Stage1_SeedAnatomy").transform;
            m_Stage1_SeedAnatomyRoot.SetParent(transform, false);

            var callouts = m_Stage1_SeedAnatomyRoot.gameObject.AddComponent<ARCalloutSystem>();

            var coatMat = CreateOrganicMaterial(
                new Color(0.54f, 0.22f, 0.14f),
                new Color(0.78f, 0.38f, 0.22f), 0.68f,
                new Color(1.00f, 0.78f, 0.28f));

            var cotyledonMat = CreateOrganicMaterial(
                new Color(0.96f, 0.88f, 0.56f),
                new Color(1.00f, 0.95f, 0.76f), 0.52f,
                new Color(1.00f, 0.92f, 0.35f));

            var embryoMat = CreateOrganicMaterial(
                new Color(0.32f, 0.84f, 0.34f),
                new Color(0.65f, 0.98f, 0.52f), 0.62f,
                new Color(0.45f, 1.00f, 0.65f));

            // Sol Çenek + Tohum Kabuğu (AI_BeanCutaway PBR Dış Tohum Kabuğu Görünümü!)
            m_SeedHalfLeft = new GameObject("SeedHalf_Left").transform;
            m_SeedHalfLeft.SetParent(m_Stage1_SeedAnatomyRoot, false);
            var aiBeanLeft = ARStudioModelLibrary.SpawnSketchfabPBR(
                "AI_BeanCutaway", m_SeedHalfLeft, Vector3.zero, Quaternion.Euler(0f, 180f, 0f), 0.072f);

            // Sağ Çenek + Tohum Kabuğu + Embriyo Kesiti (AI_BeanCutaway PBR İç Çenek & Yeşil Embriyo Kesiti!)
            m_SeedHalfRight = new GameObject("SeedHalf_Right").transform;
            m_SeedHalfRight.SetParent(m_Stage1_SeedAnatomyRoot, false);
            var aiBeanRight = ARStudioModelLibrary.SpawnSketchfabPBR(
                "AI_BeanCutaway", m_SeedHalfRight, Vector3.zero, Quaternion.identity, 0.074f);

            m_EmbryoGroup = new GameObject("EmbryoBabyPlant").transform;
            m_EmbryoGroup.SetParent(m_Stage1_SeedAnatomyRoot, false);
            m_EmbryoGroup.localPosition = new Vector3(0.022f, 0.068f, -0.008f);

            if (aiBeanLeft == null || aiBeanRight == null)
            {
                var beanMesh = BuildKidneyBeanHalfMesh("BeanHalf", 24, 18);
                var coatL = CreateMeshObject("SeedCoat_L", m_SeedHalfLeft, beanMesh, coatMat);
                coatL.transform.localScale = new Vector3(1.06f, 1.06f, 1.06f);
                CreateMeshObject("Cotyledon_L", m_SeedHalfLeft, beanMesh, cotyledonMat);
                var coatR = CreateMeshObject("SeedCoat_R", m_SeedHalfRight, beanMesh, coatMat);
                coatR.transform.localScale = new Vector3(-1.06f, 1.06f, 1.06f);
                var cotR = CreateMeshObject("Cotyledon_R", m_SeedHalfRight, beanMesh, cotyledonMat);
                cotR.transform.localScale = new Vector3(-1f, 1f, 1f);

                var radiclePts = new Vector3[]
                {
                    new(0f, 0.004f, 0f),
                    new(0.003f, -0.006f, -0.002f),
                    new(0.001f, -0.016f, -0.003f)
                };
                CreateMeshObject("EmbryonicRoot", m_EmbryoGroup, BuildTubeMesh(radiclePts, 0.0032f, 12, 0.0012f), embryoMat);
            }

            // Tohuma dokununca aç/kapat
            var col = m_Stage1_SeedAnatomyRoot.gameObject.AddComponent<SphereCollider>();
            col.center = new Vector3(0f, 0.058f, 0f);
            col.radius = 0.052f;
            var tap = m_Stage1_SeedAnatomyRoot.gameObject.AddComponent<TapProxy>();
            tap.onTap = () => m_SeedManualToggle = !m_SeedManualToggle;

            // Callout Kartları
            callouts.AddPin(m_Stage1_SeedAnatomyRoot,
                new Vector3(-0.032f, 0.058f, 0f),
                new Vector3(-0.058f, 0.045f, 0f),
                "Tohum Kabuğu",
                "Tohumun en dış kısmıdır; içindeki embriyoyu dış etkenlerden korur. Su aldığında şişerek çatlar.",
                new Color(0.95f, 0.52f, 0.32f));

            callouts.AddPin(m_Stage1_SeedAnatomyRoot,
                new Vector3(0.016f, 0.046f, 0f),
                new Vector3(0.062f, 0.042f, 0f),
                "Çenek (Besin Dokusu)",
                "Tohum çimlenip ilk yapraklarıyla fotosentez yapana kadar embriyonun besin ihtiyacını karşılar.",
                new Color(1.00f, 0.86f, 0.28f));

            callouts.AddPin(m_Stage1_SeedAnatomyRoot,
                new Vector3(0.026f, 0.068f, -0.006f),
                new Vector3(0.000f, 0.062f, 0f),
                "Embriyo (Genç Bitki Taslağı)",
                "Döllenmiş yumurtanın (zigot) gelişmesiyle oluşur; uygun koşullarda kök, gövde ve yaprakları oluşturur.",
                new Color(0.35f, 0.98f, 0.55f));

            UpdateSeedAnatomySplit(0.85f);
        }

        void UpdateSeedAnatomySplit(float openT)
        {
            if (m_SeedHalfLeft == null || m_SeedHalfRight == null) return;
            float sep = Mathf.Lerp(0.002f, 0.024f, openT);
            float yaw = Mathf.Lerp(0f, 16f, openT);

            m_SeedHalfLeft.localPosition = new Vector3(-sep, 0.058f, 0f);
            m_SeedHalfLeft.localRotation = Quaternion.Euler(0f, yaw, 6f * openT);

            m_SeedHalfRight.localPosition = new Vector3(sep, 0.058f, 0f);
            m_SeedHalfRight.localRotation = Quaternion.Euler(0f, -yaw, -6f * openT);
        }

        // =====================================================================
        // EVRE 2: GÖRSEL 3.1.8 — BİR TOHUMUN ÇİMLENME SÜRECİ (4 AŞAMALI KESİT)
        // =====================================================================

        void BuildStage2_GerminationProgression()
        {
            m_Stage2_ProgressionRoot = new GameObject("Stage2_GerminationProgression").transform;
            m_Stage2_ProgressionRoot.SetParent(transform, false);

            var callouts = m_Stage2_ProgressionRoot.gameObject.AddComponent<ARCalloutSystem>();

            var soilMat = CreateOrganicMaterial(
                new Color(0.38f, 0.24f, 0.14f),
                new Color(0.55f, 0.36f, 0.20f), 0.32f, Color.yellow);
            var glassMat = CreateHologramMaterial(new Color(0.35f, 0.88f, 0.62f), 0.14f, 1.8f);
            var seedMat = CreateOrganicMaterial(
                new Color(0.62f, 0.26f, 0.16f),
                new Color(0.85f, 0.48f, 0.28f), 0.65f, Color.yellow);
            var cotMat = CreateOrganicMaterial(
                new Color(0.92f, 0.85f, 0.48f),
                new Color(1.00f, 0.95f, 0.72f), 0.55f, Color.yellow);
            var rootMat = CreateOrganicMaterial(
                new Color(0.92f, 0.86f, 0.72f),
                new Color(0.98f, 0.94f, 0.84f), 0.45f, Color.white);
            var shootMat = CreateOrganicMaterial(
                new Color(0.26f, 0.78f, 0.30f),
                new Color(0.58f, 0.96f, 0.45f), 0.58f, Color.green);

            // Uzun Toprak Kesiti Teraryumu (Kitap S. 96 Görsel 3.1.8 Birebir Karşılığı)
            var soilBlock = CreateMeshObject("TerrariumSoil", m_Stage2_ProgressionRoot,
                BuildBoxMesh(0.156f, 0.036f, 0.034f), soilMat);
            soilBlock.transform.localPosition = new Vector3(0f, 0.020f, 0f);

            var glassRim = CreateMeshObject("TerrariumGlass", m_Stage2_ProgressionRoot,
                BuildBoxMesh(0.160f, 0.040f, 0.038f), glassMat);
            glassRim.transform.localPosition = new Vector3(0f, 0.021f, 0f);

            var sph = BuildSphereMesh(1f, 14, 10);
            var leafMesh = BuildLeafBladeMesh("FirstLeaf", 0.022f, 0.013f, 10, 8);

            float[] xPositions = { -0.054f, -0.018f, 0.018f, 0.054f };

            for (int i = 0; i < 4; i++)
            {
                var station = new GameObject($"GermStage_{i + 1}").transform;
                station.SetParent(m_Stage2_ProgressionRoot, false);
                station.localPosition = new Vector3(xPositions[i], 0.034f, -0.008f);
                m_Stage2Seeds.Add(station);

                // Gerçek PBR Tohum & Filiz Modelleri
                var pbrSeed = ARStudioModelLibrary.SpawnSketchfabPBR(
                    "SF_SeedGermination", station, Vector3.zero, Quaternion.Euler(0f, 180f, -18f), 0.024f, false, false, "Seed_Scene_-_Root_0.001");
                if (pbrSeed == null)
                {
                    var bean = CreateMeshObject("BeanCoat", station, sph, seedMat);
                    bean.transform.localScale = new Vector3(0.013f, 0.009f, 0.008f);
                    bean.transform.localRotation = Quaternion.Euler(0f, 0f, -18f);
                }

                // 1. Aşama: İlk kök ucu (Radikula) çıkışı
                if (i == 0)
                {
                    var r0 = new Vector3[] { new(0.005f, 0f, 0f), new(0.009f, -0.008f, 0f) };
                    CreateMeshObject("RootTip", station, BuildTubeMesh(r0, 0.0022f, 8, 0.0008f), shootMat);
                }
                // 2. Aşama: Kök aşağı uzar + Hipokotil dirseği yukarı kıvrılır
                else if (i == 1)
                {
                    var r1 = new Vector3[] { new(0.005f, -0.002f, 0f), new(0.007f, -0.012f, 0f), new(0.004f, -0.022f, 0f) };
                    CreateMeshObject("PrimaryRoot", station, BuildTubeMesh(r1, 0.0020f, 8, 0.0007f), rootMat);

                    var arch = new Vector3[] { new(0.004f, 0.002f, 0f), new(0.006f, 0.010f, 0f), new(0.001f, 0.008f, 0f) };
                    CreateMeshObject("HypocotylArch", station, BuildTubeMesh(arch, 0.0024f, 8, 0.0018f), shootMat);
                }
                // 3. Aşama: Saçak kökler + Gerçek PBR Filiz Yükselişi
                else if (i == 2)
                {
                    BuildBranchingRoots(station, rootMat, 0.026f, 3);
                    if (ARStudioModelLibrary.SpawnSketchfabPBR("SF_BeanSprout", station, new Vector3(0f, 0.002f, 0f), Quaternion.Euler(0f, 180f, 0f), 0.042f, true) == null)
                    {
                        var stem = new Vector3[] { new(0.003f, 0.002f, 0f), new(0.004f, 0.014f, 0f), new(0.000f, 0.025f, 0f) };
                        CreateMeshObject("RisingStem", station, BuildTubeMesh(stem, 0.0025f, 8, 0.0018f), shootMat);
                    }
                }
                // 4. Aşama: Gelişmiş kök ağı + Uzun gövde + İlk gerçek yeşil yapraklar
                else if (i == 3)
                {
                    BuildBranchingRoots(station, rootMat, 0.030f, 5);
                    ARStudioModelLibrary.SpawnSketchfabPBR("SF_BeanSprout", station, new Vector3(0f, 0.002f, 0f), Quaternion.Euler(0f, 180f, 0f), 0.062f, true);
                    var tallStem = new Vector3[]
                    {
                        new(0.002f, 0.002f, 0f),
                        new(0.003f, 0.020f, 0f),
                        new(0.001f, 0.042f, 0f),
                        new(-0.002f, 0.058f, 0f)
                    };
                    CreateMeshObject("YoungStem", station, BuildTubeMesh(tallStem, 0.0028f, 10, 0.0020f), shootMat);

                    var lf1 = CreateMeshObject("LeafL", station, leafMesh, shootMat);
                    lf1.transform.localPosition = new Vector3(-0.002f, 0.056f, 0f);
                    lf1.transform.localRotation = Quaternion.Euler(-20f, -75f, 0f);

                    var lf2 = CreateMeshObject("LeafR", station, leafMesh, shootMat);
                    lf2.transform.localPosition = new Vector3(-0.002f, 0.058f, 0f);
                    lf2.transform.localRotation = Quaternion.Euler(-15f, 65f, 0f);
                }
            }

            callouts.AddPin(m_Stage2_ProgressionRoot,
                new Vector3(-0.054f, 0.038f, -0.008f),
                new Vector3(-0.032f, 0.054f, 0f),
                "1. Su Alma ve Şişme",
                "Uygun koşullarda su alan tohum şişer, tohum kabuğu çatlar ve embriyo aktifleşir.",
                new Color(0.35f, 0.85f, 1.00f));

            callouts.AddPin(m_Stage2_ProgressionRoot,
                new Vector3(-0.018f, 0.024f, -0.008f),
                new Vector3(-0.020f, 0.088f, 0f),
                "2. Embriyonik Kök Çıkışı",
                "Çimlenmede tohumdan İLK ÖNCE embriyonik kök çıkar ve toprağa doğru büyür.",
                new Color(0.98f, 0.84f, 0.28f));

            callouts.AddPin(m_Stage2_ProgressionRoot,
                new Vector3(0.018f, 0.055f, -0.008f),
                new Vector3(0.018f, 0.062f, 0f),
                "3. Embriyonik Gövde",
                "Kökten sonra embriyonik gövde toprak yüzeyine doğru yükselir.",
                new Color(0.52f, 0.95f, 0.42f));

            callouts.AddPin(m_Stage2_ProgressionRoot,
                new Vector3(0.054f, 0.092f, -0.008f),
                new Vector3(0.032f, 0.036f, 0f),
                "4. Genç Bitki ve İlk Yapraklar",
                "Toprak üstüne çıkan gövdede ilk yeşil yapraklar açılır ve bitki kendi besinini üretmeye başlar.",
                new Color(0.28f, 0.98f, 0.58f));
        }

        // =====================================================================
        // EVRE 3: İNTERAKTİF ÇİMLENME DENEY SETİ (SU, OKSİJEN, SICAKLIK, IŞIK)
        // =====================================================================

        void BuildStage3_InteractiveLab()
        {
            m_Stage3_LabExperimentRoot = new GameObject("Stage3_InteractiveLab").transform;
            m_Stage3_LabExperimentRoot.SetParent(transform, false);

            // Merkezde Cam Deney Kabı + Toprak + Canlı Çimlenen Fasulye
            var vesselRoot = new GameObject("LabTerrarium").transform;
            vesselRoot.SetParent(m_Stage3_LabExperimentRoot, false);
            vesselRoot.localPosition = new Vector3(0f, 0.004f, 0f);

            m_SoilMat = CreateOrganicMaterial(
                new Color(0.32f, 0.20f, 0.11f),
                new Color(0.48f, 0.30f, 0.16f), 0.45f, Color.yellow);
            var glassMat = CreateHologramMaterial(new Color(0.28f, 0.88f, 1.00f), 0.16f, 2.0f);

            var soilGo = CreateMeshObject("LabSoil", vesselRoot, BuildBoxMesh(0.072f, 0.042f, 0.044f), m_SoilMat);
            soilGo.transform.localPosition = new Vector3(0f, 0.022f, 0f);
            m_SoilBlockRenderer = soilGo.GetComponent<MeshRenderer>();

            var glassGo = CreateMeshObject("LabGlassChamber", vesselRoot, BuildBoxMesh(0.078f, 0.092f, 0.050f), glassMat);
            glassGo.transform.localPosition = new Vector3(0f, 0.047f, 0f);

            // Deney Kabı İçindeki Tohum, Kök, Gövde ve Yapraklar
            var seedMat = CreateOrganicMaterial(new Color(0.62f, 0.25f, 0.15f), new Color(0.85f, 0.45f, 0.25f), 0.65f, Color.yellow);
            var rootMat = CreateOrganicMaterial(new Color(0.95f, 0.90f, 0.76f), Color.white, 0.45f, Color.white);
            var shootMat = CreateOrganicMaterial(new Color(0.24f, 0.82f, 0.32f), new Color(0.58f, 0.98f, 0.45f), 0.62f, Color.green);
            var sph = BuildSphereMesh(1f, 16, 12);

            var pbrLabSeed = ARStudioModelLibrary.SpawnSketchfabPBR(
                "SF_SeedGermination", vesselRoot, new Vector3(0f, 0.038f, -0.006f), Quaternion.Euler(0f, 180f, -15f), 0.024f, false, false, "Seed_Scene_-_Root_0.001");
            if (pbrLabSeed != null)
            {
                m_LabSeedBody = pbrLabSeed.transform;
            }
            else
            {
                m_LabSeedBody = CreateMeshObject("LabSeed", vesselRoot, sph, seedMat).transform;
                m_LabSeedBody.localPosition = new Vector3(0f, 0.038f, -0.006f);
                m_LabSeedBody.localScale = new Vector3(0.016f, 0.011f, 0.010f);
            }

            m_LabRootSystem = new GameObject("LabRootSystem").transform;
            m_LabRootSystem.SetParent(vesselRoot, false);
            m_LabRootSystem.localPosition = new Vector3(0f, 0.036f, -0.006f);
            BuildBranchingRoots(m_LabRootSystem, rootMat, 0.032f, 5);

            m_LabShootStem = new GameObject("LabShootStem").transform;
            m_LabShootStem.SetParent(vesselRoot, false);
            m_LabShootStem.localPosition = new Vector3(0f, 0.038f, -0.006f);
            ARStudioModelLibrary.SpawnSketchfabPBR("SF_BeanSprout", m_LabShootStem, Vector3.zero, Quaternion.Euler(0f, 180f, 0f), 0.058f, true);
            var stemPts = new Vector3[]
            {
                Vector3.zero,
                new(0.002f, 0.018f, 0f),
                new(0.000f, 0.038f, 0f),
                new(-0.001f, 0.054f, 0f)
            };
            CreateMeshObject("StemTube", m_LabShootStem, BuildTubeMesh(stemPts, 0.0032f, 10, 0.0022f), shootMat);

            m_LabFirstLeaves = new GameObject("LabFirstLeaves").transform;
            m_LabFirstLeaves.SetParent(m_LabShootStem, false);
            m_LabFirstLeaves.localPosition = new Vector3(-0.001f, 0.052f, 0f);
            var leafMesh = BuildLeafBladeMesh("LabLeaf", 0.024f, 0.014f, 10, 8);
            var lfL = CreateMeshObject("LeafL", m_LabFirstLeaves, leafMesh, shootMat);
            lfL.transform.localRotation = Quaternion.Euler(-18f, -75f, 0f);
            var lfR = CreateMeshObject("LeafR", m_LabFirstLeaves, leafMesh, shootMat);
            lfR.transform.localRotation = Quaternion.Euler(-18f, 75f, 0f);

            // 1. SU DAMLALARI EFEKTİ (Mavi)
            var waterMat = CreateOrganicMaterial(new Color(0.18f, 0.68f, 1.00f), new Color(0.55f, 0.88f, 1.00f), 0.85f, Color.cyan);
            m_WaterDropsGroup = new GameObject("WaterDropsFX").transform;
            m_WaterDropsGroup.SetParent(vesselRoot, false);
            for (int i = 0; i < 6; i++)
            {
                var drop = CreateMeshObject($"Drop_{i}", m_WaterDropsGroup, sph, waterMat);
                drop.transform.localPosition = new Vector3((i - 2.5f) * 0.009f, 0.075f, -0.005f);
                drop.transform.localScale = new Vector3(0.0028f, 0.0045f, 0.0028f);
            }

            // 2. OKSİJEN (O2) HAVA KABARCIKLARI EFEKTİ (Turkuaz)
            var oxyMat = CreateHologramMaterial(new Color(0.35f, 0.96f, 1.00f), 0.35f, 2.2f);
            m_OxygenBubblesGroup = new GameObject("OxygenBubblesFX").transform;
            m_OxygenBubblesGroup.SetParent(vesselRoot, false);
            for (int i = 0; i < 6; i++)
            {
                var bub = CreateMeshObject($"O2Bubble_{i}", m_OxygenBubblesGroup, sph, oxyMat);
                bub.transform.localPosition = new Vector3((i - 2.5f) * 0.010f, 0.025f, -0.012f);
                bub.transform.localScale = Vector3.one * 0.0036f;
            }

            // 3. TERMOMETRE (Uygun Sıcaklık: 25°C Turuncu/Kırmızı vs Soğuk: 0°C Buz Mavisi)
            m_ThermoMat = CreateOrganicMaterial(new Color(1.00f, 0.38f, 0.16f), new Color(1.00f, 0.68f, 0.25f), 0.75f, Color.yellow);
            var thermoRoot = new GameObject("Thermometer3D").transform;
            thermoRoot.SetParent(vesselRoot, false);
            thermoRoot.localPosition = new Vector3(0.032f, 0.048f, -0.018f);
            var bulbGo = CreateMeshObject("ThermoBulb", thermoRoot, sph, m_ThermoMat);
            bulbGo.transform.localScale = Vector3.one * 0.0075f;
            var colPts = new Vector3[] { Vector3.zero, new(0f, 0.032f, 0f) };
            CreateMeshObject("ThermoColumn", thermoRoot, BuildTubeMesh(colPts, 0.0028f, 10), m_ThermoMat);
            m_ThermoBulbRenderer = bulbGo.GetComponent<MeshRenderer>();

            // 4. GÜNEŞ / IŞIK LAMBASI (Işık Açık/Kapalı)
            var sunMat = CreateOrganicMaterial(new Color(1.00f, 0.86f, 0.18f), new Color(1.00f, 0.96f, 0.55f), 0.80f, Color.yellow);
            m_SunLampGroup = new GameObject("SunLightFX").transform;
            m_SunLampGroup.SetParent(vesselRoot, false);
            m_SunLampGroup.localPosition = new Vector3(0f, 0.101f, 0f);
            var sunSphere = CreateMeshObject("SunOrb", m_SunLampGroup, sph, sunMat);
            sunSphere.transform.localScale = Vector3.one * 0.014f;

            // 4 İnteraktif 3D Faktör Anahtarı (Sol 2, Sağ 2)
            CreateFactorSwitch(0, "SU (Nem)", new Vector3(-0.072f, 0.082f, 0f), new Color(0.20f, 0.72f, 1.00f));
            CreateFactorSwitch(1, "OKSİJEN (O2)", new Vector3(-0.072f, 0.026f, 0f), new Color(0.25f, 0.95f, 0.85f));
            CreateFactorSwitch(2, "SICAKLIK (25°C)", new Vector3(0.072f, 0.082f, 0f), new Color(1.00f, 0.52f, 0.20f));
            CreateFactorSwitch(3, "IŞIK (Güneş)", new Vector3(0.072f, 0.026f, 0f), new Color(1.00f, 0.85f, 0.22f));

            // Üst Durum / Sonuç Tabelası (WorldSpace Bilimsel Sonuç Bandı)
            BuildLabStatusBanner();
            RefreshLabStateUI();
            ApplyLabSeedGrowth(1f);
        }

        void CreateFactorSwitch(int index, string factorTitle, Vector3 localPos, Color themeColor)
        {
            var swRoot = new GameObject($"Switch_{factorTitle}").transform;
            swRoot.SetParent(m_Stage3_LabExperimentRoot, false);
            swRoot.localPosition = localPos;

            var sph = BuildSphereMesh(1f, 16, 12);
            var orbMat = CreateOrganicMaterial(themeColor, Color.Lerp(themeColor, Color.white, 0.4f), 0.75f, themeColor);
            var orbGo = CreateMeshObject("SwitchOrb", swRoot, sph, orbMat);
            orbGo.transform.localPosition = new Vector3(0f, 0.014f, 0f);
            orbGo.transform.localScale = Vector3.one * 0.011f;

            // Dokunma Collider'ı
            var col = swRoot.gameObject.AddComponent<SphereCollider>();
            col.center = new Vector3(0f, 0f, 0f);
            col.radius = 0.024f;
            var tap = swRoot.gameObject.AddComponent<TapProxy>();
            int captured = index;
            tap.onTap = () => ToggleFactor(captured);

            // WorldSpace Kart (8x kanvas olcegi: Mobile SDF shader'inin kucuk AR olceginde glif kirpmasini onler)
            var cardGo = new GameObject("SwitchCard", typeof(RectTransform), typeof(Canvas));
            var rt = cardGo.GetComponent<RectTransform>();
            rt.SetParent(swRoot, false);
            rt.localPosition = new Vector3(0f, -0.011f, -0.008f);
            rt.sizeDelta = new Vector2(27f, 9.5f);
            rt.localScale = Vector3.one * 0.00224f;
            cardGo.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;

            var borderGo = new GameObject("Border", typeof(RectTransform), typeof(Image));
            borderGo.transform.SetParent(rt, false);
            var brt = borderGo.GetComponent<RectTransform>();
            brt.anchorMin = Vector2.zero; brt.anchorMax = Vector2.one;
            brt.offsetMin = Vector2.zero; brt.offsetMax = Vector2.zero;
            var borderImg = borderGo.GetComponent<Image>();
            borderImg.sprite = ARUIStyle.PillSolidSprite;
            borderImg.type = Image.Type.Sliced;
            borderImg.pixelsPerUnitMultiplier = 8f;
            borderImg.color = themeColor;

            var bgGo = new GameObject("Bg", typeof(RectTransform), typeof(Image));
            bgGo.transform.SetParent(borderGo.transform, false);
            var bgrt = bgGo.GetComponent<RectTransform>();
            bgrt.anchorMin = Vector2.zero; bgrt.anchorMax = Vector2.one;
            bgrt.offsetMin = new Vector2(0.375f, 0.375f); bgrt.offsetMax = new Vector2(-0.375f, -0.375f);
            var bgImg = bgGo.GetComponent<Image>();
            bgImg.sprite = ARUIStyle.PillSolidSprite;
            bgImg.type = Image.Type.Sliced;
            bgImg.pixelsPerUnitMultiplier = 8f;
            bgImg.color = new Color(0.05f, 0.12f, 0.22f, 0.96f);

            var txtGo = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
            txtGo.transform.SetParent(bgGo.transform, false);
            var trt = txtGo.GetComponent<RectTransform>();
            trt.anchorMin = Vector2.zero; trt.anchorMax = Vector2.one;
            trt.offsetMin = new Vector2(1f, 0.5f); trt.offsetMax = new Vector2(-1f, -0.5f);
            var tmp = txtGo.GetComponent<TextMeshProUGUI>();
            ARUIStyle.ApplyFont(tmp, true);
            tmp.fontSize = 1.875f;
            tmp.enableAutoSizing = true;
            tmp.fontSizeMin = 1.4375f;
            tmp.fontSizeMax = 1.875f;
            tmp.fontStyle = FontStyles.Bold;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.color = Color.white;

            m_FactorSwitches.Add(new FactorSwitchUI
            {
                index = index,
                button3D = swRoot,
                orbTransform = orbGo.transform,
                orbMat = orbMat,
                themeColor = themeColor,
                cardBg = bgImg,
                borderImg = borderImg,
                stateText = tmp
            });
        }

        void BuildLabStatusBanner()
        {
            var bannerGo = new GameObject("LabStatusBanner", typeof(RectTransform), typeof(Canvas));
            var rt = bannerGo.GetComponent<RectTransform>();
            rt.SetParent(m_Stage3_LabExperimentRoot, false);
            rt.localPosition = new Vector3(0f, 0.137f, 0f);
            rt.sizeDelta = new Vector2(77.5f, 13f);
            rt.localScale = Vector3.one * 0.00224f;
            bannerGo.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;

            var bgGo = new GameObject("BannerBg", typeof(RectTransform), typeof(Image));
            bgGo.transform.SetParent(rt, false);
            var bgrt = bgGo.GetComponent<RectTransform>();
            bgrt.anchorMin = Vector2.zero; bgrt.anchorMax = Vector2.one;
            bgrt.offsetMin = Vector2.zero; bgrt.offsetMax = Vector2.zero;
            m_LabStatusBannerBg = bgGo.GetComponent<Image>();
            m_LabStatusBannerBg.sprite = ARUIStyle.RoundedRect16Sprite;
            m_LabStatusBannerBg.type = Image.Type.Sliced;
            m_LabStatusBannerBg.pixelsPerUnitMultiplier = 8f;

            var titleGo = new GameObject("StatusTitle", typeof(RectTransform), typeof(TextMeshProUGUI));
            titleGo.transform.SetParent(bgGo.transform, false);
            var trt = titleGo.GetComponent<RectTransform>();
            trt.anchorMin = new Vector2(0f, 0.54f); trt.anchorMax = new Vector2(1f, 1f);
            trt.offsetMin = new Vector2(2f, 0.25f); trt.offsetMax = new Vector2(-2f, -0.75f);
            m_LabStatusTitle = titleGo.GetComponent<TextMeshProUGUI>();
            ARUIStyle.ApplyFont(m_LabStatusTitle, true);
            m_LabStatusTitle.fontSize = 2.1875f;
            m_LabStatusTitle.enableAutoSizing = true;
            m_LabStatusTitle.fontSizeMin = 1.625f;
            m_LabStatusTitle.fontSizeMax = 2.25f;
            m_LabStatusTitle.fontStyle = FontStyles.Bold;
            m_LabStatusTitle.alignment = TextAlignmentOptions.Center;
            m_LabStatusTitle.color = Color.white;

            var detGo = new GameObject("StatusDetail", typeof(RectTransform), typeof(TextMeshProUGUI));
            detGo.transform.SetParent(bgGo.transform, false);
            var drt = detGo.GetComponent<RectTransform>();
            drt.anchorMin = new Vector2(0f, 0f); drt.anchorMax = new Vector2(1f, 0.52f);
            drt.offsetMin = new Vector2(2f, 0.75f); drt.offsetMax = new Vector2(-2f, -0.25f);
            m_LabStatusDetail = detGo.GetComponent<TextMeshProUGUI>();
            ARUIStyle.ApplyFont(m_LabStatusDetail, false);
            m_LabStatusDetail.fontSize = 1.6875f;
            m_LabStatusDetail.enableAutoSizing = true;
            m_LabStatusDetail.fontSizeMin = 1.375f;
            m_LabStatusDetail.fontSizeMax = 1.75f;
            m_LabStatusDetail.alignment = TextAlignmentOptions.Center;
            m_LabStatusDetail.color = new Color(0.92f, 0.98f, 1f, 1f);
        }

        public void ToggleFactor(int index)
        {
            switch (index)
            {
                case 0: m_HasWater = !m_HasWater; break;
                case 1: m_HasOxygen = !m_HasOxygen; break;
                case 2: m_HasWarmth = !m_HasWarmth; break;
                case 3: m_HasLight = !m_HasLight; break;
            }
            RefreshLabStateUI();
        }

        void RefreshLabStateUI()
        {
            bool en = ARLocalization.IsEnglish;
            bool[] states = { m_HasWater, m_HasOxygen, m_HasWarmth, m_HasLight };
            string[] names = en
                ? new[] { "WATER (Moisture)", "OXYGEN (O2)", "TEMPERATURE", "LIGHT (Sun)" }
                : new[] { "SU (Nem)", "OKSİJEN (O2)", "SICAKLIK", "IŞIK (Güneş)" };
            string[] onText = en
                ? new[] { "On · Moist", "On · Air Present", "On · 25°C Suitable", "On · Bright" }
                : new[] { "Açık · Nemli", "Açık · Hava Var", "Açık · 25°C Uygun", "Açık · Aydınlık" };
            string[] offText = en
                ? new[] { "Off · Dry", "Off · No Air", "Off · 0°C Cold", "Off · Dark" }
                : new[] { "Kapalı · Kuru", "Kapalı · Havasız", "Kapalı · 0°C Soğuk", "Kapalı · Karanlık" };

            for (int i = 0; i < m_FactorSwitches.Count; i++)
            {
                var sw = m_FactorSwitches[i];
                bool isOn = states[i];
                sw.stateText.text = $"{names[i]}\n{(isOn ? onText[i] : offText[i])}";
                sw.cardBg.color = isOn
                    ? Color.Lerp(new Color(0.08f, 0.24f, 0.36f, 0.96f), sw.themeColor, 0.14f)
                    : new Color(0.11f, 0.12f, 0.16f, 0.90f);
                if (sw.borderImg != null)
                    sw.borderImg.color = isOn ? sw.themeColor : new Color(0.40f, 0.45f, 0.54f, 0.72f);
                sw.orbMat.SetColor(s_BaseColorId, isOn ? sw.themeColor : Color.Lerp(sw.themeColor, Color.gray, 0.75f));
                sw.orbMat.SetFloat(s_HighlightId, isOn ? 1f : 0f);
                if (sw.orbTransform != null)
                    sw.orbTransform.localScale = Vector3.one * (isOn ? 0.0115f : 0.0085f);
            }

            if (m_WaterDropsGroup != null) m_WaterDropsGroup.gameObject.SetActive(m_HasWater);
            if (m_OxygenBubblesGroup != null) m_OxygenBubblesGroup.gameObject.SetActive(m_HasOxygen);
            if (m_SunLampGroup != null) m_SunLampGroup.gameObject.SetActive(m_HasLight);

            if (m_SoilMat != null)
            {
                Color wetSoil = new Color(0.28f, 0.17f, 0.09f);
                Color drySoil = new Color(0.62f, 0.48f, 0.32f);
                m_SoilMat.SetColor(s_BaseColorId, m_HasWater ? wetSoil : drySoil);
            }

            if (m_ThermoMat != null)
            {
                Color warmCol = new Color(1.00f, 0.35f, 0.15f);
                Color coldCol = new Color(0.25f, 0.72f, 1.00f);
                m_ThermoMat.SetColor(s_BaseColorId, m_HasWarmth ? warmCol : coldCol);
            }

            bool canGerminate = m_HasWater && m_HasOxygen && m_HasWarmth;
            if (canGerminate)
            {
                m_LabStatusBannerBg.color = new Color(0.08f, 0.46f, 0.28f, 0.96f);
                m_LabStatusTitle.text = ARLocalization.GetUI(
                    "SONUÇ: TOHUM ÇİMLENİR! (Su + Oksijen + Uygun Sıcaklık Tamam)",
                    "RESULT: THE SEED GERMINATES! (Water + Oxygen + Suitable Temperature OK)");
                m_LabStatusDetail.text = m_HasLight
                    ? ARLocalization.GetUI(
                        "Işık açıkken de çimlenir; ancak çimlenme için ışığa ihtiyaç yoktur.",
                        "It also germinates with the light on; however, germination does not need light.")
                    : ARLocalization.GetUI(
                        "DİKKAT: Ortam karanlık (Işık Kapalı) olmasına rağmen tohum başarıyla çimlendi!",
                        "NOTE: The seed germinated successfully even though it is dark (Light Off)!");
            }
            else
            {
                m_LabStatusBannerBg.color = new Color(0.56f, 0.16f, 0.18f, 0.96f);
                var missing = new List<string>();
                if (!m_HasWater) missing.Add(ARLocalization.GetUI("Su", "Water"));
                if (!m_HasOxygen) missing.Add(ARLocalization.GetUI("Oksijen", "Oxygen"));
                if (!m_HasWarmth) missing.Add(ARLocalization.GetUI("Uygun Sıcaklık", "Suitable Temperature"));
                m_LabStatusTitle.text = ARLocalization.GetUI("SONUÇ: TOHUM ÇİMLENEMEZ!", "RESULT: THE SEED CANNOT GERMINATE!");
                m_LabStatusDetail.text = ARLocalization.IsEnglish
                    ? $"Missing Factor: the embryo cannot develop without {string.Join(", ", missing)}."
                    : $"Eksik Faktör: {string.Join(", ", missing)} olmadan embriyo gelişemez.";
            }
        }

        void OnEnable()
        {
            ARLocalization.LanguageChanged += OnLabLanguageChanged;
            if (m_LabStatusTitle != null && m_FactorSwitches != null && m_FactorSwitches.Count > 0)
                RefreshLabStateUI();
        }

        void OnDisable()
        {
            ARLocalization.LanguageChanged -= OnLabLanguageChanged;
        }

        void OnLabLanguageChanged(ARLanguage lang)
        {
            if (m_LabStatusTitle != null && m_FactorSwitches != null && m_FactorSwitches.Count > 0)
                RefreshLabStateUI();
        }

        void ApplyLabSeedGrowth(float g)
        {
            if (m_LabSeedBody != null)
            {
                float swell = Mathf.Lerp(0.85f, 1.08f, Mathf.Clamp01(g * 2f));
                m_LabSeedBody.localScale = Vector3.one * swell;
            }
            if (m_LabRootSystem != null)
            {
                float rootS = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(g / 0.55f));
                m_LabRootSystem.localScale = Vector3.one * rootS;
            }
            if (m_LabShootStem != null)
            {
                float shootS = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((g - 0.25f) / 0.60f));
                m_LabShootStem.localScale = Vector3.one * shootS;
            }
            if (m_LabFirstLeaves != null)
            {
                float leafS = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((g - 0.65f) / 0.35f));
                m_LabFirstLeaves.localScale = Vector3.one * leafS;
            }
        }

        // =====================================================================
        // EVRE 4: ÇİMLENME vs. FOTOSENTEZ KARŞILAŞTIRMASI
        // =====================================================================

        void BuildStage4_GerminationVsPhotosynthesis()
        {
            m_Stage4_PhotosynthesisRoot = new GameObject("Stage4_GerminationVsPhotosynthesis").transform;
            m_Stage4_PhotosynthesisRoot.SetParent(transform, false);

            var callouts = m_Stage4_PhotosynthesisRoot.gameObject.AddComponent<ARCalloutSystem>();

            var soilMat = CreateOrganicMaterial(new Color(0.35f, 0.22f, 0.12f), new Color(0.52f, 0.34f, 0.18f), 0.4f, Color.yellow);
            var cotMat = CreateOrganicMaterial(new Color(0.92f, 0.82f, 0.45f), new Color(1.00f, 0.94f, 0.68f), 0.55f, Color.yellow);
            var shootMat = CreateOrganicMaterial(new Color(0.22f, 0.80f, 0.30f), new Color(0.55f, 0.96f, 0.42f), 0.62f, Color.green);
            var sunMat = CreateOrganicMaterial(new Color(1.00f, 0.85f, 0.16f), new Color(1.00f, 0.95f, 0.55f), 0.80f, Color.yellow);
            var sph = BuildSphereMesh(1f, 16, 12);
            var leafMesh = BuildLeafBladeMesh("CompLeaf", 0.026f, 0.015f, 12, 8);

            // Sol Taraf: Toprak Altında Çimlenen Tohum (Çenek Besini Kullanır — Işık & CO2 Gerekmez)
            var leftBase = new GameObject("Left_GerminatingSeed").transform;
            leftBase.SetParent(m_Stage4_PhotosynthesisRoot, false);
            leftBase.localPosition = new Vector3(-0.042f, 0f, 0f);

            var soilL = CreateMeshObject("SoilL", leftBase, BuildBoxMesh(0.056f, 0.036f, 0.038f), soilMat);
            soilL.transform.localPosition = new Vector3(0f, 0.018f, 0f);

            if (ARStudioModelLibrary.SpawnSketchfabPBR("SF_SeedGermination", leftBase, new Vector3(0f, 0.026f, -0.010f), Quaternion.Euler(0f, 180f, -15f), 0.030f, false, false, "Seed_Scene_-_Root_0.001") == null)
            {
                var seedL = CreateMeshObject("SeedCotyledonL", leftBase, sph, cotMat);
                seedL.transform.localPosition = new Vector3(0f, 0.026f, -0.012f);
                seedL.transform.localScale = new Vector3(0.018f, 0.013f, 0.011f);
            }
            BuildBranchingRoots(leftBase, cotMat, 0.022f, 4);

            // Sağ Taraf: Toprak Üstüne Çıkmış Yapraklı Genç Bitki + Güneş Işınları (Fotosentez — Işık & CO2 Gerekir)
            var rightBase = new GameObject("Right_PhotosynthesisPlant").transform;
            rightBase.SetParent(m_Stage4_PhotosynthesisRoot, false);
            rightBase.localPosition = new Vector3(0.042f, 0f, 0f);

            var soilR = CreateMeshObject("SoilR", rightBase, BuildBoxMesh(0.056f, 0.026f, 0.038f), soilMat);
            soilR.transform.localPosition = new Vector3(0f, 0.013f, 0f);

            ARStudioModelLibrary.SpawnSketchfabPBR("SF_BeanSprout", rightBase, new Vector3(0f, 0.022f, 0f), Quaternion.Euler(0f, 180f, 0f), 0.068f, true);

            var stemPts = new Vector3[] { new(0f, 0.020f, 0f), new(0f, 0.052f, 0f), new(0f, 0.078f, 0f) };
            CreateMeshObject("PhotosynthesisStem", rightBase, BuildTubeMesh(stemPts, 0.0032f, 10, 0.0022f), shootMat);

            for (int i = -1; i <= 1; i += 2)
            {
                var lf = CreateMeshObject($"GreenLeaf_{i}", rightBase, leafMesh, shootMat);
                lf.transform.localPosition = new Vector3(0f, 0.072f, 0f);
                lf.transform.localRotation = Quaternion.Euler(-15f, i * 75f, 0f);
            }

            var sunOrb = CreateMeshObject("SunSource", rightBase, sph, sunMat);
            sunOrb.transform.localPosition = new Vector3(0.016f, 0.118f, 0f);
            sunOrb.transform.localScale = Vector3.one * 0.015f;

            var rayMat = CreateImpulseMaterial(new Color(1.00f, 0.90f, 0.22f), false, 4f, 2.4f);
            var rayPts = new Vector3[] { new(0.016f, 0.118f, 0f), new(0f, 0.075f, 0f) };
            CreateFlowLine("SunlightRay", rightBase, rayPts, 0.0030f, rayMat);

            callouts.AddPin(m_Stage4_PhotosynthesisRoot,
                new Vector3(-0.042f, 0.028f, -0.012f),
                new Vector3(-0.036f, 0.068f, 0f),
                "Çimlenme: Çenek Besini",
                "Henüz yaprak yoktur; embriyo çenekteki hazır besini kullanır. Su, Oksijen ve Sıcaklık yeterlidir (Işık ve CO2 gerekmez).",
                new Color(1.00f, 0.82f, 0.25f));

            callouts.AddPin(m_Stage4_PhotosynthesisRoot,
                new Vector3(0.042f, 0.075f, 0f),
                new Vector3(0.036f, 0.052f, 0f),
                "Fotosentez: Işık ve CO2",
                "Toprak üstünde ilk yeşil yapraklar oluşunca çenek küçülür; bitki artık IŞIK ve KARBON DİOKSİT kullanarak kendi besinini üretir.",
                new Color(0.32f, 0.98f, 0.55f));
        }

        // =====================================================================
        // PROSEDÜREL BOTANİK MESH VE MATERYAL YARDIMCILARI
        // =====================================================================

        static void BuildBranchingRoots(Transform parent, Material mat, float depth, int lateralCount)
        {
            var mainPts = new Vector3[]
            {
                Vector3.zero,
                new(0.002f, -depth * 0.45f, 0.001f),
                new(-0.001f, -depth, -0.001f)
            };
            CreateMeshObject("MainTapRoot", parent, BuildTubeMesh(mainPts, 0.0022f, 8, 0.0006f), mat);

            for (int i = 0; i < lateralCount; i++)
            {
                float t = (i + 1f) / (lateralCount + 1f);
                float side = (i % 2 == 0) ? 1f : -1f;
                Vector3 start = new Vector3(0f, -depth * t * 0.85f, 0f);
                Vector3 mid = start + new Vector3(side * 0.007f, -0.004f, (i % 3 - 1) * 0.003f);
                Vector3 end = mid + new Vector3(side * 0.006f, -0.006f, 0f);
                CreateMeshObject($"LateralRoot_{i}", parent, BuildTubeMesh(new[] { start, mid, end }, 0.0012f, 6, 0.0003f), mat);
            }
        }

        static Mesh BuildKidneyBeanHalfMesh(string name, int lonSegs, int latSegs)
        {
            return BuildDeformedSphereMesh(name, lonSegs, latSegs, (dir, u, v) =>
            {
                // Yarı küre (x <= 0 dış kabuk, x = 0 düz iç çenek kesiti)
                float x = -Mathf.Abs(dir.x) * 0.012f;
                float y = dir.y * 0.024f;
                float z = dir.z * 0.015f;

                // Fasulye böbrek kıvrımı (hilum girintisi)
                float bend = (1f - dir.y * dir.y) * 0.0045f;
                z -= bend;
                return new Vector3(x, y, z);
            });
        }

        static Mesh BuildLeafBladeMesh(string name, float length, float maxWidth, int lenSegs, int widSegs)
        {
            int vCount = (lenSegs + 1) * (widSegs + 1);
            var verts = new Vector3[vCount];
            var uvs = new Vector2[vCount];
            var tris = new int[lenSegs * widSegs * 12];

            int vi = 0;
            for (int y = 0; y <= lenSegs; y++)
            {
                float v = y / (float)lenSegs;
                float halfW = 0.5f * maxWidth * Mathf.Sin(Mathf.Pow(v, 0.7f) * Mathf.PI);
                float zPos = v * length;
                float yArc = Mathf.Sin(v * Mathf.PI * 0.85f) * (length * 0.28f);

                for (int x = 0; x <= widSegs; x++)
                {
                    float u = x / (float)widSegs;
                    float s = (u - 0.5f) * 2f;
                    verts[vi] = new Vector3(s * halfW, yArc + Mathf.Abs(s) * 0.0015f, zPos);
                    uvs[vi] = new Vector2(u, v);
                    vi++;
                }
            }

            int ti = 0;
            for (int y = 0; y < lenSegs; y++)
            {
                for (int x = 0; x < widSegs; x++)
                {
                    int a = y * (widSegs + 1) + x;
                    int b = a + 1;
                    int c = a + (widSegs + 1);
                    int d = c + 1;
                    tris[ti++] = a; tris[ti++] = c; tris[ti++] = b;
                    tris[ti++] = b; tris[ti++] = c; tris[ti++] = d;
                    tris[ti++] = a; tris[ti++] = b; tris[ti++] = c;
                    tris[ti++] = b; tris[ti++] = d; tris[ti++] = c;
                }
            }

            var mesh = new Mesh { name = name };
            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.triangles = tris;
            ARMeshUtil.RecalculateNormalsDoubleSided(mesh);
            mesh.RecalculateBounds();
            return mesh;
        }

        static Mesh BuildBoxMesh(float w, float h, float d)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            var src = go.GetComponent<MeshFilter>().sharedMesh;
            var verts = src.vertices;
            var scaled = new Vector3[verts.Length];
            for (int i = 0; i < verts.Length; i++)
                scaled[i] = new Vector3(verts[i].x * w, verts[i].y * h, verts[i].z * d);

            var m = new Mesh
            {
                name = "ProceduralBox",
                vertices = scaled,
                uv = src.uv,
                triangles = src.triangles
            };
            Destroy(go);
            ARMeshUtil.RecalculateNormalsDoubleSided(m);
            m.RecalculateBounds();
            return m;
        }

        static Mesh BuildSphereMesh(float radius, int lonSegs, int latSegs)
        {
            return BuildDeformedSphereMesh("Sphere", lonSegs, latSegs, (dir, u, v) => dir * radius);
        }

        static Mesh BuildDeformedSphereMesh(string name, int lonSegs, int latSegs, Func<Vector3, float, float, Vector3> deform)
        {
            int vCount = (lonSegs + 1) * (latSegs + 1);
            var verts = new Vector3[vCount];
            var uvs = new Vector2[vCount];
            var tris = new int[lonSegs * latSegs * 6];

            int vi = 0;
            for (int y = 0; y <= latSegs; y++)
            {
                float v = y / (float)latSegs;
                float phi = v * Mathf.PI;
                float sinPhi = Mathf.Sin(phi);
                float cosPhi = Mathf.Cos(phi);

                for (int x = 0; x <= lonSegs; x++)
                {
                    float u = x / (float)lonSegs;
                    float theta = u * Mathf.PI * 2f;
                    Vector3 dir = new Vector3(Mathf.Cos(theta) * sinPhi, cosPhi, Mathf.Sin(theta) * sinPhi);
                    verts[vi] = deform(dir, u, v);
                    uvs[vi] = new Vector2(u, v);
                    vi++;
                }
            }

            int ti = 0;
            for (int y = 0; y < latSegs; y++)
            {
                for (int x = 0; x < lonSegs; x++)
                {
                    int i0 = y * (lonSegs + 1) + x;
                    int i1 = i0 + 1;
                    int i2 = i0 + (lonSegs + 1);
                    int i3 = i2 + 1;
                    tris[ti++] = i0; tris[ti++] = i1; tris[ti++] = i2;
                    tris[ti++] = i1; tris[ti++] = i3; tris[ti++] = i2;
                }
            }

            var mesh = new Mesh { name = name };
            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.triangles = tris;
            ARMeshUtil.RecalculateNormalsDoubleSided(mesh);
            mesh.RecalculateBounds();
            return mesh;
        }

        static Mesh BuildTubeMesh(IReadOnlyList<Vector3> path, float startRadius, int radialSegs, float endRadius = -1f)
        {
            int rings = path.Count;
            var verts = new Vector3[rings * (radialSegs + 1)];
            var uvs = new Vector2[verts.Length];
            var tris = new int[(rings - 1) * radialSegs * 6];

            int vi = 0;
            for (int i = 0; i < rings; i++)
            {
                float t = i / (float)(rings - 1);
                Vector3 fwd = (i < rings - 1) ? (path[i + 1] - path[i]) : (path[i] - path[i - 1]);
                if (fwd.sqrMagnitude < 1e-8f) fwd = Vector3.up;
                fwd.Normalize();

                Vector3 up = Mathf.Abs(Vector3.Dot(fwd, Vector3.up)) > 0.9f ? Vector3.right : Vector3.up;
                Vector3 right = Vector3.Cross(fwd, up).normalized;
                up = Vector3.Cross(right, fwd).normalized;

                float r = endRadius >= 0f ? Mathf.Lerp(startRadius, endRadius, t) : startRadius;
                for (int j = 0; j <= radialSegs; j++)
                {
                    float u = j / (float)radialSegs;
                    float ang = u * Mathf.PI * 2f;
                    Vector3 normal = Mathf.Cos(ang) * right + Mathf.Sin(ang) * up;
                    verts[vi] = path[i] + normal * r;
                    uvs[vi] = new Vector2(t, u);
                    vi++;
                }
            }

            int ti = 0;
            for (int i = 0; i < rings - 1; i++)
            {
                for (int j = 0; j < radialSegs; j++)
                {
                    int a = i * (radialSegs + 1) + j;
                    int b = a + 1;
                    int c = a + (radialSegs + 1);
                    int d = c + 1;
                    tris[ti++] = a; tris[ti++] = c; tris[ti++] = b;
                    tris[ti++] = b; tris[ti++] = c; tris[ti++] = d;
                }
            }

            var mesh = new Mesh { name = "Tube" };
            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.triangles = tris;
            ARMeshUtil.RecalculateNormalsDoubleSided(mesh);
            mesh.RecalculateBounds();
            return mesh;
        }

        static GameObject CreateMeshObject(string name, Transform parent, Mesh mesh, Material mat)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            mr.receiveShadows = true;
            return go;
        }

        static LineRenderer CreateFlowLine(string name, Transform parent, Vector3[] localPts, float width, Material mat)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var lr = go.AddComponent<LineRenderer>();
            lr.useWorldSpace = false;
            lr.positionCount = localPts.Length;
            lr.SetPositions(localPts);
            lr.startWidth = width;
            lr.endWidth = width;
            lr.textureMode = LineTextureMode.Stretch;
            lr.numCapVertices = 4;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lr.receiveShadows = false;
            lr.sharedMaterial = mat;
            return lr;
        }

        Material CreateOrganicMaterial(Color baseCol, Color sssCol, float smoothness, Color highlightCol)
        {
            var mat = new Material(organicTemplate);
            mat.SetColor(s_BaseColorId, baseCol);
            mat.SetColor(s_SubsurfaceColId, sssCol);
            mat.SetFloat(s_SmoothnessId, smoothness);
            mat.SetColor(s_HighlightColId, highlightCol);
            return mat;
        }

        Material CreateHologramMaterial(Color col, float innerAlpha, float fresnelIntensity)
        {
            var mat = new Material(hologramTemplate);
            mat.SetColor(s_ColorId, col);
            mat.SetColor(s_FresnelColId, col);
            mat.SetFloat("_InnerAlpha", innerAlpha);
            mat.SetFloat("_FresnelIntensity", fresnelIntensity);
            return mat;
        }

        Material CreateImpulseMaterial(Color col, bool progressMode, float pulseCount, float speed)
        {
            var mat = new Material(impulseTemplate);
            mat.SetColor(s_ColorId, col);
            mat.SetColor(s_CoreColorId, Color.white);
            mat.SetFloat(s_ModeId, progressMode ? 1f : 0f);
            mat.SetFloat(s_PulseCountId, pulseCount);
            mat.SetFloat(s_SpeedId, speed);
            return mat;
        }
    }
}
