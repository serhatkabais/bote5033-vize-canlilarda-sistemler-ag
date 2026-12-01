using System;
using System.Collections.Generic;
using UnityEngine;

namespace MuzafferHoca.AR
{
    /// <summary>
    /// Modül 3 — Bitkilerde Üreme: Tozlaşma, Döllenme, Meyve Oluşumu ve Elma Bitkisinin Yaşam Döngüsü
    /// Kitap Sayfaları: S. 90 (PDF 13, Görsel 3.1.7: Tozlaşma olayı) ve S. 91 (PDF 14, Etkinlik İstasyonu-6)
    ///
    /// 4 Anlatım Evresi + 0..1 Timeline + Dokunmatik Etkileşim:
    ///  1. Arı ile Tozlaşma (0.00–0.25): Bal arısı 1. çiçeğin başçığından aldığı polenleri 2. çiçeğin dişicik tepesine taşır.
    ///  2. Polen Tüpü ve Döllenme (0.25–0.50): Dişi organ X-Ray kesitinde polen tüpü dişicik borusundan yumurtalığa iner, sperm + yumurta = Zigot!
    ///  3. Çiçekten Meyveye Dönüşüm (0.50–0.75): Taç yapraklar dökülür, yumurtalık gelişerek çekirdekli (tohumlu) 3D Elma meyvesine dönüşür.
    ///  4. Elma Bitkisinin Yaşam Döngüsü (0.75–1.00): S. 91'deki 6 aşamalı 3D yaşam döngüsü çarkı (Tohum -> Çimlenme -> Fide -> Ağaç -> Çiçek -> Meyve).
    /// </summary>
    public class M3_PollinationLifeCycleModule : ARModuleBase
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
        static readonly int s_ProgressId       = Shader.PropertyToID("_Progress");
        static readonly int s_SpeedId          = Shader.PropertyToID("_Speed");
        static readonly int s_PulseCountId     = Shader.PropertyToID("_PulseCount");

        // 4 Alt Sahne Kökü
        Transform m_Stage1_PollinationRoot;
        Transform m_Stage2_FertilizationRoot;
        Transform m_Stage3_FruitMorphRoot;
        Transform m_Stage4_LifeCycleRoot;

        // Evre 1: İki çiçek + Uçan 3D Bal Arısı
        Transform m_BeeRoot;
        Transform m_BeeWingL;
        Transform m_BeeWingR;
        Vector3[] m_BeeFlightCurve;
        float m_ManualBeeFlightTimer = -1f;

        // Evre 2: Polen Tüpü & Döllenme X-Ray
        Material m_PollenTubeFlowMat;
        Transform m_SpermNucleusBall;
        Transform m_ZygoteGlowSphere;
        Vector3[] m_PollenTubePath;

        // Evre 3: Çiçekten Elmaya Dönüşüm (Morph)
        readonly List<Transform> m_WitheringPetals = new();
        Transform m_SwellingAppleGroup;
        MeshRenderer m_AppleOuterRenderer;
        Material m_AppleSkinMat;

        // Evre 4: Elma Yaşam Döngüsü Çarkı (S. 91)
        Transform m_CycleWheelTurntable;

        bool m_Built;

