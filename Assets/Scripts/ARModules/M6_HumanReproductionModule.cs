using System;
using System.Collections.Generic;
using UnityEngine;

namespace MuzafferHoca.AR
{
    /// <summary>
    /// Modül 6 — İnsanda Üreme, Büyüme ve Gelişme: Üreme Organları ve "Zigottan Bebeğe" Yolculuk
    /// Kitap Sayfaları: S. 104 (PDF 27, Görsel 3.1.21–23) ve S. 105 (PDF 28, Etkinlik İstasyonu-17)
    ///
    /// 4 Anlatım Evresi + 0..1 Timeline + Dokunmatik Etkileşim:
    ///  1. Erkek Üreme Yapı ve Organları (0.00–0.25): Testis, Sperm Kanalı, Salgı Bezi ve Penis (Görsel 3.1.22 şeması)
    ///  2. Dişi Üreme Yapı ve Organları (0.25–0.50): Yumurtalık, Yumurta Kanalı (Döllenme Yeri), Döl Yatağı ve Vajina (Görsel 3.1.23 şeması)
    ///  3. Eşey Hücreleri ve Döllenme (0.50–0.75): Yumurta hücresi ve kamçılı Sperm hücrelerinin birleşerek Zigotu oluşturması (Görsel 3.1.21)
    ///  4. Zigottan Bebeğe Yaşam Döngüsü (0.75–1.00): Sperm + Yumurta -> Zigot (2-4-8 Hücre Bölünmesi) -> Embriyo -> Fetüs -> Bebek (Etkinlik İstasyonu-17)
    /// </summary>
    public class M6_HumanReproductionModule : ARModuleBase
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
        static readonly int s_PulseCountId     = Shader.PropertyToID("_PulseCount");
        static readonly int s_SpeedId          = Shader.PropertyToID("_Speed");

        // 4 Alt Sahne Kökü
        Transform m_Stage1_MaleSystemRoot;
        Transform m_Stage2_FemaleSystemRoot;
        Transform m_Stage3_FertilizationRoot;
        Transform m_Stage4_ZygoteToBabyRoot;

        // Evre 1 & 2: Dokunulabilir organ grupları
        readonly List<OrganNode> m_MaleOrgans = new();
        readonly List<OrganNode> m_FemaleOrgans = new();
        int m_SelectedMaleOrgan = -1;
        int m_SelectedFemaleOrgan = -1;

        // Evre 3: Döllenme (Yumurta + Yüzerek yaklaşan Spermler + Zigot ışıması)
        Transform m_EggCellGroup;
        Transform m_LeadSperm;
        readonly List<Transform> m_SwimmingSperms = new();
        Transform m_FusionFlashSphere;

        // Evre 4: Zigottan Bebeğe (Etkinlik İstasyonu-17)
        Transform m_EmbryoHeartOrb;
        Transform m_DividingZygoteCluster;

        bool m_Built;

        sealed class OrganNode
        {
            public int index;
            public readonly List<MeshRenderer> renderers = new();
            public ARCalloutPin pin;
        }

