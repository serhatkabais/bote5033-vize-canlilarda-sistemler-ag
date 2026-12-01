using System;
using System.Collections.Generic;
using UnityEngine;

namespace MuzafferHoca.AR
{
    /// <summary>
    /// Modül 5 — Başkalaşım (Metamorfoz) Zaman Çarkı: Kelebek ve Kurbağa
    /// Kitap Sayfaları: S. 98 (PDF 21, Etkinlik İstasyonu-13: Kelebeğin Başkalaşımı) ve S. 101 (PDF 24, Görsel 3.1.12: Kurbağada Başkalaşım)
    ///
    /// 4 Anlatım Evresi + 0..1 Timeline + Dokunmatik Etkileşim:
    ///  1. Kelebeğin Başkalaşım Döngüsü (0.00–0.25): Yaprakta Yumurta -> Larva (Tırtıl) -> Pupa (Koza) -> Kozadan Çıkış -> Yetişkin Kelebek
    ///  2. Pupa (Koza) X-Ray Kesiti ve Kelebek Uçuşu (0.25–0.50): Yarı saydam koza içindeki dönüşüm ve kanat çırpan 3D Hükümdar Kelebeği
    ///  3. Kurbağada Başkalaşım Döngüsü (0.50–0.75): Su/Kara gölet kesitinde Döllenmiş Yumurta -> Larva -> İribaş -> Ergin Kurbağa -> Yetişkin Kurbağa
    ///  4. İribaştan Kurbağaya Dönüşüm ve Yavru Bakımı (0.75–1.00): Kuyruğun kısalıp 4 bacağın çıkması (Solungaç -> Akciğer) + Yavru Bakımı karşılaştırması
    /// </summary>
    public class M5_MetamorphosisModule : ARModuleBase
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
        Transform m_Stage1_ButterflyWheelRoot;
        Transform m_Stage2_ChrysalisAndFlightRoot;
        Transform m_Stage3_FrogWheelRoot;
        Transform m_Stage4_TadpoleMorphRoot;

        // Evre 1: Kelebek döngüsü kanat ve tırtıl animasyonları
        Transform m_WheelButterflyRoot;
        Transform m_WheelCaterpillarRoot;

        // Evre 2: X-Ray Koza & Büyük 3D Hükümdar Kelebeği
        Transform m_HeroButterflyRoot;
        float m_FlightBoostTimer = -1f;

        // Evre 3: Kurbağa gölet döngüsü
        Transform m_SwimmingLarva;
        Transform m_SwimmingTadpole;
        Transform m_JumpingAdultFrog;
        float m_FrogJumpTimer = -1f;

        // Evre 4: İribaştan Kurbağaya Dönüşüm Vitirini
        Transform m_Stage4TadpoleModel;
        Transform m_Stage4YoungFrogModel;
        Transform m_Stage4HeroFrogModel;
        float m_Stage4FrogHopTimer = -1f;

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
            playDuration = 20f;
            stepSeekDuration = 0.75f;