        sealed class TapActionProxy : MonoBehaviour, IARTappable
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
                    title = "Tozlaşma: Arının Polen Taşıması",
                    description = "Erkek organın başçığındaki polenlerin su, rüzgâr veya arı gibi hayvanlarla dişi organın tepesine taşınmasına tozlaşma denir. Arıya dokunun!",
                    timelineStart = 0.00f
                },
                new ARModuleStep
                {
                    title = "Polen Tüpü ve Döllenme (Kesit)",
                    description = "Dişicik tepesine ulaşan polen, dişicik borusundan yumurtalığa doğru polen tüpü oluşturur. Sperm ve yumurta birleşerek zigotu oluşturur.",
                    timelineStart = 0.25f
                },
                new ARModuleStep
                {
                    title = "Tohum ve Meyve Oluşumu",
                    description = "Döllenmeden sonra zigot gelişerek embriyoyu, tohum taslağı tohumu (çekirdeği), yumurtalık ise gelişerek sulu elma meyvesini oluşturur.",
                    timelineStart = 0.50f
                },
                new ARModuleStep
                {
                    title = "Elma Bitkisinin Yaşam Döngüsü",
                    description = "Tohumun çimlenmesiyle genç bitki (fide) ve yetişkin elma ağacı oluşur; çiçek açma, tozlaşma, döllenme ve meyve ile döngü tamamlanır.",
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
        }

        protected override void OnStepEntered(int stepIndex, bool instant)
        {
            EnsureBuilt();
            SetActiveStage(stepIndex);
        }

        void SetActiveStage(int activeIdx)
        {
            Transform[] roots =
            {
                m_Stage1_PollinationRoot,
                m_Stage2_FertilizationRoot,
                m_Stage3_FruitMorphRoot,
                m_Stage4_LifeCycleRoot
            };

            for (int i = 0; i < roots.Length; i++)
            {
                if (roots[i] == null) continue;
                bool shouldBeActive = (i == activeIdx);
                if (roots[i].gameObject.activeSelf != shouldBeActive)
                {
                    if (shouldBeActive)
                    {
                        var r = roots[i];
                        r.gameObject.SetActive(true);
                        r.localScale = Vector3.one * 0.85f;
                        ARTween.Float(0.85f, 1.0f, 0.35f, s =>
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

            // Evre 1 (0.00..0.25): Arı uçuşu
            if (targetStage == 0)
            {
                float subT = Mathf.Clamp01(normalizedTime / 0.25f);
                UpdateBeePose(subT);
            }
            // Evre 2 (0.25..0.50): Polen tüpü ilerlemesi & döllenme parlaması
            else if (targetStage == 1)
            {
                float subT = Mathf.Clamp01((normalizedTime - 0.25f) / 0.25f);
                UpdateFertilizationProgress(subT);
            }
            // Evre 3 (0.50..0.75): Çiçekten Elmaya dönüşüm
            else if (targetStage == 2)
            {
                float subT = Mathf.Clamp01((normalizedTime - 0.50f) / 0.25f);
                UpdateFruitMorph(subT);
            }
        }

        protected override void Update()
        {
            base.Update();
            if (!IsShown || !m_Built) return;
            float dt = Time.deltaTime;

            // Evre 1: Arı kanat çırpışı ve otomatik/manuel uçuş döngüsü
            if (m_Stage1_PollinationRoot != null && m_Stage1_PollinationRoot.gameObject.activeSelf)
            {
                float wingAngle = Mathf.Sin(Time.time * 48f) * 32f;
                if (m_BeeWingL != null) m_BeeWingL.localRotation = Quaternion.Euler(12f, -20f, wingAngle);
                if (m_BeeWingR != null) m_BeeWingR.localRotation = Quaternion.Euler(12f, 20f, -wingAngle);

                if (m_ManualBeeFlightTimer >= 0f)
                {
                    m_ManualBeeFlightTimer += dt * 0.55f;
                    if (m_ManualBeeFlightTimer >= 1f)
                    {
                        UpdateBeePose(1f);
                        m_ManualBeeFlightTimer = -1f;
                    }
                    else
                    {
                        UpdateBeePose(m_ManualBeeFlightTimer);
                    }
                }
                else if (!IsPlaying && !IsUserScrubbing)
                {
                    // Duraklatılmışken bile arı iki çiçek arasında yumuşak devriye uçuşu yapsın
                    float loopT = Mathf.PingPong(Time.time * 0.38f, 1f);
                    UpdateBeePose(Mathf.SmoothStep(0f, 1f, loopT));
                }
            }

            // Evre 2: Duraklatılmışken polen tüpü ve sperm çekirdeği akışı canlı dönsün
            if (m_Stage2_FertilizationRoot != null && m_Stage2_FertilizationRoot.gameObject.activeSelf && !IsPlaying && !IsUserScrubbing)
            {
                float autoT = Mathf.Repeat(Time.time * 0.35f, 1f);
                UpdateFertilizationProgress(autoT);
            }

            // Evre 3: Duraklatılmışken çiçekten elmaya dönüşüm yumuşak nefes alsın
            if (m_Stage3_FruitMorphRoot != null && m_Stage3_FruitMorphRoot.gameObject.activeSelf && !IsPlaying && !IsUserScrubbing)
            {
                float morphT = Mathf.SmoothStep(0.15f, 1f, Mathf.PingPong(Time.time * 0.32f, 1f));
                UpdateFruitMorph(morphT);
            }

            // Evre 4: Yaşam döngüsü çarkının hafif dönüşü
            if (m_Stage4_LifeCycleRoot != null && m_Stage4_LifeCycleRoot.gameObject.activeSelf && m_CycleWheelTurntable != null)
            {
                m_CycleWheelTurntable.Rotate(0f, dt * 8f, 0f, Space.Self);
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

            BuildStage1_Pollination();
            BuildStage2_Fertilization();
            BuildStage3_FruitMorph();
            BuildStage4_LifeCycleWheel();
        }

        // =====================================================================
        // EVRE 1: ARI İLE TOZLAŞMA (S. 90, GÖRSEL 3.1.7)
        // =====================================================================

        void BuildStage1_Pollination()
        {
            m_Stage1_PollinationRoot = new GameObject("Stage1_Pollination").transform;
            m_Stage1_PollinationRoot.SetParent(transform, false);

            var callouts = m_Stage1_PollinationRoot.gameObject.AddComponent<ARCalloutSystem>();

            // Sol Çiçek (Polen Veren — Erkek Organ Başçığı Vurgulu)
            var flowerA = BuildMiniFlower("FlowerA_Donor", m_Stage1_PollinationRoot,
                new Color(0.95f, 0.28f, 0.55f), 1.0f);
            flowerA.localPosition = new Vector3(-0.036f, 0.00f, 0f);
            flowerA.localRotation = Quaternion.Euler(0f, 0f, -10f);

            // Sağ Çiçek (Polen Alan — Dişi Organ Tepesi Vurgulu)
            var flowerB = BuildMiniFlower("FlowerB_Receiver", m_Stage1_PollinationRoot,
                new Color(0.92f, 0.34f, 0.62f), 1.0f);
            flowerB.localPosition = new Vector3(0.036f, 0.00f, 0f);
            flowerB.localRotation = Quaternion.Euler(0f, 0f, 10f);

            // İki çiçek arasında altın polen uçuş yay çizgisi
            m_BeeFlightCurve = SampleBezier(
                new Vector3(-0.032f, 0.066f, 0.004f),
                new Vector3(-0.014f, 0.098f, -0.010f),
                new Vector3( 0.014f, 0.098f, -0.010f),
                new Vector3( 0.033f, 0.066f, 0.000f), 28);

            var arcMat = CreateImpulseMaterial(new Color(1.00f, 0.85f, 0.22f), false, 6f, 2.2f);
            CreateFlowLine("PollenFlightArc", m_Stage1_PollinationRoot, m_BeeFlightCurve, 0.0028f, arcMat);

            // 3D Bal Arısı (Tozlayıcı)
            m_BeeRoot = Build3DHoneyBee(m_Stage1_PollinationRoot);
            var beeTap = m_BeeRoot.gameObject.AddComponent<TapActionProxy>();
            beeTap.onTap = () => m_ManualBeeFlightTimer = 0f;

            // Callout Kartları (S. 90 Görsel 3.1.7)
            AddStagePin(callouts, m_Stage1_PollinationRoot,
                "1. Başçıktan Polen Alımı",
                "Çiçeğin nektarıyla beslenen arının tüylü vücuduna başçıktaki altın polenler yapışır.",
                new Vector3(-0.034f, 0.062f, 0f),
                new Vector3(-0.068f, 0.096f, 0f),
                new Color(1.00f, 0.82f, 0.22f));

            AddStagePin(callouts, m_Stage1_PollinationRoot,
                "2. Tozlayıcı Bal Arısı",
                "Rüzgâr, su, böcek ve kuşlar polenleri çiçekten çiçeğe taşıyarak tozlaşmayı sağlar.",
                new Vector3(0f, 0.088f, -0.008f),
                new Vector3(0f, 0.120f, 0f),
                new Color(0.98f, 0.65f, 0.18f));

            AddStagePin(callouts, m_Stage1_PollinationRoot,
                "3. Dişicik Tepesine Ulaşım",
                "Polenlerin dişi organın yapışkan dişicik tepesine yerleşmesiyle tozlaşma tamamlanır.",
                new Vector3(0.034f, 0.064f, 0f),
                new Vector3(0.068f, 0.096f, 0f),
                new Color(0.32f, 0.94f, 0.72f));

            UpdateBeePose(0.35f);
        }

        void UpdateBeePose(float t)
        {
            if (m_BeeRoot == null || m_BeeFlightCurve == null || m_BeeFlightCurve.Length < 2) return;
            float f = Mathf.Clamp01(t) * (m_BeeFlightCurve.Length - 1);
            int i0 = Mathf.Clamp(Mathf.FloorToInt(f), 0, m_BeeFlightCurve.Length - 2);
            int i1 = i0 + 1;
            float frac = f - i0;

            Vector3 pos = Vector3.Lerp(m_BeeFlightCurve[i0], m_BeeFlightCurve[i1], frac);
            Vector3 dir = (m_BeeFlightCurve[i1] - m_BeeFlightCurve[i0]).normalized;
            m_BeeRoot.localPosition = pos;
            if (dir.sqrMagnitude > 1e-5f)
                m_BeeRoot.localRotation = Quaternion.LookRotation(dir, Vector3.up);
        }

        Transform Build3DHoneyBee(Transform parent)
        {
            var bee = new GameObject("HoneyBee3D").transform;
            bee.SetParent(parent, false);

            var pbrBee = ARStudioModelLibrary.SpawnSketchfabPBR(
                "SF_HoneyBee", bee, Vector3.zero, Quaternion.Euler(0f, -60f, 0f), 0.038f);
            if (pbrBee != null)
            {
                var pCol = bee.gameObject.AddComponent<SphereCollider>();
                pCol.radius = 0.020f;
                return bee;
            }

            var yellowMat = CreateOrganicMaterial(
                new Color(0.98f, 0.76f, 0.12f),
                new Color(1.00f, 0.90f, 0.35f), 0.55f,
                new Color(1.00f, 0.92f, 0.30f));

            var darkStripeMat = CreateOrganicMaterial(
                new Color(0.16f, 0.12f, 0.08f),
                new Color(0.32f, 0.24f, 0.16f), 0.45f,
                new Color(1.00f, 0.85f, 0.25f));

            var wingMat = CreateHologramMaterial(new Color(0.82f, 0.96f, 1.00f), 0.28f, 2.2f);
            var sph = BuildSphereMesh(1f, 14, 10);

            var thorax = CreateMeshObject("BeeThorax", bee, sph, yellowMat);
            thorax.transform.localScale = new Vector3(0.0056f, 0.0052f, 0.0062f);

            var wingMesh = BuildBladeMesh("BeeWing", 0.014f, 0.0075f, 0f, 10, 8);
            m_BeeWingL = new GameObject("WingL").transform;
            m_BeeWingL.SetParent(bee, false);
            m_BeeWingL.localPosition = new Vector3(-0.0032f, 0.0038f, 0f);
            var wl = CreateMeshObject("WingMeshL", m_BeeWingL, wingMesh, wingMat);
            wl.transform.localRotation = Quaternion.Euler(0f, -90f, 0f);

            m_BeeWingR = new GameObject("WingR").transform;
            m_BeeWingR.SetParent(bee, false);
            m_BeeWingR.localPosition = new Vector3(0.0032f, 0.0038f, 0f);
            var wr = CreateMeshObject("WingMeshR", m_BeeWingR, wingMesh, wingMat);
            wr.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);

            var col = bee.gameObject.AddComponent<SphereCollider>();
            col.radius = 0.018f;
            return bee;
        }

        // =====================================================================
        // EVRE 2: POLEN TÜPÜ VE DÖLLENME (X-RAY DİŞİ ORGAN KESİTİ)
        // =====================================================================

        void BuildStage2_Fertilization()
        {
            m_Stage2_FertilizationRoot = new GameObject("Stage2_Fertilization").transform;
            m_Stage2_FertilizationRoot.SetParent(transform, false);

            var callouts = m_Stage2_FertilizationRoot.gameObject.AddComponent<ARCalloutSystem>();

            var pistilXRayMat = CreateHologramMaterial(new Color(0.28f, 0.92f, 0.58f), 0.22f, 2.4f);
            var ovuleWallMat = CreateOrganicMaterial(
                new Color(0.55f, 0.85f, 0.38f),
                new Color(0.82f, 0.98f, 0.58f), 0.55f,
                new Color(0.40f, 1.00f, 0.75f));
            var eggCellMat = CreateOrganicMaterial(
                new Color(1.00f, 0.45f, 0.68f),
                new Color(1.00f, 0.78f, 0.88f), 0.78f,
                new Color(1.00f, 0.92f, 0.32f));
            var pollenGoldMat = CreateOrganicMaterial(
                new Color(1.00f, 0.80f, 0.14f),
                new Color(1.00f, 0.94f, 0.48f), 0.72f,
                new Color(1.00f, 0.95f, 0.35f));

            // Büyük boy X-Ray Dişi Organ (Yumurtalık + Dişicik Borusu + Dişicik Tepesi)
            var ovaryShell = CreateMeshObject("XRayOvary", m_Stage2_FertilizationRoot,
                BuildDeformedSphereMesh("XRayOvaryMesh", 24, 18, (dir, u, v) =>
                    new Vector3(dir.x * 0.032f, dir.y * 0.036f, dir.z * 0.024f)),
                pistilXRayMat);
            ovaryShell.transform.localPosition = new Vector3(0f, 0.042f, 0f);

            var stylePts = new Vector3[]
            {
                new(0f, 0.072f, 0f),
                new(0f, 0.092f, 0f),
                new(0f, 0.112f, 0f),
                new(0f, 0.128f, 0f)
            };
            CreateMeshObject("XRayStyle", m_Stage2_FertilizationRoot,
                BuildTubeMesh(stylePts, 0.0085f, 16, false, 0.0065f), pistilXRayMat);

            var stigmaCrown = CreateMeshObject("XRayStigma", m_Stage2_FertilizationRoot,
                BuildDeformedSphereMesh("XRayStigmaMesh", 18, 12, (dir, u, v) =>
                {
                    float lobe = 1f + 0.20f * Mathf.Cos(u * Mathf.PI * 6f);
                    return new Vector3(dir.x * 0.013f * lobe, dir.y * 0.0055f, dir.z * 0.013f * lobe);
                }), pistilXRayMat);
            stigmaCrown.transform.localPosition = new Vector3(0f, 0.130f, 0f);

            // Dişicik tepesine konmuş altın Polen Tanesi
            var sph = BuildSphereMesh(1f, 16, 12);
            var landedPollen = CreateMeshObject("LandedPollenGrain", m_Stage2_FertilizationRoot, sph, pollenGoldMat);
            landedPollen.transform.localPosition = new Vector3(0.0035f, 0.135f, -0.002f);
            landedPollen.transform.localScale = Vector3.one * 0.0062f;

            // Yumurtalık içinde Tohum Taslağı (Ovule) ve merkezde Yumurta Hücresi (Egg Cell)
            var ovuleSac = CreateMeshObject("TohumTaslagiKesit", m_Stage2_FertilizationRoot,
                BuildDeformedSphereMesh("OvuleSacMesh", 18, 14, (dir, u, v) =>
                    new Vector3(dir.x * 0.016f, dir.y * 0.020f, dir.z * 0.010f)), ovuleWallMat);
            ovuleSac.transform.localPosition = new Vector3(0f, 0.040f, -0.004f);

            var eggCell = CreateMeshObject("YumurtaHucresi", m_Stage2_FertilizationRoot, sph, eggCellMat);
            eggCell.transform.localPosition = new Vector3(0f, 0.040f, -0.012f);
            eggCell.transform.localScale = Vector3.one * 0.0085f;

            // Polen Tüpü Yolu (Dişicik tepesinden dişicik borusu boyunca yumurta hücresine)
            m_PollenTubePath = SampleBezier(
                new Vector3(0.0035f, 0.134f, -0.002f),
                new Vector3(0.0020f, 0.098f, -0.004f),
                new Vector3(0.0040f, 0.062f, -0.008f),
                new Vector3(0.0000f, 0.040f, -0.012f), 32);

            m_PollenTubeFlowMat = CreateImpulseMaterial(new Color(1.00f, 0.86f, 0.18f), true, 4f, 2.5f);
            CreateFlowLine("PollenTubeLine", m_Stage2_FertilizationRoot, m_PollenTubePath, 0.0036f, m_PollenTubeFlowMat);

            // Tüp içinde ilerleyen Erkek Üreme Hücresi (Sperm Çekirdeği) ve Döllenme (Zigot) ışıması
            m_SpermNucleusBall = CreateMeshObject("SpermHucresi", m_Stage2_FertilizationRoot, sph, pollenGoldMat).transform;
            m_SpermNucleusBall.localScale = Vector3.one * 0.0052f;

            var zygoteMat = CreateHologramMaterial(new Color(1.00f, 0.92f, 0.28f), 0.45f, 3.0f);
            m_ZygoteGlowSphere = CreateMeshObject("ZigotParlamasi", m_Stage2_FertilizationRoot, sph, zygoteMat).transform;
            m_ZygoteGlowSphere.localPosition = new Vector3(0f, 0.040f, -0.012f);
            m_ZygoteGlowSphere.localScale = Vector3.zero;

            // Callout Kartları
            AddStagePin(callouts, m_Stage2_FertilizationRoot,
                "Polen ve Polen Tüpü",
                "Dişicik tepesindeki polen çimlenerek dişicik borusu içinde yumurtalığa doğru polen tüpü oluşturur.",
                new Vector3(0.003f, 0.115f, -0.003f),
                new Vector3(0.078f, 0.122f, 0f),
                new Color(1.00f, 0.84f, 0.20f));

            AddStagePin(callouts, m_Stage2_FertilizationRoot,
                "Tohum Taslağı ve Yumurta",
                "Yumurtalık içindeki tohum taslağında dişi üreme hücresi olan yumurta hücresi yer alır.",
                new Vector3(-0.014f, 0.045f, -0.006f),
                new Vector3(-0.084f, 0.068f, 0f),
                new Color(1.00f, 0.48f, 0.72f));

            AddStagePin(callouts, m_Stage2_FertilizationRoot,
                "Döllenme ve Zigot Oluşumu",
                "Polen tüpünden gelen erkek üreme hücresi (sperm) ile yumurta birleşir; döllenmiş yumurtaya zigot denir.",
                new Vector3(0f, 0.038f, -0.012f),
                new Vector3(0.082f, 0.035f, 0f),
                new Color(0.35f, 0.98f, 0.68f));

            UpdateFertilizationProgress(0.65f);
        }

        void UpdateFertilizationProgress(float subT)
        {
            float tubeProg = Mathf.Clamp01(subT / 0.78f);
            if (m_PollenTubeFlowMat != null)
                m_PollenTubeFlowMat.SetFloat(s_ProgressId, tubeProg);

            if (m_SpermNucleusBall != null && m_PollenTubePath != null && m_PollenTubePath.Length > 1)
            {
                float f = tubeProg * (m_PollenTubePath.Length - 1);
                int i0 = Mathf.Clamp(Mathf.FloorToInt(f), 0, m_PollenTubePath.Length - 2);
                m_SpermNucleusBall.localPosition = Vector3.Lerp(m_PollenTubePath[i0], m_PollenTubePath[i0 + 1], f - i0);
            }

            if (m_ZygoteGlowSphere != null)
            {
                float fuseT = Mathf.Clamp01((subT - 0.72f) / 0.28f);
                float pulse = fuseT > 0f ? (0.014f + 0.003f * Mathf.Sin(Time.time * 8f)) * fuseT : 0f;
                m_ZygoteGlowSphere.localScale = Vector3.one * pulse;
            }
        }

        // =====================================================================
        // EVRE 3: ÇİÇEKTEN MEYVEYE DÖNÜŞÜM (TOHUM VE ELMA OLUŞUMU)
        // =====================================================================

        void BuildStage3_FruitMorph()
        {
            m_Stage3_FruitMorphRoot = new GameObject("Stage3_FruitMorph").transform;
            m_Stage3_FruitMorphRoot.SetParent(transform, false);

            var callouts = m_Stage3_FruitMorphRoot.gameObject.AddComponent<ARCalloutSystem>();

            // Sap ve meyve gövdesi doğrudan PBR SF_Apple / SF_AppleCut modellerinde mevcuttur.

            // Dökülen Taç Yapraklar (Morph başında çiçek halinde, ilerledikçe solup aşağı dökülür)
            var petalMat = CreateOrganicMaterial(
                new Color(0.95f, 0.38f, 0.62f),
                new Color(1.00f, 0.72f, 0.84f), 0.55f,
                new Color(1.00f, 0.55f, 0.78f));
            var petalMesh = BuildPetalMesh("WitherPetal", 0.032f, 0.018f, 12, 10);

            for (int i = 0; i < 5; i++)
            {
                float ang = i * 72f;
                var pGo = CreateMeshObject($"WitherPetal_{i}", m_Stage3_FruitMorphRoot, petalMesh, petalMat);
                pGo.transform.localRotation = Quaternion.Euler(15f, ang, 0f);
                m_WitheringPetals.Add(pGo.transform);
            }

            // Şişerek olgunlaşan 3D Elma (Kesitli: Dış kabuk + Beyaz etli kısım + Kahverengi Tohumlar/Çekirdekler)
            m_SwellingAppleGroup = new GameObject("SwellingApple").transform;
            m_SwellingAppleGroup.SetParent(m_Stage3_FruitMorphRoot, false);
            m_SwellingAppleGroup.localPosition = new Vector3(0f, 0.056f, 0f);

            m_AppleSkinMat = CreateOrganicMaterial(
                new Color(0.88f, 0.14f, 0.16f),
                new Color(1.00f, 0.45f, 0.25f), 0.72f,
                new Color(1.00f, 0.85f, 0.28f));

            var fleshMat = CreateOrganicMaterial(
                new Color(0.98f, 0.95f, 0.78f),
                new Color(1.00f, 0.98f, 0.88f), 0.52f,
                new Color(1.00f, 0.92f, 0.42f));

            var seedMat = CreateOrganicMaterial(
                new Color(0.28f, 0.14f, 0.06f),
                new Color(0.48f, 0.26f, 0.12f), 0.68f,
                new Color(1.00f, 0.84f, 0.22f));

            // Gerçek PBR Fotogerçekçi Bütün Elma (Sol) + Kesitli Yarım Elma ve Çekirdekleri (Sağ)!
            var wholeApplePbr = ARStudioModelLibrary.SpawnSketchfabPBR(
                "SF_Apple", m_SwellingAppleGroup,
                new Vector3(-0.024f, 0f, 0f), Quaternion.Euler(0f, 180f, 0f), 0.072f);
            var halfApplePbr = ARStudioModelLibrary.SpawnSketchfabPBR(
                "SF_AppleCut", m_SwellingAppleGroup,
                new Vector3(0.024f, 0f, -0.004f), Quaternion.Euler(0f, 90f, 0f), 0.070f,
                false, false, "APPLE_red_Half_red_apple_3_texture_0.001");

            if (wholeApplePbr == null)
            {
                var appleGo = ARStudioModelLibrary.SpawnFitted(
                    "BotanyAndZoologyPack", "AppleFruit",
                    m_SwellingAppleGroup, Vector3.zero, Quaternion.identity, 0.074f, m_AppleSkinMat);
                if (appleGo != null) m_AppleOuterRenderer = appleGo.GetComponentInChildren<MeshRenderer>();

                var fleshCutGo = CreateMeshObject("AppleFleshCut", m_SwellingAppleGroup,
                    BuildDeformedSphereMesh("AppleFleshMesh", 18, 14, (dir, u, v) =>
                        new Vector3(dir.x * 0.025f, dir.y * 0.026f, dir.z * 0.008f)), fleshMat);
                fleshCutGo.transform.localPosition = new Vector3(0f, 0f, -0.028f);
            }
            else if (halfApplePbr == null)
            {
                // Kesitli elma yoksa beyaz etli kesit + çekirdekleri göster
                var fleshCutGo = CreateMeshObject("AppleFleshCut", m_SwellingAppleGroup,
                    BuildDeformedSphereMesh("AppleFleshMesh", 18, 14, (dir, u, v) =>
                        new Vector3(dir.x * 0.024f, dir.y * 0.025f, dir.z * 0.008f)), fleshMat);
                fleshCutGo.transform.localPosition = new Vector3(0.024f, 0f, -0.012f);
            }

            var seedMesh = BuildDeformedSphereMesh("AppleSeed", 12, 10, (dir, u, v) =>
                new Vector3(dir.x * 0.0026f, dir.y * 0.0048f, dir.z * 0.0020f));
            Vector3[] seedPos =
            {
                new(0.020f,  0.0040f, -0.018f),
                new(0.028f,  0.0040f, -0.018f),
                new(0.020f, -0.0045f, -0.018f),
                new(0.028f, -0.0045f, -0.018f)
            };
            for (int i = 0; i < seedPos.Length; i++)
            {
                var sGo = CreateMeshObject($"ElmaTohumu_{i + 1}", m_SwellingAppleGroup, seedMesh, seedMat);
                sGo.transform.localPosition = seedPos[i];
            }

            AddStagePin(callouts, m_Stage3_FruitMorphRoot,
                "Tohum (Çekirdek) ve Embriyo",
                "Zigot gelişerek embriyoyu, tohum taslağı ise sertleşerek tohumu (elma çekirdeğini) oluşturur.",
                new Vector3(0f, 0.056f, -0.033f),
                new Vector3(-0.082f, 0.082f, 0f),
                new Color(1.00f, 0.82f, 0.25f));

            AddStagePin(callouts, m_Stage3_FruitMorphRoot,
                "Yumurtalıktan Meyveye",
                "Tohum oluşurken dişi organın yumurtalığı etlenip sulanarak tohumları koruyan meyveyi oluşturur.",
                new Vector3(0.030f, 0.058f, 0f),
                new Vector3(0.085f, 0.075f, 0f),
                new Color(0.98f, 0.32f, 0.35f));

            UpdateFruitMorph(0.85f);
        }

        void UpdateFruitMorph(float t)
        {
            // Taç yapraklar t = 0..0.45 arasında dışa açılıp aşağı dökülür
            float petalFall = Mathf.Clamp01(t / 0.50f);
            for (int i = 0; i < m_WitheringPetals.Count; i++)
            {
                var p = m_WitheringPetals[i];
                if (p == null) continue;
                float ang = i * 72f;
                Quaternion rotY = Quaternion.Euler(0f, ang, 0f);
                Vector3 radial = rotY * Vector3.forward;

                p.localPosition = new Vector3(0f, Mathf.Lerp(0.060f, 0.012f, petalFall), 0f) + radial * Mathf.Lerp(0.010f, 0.045f, petalFall);
                p.localRotation = rotY * Quaternion.Euler(Mathf.Lerp(15f, 75f, petalFall), 0f, 0f);
                p.localScale = Vector3.one * Mathf.Lerp(1f, 0.35f, petalFall);
            }

            // Yumurtalık küçük yeşil küreden olgun kırmızı elmaya büyür
            if (m_SwellingAppleGroup != null)
            {
                float appleScale = Mathf.Lerp(0.32f, 1.00f, Mathf.SmoothStep(0f, 1f, t));
                m_SwellingAppleGroup.localScale = Vector3.one * appleScale;
            }

            if (m_AppleSkinMat != null)
            {
                Color unripeGreen = new Color(0.42f, 0.78f, 0.25f);
                Color ripeRed     = new Color(0.88f, 0.14f, 0.16f);
                m_AppleSkinMat.SetColor(s_BaseColorId, Color.Lerp(unripeGreen, ripeRed, Mathf.SmoothStep(0.15f, 0.85f, t)));
            }
        }

        // =====================================================================
        // EVRE 4: ELMA BİTKİSİNİN YAŞAM DÖNGÜSÜ ÇARKI (S. 91 ETKİNLİK İSTASYONU-6)
        // =====================================================================

        void BuildStage4_LifeCycleWheel()
        {
            m_Stage4_LifeCycleRoot = new GameObject("Stage4_LifeCycleWheel").transform;
            m_Stage4_LifeCycleRoot.SetParent(transform, false);

            var callouts = m_Stage4_LifeCycleRoot.gameObject.AddComponent<ARCalloutSystem>();

            m_CycleWheelTurntable = new GameObject("CycleTurntable").transform;
            m_CycleWheelTurntable.SetParent(m_Stage4_LifeCycleRoot, false);
            m_CycleWheelTurntable.localPosition = new Vector3(0f, 0.012f, 0f);

            // Döngü oklarını temsil eden dairesel ImpulseFlow halkası
            float radius = 0.046f;
            int circlePtsCount = 48;
            var ringPts = new Vector3[circlePtsCount];
            for (int i = 0; i < circlePtsCount; i++)
            {
                float a = (i / (float)(circlePtsCount - 1)) * Mathf.PI * 2f;
                ringPts[i] = new Vector3(Mathf.Sin(a) * radius, 0.018f, -Mathf.Cos(a) * radius);
            }
            var cycleFlowMat = CreateImpulseMaterial(new Color(0.28f, 0.95f, 0.65f), false, 8f, 1.8f);
            CreateFlowLine("LifeCycleFlowRing", m_CycleWheelTurntable, ringPts, 0.0032f, cycleFlowMat);

            // 6 İstasyon (S. 91 Elma Yaşam Döngüsü Aşamaları):
            // 0: Tohum -> 1: Çimlenme -> 2: Genç Bitki (Fide) -> 3: Yetişkin Elma Ağacı -> 4: Çiçek & Tozlaşma -> 5: Meyve ve Tohum
            string[] titles =
            {
                "1. Tohum (Çekirdek)",
                "2. Çimlenme (Su, Sıcaklık, O2)",
                "3. Genç Bitki (Fide)",
                "4. Yetişkin Elma Ağacı",
                "5. Çiçek Açma ve Tozlaşma",
                "6. Döllenme ve Elma Meyvesi"
            };
            string[] descs =
            {
                "Uygun şartlar oluşana kadar embriyo tohum kabuğu içinde korunur.",
                "Su, uygun sıcaklık ve oksijen (SOS) ile embriyo çimlenerek kök ve gövde oluşturur.",
                "Toprak üstüne çıkan genç bitki ilk yapraklarıyla fotosentez yapmaya başlar.",
                "Büyüyüp gelişen genç bitki yetişkin elma ağacına dönüşür.",
                "Yetişkin ağaç çiçek açar; arı ve rüzgârla tozlaşma gerçekleşir.",
                "Döllenme sonucu yumurtalık elma meyvesine dönüşür ve içinde yeni tohumlar oluşur."
            };
            Color[] colors =
            {
                new(0.85f, 0.62f, 0.28f),
                new(0.55f, 0.92f, 0.35f),
                new(0.28f, 0.90f, 0.52f),
                new(0.22f, 0.82f, 0.42f),
                new(1.00f, 0.45f, 0.72f),
                new(0.98f, 0.32f, 0.32f)
            };

            var sph = BuildSphereMesh(1f, 14, 10);
            var brownMat = CreateOrganicMaterial(new Color(0.38f, 0.22f, 0.10f), new Color(0.58f, 0.36f, 0.18f), 0.55f, Color.yellow);
            var greenMat = CreateOrganicMaterial(new Color(0.24f, 0.74f, 0.28f), new Color(0.55f, 0.95f, 0.42f), 0.58f, Color.green);
            var redMat   = CreateOrganicMaterial(new Color(0.88f, 0.16f, 0.18f), new Color(1.00f, 0.45f, 0.28f), 0.72f, Color.red);

            for (int i = 0; i < 6; i++)
            {
                float ang = i * 60f * Mathf.Deg2Rad;
                Vector3 nodePos = new Vector3(Mathf.Sin(ang) * radius, 0.018f, -Mathf.Cos(ang) * radius);

                var nodeRoot = new GameObject($"CycleNode_{i + 1}").transform;
                nodeRoot.SetParent(m_CycleWheelTurntable, false);
                nodeRoot.localPosition = nodePos;

                // Her aşamaya özel 3D minyatür model
                switch (i)
                {
                    case 0: // Tohum
                        if (ARStudioModelLibrary.SpawnSketchfabPBR("SF_SeedGermination", nodeRoot, new Vector3(0f, 0.010f, 0f), Quaternion.Euler(0f, 180f, 0f), 0.022f, false, false, "Seed_Scene_-_Root_0.001") == null)
                        {
                            var seed = CreateMeshObject("SeedModel", nodeRoot, sph, brownMat);
                            seed.transform.localScale = new Vector3(0.008f, 0.012f, 0.006f);
                        }
                        break;

                    case 1: // Çimlenme (Tohum + İlk Kök ve Filiz)
                        if (ARStudioModelLibrary.SpawnSketchfabPBR("SF_BeanSprout", nodeRoot, Vector3.zero, Quaternion.Euler(0f, 180f, 0f), 0.034f, true) == null)
                        {
                            var gSeed = CreateMeshObject("GermSeed", nodeRoot, sph, brownMat);
                            gSeed.transform.localScale = new Vector3(0.007f, 0.010f, 0.006f);
                            var shootPts = new Vector3[] { Vector3.zero, new(0f, 0.010f, 0f), new(0.003f, 0.020f, 0f) };
                            CreateMeshObject("GermShoot", nodeRoot, BuildTubeMesh(shootPts, 0.0020f, 8), greenMat);
                        }
                        break;

                    case 2: // Genç Bitki (Fide)
                        if (ARStudioModelLibrary.SpawnSketchfabPBR("SF_BeanSprout", nodeRoot, Vector3.zero, Quaternion.Euler(0f, 145f, 0f), 0.048f, true) == null)
                        {
                            var sapPts = new Vector3[] { Vector3.zero, new(0f, 0.016f, 0f), new(0f, 0.032f, 0f) };
                            CreateMeshObject("SaplingStem", nodeRoot, BuildTubeMesh(sapPts, 0.0024f, 8), greenMat);
                        }
                        break;

                    case 3: // Yetişkin Elma Ağacı
                        var trunkPts = new Vector3[] { Vector3.zero, new(0f, 0.022f, 0f) };
                        CreateMeshObject("TreeTrunk", nodeRoot, BuildTubeMesh(trunkPts, 0.0042f, 10, false, 0.0028f), brownMat);
                        var crown = CreateMeshObject("TreeCrown", nodeRoot, sph, greenMat);
                        crown.transform.localPosition = new Vector3(0f, 0.034f, 0f);
                        crown.transform.localScale = new Vector3(0.024f, 0.020f, 0.024f);
                        ARStudioModelLibrary.SpawnSketchfabPBR("SF_Apple", nodeRoot, new Vector3(0.008f, 0.032f, -0.010f), Quaternion.Euler(0f, 180f, 0f), 0.010f);
                        ARStudioModelLibrary.SpawnSketchfabPBR("SF_Apple", nodeRoot, new Vector3(-0.008f, 0.035f, -0.009f), Quaternion.Euler(0f, 180f, 0f), 0.010f);
                        break;

                    case 4: // Çiçek Açma
                        var miniFlw = BuildMiniFlower("CycleFlower", nodeRoot, new Color(0.96f, 0.34f, 0.62f), 0.58f);
                        miniFlw.localPosition = Vector3.zero;
                        break;

                    case 5: // Olgun Elma Meyvesi
                        if (ARStudioModelLibrary.SpawnSketchfabPBR("SF_Apple", nodeRoot, Vector3.zero, Quaternion.Euler(0f, 180f, 0f), 0.034f, true) == null)
                        {
                            var miniApple = CreateMeshObject("CycleApple", nodeRoot, sph, redMat);
                            miniApple.transform.localPosition = new Vector3(0f, 0.012f, 0f);
                            miniApple.transform.localScale = new Vector3(0.015f, 0.014f, 0.015f);
                        }
                        break;
                }

                Vector3 outward = nodePos.normalized;
                AddStagePin(callouts, m_Stage4_LifeCycleRoot,
                    titles[i],
                    descs[i],
                    nodePos + new Vector3(0f, 0.026f, 0f),
                    nodePos + outward * 0.030f + new Vector3(0f, 0.046f + (i % 2) * 0.018f, 0f),
                    colors[i]);
            }
        }

        // =====================================================================
        // YARDIMCI MINI ÇİÇEK, MESH VE MATERYAL METOTLARI
        // =====================================================================

        Transform BuildMiniFlower(string name, Transform parent, Color petalColor, float scale)
        {
            var root = new GameObject(name).transform;
            root.SetParent(parent, false);
            root.localScale = Vector3.one * scale;

            var pbrFlw = ARStudioModelLibrary.SpawnSketchfabPBR(
                "SF_FlowerAnatomy", root, Vector3.zero, Quaternion.Euler(0f, 180f, 0f), 0.076f, true);
            if (pbrFlw != null)
                return root;

            var stemMat = CreateOrganicMaterial(new Color(0.20f, 0.62f, 0.24f), new Color(0.50f, 0.90f, 0.35f), 0.5f, Color.green);
            var petalMat = CreateOrganicMaterial(petalColor, Color.Lerp(petalColor, Color.white, 0.45f), 0.6f, petalColor);
            var goldMat = CreateOrganicMaterial(new Color(1.00f, 0.80f, 0.14f), new Color(1.00f, 0.94f, 0.45f), 0.7f, Color.yellow);

            var stemPts = new Vector3[] { Vector3.zero, new(0f, 0.028f, 0f), new(0f, 0.052f, 0f) };
            CreateMeshObject("Stem", root, BuildTubeMesh(stemPts, 0.0032f, 10), stemMat);

            var petalMesh = BuildPetalMesh("MiniPetal", 0.026f, 0.015f, 12, 8);
            for (int i = 0; i < 5; i++)
            {
                var p = CreateMeshObject($"Petal_{i}", root, petalMesh, petalMat);
                p.transform.localPosition = new Vector3(0f, 0.052f, 0f);
                p.transform.localRotation = Quaternion.Euler(-18f, i * 72f, 0f);
            }

            var center = CreateMeshObject("CenterStigmaAndAnthers", root, BuildSphereMesh(0.0068f, 12, 10), goldMat);
            center.transform.localPosition = new Vector3(0f, 0.056f, 0f);
            return root;
        }

        static void AddStagePin(ARCalloutSystem sys, Transform parent, string title, string sub, Vector3 anchorPos, Vector3 cardPos, Color col)
        {
            sys.AddPin(parent, anchorPos, cardPos - anchorPos, title, sub, col);
        }

        static Mesh BuildPetalMesh(string name, float length, float maxWidth, int lenSegs, int widSegs)
        {
            int vCount = (lenSegs + 1) * (widSegs + 1);
            var verts = new Vector3[vCount];
            var uvs = new Vector2[vCount];
            var tris = new int[lenSegs * widSegs * 12];

            int vi = 0;
            for (int y = 0; y <= lenSegs; y++)
            {
                float v = y / (float)lenSegs;
                float halfW = 0.5f * maxWidth * Mathf.Sin(Mathf.Pow(v, 0.72f) * Mathf.PI);
                float zPos = v * length;
                float yLift = Mathf.Sin(v * Mathf.PI * 0.80f) * (length * 0.45f);

                for (int x = 0; x <= widSegs; x++)
                {
                    float u = x / (float)widSegs;
                    float s = (u - 0.5f) * 2f;
                    verts[vi] = new Vector3(s * halfW, yLift + (1f - s * s) * 0.0025f, zPos);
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

        static Mesh BuildBladeMesh(string name, float length, float maxWidth, float droopY, int lenSegs, int widSegs)
        {
            return BuildPetalMesh(name, length, maxWidth, lenSegs, widSegs);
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

        static Mesh BuildTubeMesh(IReadOnlyList<Vector3> path, float radius, int radialSegs, bool spindle = false, float endRadius = -1f)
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

                float r = endRadius >= 0f ? Mathf.Lerp(radius, endRadius, t) : radius;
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

        static Vector3[] SampleBezier(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, int samples)
        {
            var res = new Vector3[samples];
            for (int i = 0; i < samples; i++)
            {
                float t = i / (float)(samples - 1);
                Vector3 a = Vector3.Lerp(p0, p1, t);
                Vector3 b = Vector3.Lerp(p1, p2, t);
                Vector3 c = Vector3.Lerp(p2, p3, t);
                Vector3 d = Vector3.Lerp(a, b, t);
                Vector3 e = Vector3.Lerp(b, c, t);
                res[i] = Vector3.Lerp(d, e, t);
            }
            return res;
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
            lr.numCornerVertices = 4;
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