        sealed class OrganTapProxy : MonoBehaviour, IARTappable
        {
            public bool isFemale;
            public int index;
            public Action<bool, int> onTap;
            public void OnARTap(RaycastHit hit) => onTap?.Invoke(isFemale, index);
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
                    title = "Erkek Üreme Yapı ve Organları (Görsel 3.1.22)",
                    description = "Testis (sperm üretir), Sperm Kanalı (spermi taşır), Salgı Bezleri (hareketi kolaylaştıran sıvı üretir) ve Penisten oluşur. Organlara dokunun!",
                    timelineStart = 0.00f
                },
                new ARModuleStep
                {
                    title = "Dişi Üreme Yapı ve Organları (Görsel 3.1.23)",
                    description = "Yumurtalık (yumurta üretir), Yumurta Kanalı (döllenmenin gerçekleştiği yer), Döl Yatağı (bebeğin geliştiği yer) ve Vajinadan oluşur.",
                    timelineStart = 0.25f
                },
                new ARModuleStep
                {
                    title = "Eşey Hücreleri ve Döllenme (Görsel 3.1.21)",
                    description = "Büyük ve hareketsiz Yumurta hücresi ile küçük, kamçılı ve hareketli Sperm hücresinin çekirdeklerinin birleşmesine döllenme denir.",
                    timelineStart = 0.50f
                },
                new ARModuleStep
                {
                    title = "Zigottan Bebeğe Gelişim Döngüsü (S. 105)",
                    description = "Döllenmiş yumurtaya Zigot denir. Zigot bölünüp gelişerek Embriyoyu, 2. aydan sonra Fetüsü ve yaklaşık 40 hafta sonunda Bebeği oluşturur.",
                    timelineStart = 0.75f
                }
            };
        }

        protected override void OnModuleShown()
        {
            EnsureStepsConfigured();
            EnsureBuilt();
            HighlightOrganList(m_MaleOrgans, -1);
            HighlightOrganList(m_FemaleOrgans, -1);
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
                m_Stage1_MaleSystemRoot,
                m_Stage2_FemaleSystemRoot,
                m_Stage3_FertilizationRoot,
                m_Stage4_ZygoteToBabyRoot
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
            if (targetStage == 2)
            {
                float subT = Mathf.Clamp01((normalizedTime - 0.50f) / 0.25f);
                UpdateFertilizationScene(subT);
            }
        }

        protected override void Update()
        {
            base.Update();
            if (!IsShown || !m_Built) return;
            float t = Time.time;

            // Evre 3: Sperm kamçısı salınımı ve döllenme animasyonu
            if (m_Stage3_FertilizationRoot != null && m_Stage3_FertilizationRoot.gameObject.activeSelf)
            {
                for (int i = 0; i < m_SwimmingSperms.Count; i++)
                {
                    var sp = m_SwimmingSperms[i];
                    if (sp == null) continue;
                    sp.localRotation = Quaternion.Euler(0f, Mathf.Sin(t * 14f + i * 1.4f) * 14f, 0f);
                }

                if (!IsPlaying && !IsUserScrubbing)
                {
                    float autoT = Mathf.Repeat(t * 0.36f, 1f);
                    UpdateFertilizationScene(autoT);
                }
            }

            // Evre 4: Embriyo kalp atışı ve zigot bölünme dönüşü
            if (m_Stage4_ZygoteToBabyRoot != null && m_Stage4_ZygoteToBabyRoot.gameObject.activeSelf)
            {
                if (m_EmbryoHeartOrb != null)
                {
                    float beat = 1f + 0.25f * Mathf.Abs(Mathf.Sin(t * 6.5f));
                    m_EmbryoHeartOrb.localScale = Vector3.one * (0.0038f * beat);
                }
                if (m_DividingZygoteCluster != null)
                {
                    m_DividingZygoteCluster.Rotate(0f, Time.deltaTime * 22f, 0f, Space.Self);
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

            BuildStage1_MaleSystem();
            BuildStage2_FemaleSystem();
            BuildStage3_Fertilization();
            BuildStage4_ZygoteToBabyCycle();
        }

        // =====================================================================
        // EVRE 1: ERKEK ÜREME YAPI VE ORGANLARI (KİTAP S. 104 GÖRSEL 3.1.22)
        // =====================================================================

        void BuildStage1_MaleSystem()
        {
            m_Stage1_MaleSystemRoot = new GameObject("Stage1_MaleSystem").transform;
            m_Stage1_MaleSystemRoot.SetParent(transform, false);

            var callouts = m_Stage1_MaleSystemRoot.gameObject.AddComponent<ARCalloutSystem>();

            for (int i = 0; i < 4; i++)
                m_MaleOrgans.Add(new OrganNode { index = i });

            // Gerçek Medikal PBR 3B Erkek Üreme Sistemi (Kitap S. 104 Görsel 3.1.22 Yan Kesit Şemasıyla Birebir!)
            var malePbr = ARStudioModelLibrary.SpawnSketchfabPBR(
                "SF_MaleRepro", m_Stage1_MaleSystemRoot,
                new Vector3(0f, 0.010f, 0f), Quaternion.Euler(0f, 180f, 0f), 0.118f, true);

            if (malePbr != null)
            {
                // 4 Organ Bölgesi İçin Hassas Dokunmatik Alanlar
                Vector3[] zoneCenters =
                {
                    new(-0.008f, 0.028f, 0f), // 0: Testis
                    new(-0.024f, 0.092f, 0f), // 1: Sperm Kanalı (Vas Deferens)
                    new( 0.018f, 0.088f, 0f), // 2: Salgı Bezleri (Seminal Vezikül & Prostat)
                    new(-0.018f, 0.055f, 0f)  // 3: Penis
                };
                float[] zoneRadii = { 0.018f, 0.020f, 0.020f, 0.020f };
                for (int z = 0; z < 4; z++)
                {
                    var touchGo = new GameObject($"MaleOrganZone_{z}");
                    touchGo.transform.SetParent(m_Stage1_MaleSystemRoot, false);
                    touchGo.transform.localPosition = zoneCenters[z];
                    var sc = touchGo.AddComponent<SphereCollider>();
                    sc.radius = zoneRadii[z];
                    var tap = touchGo.AddComponent<OrganTapProxy>();
                    tap.isFemale = false;
                    tap.index = z;
                    tap.onTap = OnOrganTapped;
                }
            }
            else
            {
                var sph = BuildSphereMesh(1f, 18, 14);
                var testisMat = CreateOrganicMaterial(new Color(0.92f, 0.52f, 0.45f), new Color(1.00f, 0.75f, 0.68f), 0.58f, new Color(0.28f, 0.90f, 1.00f));
                for (int side = -1; side <= 1; side += 2)
                {
                    var tGo = CreateMeshObject($"Testis_{side}", m_Stage1_MaleSystemRoot, sph, testisMat);
                    tGo.transform.localPosition = new Vector3(side * 0.022f, 0.026f, 0f);
                    tGo.transform.localScale = new Vector3(0.013f, 0.017f, 0.012f);
                    RegisterOrgan(false, 0, tGo, Vector3.zero, 0.014f);
                }
            }

            // Callout Kartları (Kitap S. 104 Görsel 3.1.22)
            m_MaleOrgans[0].pin = callouts.AddPin(m_Stage1_MaleSystemRoot,
                new Vector3(-0.008f, 0.026f, 0f),
                new Vector3(0.058f, 0.008f, 0f),
                "Testis (2 Adet)",
                "Erkek üreme hücresi olan sperm hücrelerinin üretildiği yerdir. Erkek bireyde iki tane bulunur.",
                new Color(0.28f, 0.90f, 1.00f));

            m_MaleOrgans[1].pin = callouts.AddPin(m_Stage1_MaleSystemRoot,
                new Vector3(-0.024f, 0.095f, 0f),
                new Vector3(-0.056f, 0.028f, 0f),
                "Sperm Kanalı",
                "Testislerde üretilen sperm hücrelerinin penise doğru iletilmesini sağlayan kanaldır.",
                new Color(1.00f, 0.84f, 0.25f));

            m_MaleOrgans[2].pin = callouts.AddPin(m_Stage1_MaleSystemRoot,
                new Vector3(0.018f, 0.088f, 0f),
                new Vector3(0.058f, 0.032f, 0f),
                "Salgı Bezleri",
                "Ürettiği özel sıvı ile sperm hücrelerinin canlı kalmasını ve hareket etmesini kolaylaştırır.",
                new Color(0.42f, 0.98f, 0.62f));

            m_MaleOrgans[3].pin = callouts.AddPin(m_Stage1_MaleSystemRoot,
                new Vector3(-0.024f, 0.052f, 0f),
                new Vector3(-0.058f, -0.008f, 0f),
                "Penis",
                "Sperm hücrelerinin ve idrarın vücut dışına atılmasını sağlayan yapıdır.",
                new Color(1.00f, 0.55f, 0.78f));
        }

        // =====================================================================
        // EVRE 2: DİŞİ ÜREME YAPI VE ORGANLARI (KİTAP S. 104 GÖRSEL 3.1.23)
        // =====================================================================

        void BuildStage2_FemaleSystem()
        {
            m_Stage2_FemaleSystemRoot = new GameObject("Stage2_FemaleSystem").transform;
            m_Stage2_FemaleSystemRoot.SetParent(transform, false);

            var callouts = m_Stage2_FemaleSystemRoot.gameObject.AddComponent<ARCalloutSystem>();

            for (int i = 0; i < 4; i++)
                m_FemaleOrgans.Add(new OrganNode { index = i });

            var sph = BuildSphereMesh(1f, 18, 14);
            var hiOvaryMat  = CreateHologramMaterial(new Color(1.00f, 0.85f, 0.25f), 0.0f, 2.2f);
            var hiTubeMat   = CreateHologramMaterial(new Color(0.32f, 0.96f, 1.00f), 0.0f, 2.2f);
            var hiUterusMat = CreateHologramMaterial(new Color(1.00f, 0.48f, 0.75f), 0.0f, 2.2f);
            var hiVaginaMat = CreateHologramMaterial(new Color(0.45f, 0.98f, 0.62f), 0.0f, 2.2f);

            // Özel Bulut Yapay Zekâ PBR 3B Dişi Üreme Sistemi Koronal Kesit Modeli (Kitap S. 104 Görsel 3.1.23 Birebir!)
            var aiFemPbr = ARStudioModelLibrary.SpawnSketchfabPBR(
                "AI_FemaleRepro",
                m_Stage2_FemaleSystemRoot,
                new Vector3(0f, 0.058f, 0f),
                Quaternion.identity,
                0.122f);

            Vector3 ovAnchor = new(0.044f, 0.068f, -0.004f);
            Vector3 ftAnchor = new(-0.040f, 0.088f, -0.004f);
            Vector3 utAnchor = new(0.002f, 0.072f, -0.006f);
            Vector3 vgAnchor = new(-0.002f, 0.024f, -0.004f);

            if (aiFemPbr != null)
            {
                // 0: Sağ & Sol Yumurtalık dokunma hedefleri
                for (int side = -1; side <= 1; side += 2)
                {
                    var ovHit = CreateMeshObject($"YumurtalikHit_{side}", m_Stage2_FemaleSystemRoot, sph, hiOvaryMat);
                    ovHit.transform.localPosition = new Vector3(side * 0.044f, 0.068f, -0.005f);
                    ovHit.transform.localScale = new Vector3(0.015f, 0.011f, 0.012f);
                    RegisterOrgan(true, 0, ovHit, Vector3.zero, 1.15f);
                }

                // 1: Sağ & Sol Yumurta Kanalı (Fallop Tüpü) dokunma hedefleri
                for (int side = -1; side <= 1; side += 2)
                {
                    var ftHit = CreateMeshObject($"YumurtaKanaliHit_{side}", m_Stage2_FemaleSystemRoot, sph, hiTubeMat);
                    ftHit.transform.localPosition = new Vector3(side * 0.038f, 0.088f, -0.005f);
                    ftHit.transform.localScale = new Vector3(0.018f, 0.011f, 0.012f);
                    RegisterOrgan(true, 1, ftHit, Vector3.zero, 1.15f);
                }

                // 2: Döl Yatağı (Rahim) koronal iç boşluk dokunma hedefi
                var utHit = CreateMeshObject("DolYatagiHit", m_Stage2_FemaleSystemRoot, sph, hiUterusMat);
                utHit.transform.localPosition = utAnchor;
                utHit.transform.localScale = new Vector3(0.022f, 0.024f, 0.014f);
                RegisterOrgan(true, 2, utHit, Vector3.zero, 1.10f);

                // 3: Vajina kaslı kanal dokunma hedefi
                var vgHit = CreateMeshObject("VajinaHit", m_Stage2_FemaleSystemRoot, sph, hiVaginaMat);
                vgHit.transform.localPosition = vgAnchor;
                vgHit.transform.localScale = new Vector3(0.013f, 0.020f, 0.012f);
                RegisterOrgan(true, 3, vgHit, Vector3.zero, 1.15f);

                HighlightOrganList(m_FemaleOrgans, -1);
            }
            else
            {
                var ovaryMat  = CreateOrganicMaterial(new Color(0.98f, 0.76f, 0.48f), new Color(1.00f, 0.90f, 0.72f), 0.62f, new Color(1.00f, 0.85f, 0.25f));
                var uterusMat = CreateOrganicMaterial(new Color(0.84f, 0.26f, 0.34f), new Color(0.98f, 0.52f, 0.58f), 0.60f, new Color(1.00f, 0.48f, 0.75f));
                var vaginaMat = CreateOrganicMaterial(new Color(0.76f, 0.22f, 0.30f), new Color(0.94f, 0.45f, 0.52f), 0.55f, new Color(0.45f, 0.98f, 0.62f));
                for (int side = -1; side <= 1; side += 2)
                {
                    var ovGo = CreateMeshObject($"Yumurtalik_{side}", m_Stage2_FemaleSystemRoot, sph, ovaryMat);
                    ovGo.transform.localPosition = new Vector3(side * 0.040f, 0.068f, 0f);
                    ovGo.transform.localScale = new Vector3(0.015f, 0.011f, 0.010f);
                    RegisterOrgan(true, 0, ovGo, Vector3.zero, 0.014f);
                }
                var uterusGo = CreateMeshObject("DolYatagi_Uterus", m_Stage2_FemaleSystemRoot, sph, uterusMat);
                uterusGo.transform.localPosition = new Vector3(0f, 0.068f, 0f);
                uterusGo.transform.localScale = new Vector3(0.020f, 0.022f, 0.012f);
                RegisterOrgan(true, 2, uterusGo, Vector3.zero, 0.020f);
                var vagPts = new Vector3[] { new(0f, utAnchor.y - 0.014f, 0f), new(0f, 0.032f, 0f), new(0f, 0.014f, 0f) };
                var vagGo = CreateMeshObject("Vajina", m_Stage2_FemaleSystemRoot, BuildTubeMesh(vagPts, 0.0065f, 14, 0.0048f), vaginaMat);
                RegisterOrgan(true, 3, vagGo, new Vector3(0f, 0.028f, 0f), 0.016f);
            }

            // Callout Kartları (Kitap S. 104 Görsel 3.1.23)
            m_FemaleOrgans[0].pin = callouts.AddPin(m_Stage2_FemaleSystemRoot,
                ovAnchor,
                new Vector3(0.045f, -0.012f, 0f),
                "Yumurtalık (2 Adet)",
                "Dişi üreme hücresi olan yumurtanın üretildiği yerdir. Dişi bireyde sağda ve solda iki tane bulunur.",
                new Color(1.00f, 0.84f, 0.25f));

            m_FemaleOrgans[1].pin = callouts.AddPin(m_Stage2_FemaleSystemRoot,
                ftAnchor,
                new Vector3(-0.045f, 0.035f, 0f),
                "Yumurta Kanalı (Döllenme Yeri)",
                "Yumurtanın döl yatağına ulaşmasını sağlar. DÖLLENME OLAYI BURADA GERÇEKLEŞİR!",
                new Color(0.32f, 0.96f, 1.00f));

            m_FemaleOrgans[2].pin = callouts.AddPin(m_Stage2_FemaleSystemRoot,
                utAnchor,
                new Vector3(0.065f, 0.042f, 0f),
                "Döl Yatağı (Rahim)",
                "Zigotun tutunduğu ve bebeğin doğumdan önce büyüyüp geliştiği kaslı yapıdır.",
                new Color(1.00f, 0.48f, 0.75f));

            m_FemaleOrgans[3].pin = callouts.AddPin(m_Stage2_FemaleSystemRoot,
                new Vector3(-0.006f, 0.028f, 0f),
                new Vector3(-0.068f, -0.008f, 0f),
                "Vajina",
                "Döl yatağı ile dış ortam arasındaki bağlantıyı sağlayan esnek yapıdır.",
                new Color(0.45f, 0.98f, 0.62f));
        }

        void RegisterOrgan(bool isFemale, int index, GameObject go, Vector3 colCenter, float colRadius)
        {
            var list = isFemale ? m_FemaleOrgans : m_MaleOrgans;
            foreach (var mr in go.GetComponentsInChildren<MeshRenderer>(true))
                list[index].renderers.Add(mr);

            if (go.GetComponent<Collider>() == null)
            {
                var mf = go.GetComponent<MeshFilter>();
                if (mf != null && mf.sharedMesh != null && mf.sharedMesh.vertexCount > 100)
                    go.AddComponent<MeshCollider>();
                else
                {
                    var col = go.AddComponent<SphereCollider>();
                    col.center = colCenter;
                    col.radius = colRadius;
                }
            }

            var tap = go.AddComponent<OrganTapProxy>();
            tap.isFemale = isFemale;
            tap.index = index;
            tap.onTap = OnOrganTapped;
        }

        void OnOrganTapped(bool isFemale, int index)
        {
            if (isFemale)
            {
                m_SelectedFemaleOrgan = (m_SelectedFemaleOrgan == index) ? -1 : index;
                HighlightOrganList(m_FemaleOrgans, m_SelectedFemaleOrgan);
                if (m_SelectedFemaleOrgan >= 0 && m_FemaleOrgans[m_SelectedFemaleOrgan].pin != null)
                    m_FemaleOrgans[m_SelectedFemaleOrgan].pin.OnARTap(default);
            }
            else
            {
                m_SelectedMaleOrgan = (m_SelectedMaleOrgan == index) ? -1 : index;
                HighlightOrganList(m_MaleOrgans, m_SelectedMaleOrgan);
                if (m_SelectedMaleOrgan >= 0 && m_MaleOrgans[m_SelectedMaleOrgan].pin != null)
                    m_MaleOrgans[m_SelectedMaleOrgan].pin.OnARTap(default);
            }
        }

            static readonly int s_AlphaId = Shader.PropertyToID("_Alpha");

            static void HighlightOrganList(List<OrganNode> list, int selectedIdx)
            {
                for (int i = 0; i < list.Count; i++)
                {
                    bool isSel = (i == selectedIdx);
                    float hi = isSel ? 1f : 0f;
                    float dim = (selectedIdx >= 0 && !isSel) ? 0.50f : 0f;
                    foreach (var r in list[i].renderers)
                    {
                        if (r == null || r.sharedMaterial == null) continue;
                        if (!r.sharedMaterial.HasProperty(s_HighlightId))
                        {
                            r.enabled = isSel;
                            if (r.sharedMaterial.HasProperty(s_AlphaId))
                                r.sharedMaterial.SetFloat(s_AlphaId, isSel ? 0.28f : 0f);
                        }
                        else
                        {
                            r.sharedMaterial.SetFloat(s_HighlightId, hi);
                            r.sharedMaterial.SetFloat(s_DimId, dim);
                        }
                    }
                }
            }

        // =====================================================================
        // EVRE 3: EŞEY HÜCRELERİ (YUMURTA & SPERM) VE DÖLLENME (GÖRSEL 3.1.21)
        // =====================================================================

        void BuildStage3_Fertilization()
        {
            m_Stage3_FertilizationRoot = new GameObject("Stage3_Fertilization").transform;
            m_Stage3_FertilizationRoot.SetParent(transform, false);

            var callouts = m_Stage3_FertilizationRoot.gameObject.AddComponent<ARCalloutSystem>();

            var sph = BuildSphereMesh(1f, 22, 16);
            var eggZonaMat = CreateHologramMaterial(new Color(1.00f, 0.55f, 0.78f), 0.26f, 2.2f);
            var eggCytoMat = CreateOrganicMaterial(new Color(0.98f, 0.52f, 0.68f), new Color(1.00f, 0.78f, 0.86f), 0.68f, Color.yellow);
            var eggNucleusMat = CreateOrganicMaterial(new Color(0.84f, 0.18f, 0.42f), new Color(0.98f, 0.42f, 0.62f), 0.78f, Color.white);
            var spermMat = CreateOrganicMaterial(new Color(0.28f, 0.78f, 1.00f), new Color(0.65f, 0.94f, 1.00f), 0.80f, Color.cyan);

            // Sağda Büyük Yumurta Hücresi (Zona Pellucida + Sitoplazma + Çekirdek)
            m_EggCellGroup = new GameObject("EggCell3D").transform;
            m_EggCellGroup.SetParent(m_Stage3_FertilizationRoot, false);
            m_EggCellGroup.localPosition = new Vector3(0.022f, 0.064f, 0f);

            var zona = CreateMeshObject("EggZona", m_EggCellGroup, sph, eggZonaMat);
            zona.transform.localScale = Vector3.one * 0.032f;

            var cyto = CreateMeshObject("EggCytoplasm", m_EggCellGroup, sph, eggCytoMat);
            cyto.transform.localScale = Vector3.one * 0.025f;

            var nuc = CreateMeshObject("EggNucleus", m_EggCellGroup, sph, eggNucleusMat);
            nuc.transform.localPosition = new Vector3(0.004f, 0.003f, -0.008f);
            nuc.transform.localScale = Vector3.one * 0.010f;

            // Soldan Yumurta Hücresine Doğru Yüzen Sperm Hücreleri (Baş + Orta Kısım + Kamçı/Kuyruk)
            m_SwimmingSperms.Clear();
            m_LeadSperm = Build3DSpermCell("LeadSperm", m_Stage3_FertilizationRoot, spermMat, 1.0f);
            m_SwimmingSperms.Add(m_LeadSperm);

            Vector3[] companionPositions =
            {
                new(-0.048f, 0.088f, -0.008f),
                new(-0.056f, 0.042f,  0.008f),
                new(-0.038f, 0.028f, -0.005f)
            };
            for (int i = 0; i < companionPositions.Length; i++)
            {
                var comp = Build3DSpermCell($"CompanionSperm_{i}", m_Stage3_FertilizationRoot, spermMat, 0.82f);
                comp.localPosition = companionPositions[i];
                m_SwimmingSperms.Add(comp);
            }

            // Döllenme Anı (Çekirdek Birleşmesi / Zigot) Işıma Küresi
            var flashMat = CreateHologramMaterial(new Color(1.00f, 0.90f, 0.30f), 0.42f, 3.0f);
            m_FusionFlashSphere = CreateMeshObject("FertilizationFlash", m_EggCellGroup, sph, flashMat).transform;
            m_FusionFlashSphere.localScale = Vector3.zero;

            callouts.AddPin(m_Stage3_FertilizationRoot,
                new Vector3(0.022f, 0.092f, 0f),
                new Vector3(0.045f, 0.038f, 0f),
                "Yumurta Hücresi (Dişi)",
                "Yumurtalıkta üretilir. Büyük, bol sitoplazmalı ve hareketsizdir.",
                new Color(1.00f, 0.48f, 0.75f));

            callouts.AddPin(m_Stage3_FertilizationRoot,
                new Vector3(-0.045f, 0.064f, 0f),
                new Vector3(-0.042f, 0.052f, 0f),
                "Sperm Hücresi (Erkek)",
                "Testiste üretilir. Küçük, az sitoplazmalı ve kuyruğu (kamçısı) sayesinde hareketlidir.",
                new Color(0.28f, 0.88f, 1.00f));

            callouts.AddPin(m_Stage3_FertilizationRoot,
                new Vector3(-0.005f, 0.056f, 0f),
                new Vector3(-0.015f, -0.038f, 0f),
                "Döllenme (Yumurta Kanalında)",
                "Sperm ve yumurta çekirdeklerinin yumurta kanalında birleşmesiyle döllenmiş yumurta (Zigot) oluşur.",
                new Color(1.00f, 0.86f, 0.25f));

            UpdateFertilizationScene(0.75f);
        }

        void UpdateFertilizationScene(float subT)
        {
            if (m_LeadSperm != null)
            {
                float moveT = Mathf.Clamp01(subT / 0.72f);
                m_LeadSperm.localPosition = Vector3.Lerp(new Vector3(-0.045f, 0.064f, 0f), new Vector3(-0.006f, 0.064f, 0f), moveT);
            }
            if (m_FusionFlashSphere != null)
            {
                float fuseT = Mathf.Clamp01((subT - 0.68f) / 0.32f);
                m_FusionFlashSphere.localScale = Vector3.one * (0.038f * fuseT);
            }
        }

        Transform Build3DSpermCell(string name, Transform parent, Material mat, float scale)
        {
            var root = new GameObject(name).transform;
            root.SetParent(parent, false);
            root.localScale = Vector3.one * scale;

            var pbrSperm = ARStudioModelLibrary.SpawnSketchfabPBR(
                "SF_Sperm", root, new Vector3(-0.015f, 0f, 0f), Quaternion.Euler(0f, 0f, 0f), 0.045f);
            if (pbrSperm != null)
                return root;

            var sph = BuildSphereMesh(1f, 14, 10);
            var head = CreateMeshObject("SpermHead", root, sph, mat);
            head.transform.localScale = new Vector3(0.010f, 0.0065f, 0.0065f);

            var tailPts = new Vector3[]
            {
                new(-0.005f, 0f, 0f),
                new(-0.014f,  0.003f, 0f),
                new(-0.024f, -0.003f, 0f),
                new(-0.034f,  0.002f, 0f)
            };
            CreateMeshObject("FlagellumTail", root, BuildTubeMesh(tailPts, 0.0014f, 8, 0.0004f), mat);
            return root;
        }

        // =====================================================================
        // EVRE 4: ZİGOTTAN BEBEĞE GELİŞİM DÖNGÜSÜ (KİTAP S. 105 ETKİNLİK İSTASYONU-17)
        // =====================================================================

        void BuildStage4_ZygoteToBabyCycle()
        {
            m_Stage4_ZygoteToBabyRoot = new GameObject("Stage4_ZygoteToBaby").transform;
            m_Stage4_ZygoteToBabyRoot.SetParent(transform, false);

            var callouts = m_Stage4_ZygoteToBabyRoot.gameObject.AddComponent<ARCalloutSystem>();

            // Dairesel Gelişim Akış Halkası
            float radius = 0.058f;
            int ptsCount = 44;
            var ringPts = new Vector3[ptsCount];
            for (int i = 0; i < ptsCount; i++)
            {
                float a = (i / (float)(ptsCount - 1)) * Mathf.PI * 2f;
                ringPts[i] = new Vector3(Mathf.Sin(a) * radius, 0.022f, -Mathf.Cos(a) * radius);
            }
            var flowMat = CreateImpulseMaterial(new Color(0.28f, 0.88f, 1.00f), false, 6f, 1.8f);
            CreateFlowLine("DevelopmentCycleRing", m_Stage4_ZygoteToBabyRoot, ringPts, 0.0030f, flowMat);

            var sph = BuildSphereMesh(1f, 16, 12);
            var cellMat = CreateOrganicMaterial(new Color(0.98f, 0.50f, 0.65f), new Color(1.00f, 0.78f, 0.86f), 0.68f, Color.yellow);
            var amnionMat = CreateHologramMaterial(new Color(0.35f, 0.88f, 1.00f), 0.22f, 2.0f);
            var skinMat = CreateOrganicMaterial(new Color(0.98f, 0.74f, 0.64f), new Color(1.00f, 0.86f, 0.78f), 0.55f, Color.white);
            var blanketMat = CreateOrganicMaterial(new Color(0.94f, 0.96f, 1.00f), Color.white, 0.45f, Color.cyan);
            var heartMat = CreateOrganicMaterial(new Color(1.00f, 0.18f, 0.24f), new Color(1.00f, 0.45f, 0.45f), 0.80f, Color.red);

            // İstasyon 1 (Sağ Üst): Yumurta + Gerçek PBR Sperm -> Döllenme
            var st1 = new GameObject("Dev1_EggAndSperm").transform;
            st1.SetParent(m_Stage4_ZygoteToBabyRoot, false);
            st1.localPosition = new Vector3(0.052f, 0.044f, 0.024f);
            var egg1 = CreateMeshObject("Egg", st1, sph, cellMat);
            egg1.transform.localScale = Vector3.one * 0.016f;
            var shell1 = CreateMeshObject("Shell", st1, sph, amnionMat);
            shell1.transform.localScale = Vector3.one * 0.020f;
            ARStudioModelLibrary.SpawnSketchfabPBR("SF_Sperm", st1, new Vector3(-0.016f, 0f, 0f), Quaternion.Euler(0f, 0f, 0f), 0.024f);

            // İstasyon 2 (Sağ Alt): Zigot ve Hücre Bölünmesi (4'lü Blastomer / Morula kümesi)
            m_DividingZygoteCluster = new GameObject("Dev2_ZygoteCleavage").transform;
            m_DividingZygoteCluster.SetParent(m_Stage4_ZygoteToBabyRoot, false);
            m_DividingZygoteCluster.localPosition = new Vector3(0.028f, 0.036f, -0.048f);
            var zShell = CreateMeshObject("ZygoteZona", m_DividingZygoteCluster, sph, amnionMat);
            zShell.transform.localScale = Vector3.one * 0.022f;
            Vector3[] blastOffsets =
            {
                new(-0.004f,  0.004f, 0f),
                new( 0.004f,  0.004f, 0f),
                new(-0.004f, -0.004f, 0f),
                new( 0.004f, -0.004f, 0f)
            };
            for (int b = 0; b < 4; b++)
            {
                var cell = CreateMeshObject($"Blastomer_{b}", m_DividingZygoteCluster, sph, cellMat);
                cell.transform.localPosition = blastOffsets[b];
                cell.transform.localScale = Vector3.one * 0.0095f;
            }

            // İstasyon 3 (Sol Alt): Embriyo (3B Organik C-Biçimli Embriyo Modeli + atan kalp)
            var st3 = new GameObject("Dev3_Embryo").transform;
            st3.SetParent(m_Stage4_ZygoteToBabyRoot, false);
            st3.localPosition = new Vector3(-0.032f, 0.038f, -0.046f);
            var embSac = CreateMeshObject("EmbryoSac", st3, sph, amnionMat);
            embSac.transform.localScale = Vector3.one * 0.026f;
            var realEmbryo = ARStudioModelLibrary.SpawnFitted("M6_ReproductiveAtlas", "EmbryoStage", st3, Vector3.zero, Quaternion.Euler(0f, 90f, 0f), 0.020f, cellMat);
            if (realEmbryo == null)
            {
                var embPts = SampleBezier(new Vector3(0.004f, 0.008f, 0f), new Vector3(-0.008f, 0.006f, 0f), new Vector3(-0.008f, -0.006f, 0f), new Vector3(0.003f, -0.007f, 0f), 14);
                CreateMeshObject("EmbryoBody", st3, BuildTubeMesh(embPts, 0.0048f, 10, 0.0022f), cellMat);
            }
            m_EmbryoHeartOrb = CreateMeshObject("EmbryoHeart", st3, sph, heartMat).transform;
            m_EmbryoHeartOrb.localPosition = new Vector3(-0.002f, 0.001f, -0.004f);
            m_EmbryoHeartOrb.localScale = Vector3.one * 0.0038f;

            // İstasyon 4 (Sol Üst): Fetüs (Saydam Rahim Kesiti İçinde Gerçek PBR 3B İnsan Fetüsü!)
            var st4 = new GameObject("Dev4_FetusInWomb").transform;
            st4.SetParent(m_Stage4_ZygoteToBabyRoot, false);
            st4.localPosition = new Vector3(-0.052f, 0.048f, 0.018f);
            var wombShell = ARStudioModelLibrary.SpawnFitted("M6_ReproductiveAtlas", "Uterus", st4, Vector3.zero, Quaternion.Euler(0f, 180f, 0f), 0.040f, amnionMat)
                ?? CreateMeshObject("WombShell", st4, sph, amnionMat);
            var realFetus = ARStudioModelLibrary.SpawnSketchfabPBR("SF_Fetus", st4, Vector3.zero, Quaternion.Euler(0f, 180f, 0f), 0.032f)
                ?? ARStudioModelLibrary.SpawnFitted("M6_ReproductiveAtlas", "FetusStage", st4, Vector3.zero, Quaternion.Euler(0f, 90f, 0f), 0.024f, skinMat);
            if (realFetus == null)
            {
                var fHead = CreateMeshObject("FetusHead", st4, sph, skinMat);
                fHead.transform.localPosition = new Vector3(0f, 0.006f, 0f);
                fHead.transform.localScale = Vector3.one * 0.011f;
            }

            // İstasyon 5 (Üst Merkez): Bebek (Bulut Yapay Zekâ PBR Kundaklı Uyuyan Yenidoğan Bebek!)
            var st5 = new GameObject("Dev5_NewbornBaby").transform;
            st5.SetParent(m_Stage4_ZygoteToBabyRoot, false);
            st5.localPosition = new Vector3(0f, 0.084f, 0.034f);
            if (ARStudioModelLibrary.SpawnSketchfabPBR("AI_SwaddledBaby", st5, Vector3.zero, Quaternion.Euler(-14f, 0f, -8f), 0.052f) == null)
            {
                var swaddle = CreateMeshObject("BabySwaddle", st5, sph, blanketMat);
                swaddle.transform.localScale = new Vector3(0.030f, 0.014f, 0.020f);
                ARStudioModelLibrary.SpawnSketchfabPBR("SF_Fetus", st5, new Vector3(0f, 0.010f, -0.002f), Quaternion.Euler(-35f, 180f, 0f), 0.038f);
            }

            // Callout Kartları (Kitap S. 105 Etkinlik İstasyonu-17 Sıralaması)
            callouts.AddPin(m_Stage4_ZygoteToBabyRoot,
                new Vector3(0.028f, 0.042f, -0.048f),
                new Vector3(0.048f, 0.028f, 0f),
                "1. Zigot (Döllenmiş Yumurta)",
                "Yumurta kanalında sperm ve yumurtanın birleşmesiyle oluşan ilk hücreye zigot denir.",
                new Color(1.00f, 0.82f, 0.25f));

            callouts.AddPin(m_Stage4_ZygoteToBabyRoot,
                new Vector3(-0.032f, 0.042f, -0.046f),
                new Vector3(-0.048f, 0.028f, 0f),
                "2. Embriyo (İlk 2 Ay)",
                "Zigotun peş peşe hücre bölünmeleri geçirip döl yatağına tutunmasıyla embriyo oluşur.",
                new Color(1.00f, 0.48f, 0.72f));

            callouts.AddPin(m_Stage4_ZygoteToBabyRoot,
                new Vector3(-0.052f, 0.054f, 0.018f),
                new Vector3(-0.045f, 0.048f, 0f),
                "3. Fetüs (2. Aydan Doğuma)",
                "2. aydan itibaren el, ayak ve organları belirginleşen embriyo artık fetüs adını alır.",
                new Color(0.32f, 0.92f, 1.00f));

            callouts.AddPin(m_Stage4_ZygoteToBabyRoot,
                new Vector3(0f, 0.074f, 0.044f),
                new Vector3(0f, 0.048f, 0f),
                "4. Bebek (Doğum Olayı)",
                "Döl yatağında yaklaşık 40 hafta (9 ay 10 gün) gelişimini tamamlayan fetüs doğumla dünyaya gelir.",
                new Color(0.38f, 0.98f, 0.62f));
        }

        // =====================================================================
        // GENEL MESH VE MATERYAL YARDIMCILARI
        // =====================================================================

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