            if (steps != null && steps.Count == 4) return;
            steps = new List<ARModuleStep>
            {
                new ARModuleStep
                {
                    title = "Kelebeğin Başkalaşımı (Etkinlik İstasyonu-13)",
                    description = "Yumurtadan çıkan tırtıl (larva) yaprak yiyerek büyür, etrafına koza örerek pupa olur ve gelişimini tamamlayıp kelebeğe dönüşür.",
                    timelineStart = 0.00f
                },
                new ARModuleStep
                {
                    title = "Pupa (Koza) X-Ray Kesiti ve Hükümdar Kelebeği",
                    description = "Pupa evresinde koza içinde kanatlar ve antenler gelişir. Kozadan çıkan kelebeğe dokunarak kanat çırpışını hızlandırın!",
                    timelineStart = 0.25f
                },
                new ARModuleStep
                {
                    title = "Kurbağada Başkalaşım (Görsel 3.1.12)",
                    description = "Suda döllenmiş yumurtalardan balığa benzeyen larvalar çıkar. Larvalar büyüyerek iribaş, ardından dört bacaklı kurbağa hâline gelir.",
                    timelineStart = 0.50f
                },
                new ARModuleStep
                {
                    title = "İribaştan Kurbağaya Dönüşüm ve Yavru Bakımı",
                    description = "İribaşın kuyruğu kısalıp kaybolur, önce arka sonra ön bacakları çıkar. Kurbağa ve kelebekte yavru bakımı görülmez; kuş ve memelilerde görülür.",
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

        protected override void OnStepEntered(int index, bool instant)
        {
            EnsureBuilt();
            SetActiveStage(index);
        }

        void SetActiveStage(int activeIdx)
        {
            Transform[] roots =
            {
                m_Stage1_ButterflyWheelRoot,
                m_Stage2_ChrysalisAndFlightRoot,
                m_Stage3_FrogWheelRoot,
                m_Stage4_TadpoleMorphRoot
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
            if (targetStage == 3)
            {
                float subT = Mathf.Clamp01((normalizedTime - 0.75f) / 0.25f);
                ApplyTadpoleToFrogMorph(subT);
            }
        }

        protected override void Update()
        {
            base.Update();
            if (!IsShown || !m_Built) return;
            float dt = Time.deltaTime;
            float t = Time.time;

            // Evre 1: Kelebek çarkındaki PBR Hükümdar Kelebeği ve PBR Tırtıl canlı hareketi
            if (m_Stage1_ButterflyWheelRoot != null && m_Stage1_ButterflyWheelRoot.gameObject.activeSelf)
            {
                if (m_WheelButterflyRoot != null)
                {
                    float wingSpan = 0.84f + 0.16f * Mathf.Abs(Mathf.Cos(t * 9f));
                    m_WheelButterflyRoot.localScale = new Vector3(wingSpan, 1f, 1f);
                }
                if (m_WheelCaterpillarRoot != null)
                {
                    float crawl = 1f + 0.06f * Mathf.Sin(t * 5.5f);
                    m_WheelCaterpillarRoot.localScale = new Vector3(crawl, 1f / crawl, 1f);
                }
            }

            // Evre 2: Büyük PBR Hükümdar Kelebeği süzülme ve kanat çırpışı
            if (m_Stage2_ChrysalisAndFlightRoot != null && m_Stage2_ChrysalisAndFlightRoot.gameObject.activeSelf)
            {
                float speedMult = 1f;
                if (m_FlightBoostTimer >= 0f)
                {
                    m_FlightBoostTimer += dt;
                    speedMult = 2.4f;
                    if (m_FlightBoostTimer > 2.2f) m_FlightBoostTimer = -1f;
                }

                if (m_HeroButterflyRoot != null)
                {
                    float wingSpan = 0.78f + 0.22f * Mathf.Abs(Mathf.Cos(t * 8.5f * speedMult));
                    m_HeroButterflyRoot.localScale = new Vector3(wingSpan, 1f, 1f);
                    m_HeroButterflyRoot.localPosition = new Vector3(
                        0.034f + Mathf.Sin(t * 1.8f) * 0.005f,
                        0.074f + Mathf.Sin(t * 3.2f) * 0.007f,
                        0f);
                }
            }

            // Evre 3: Kurbağa döngüsünde yüzen PBR İribaş salınımı ve zıplayan PBR Ağaç Kurbağası
            if (m_Stage3_FrogWheelRoot != null && m_Stage3_FrogWheelRoot.gameObject.activeSelf)
            {
                if (m_SwimmingLarva != null)
                    m_SwimmingLarva.localRotation = Quaternion.Euler(0f, Mathf.Sin(t * 10f) * 12f, 0f);
                if (m_SwimmingTadpole != null)
                    m_SwimmingTadpole.localRotation = Quaternion.Euler(0f, 12f + Mathf.Sin(t * 8f) * 11f, 0f);

                if (m_JumpingAdultFrog != null)
                {
                    float jumpY = 0f;
                    if (m_FrogJumpTimer >= 0f)
                    {
                        m_FrogJumpTimer += dt * 2.2f;
                        if (m_FrogJumpTimer >= 1f) m_FrogJumpTimer = -1f;
                        else jumpY = Mathf.Sin(m_FrogJumpTimer * Mathf.PI) * 0.028f;
                    }
                    else
                    {
                        jumpY = Mathf.Max(0f, Mathf.Sin(t * 2.6f)) * 0.006f;
                    }
                    Vector3 p = m_JumpingAdultFrog.localPosition;
                    m_JumpingAdultFrog.localPosition = new Vector3(p.x, 0.024f + jumpY, p.z);
                }
            }

            // Evre 4: İribaştan Kurbağaya PBR Dönüşüm Sahnesi canlılığı
            if (m_Stage4_TadpoleMorphRoot != null && m_Stage4_TadpoleMorphRoot.gameObject.activeSelf)
            {
                if (m_Stage4TadpoleModel != null)
                    m_Stage4TadpoleModel.localRotation = Quaternion.Euler(0f, 90f + Mathf.Sin(t * 7.5f) * 10f, 0f);

                if (m_Stage4HeroFrogModel != null)
                {
                    float hopY = 0f;
                    if (m_Stage4FrogHopTimer >= 0f)
                    {
                        m_Stage4FrogHopTimer += dt * 2.2f;
                        if (m_Stage4FrogHopTimer >= 1f) m_Stage4FrogHopTimer = -1f;
                        else hopY = Mathf.Sin(m_Stage4FrogHopTimer * Mathf.PI) * 0.026f;
                    }
                    Vector3 hp = m_Stage4HeroFrogModel.localPosition;
                    m_Stage4HeroFrogModel.localPosition = new Vector3(hp.x, 0.018f + hopY, hp.z);
                }

                if (!IsPlaying && !IsUserScrubbing)
                {
                    float morphT = Mathf.SmoothStep(0f, 1f, Mathf.PingPong(t * 0.38f, 1f));
                    ApplyTadpoleToFrogMorph(morphT);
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

            BuildStage1_ButterflyWheel();
            BuildStage2_ChrysalisAndButterfly();
            BuildStage3_FrogPondWheel();
            BuildStage4_TadpoleMorphAndCare();
        }

        // =====================================================================
        // EVRE 1: KELEBEĞİN BAŞKALAŞIM DÖNGÜSÜ (KİTAP S. 98 ETKİNLİK İSTASYONU-13)
        // =====================================================================

        void BuildStage1_ButterflyWheel()
        {
            m_Stage1_ButterflyWheelRoot = new GameObject("Stage1_ButterflyWheel").transform;
            m_Stage1_ButterflyWheelRoot.SetParent(transform, false);

            var callouts = m_Stage1_ButterflyWheelRoot.gameObject.AddComponent<ARCalloutSystem>();

            // Dairesel Başkalaşım Akış Halkası
            float radius = 0.044f;
            int ptsCount = 44;
            var ringPts = new Vector3[ptsCount];
            for (int i = 0; i < ptsCount; i++)
            {
                float a = (i / (float)(ptsCount - 1)) * Mathf.PI * 2f;
                ringPts[i] = new Vector3(Mathf.Sin(a) * radius, 0.020f, -Mathf.Cos(a) * radius);
            }
            var flowMat = CreateImpulseMaterial(new Color(1.00f, 0.68f, 0.18f), false, 6f, 1.8f);
            CreateFlowLine("ButterflyCycleRing", m_Stage1_ButterflyWheelRoot, ringPts, 0.0030f, flowMat);

            var leafMat = CreateOrganicMaterial(new Color(0.22f, 0.74f, 0.28f), new Color(0.55f, 0.95f, 0.42f), 0.58f, Color.green);
            var eggMat = CreateOrganicMaterial(new Color(0.96f, 0.96f, 0.88f), Color.white, 0.78f, Color.yellow);
            var twigMat = CreateOrganicMaterial(new Color(0.42f, 0.26f, 0.14f), new Color(0.62f, 0.38f, 0.20f), 0.42f, Color.yellow);
            var pupaMat = CreateOrganicMaterial(new Color(0.45f, 0.85f, 0.32f), new Color(0.75f, 0.98f, 0.48f), 0.68f, Color.green);
            var sph = BuildSphereMesh(1f, 14, 10);
            var leafMesh = BuildLeafBladeMesh("HostLeaf", 0.032f, 0.018f, 12, 8);

            // İstasyon 1 (Sağ Üst): Yaprak Üstünde Yumurtalar
            var eggNode = new GameObject("Node1_EggsOnLeaf").transform;
            eggNode.SetParent(m_Stage1_ButterflyWheelRoot, false);
            eggNode.localPosition = new Vector3(0.038f, 0.030f, 0.014f);
            var hostLeaf = CreateMeshObject("Leaf", eggNode, leafMesh, leafMat);
            hostLeaf.transform.localRotation = Quaternion.Euler(-10f, 90f, 0f);
            for (int e = 0; e < 3; e++)
            {
                var egg = CreateMeshObject($"Egg_{e}", eggNode, sph, eggMat);
                egg.transform.localPosition = new Vector3(0.012f + e * 0.0045f, 0.005f, (e - 1) * 0.003f);
                egg.transform.localScale = new Vector3(0.0038f, 0.0046f, 0.0038f);
            }

            // İstasyon 2 (Sağ Alt): Dal Üstünde Tırtıl (Larva)
            var larvaNode = new GameObject("Node2_Caterpillar").transform;
            larvaNode.SetParent(m_Stage1_ButterflyWheelRoot, false);
            larvaNode.localPosition = new Vector3(0.028f, 0.024f, -0.033f);
            BuildCaterpillarOnTwig(larvaNode, twigMat, sph);

            // İstasyon 3 (Sol Alt): Dalda Asılı Pupa (Koza — AI_Chrysalis Hükümdar Kelebeği Kozası!)
            var pupaNode = new GameObject("Node3_PupaChrysalis").transform;
            pupaNode.SetParent(m_Stage1_ButterflyWheelRoot, false);
            pupaNode.localPosition = new Vector3(-0.028f, 0.040f, -0.033f);
            var branchPts = new Vector3[] { new(-0.016f, 0.014f, 0f), new(0.016f, 0.016f, 0f) };
            CreateMeshObject("PupaTwig", pupaNode, BuildTubeMesh(branchPts, 0.0024f, 8), twigMat);
            var pupaMesh = BuildDeformedSphereMesh("Chrysalis", 16, 14, (dir, u, v) =>
            {
                float taper = Mathf.Sin(v * Mathf.PI);
                return new Vector3(dir.x * 0.0075f * taper, dir.y * 0.015f, dir.z * 0.0075f * taper);
            });
            if (ARStudioModelLibrary.SpawnSketchfabPBR("AI_Chrysalis", pupaNode, new Vector3(0f, -0.002f, 0f), Quaternion.Euler(0f, 180f, 0f), 0.032f) == null)
            {
                var pupaGo = CreateMeshObject("ChrysalisPod", pupaNode, pupaMesh, pupaMat);
                pupaGo.transform.localPosition = new Vector3(0f, -0.002f, 0f);
            }

            // İstasyon 4 (Sol Üst): Kozadan Çıkan Genç Kelebek
            var emergeNode = new GameObject("Node4_EmergingPupa").transform;
            emergeNode.SetParent(m_Stage1_ButterflyWheelRoot, false);
            emergeNode.localPosition = new Vector3(-0.038f, 0.044f, 0.014f);
            CreateMeshObject("EmergeTwig", emergeNode, BuildTubeMesh(branchPts, 0.0024f, 8), twigMat);
            if (ARStudioModelLibrary.SpawnSketchfabPBR("AI_Chrysalis", emergeNode, new Vector3(0f, 0.001f, 0f), Quaternion.Euler(0f, 180f, 0f), 0.028f) == null)
            {
                var openPupaMat = CreateHologramMaterial(new Color(0.55f, 0.95f, 0.45f), 0.25f, 2.0f);
                var openPod = CreateMeshObject("OpenPod", emergeNode, pupaMesh, openPupaMat);
                openPod.transform.localPosition = new Vector3(0f, -0.002f, 0f);
            }
            ARStudioModelLibrary.SpawnSketchfabPBR("SF_Butterfly", emergeNode, new Vector3(0f, -0.014f, -0.004f), Quaternion.Euler(-75f, 180f, 0f), 0.028f);

            // İstasyon 5 (Üst Merkez): Gerçek PBR Hükümdar Kelebeği (Monarch Butterfly)
            var pbrBfly = ARStudioModelLibrary.SpawnSketchfabPBR(
                "SF_Butterfly", m_Stage1_ButterflyWheelRoot,
                new Vector3(0f, 0.068f, 0.028f), Quaternion.Euler(-65f, 180f, 0f), 0.062f);
            if (pbrBfly != null)
            {
                m_WheelButterflyRoot = pbrBfly.transform;
            }
            else
            {
                Transform wL, wR;
                m_WheelButterflyRoot = BuildMonarchButterfly("Node5_AdultButterfly", m_Stage1_ButterflyWheelRoot, 0.72f, out wL, out wR);
                m_WheelButterflyRoot.localPosition = new Vector3(0f, 0.066f, 0.032f);
                m_WheelButterflyRoot.localRotation = Quaternion.Euler(28f, 180f, 0f);
            }

            // Callout Kartları (Kitap S. 98'deki boşlukların tam cevapları)
            callouts.AddPin(m_Stage1_ButterflyWheelRoot,
                new Vector3(0.038f, 0.036f, 0.014f),
                new Vector3(0.038f, 0.042f, 0f),
                "1. Yumurta",
                "Dişi kelebek döllenmiş yumurtalarını bitki yapraklarının üzerine bırakır.",
                new Color(0.95f, 0.95f, 0.55f));

            callouts.AddPin(m_Stage1_ButterflyWheelRoot,
                new Vector3(0.028f, 0.030f, -0.033f),
                new Vector3(0.042f, 0.026f, 0f),
                "2. Tırtıl (Larva)",
                "Yumurtadan çıkan kurtçuk şeklindeki larvaya tırtıl denir; yapraklarla beslenerek hızla büyür.",
                new Color(0.45f, 0.96f, 0.42f));

            callouts.AddPin(m_Stage1_ButterflyWheelRoot,
                new Vector3(-0.028f, 0.040f, -0.033f),
                new Vector3(-0.042f, 0.026f, 0f),
                "3. Pupa (Koza)",
                "Gelişimini sürdüren tırtıl, salgıladığı ipliklerle etrafına koza örer ve pupa evresine geçer.",
                new Color(0.32f, 0.92f, 0.72f));

            callouts.AddPin(m_Stage1_ButterflyWheelRoot,
                new Vector3(0f, 0.070f, 0.030f),
                new Vector3(0f, 0.044f, 0f),
                "4. Yetişkin Kelebek",
                "Pupa içinde başkalaşımını tamamlayan canlı, kozayı yırtarak kanatlı yetişkin kelebek olarak çıkar.",
                new Color(1.00f, 0.58f, 0.18f));
        }

        void BuildCaterpillarOnTwig(Transform parent, Material twigMat, Mesh sph)
        {
            var twigPts = new Vector3[] { new(-0.022f, 0f, 0f), new(0f, 0.002f, 0f), new(0.022f, -0.002f, 0f) };
            CreateMeshObject("Twig", parent, BuildTubeMesh(twigPts, 0.0025f, 8), twigMat);

            var pbrCat = ARStudioModelLibrary.SpawnSketchfabPBR(
                "SF_Caterpillar", parent,
                new Vector3(0f, 0.009f, 0f), Quaternion.Euler(0f, 180f, 90f), 0.040f);
            if (pbrCat != null)
            {
                m_WheelCaterpillarRoot = pbrCat.transform;
                return;
            }

            var greenSegMat = CreateOrganicMaterial(new Color(0.32f, 0.82f, 0.25f), new Color(0.65f, 0.98f, 0.42f), 0.55f, Color.green);
            for (int i = 0; i < 5; i++)
            {
                var seg = CreateMeshObject($"CaterpillarSeg_{i}", parent, sph, greenSegMat);
                seg.transform.localPosition = new Vector3(-0.010f + i * 0.005f, 0.005f, 0f);
                seg.transform.localScale = Vector3.one * 0.0055f;
            }
        }

        // =====================================================================
        // EVRE 2: PUPA (KOZA) X-RAY KESİTİ VE HÜKÜMDAR KELEBEĞİ
        // =====================================================================

        void BuildStage2_ChrysalisAndButterfly()
        {
            m_Stage2_ChrysalisAndFlightRoot = new GameObject("Stage2_ChrysalisAndFlight").transform;
            m_Stage2_ChrysalisAndFlightRoot.SetParent(transform, false);

            var callouts = m_Stage2_ChrysalisAndFlightRoot.gameObject.AddComponent<ARCalloutSystem>();

            var twigMat = CreateOrganicMaterial(new Color(0.42f, 0.26f, 0.14f), new Color(0.62f, 0.38f, 0.20f), 0.45f, Color.yellow);
            var pupaXRayMat = CreateHologramMaterial(new Color(0.38f, 0.98f, 0.58f), 0.22f, 2.4f);

            // Sol Taraf: Dalda Asılı Büyük X-Ray Pupa (İçinde katlanmış turuncu kanatlar görünür)
            var pupaGroup = new GameObject("XRayChrysalisGroup").transform;
            pupaGroup.SetParent(m_Stage2_ChrysalisAndFlightRoot, false);
            pupaGroup.localPosition = new Vector3(-0.036f, 0.078f, 0f);

            var branchPts = new Vector3[] { new(-0.032f, 0.028f, 0f), new(0.028f, 0.030f, 0f) };
            CreateMeshObject("Branch", pupaGroup, BuildTubeMesh(branchPts, 0.0035f, 10), twigMat);

            // Dış görünüm: Gerçek Altın Benekli Yeşim Koza (AI_Chrysalis) + Yanında X-Ray İç Kesit Koza!
            ARStudioModelLibrary.SpawnSketchfabPBR("AI_Chrysalis", pupaGroup, new Vector3(-0.018f, -0.002f, 0f), Quaternion.Euler(0f, 180f, 0f), 0.054f);

            var chrysalisMesh = BuildDeformedSphereMesh("XRayChrysalisMesh", 22, 18, (dir, u, v) =>
            {
                float profile = Mathf.Sin(v * Mathf.PI);
                return new Vector3(dir.x * 0.014f * profile, dir.y * 0.026f, dir.z * 0.014f * profile);
            });
            var xrayShell = CreateMeshObject("ChrysalisOuterShell", pupaGroup, chrysalisMesh, pupaXRayMat);
            xrayShell.transform.localPosition = new Vector3(0.014f, -0.002f, 0f);

            // X-Ray Koza içindeki gelişen PBR kelebek
            var innerPbr = ARStudioModelLibrary.SpawnSketchfabPBR(
                "SF_Butterfly", pupaGroup,
                new Vector3(0.014f, -0.002f, 0f), Quaternion.Euler(-80f, 180f, 0f), 0.032f);
            if (innerPbr == null)
            {
                Transform dummyL, dummyR;
                var innerBfly = BuildMonarchButterfly("DevelopingButterfly", pupaGroup, 0.48f, out dummyL, out dummyR);
                innerBfly.localPosition = new Vector3(0f, -0.002f, 0f);
                innerBfly.localRotation = Quaternion.Euler(90f, 0f, 0f);
            }

            // Sağ Taraf: Uçan Büyük PBR Hükümdar Kelebeği (Dokunulabilir!)
            var heroPbr = ARStudioModelLibrary.SpawnSketchfabPBR(
                "SF_Butterfly", m_Stage2_ChrysalisAndFlightRoot,
                new Vector3(0.034f, 0.074f, 0f), Quaternion.Euler(-65f, 180f, 0f), 0.092f, false, true);
            if (heroPbr != null)
            {
                m_HeroButterflyRoot = heroPbr.transform;
            }
            else
            {
                Transform wL, wR;
                m_HeroButterflyRoot = BuildMonarchButterfly("HeroMonarchButterfly", m_Stage2_ChrysalisAndFlightRoot, 1.18f, out wL, out wR);
                m_HeroButterflyRoot.localPosition = new Vector3(0.034f, 0.074f, 0f);
                m_HeroButterflyRoot.localRotation = Quaternion.Euler(-52f, 180f, 0f);
                var col = m_HeroButterflyRoot.gameObject.AddComponent<SphereCollider>();
                col.radius = 0.035f;
            }
            var tap = m_HeroButterflyRoot.gameObject.AddComponent<TapProxy>();
            tap.onTap = () => m_FlightBoostTimer = 0f;

            callouts.AddPin(m_Stage2_ChrysalisAndFlightRoot,
                new Vector3(-0.036f, 0.078f, 0f),
                new Vector3(-0.040f, 0.042f, 0f),
                "Pupa İçinde Yeniden Yapılanma",
                "Koza içinde hareketsiz görünen pupada tırtılın dokuları tamamen değişerek kanat, bacak ve antenler gelişir.",
                new Color(0.35f, 0.98f, 0.62f));

            callouts.AddPin(m_Stage2_ChrysalisAndFlightRoot,
                new Vector3(0.032f, 0.075f, 0f),
                new Vector3(0.042f, 0.045f, 0f),
                "Ata Canlıya Benzerlik",
                "Yumurtadan çıktığında ata canlıya hiç benzemeyen tırtıl, başkalaşım sonunda kelebeğe benzer hâle gelir.",
                new Color(1.00f, 0.58f, 0.18f));
        }

        // =====================================================================
        // EVRE 3: KURBAĞADA BAŞKALAŞIM DÖNGÜSÜ (KİTAP S. 101 GÖRSEL 3.1.12)
        // =====================================================================

        void BuildStage3_FrogPondWheel()
        {
            m_Stage3_FrogWheelRoot = new GameObject("Stage3_FrogPondWheel").transform;
            m_Stage3_FrogWheelRoot.SetParent(transform, false);

            var callouts = m_Stage3_FrogWheelRoot.gameObject.AddComponent<ARCalloutSystem>();

            float radius = 0.044f;
            int ptsCount = 44;
            var ringPts = new Vector3[ptsCount];
            for (int i = 0; i < ptsCount; i++)
            {
                float a = (i / (float)(ptsCount - 1)) * Mathf.PI * 2f;
                ringPts[i] = new Vector3(Mathf.Sin(a) * radius, 0.024f, -Mathf.Cos(a) * radius);
            }
            var flowMat = CreateImpulseMaterial(new Color(0.35f, 0.95f, 0.52f), false, 6f, 1.8f);
            CreateFlowLine("FrogCycleRing", m_Stage3_FrogWheelRoot, ringPts, 0.0030f, flowMat);

            var sph = BuildSphereMesh(1f, 14, 10);
            var jellyMat = CreateHologramMaterial(new Color(0.75f, 0.94f, 1.00f), 0.32f, 2.0f);
            var darkNucleusMat = CreateOrganicMaterial(new Color(0.12f, 0.12f, 0.14f), new Color(0.28f, 0.28f, 0.32f), 0.75f, Color.white);
            var tadpoleMat = CreateOrganicMaterial(new Color(0.34f, 0.42f, 0.22f), new Color(0.55f, 0.68f, 0.34f), 0.65f, Color.green);
            var frogMat = CreateOrganicMaterial(new Color(0.26f, 0.68f, 0.24f), new Color(0.55f, 0.92f, 0.38f), 0.65f, Color.green);

            // 1. Döllenmiş Yumurta (Sağ Üst — Suya bırakılan jelatinli yumurta kümesi)
            var eggCluster = new GameObject("Frog1_FertilizedEggs").transform;
            eggCluster.SetParent(m_Stage3_FrogWheelRoot, false);
            eggCluster.localPosition = new Vector3(0.036f, 0.028f, 0.024f);
            for (int i = 0; i < 4; i++)
            {
                Vector3 off = new Vector3((i % 2 - 0.5f) * 0.009f, (i / 2) * 0.006f, (i % 2) * 0.004f);
                var jelly = CreateMeshObject($"EggJelly_{i}", eggCluster, sph, jellyMat);
                jelly.transform.localPosition = off;
                jelly.transform.localScale = Vector3.one * 0.0082f;
                var core = CreateMeshObject($"EggCore_{i}", eggCluster, sph, darkNucleusMat);
                core.transform.localPosition = off;
                core.transform.localScale = Vector3.one * 0.0036f;
            }

            // 2. Larva (Üst Merkez — Yumurtadan yeni çıkmış küçük balığa benzer larva)
            m_SwimmingLarva = Build3DTadpole("Frog2_Larva", m_Stage3_FrogWheelRoot, tadpoleMat, 0.72f, false, false);
            m_SwimmingLarva.localPosition = new Vector3(0.002f, 0.032f, 0.039f);

            // 3. İribaş (Sol Üst — Büyümüş gövdeli, uzun yüzgeç kuyruklu PBR İribaş)
            m_SwimmingTadpole = Build3DTadpole("Frog3_Tadpole", m_Stage3_FrogWheelRoot, tadpoleMat, 1.08f, false, false);
            m_SwimmingTadpole.localPosition = new Vector3(-0.038f, 0.032f, 0.014f);

            // 4. Erginleşen Kuyruklu Yavru Kurbağa (Sol Alt — AI_Froglet: 4 Bacaklı + Kuyruklu!)
            var youngFrog = Build3DFrog("Frog4_YoungFrog", m_Stage3_FrogWheelRoot, frogMat, 0.92f, true);
            youngFrog.localPosition = new Vector3(-0.029f, 0.020f, -0.030f);
            youngFrog.localRotation = Quaternion.Euler(0f, 15f, 0f);

            // 5. Yetişkin Yeşil Gölet Kurbağası (Sağ Alt — AI_PondFrog)
            m_JumpingAdultFrog = Build3DFrog("Frog5_AdultFrog", m_Stage3_FrogWheelRoot, frogMat, 1.15f, false);
            m_JumpingAdultFrog.localPosition = new Vector3(0.028f, 0.023f, -0.029f);
            m_JumpingAdultFrog.localRotation = Quaternion.Euler(0f, -15f, 0f);

            var col = m_JumpingAdultFrog.gameObject.AddComponent<SphereCollider>();
            col.radius = 0.026f;
            var tap = m_JumpingAdultFrog.gameObject.AddComponent<TapProxy>();
            tap.onTap = () => m_FrogJumpTimer = 0f;

            // Callout Kartları (Kitap S. 101 Görsel 3.1.12 etiketleriyle birebir)
            callouts.AddPin(m_Stage3_FrogWheelRoot,
                new Vector3(0.036f, 0.032f, 0.024f),
                new Vector3(0.040f, 0.046f, 0f),
                "1. Döllenmiş Yumurta",
                "Kurbağaların yaşam döngüsü yumurtalarını suya bırakması ve spermlerle dış döllenmesiyle başlar.",
                new Color(0.45f, 0.88f, 1.00f));

            callouts.AddPin(m_Stage3_FrogWheelRoot,
                new Vector3(0.004f, 0.034f, 0.042f),
                new Vector3(0.000f, 0.062f, 0f),
                "2. Larva",
                "Döllenmiş yumurtalardan çıkan larvalar başlangıçta balığa benzer ve suda solungaçlarıyla nefes alır.",
                new Color(0.62f, 0.95f, 0.45f));

            callouts.AddPin(m_Stage3_FrogWheelRoot,
                new Vector3(-0.039f, 0.034f, 0.016f),
                new Vector3(-0.040f, 0.046f, 0f),
                "3. İribaş",
                "Larvaların biraz büyümüş hâline iribaş adı verilir; zamanla arka ve ön bacakları çıkmaya başlar.",
                new Color(0.98f, 0.82f, 0.25f));

            callouts.AddPin(m_Stage3_FrogWheelRoot,
                new Vector3(0.028f, 0.036f, -0.030f),
                new Vector3(0.040f, 0.036f, 0f),
                "4. Ergin / Yetişkin Kurbağa",
                "Kuyruğu kaybolur, akciğer gelişir ve dört bacaklı kurbağa hem suda hem karada yaşayabilir.",
                new Color(0.32f, 0.98f, 0.55f));
        }

        // =====================================================================
        // EVRE 4: İRİBAŞTAN KURBAĞAYA DÖNÜŞÜM VE YAVRU BAKIMI
        // =====================================================================

        void BuildStage4_TadpoleMorphAndCare()
        {
            m_Stage4_TadpoleMorphRoot = new GameObject("Stage4_TadpoleMorph").transform;
            m_Stage4_TadpoleMorphRoot.SetParent(transform, false);

            var callouts = m_Stage4_TadpoleMorphRoot.gameObject.AddComponent<ARCalloutSystem>();

            var lilyMat = CreateOrganicMaterial(new Color(0.22f, 0.68f, 0.26f), new Color(0.52f, 0.92f, 0.38f), 0.58f, Color.green);

            // Sol İribaş (Solungaç Solunumu)
            var tadPbr = ARStudioModelLibrary.SpawnSketchfabPBR(
                "SF_Tadpole", m_Stage4_TadpoleMorphRoot,
                new Vector3(-0.036f, 0.032f, 0f), Quaternion.Euler(0f, 90f, 0f), 0.050f);
            if (tadPbr != null) m_Stage4TadpoleModel = tadPbr.transform;
            else
            {
                m_Stage4TadpoleModel = Build3DTadpole("Stage4Tadpole", m_Stage4_TadpoleMorphRoot, lilyMat, 1.25f, false, false);
                m_Stage4TadpoleModel.localPosition = new Vector3(-0.036f, 0.032f, 0f);
            }

            // Orta Geçiş (Erginleşen Yavru Kurbağa — AI_Froglet: 4 Bacak + Benekli Kuyruk)
            var youngPbr = ARStudioModelLibrary.SpawnSketchfabPBR(
                "AI_Froglet", m_Stage4_TadpoleMorphRoot,
                new Vector3(-0.002f, 0.018f, 0.004f), Quaternion.Euler(0f, 185f, 0f), 0.056f, true);
            if (youngPbr != null) m_Stage4YoungFrogModel = youngPbr.transform;

            // Sağ Yetişkin Yeşil Gölet Kurbağası (AI_PondFrog — Dokununca Zıplar!)
            var heroFrog = ARStudioModelLibrary.SpawnSketchfabPBR(
                "AI_PondFrog", m_Stage4_TadpoleMorphRoot,
                new Vector3(0.035f, 0.018f, 0f), Quaternion.Euler(0f, 200f, 0f), 0.076f, true, true);
            if (heroFrog != null)
            {
                m_Stage4HeroFrogModel = heroFrog.transform;
                var tap = heroFrog.AddComponent<TapProxy>();
                tap.onTap = () => m_Stage4FrogHopTimer = 0f;
            }

            // İribaş -> Yavru -> Yetişkin Başkalaşım Akış Hattı
            var morphFlowMat = CreateImpulseMaterial(new Color(0.32f, 0.96f, 0.58f), false, 5f, 2.0f);
            var morphArc = new Vector3[]
            {
                new(-0.036f, 0.022f, -0.012f),
                new(-0.002f, 0.024f, -0.014f),
                new( 0.035f, 0.022f, -0.012f)
            };
            CreateFlowLine("MetamorphosisArrow", m_Stage4_TadpoleMorphRoot, morphArc, 0.0032f, morphFlowMat);

            callouts.AddPin(m_Stage4_TadpoleMorphRoot,
                new Vector3(-0.036f, 0.038f, 0f),
                new Vector3(-0.046f, 0.052f, 0f),
                "1. İribaş (Solungaç & Kuyruk)",
                "Suda yaşayan iribaş solungaçlarıyla nefes alır; gelişirken uzun yüzgeçli kuyruğu küçülerek kaybolur.",
                new Color(1.00f, 0.78f, 0.25f));

            callouts.AddPin(m_Stage4_TadpoleMorphRoot,
                new Vector3(0.035f, 0.050f, 0f),
                new Vector3(0.046f, 0.050f, 0f),
                "2. Yetişkin Kurbağa (Akciğer)",
                "Önce arka, sonra ön bacaklar gelişir; solungaç yerine akciğer ve deri solunumu başlar (Dokun & Zıplat!).",
                new Color(0.35f, 0.98f, 0.58f));

            callouts.AddPin(m_Stage4_TadpoleMorphRoot,
                new Vector3(-0.002f, 0.044f, 0.004f),
                new Vector3(0f, 0.066f, 0f),
                "Yavru Bakımı Görülmez!",
                "Kurbağa, kelebek, balık ve sürüngenlerde yavru bakımı görülmez; kuşlar ve memeliler ise yavrularını besleyip korur.",
                new Color(0.32f, 0.88f, 1.00f));

            ApplyTadpoleToFrogMorph(0.75f);
        }

        void ApplyTadpoleToFrogMorph(float t)
        {
            if (m_Stage4YoungFrogModel != null)
            {
                float s = Mathf.Lerp(0.88f, 1.08f, Mathf.Sin(t * Mathf.PI));
                m_Stage4YoungFrogModel.localScale = Vector3.one * s;
            }
        }

        // =====================================================================
        // PROSEDÜREL 3D KELEBEK, İRİBAŞ VE KURBAĞA MODEL ÜRETİCİLERİ
        // =====================================================================

        Transform BuildMonarchButterfly(string name, Transform parent, float scale, out Transform wingL, out Transform wingR)
        {
            var root = new GameObject(name).transform;
            root.SetParent(parent, false);
            root.localScale = Vector3.one * scale;

            var bodyMat = CreateOrganicMaterial(new Color(0.14f, 0.12f, 0.10f), new Color(0.30f, 0.25f, 0.20f), 0.5f, Color.white);
            var orangeWingMat = CreateOrganicMaterial(new Color(1.00f, 0.48f, 0.08f), new Color(1.00f, 0.78f, 0.22f), 0.68f, Color.yellow);
            var blackRimMat = CreateOrganicMaterial(new Color(0.12f, 0.10f, 0.08f), new Color(0.25f, 0.20f, 0.15f), 0.55f, Color.yellow);

            var sph = BuildSphereMesh(1f, 12, 10);
            var body = ARStudioModelLibrary.SpawnFitted("BotanyExtraPack", "HoneyBeeBody", root, Vector3.zero, Quaternion.identity, 0.026f, bodyMat)
                ?? CreateMeshObject("ButterflyBody", root, sph, bodyMat);
            if (body.name == "ButterflyBody") body.transform.localScale = new Vector3(0.0042f, 0.0042f, 0.022f);

            wingL = new GameObject("WingPivot_L").transform;
            wingL.SetParent(root, false);
            wingR = new GameObject("WingPivot_R").transform;
            wingR.SetParent(root, false);

            var realWingR = ARStudioModelLibrary.SpawnFitted("BotanyExtraPack", "ButterflyWing", wingR, new Vector3(0.017f, 0f, 0f), Quaternion.identity, 0.040f, orangeWingMat);
            var realWingL = ARStudioModelLibrary.SpawnFitted("BotanyExtraPack", "ButterflyWing", wingL, new Vector3(-0.017f, 0f, 0f), Quaternion.Euler(0f, 0f, 180f), 0.040f, orangeWingMat);
            for (int side = -1; side <= 1; side += 2)
            {
                var antPts = new Vector3[]
                {
                    new(side * 0.0018f, 0.002f, 0.010f),
                    new(side * 0.0055f, 0.006f, 0.018f),
                    new(side * 0.0085f, 0.009f, 0.023f)
                };
                CreateMeshObject($"Antenna_{side}", root, BuildTubeMesh(antPts, 0.0007f, 6), blackRimMat);
            }
            if (realWingL != null && realWingR != null)
                return root;

            var foreWingMesh = BuildLeafBladeMesh("ForeWing", 0.028f, 0.018f, 12, 8);
            var hindWingMesh = BuildLeafBladeMesh("HindWing", 0.020f, 0.015f, 10, 8);
            var fwL = CreateMeshObject("ForeWing_L", wingL, foreWingMesh, orangeWingMat);
            fwL.transform.localRotation = Quaternion.Euler(0f, -68f, 0f);
            var hwL = CreateMeshObject("HindWing_L", wingL, hindWingMesh, orangeWingMat);
            hwL.transform.localRotation = Quaternion.Euler(0f, -112f, 0f);
            var fwR = CreateMeshObject("ForeWing_R", wingR, foreWingMesh, orangeWingMat);
            fwR.transform.localRotation = Quaternion.Euler(0f, 68f, 0f);
            var hwR = CreateMeshObject("HindWing_R", wingR, hindWingMesh, orangeWingMat);
            hwR.transform.localRotation = Quaternion.Euler(0f, 112f, 0f);
            return root;
        }

        Transform Build3DTadpole(string name, Transform parent, Material mat, float scale, bool hasBackBuds, bool hasFrontLegs)
        {
            var root = new GameObject(name).transform;
            root.SetParent(parent, false);
            root.localScale = Vector3.one * scale;

            var pbrTad = ARStudioModelLibrary.SpawnSketchfabPBR(
                "SF_Tadpole", root, Vector3.zero, Quaternion.Euler(0f, 90f, 0f), 0.038f);
            if (pbrTad != null)
                return root;

            var realTad = ARStudioModelLibrary.SpawnFitted("BotanyExtraPack", "Tadpole", root, Vector3.zero, Quaternion.Euler(0f, 180f, 0f), 0.034f, mat);
            if (realTad == null)
            {
                var sph = BuildSphereMesh(1f, 14, 10);
                var head = CreateMeshObject("HeadBody", root, sph, mat);
                head.transform.localScale = new Vector3(0.011f, 0.009f, 0.015f);
            }
            return root;
        }

        Transform Build3DFrog(string name, Transform parent, Material mat, float scale, bool hasShortTail)
        {
            var root = new GameObject(name).transform;
            root.SetParent(parent, false);
            root.localScale = Vector3.one * scale;

            string modelKey = hasShortTail ? "AI_Froglet" : "AI_PondFrog";
            float yaw = hasShortTail ? 185f : 198f;
            float sizeM = hasShortTail ? 0.050f : 0.048f;
            var pbrFrog = ARStudioModelLibrary.SpawnSketchfabPBR(
                modelKey, root, Vector3.zero, Quaternion.Euler(0f, yaw, 0f), sizeM, true);
            if (pbrFrog != null)
                return root;

            var sph = BuildSphereMesh(1f, 16, 12);
            var body = CreateMeshObject("FrogBody", root, sph, mat);
            body.transform.localScale = new Vector3(0.016f, 0.012f, 0.020f);
            return root;
        }

        // =====================================================================
        // GENEL MESH VE MATERYAL YARDIMCILARI
        // =====================================================================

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
                float halfW = 0.5f * maxWidth * Mathf.Sin(Mathf.Pow(v, 0.68f) * Mathf.PI);
                float zPos = v * length;
                float yArc = Mathf.Sin(v * Mathf.PI * 0.85f) * (length * 0.16f);

                for (int x = 0; x <= widSegs; x++)
                {
                    float u = x / (float)widSegs;
                    float s = (u - 0.5f) * 2f;
                    verts[vi] = new Vector3(s * halfW, yArc, zPos);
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
