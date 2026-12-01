using System;
using System.Collections.Generic;
using UnityEngine;

namespace MuzafferHoca.AR
{
    /// <summary>
    /// Modül 2 — Çiçekli Bitkilerde Üreme: Çiçeğin Kısımları (Katmanlı Exploded View & Kesit)
    /// Kitap Sayfaları: S. 88 (PDF 11) ve S. 89 (PDF 12, Görsel 3.1.6: Çiçeğin kısımları)
    ///
    /// 4 Anlatım Evresi + Sürekli 0..1 Timeline (Katmanlı Ayrışma / Exploded View):
    ///  1. Çiçeğin Bütün Görünümü ve Katmanlı Yapısı (0.00 -> 0.25 arası dıştan içe katmanlar açılır)
    ///  2. Taç Yaprak, Çanak Yaprak ve Çiçek Sapı (Koruyucu ve tozlayıcı çekici dış halkalar)
    ///  3. Erkek Üreme Organı: Başçık ve Sapçık (6 adet stamen + altın polen tanecikleri)
    ///  4. Dişi Üreme Organı: Dişicik Tepesi, Dişicik Borusu ve Yumurtalık (Kesit + Tohum Taslakları)
    /// </summary>
    public class M2_FlowerAnatomyModule : ARModuleBase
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
        static readonly int s_FresnelColId     = Shader.PropertyToID("_FresnelColor");

        Transform m_FlowerRoot;
        ARCalloutSystem m_Callouts;

        // Katmanlı ayrışma (Exploded View) için dinamik parçalar
        readonly List<ExplodablePiece> m_Explodables = new();
        readonly List<OrganGroup> m_OrganGroups = new();
        readonly List<Transform> m_PollenSpores = new();

        Transform m_PistilGroup;
        Transform m_OvaryCutawayGroup;
        int m_SelectedGroup = -1;
        bool m_Built;

        struct ExplodablePiece
        {
            public Transform transform;
            public Vector3 closedLocalPos;
            public Quaternion closedLocalRot;
            public Vector3 explodedLocalPos;
            public Quaternion explodedLocalRot;
        }

        sealed class OrganGroup
        {
            public int groupIndex;
            public string title;
            public readonly List<MeshRenderer> renderers = new();
            public ARCalloutPin pin;
        }

        sealed class OrganTapProxy : MonoBehaviour, IARTappable
        {
            public int groupIndex;
            public Action<int> onTapped;
            public void OnARTap(RaycastHit hit) => onTapped?.Invoke(groupIndex);
        }

        void Awake()
        {
            EnsureStepsConfigured();
            EnsureBuilt();
        }

        void EnsureStepsConfigured()
        {
            useTimeline = true;
            playDuration = 16f;
            stepSeekDuration = 0.8f;

            if (steps != null && steps.Count == 4) return;
            steps = new List<ARModuleStep>
            {
                new ARModuleStep
                {
                    title = "Çiçeğin Kısımları (Genel ve Katmanlı Yapı)",
                    description = "Çiçek; çiçek sapı, çanak yaprak, taç yaprak, erkek organ ve dişi organdan oluşan üreme yapısıdır. Zaman çubuğunu kaydırarak katmanları ayırın!",
                    timelineStart = 0.00f
                },
                new ARModuleStep
                {
                    title = "Taç Yaprak, Çanak Yaprak ve Çiçek Sapı",
                    description = "Yeşil çanak yapraklar tomurcuğu korur ve fotosentez yapar; renkli taç yapraklar ise arı ve kelebekleri çiçeğe çeker.",
                    timelineStart = 0.33f
                },
                new ARModuleStep
                {
                    title = "Erkek Organ: Başçık ve Sapçık",
                    description = "Sapçık başçığı taşır; başçıkta ise erkek üreme hücrelerini barındıran altın sarısı polenler (çiçek tozları) üretilir.",
                    timelineStart = 0.66f
                },
                new ARModuleStep
                {
                    title = "Dişi Organ: Tepesi, Borusu ve Yumurtalık",
                    description = "Yapışkan dişicik tepesi poleni tutar, dişicik borusu yumurtalığa iletir. Yumurtalık içindeki tohum taslaklarında yumurta hücresi bulunur.",
                    timelineStart = 1.00f
                }
            };
        }

        protected override void OnModuleShown()
        {
            EnsureStepsConfigured();
            EnsureBuilt();
            SelectOrganGroup(-1);
            OnStepEntered(0, true);
            OnTimelineChanged(0f, true);
        }

        protected override void OnStepEntered(int stepIndex, bool instant)
        {
            EnsureBuilt();

            // Adıma göre ilgili organ grubunu otomatik vurgula
            switch (stepIndex)
            {
                case 0:
                    SelectOrganGroup(-1);
                    break;
                case 1:
                    // Çiçek sapı (0), çanak yaprak (1) ve taç yaprak (2) birlikte vurgulansın
                    ApplyOrganGroupHighlight((1 << 0) | (1 << 1) | (1 << 2));
                    m_SelectedGroup = 1;
                    break;
                case 2:
                    SelectOrganGroup(3); // Erkek Organ (Başçık & Sapçık)
                    break;
                case 3:
                    SelectOrganGroup(4); // Dişi Organ (Yumurtalık kesiti & Tohum taslakları)
                    break;
            }
        }

        protected override void OnTimelineChanged(float normalizedTime, bool instant)
        {
            EnsureBuilt();

            // 0.00 -> 0.35 arasında çiçek kapalıdan tam katmanlı (Exploded View) konuma açılır;
            // 0.35 -> 1.00 arasında katmanlar açık kalır ve iç kesit net incelenir.
            float explodeT = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(normalizedTime / 0.35f));

            for (int i = 0; i < m_Explodables.Count; i++)
            {
                var p = m_Explodables[i];
                if (p.transform == null) continue;
                p.transform.localPosition = Vector3.Lerp(p.closedLocalPos, p.explodedLocalPos, explodeT);
                p.transform.localRotation = Quaternion.Slerp(p.closedLocalRot, p.explodedLocalRot, explodeT);
            }

            // Dişi organ 4. evrede hafifçe yukarı kalkıp kesit yüzünü kameraya dönsün
            if (m_PistilGroup != null)
            {
                float pistilLift = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.55f, 0.90f, normalizedTime));
                m_PistilGroup.localPosition = new Vector3(0f, 0.052f + pistilLift * 0.018f, 0f);
            }
        }

        protected override void Update()
        {
            base.Update();
            if (!IsShown || !m_Built) return;

            // Altın polen taneciklerinin başçık çevresinde hafif süzülmesi
            float t = Time.time;
            for (int i = 0; i < m_PollenSpores.Count; i++)
            {
                var sp = m_PollenSpores[i];
                if (sp == null) continue;
                float phase = t * 2.4f + i * 1.13f;
                sp.localScale = Vector3.one * (0.0028f * (1f + 0.18f * Mathf.Sin(phase)));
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

            m_FlowerRoot = new GameObject("FlowerAnatomyRoot").transform;
            m_FlowerRoot.SetParent(transform, false);

            m_Callouts = m_FlowerRoot.gameObject.AddComponent<ARCalloutSystem>();

            // 5 Ana Organ Grubu:
            // 0: Çiçek Sapı & Çiçek Tablası
            // 1: Çanak Yaprak (Yeşil)
            // 2: Taç Yaprak (Pembe/Macenta)
            // 3: Erkek Organ (Başçık + Sapçık)
            // 4: Dişi Organ (Dişicik Tepesi + Borusu + Yumurtalık Kesiti)
            for (int i = 0; i < 5; i++)
                m_OrganGroups.Add(new OrganGroup { groupIndex = i });

            BuildStemAndReceptacle();
            BuildSepals();
            BuildPetals();
            BuildStamens();
            BuildPistilCutaway();
            BuildCalloutPins();
        }

        // =====================================================================
        // 1. ÇİÇEK SAPI (PEDİSEL) VE ÇİÇEK TABLASI (RESEPTAKULUM)
        // =====================================================================

        void BuildStemAndReceptacle()
        {
            var stemMat = CreateOrganicMaterial(
                new Color(0.18f, 0.56f, 0.22f),
                new Color(0.45f, 0.85f, 0.30f),
                0.48f,
                new Color(0.40f, 1.00f, 0.55f));

            var stemGroup = new GameObject("StemAndReceptacle").transform;
            stemGroup.SetParent(m_FlowerRoot, false);

            // Hafif kavisli çiçek sapı (y = 0.00 -> 0.048)
            var stemPts = SampleBezier(
                new Vector3(0f, 0.002f, 0.006f),
                new Vector3(0f, 0.018f, 0.002f),
                new Vector3(0f, 0.035f, 0.000f),
                new Vector3(0f, 0.050f, 0.000f), 16);
            var stemMesh = BuildTubeMesh(stemPts, 0.0048f, 14, false, 0.0065f);
            var stemGo = CreateMeshObject("CicekSapi", stemGroup, stemMesh, stemMat);
            RegisterOrganRenderer(0, stemGo, new Vector3(0f, 0.025f, 0f), 0.016f);

            // Çiçek tablası (şişkin kadeh tabanı)
            var recMesh = BuildDeformedSphereMesh("CicekTablasi", 20, 14, (dir, u, v) =>
            {
                float cup = Mathf.Lerp(0.65f, 1.25f, v);
                return new Vector3(dir.x * 0.014f * cup, dir.y * 0.009f, dir.z * 0.014f * cup);
            });
            var recGo = CreateMeshObject("CicekTablasi", stemGroup, recMesh, stemMat);
            recGo.transform.localPosition = new Vector3(0f, 0.051f, 0f);
            RegisterOrganRenderer(0, recGo, Vector3.zero, 0.016f);
        }

        // =====================================================================
        // 2. ÇANAK YAPRAKLAR (SEPAL — 5 ADET YEŞİL YAPRAK)
        // =====================================================================

        void BuildSepals()
        {
            var sepalMat = CreateOrganicMaterial(
                new Color(0.22f, 0.66f, 0.25f),
                new Color(0.58f, 0.95f, 0.35f),
                0.52f,
                new Color(0.45f, 1.00f, 0.50f));

            var sepalRoot = new GameObject("SepalsWhorl").transform;
            sepalRoot.SetParent(m_FlowerRoot, false);

            var sepalMesh = BuildBladeMesh("SepalBlade", 0.028f, 0.013f, -0.006f, 14, 10);

            int count = 5;
            for (int i = 0; i < count; i++)
            {
                float ang = (i * 360f / count) + 36f;
                Quaternion rotY = Quaternion.Euler(0f, ang, 0f);
                Vector3 radialDir = rotY * Vector3.forward;

                var go = CreateMeshObject($"CanakYaprak_{i + 1}", sepalRoot, sepalMesh, sepalMat);
                Vector3 closedPos = new Vector3(0f, 0.049f, 0f) + radialDir * 0.010f;
                Quaternion closedRot = rotY * Quaternion.Euler(28f, 0f, 0f);

                Vector3 explodedPos = closedPos + radialDir * 0.022f + new Vector3(0f, -0.010f, 0f);
                Quaternion explodedRot = rotY * Quaternion.Euler(46f, 0f, 0f);

                go.transform.localPosition = closedPos;
                go.transform.localRotation = closedRot;

                m_Explodables.Add(new ExplodablePiece
                {
                    transform = go.transform,
                    closedLocalPos = closedPos,
                    closedLocalRot = closedRot,
                    explodedLocalPos = explodedPos,
                    explodedLocalRot = explodedRot
                });

                RegisterOrganRenderer(1, go, new Vector3(0f, 0f, 0.014f), 0.014f);
            }
        }

        // =====================================================================
        // 3. TAÇ YAPRAKLAR (PETAL — 5 ADET CANLI PEMBE/MACENTA YAPRAK)
        // =====================================================================

        void BuildPetals()
        {
            var petalMat = CreateOrganicMaterial(
                new Color(0.94f, 0.24f, 0.54f),
                new Color(1.00f, 0.62f, 0.78f),
                0.62f,
                new Color(1.00f, 0.45f, 0.75f));

            var petalRoot = new GameObject("PetalsWhorl").transform;
            petalRoot.SetParent(m_FlowerRoot, false);

            var petalMesh = BuildPetalMesh("FlowerPetal", 0.048f, 0.028f, 18, 14);

            int count = 5;
            for (int i = 0; i < count; i++)
            {
                float ang = i * 360f / count;
                Quaternion rotY = Quaternion.Euler(0f, ang, 0f);
                Vector3 radialDir = rotY * Vector3.forward;

                var go = CreateMeshObject($"TacYaprak_{i + 1}", petalRoot, petalMesh, petalMat);

                // Ön taç yapraklar kesiti kapatmasın diyeexploded modda daha geniş açılır
                bool isFront = Mathf.Abs(Mathf.DeltaAngle(ang, 180f)) < 75f;
                Vector3 closedPos = new Vector3(0f, 0.053f, 0f) + radialDir * 0.011f;
                Quaternion closedRot = rotY * Quaternion.Euler(-22f, 0f, 0f);

                float extraSpread = isFront ? 0.040f : 0.028f;
                float extraPitch = isFront ? 38f : 18f;
                Vector3 explodedPos = closedPos + radialDir * extraSpread + new Vector3(0f, isFront ? -0.008f : 0.004f, 0f);
                Quaternion explodedRot = rotY * Quaternion.Euler(extraPitch, 0f, 0f);

                go.transform.localPosition = closedPos;
                go.transform.localRotation = closedRot;

                m_Explodables.Add(new ExplodablePiece
                {
                    transform = go.transform,
                    closedLocalPos = closedPos,
                    closedLocalRot = closedRot,
                    explodedLocalPos = explodedPos,
                    explodedLocalRot = explodedRot
                });

                RegisterOrganRenderer(2, go, new Vector3(0f, 0.008f, 0.024f), 0.018f);
            }
        }

        // =====================================================================
        // 4. ERKEK ÜREME ORGANI (STAMEN: 6× SAPÇIK VE BAŞÇIK + POLENLER)
        // =====================================================================

        void BuildStamens()
        {
            var filamentMat = CreateOrganicMaterial(
                new Color(0.95f, 0.92f, 0.72f),
                new Color(1.00f, 0.96f, 0.82f),
                0.55f,
                new Color(1.00f, 0.88f, 0.30f));

            var antherMat = CreateOrganicMaterial(
                new Color(0.98f, 0.74f, 0.12f),
                new Color(1.00f, 0.90f, 0.35f),
                0.68f,
                new Color(1.00f, 0.92f, 0.28f));

            var stamenRoot = new GameObject("StamensWhorl").transform;
            stamenRoot.SetParent(m_FlowerRoot, false);

            var antherLobeMesh = BuildDeformedSphereMesh("AntherLobe", 14, 10, (dir, u, v) =>
                new Vector3(dir.x * 0.0026f, dir.y * 0.0052f, dir.z * 0.0024f));
            var pollenMesh = BuildSphereMesh(1f, 10, 8);

            int count = 6;
            for (int i = 0; i < count; i++)
            {
                float ang = i * 360f / count + 15f;
                Quaternion rotY = Quaternion.Euler(0f, ang, 0f);
                Vector3 radialDir = rotY * Vector3.forward;

                var stamenUnit = new GameObject($"ErkekOrgan_{i + 1}").transform;
                stamenUnit.SetParent(stamenRoot, false);

                // Sapçık (Filament)
                var filPts = SampleBezier(
                    new Vector3(0f, 0.000f, 0.000f),
                    new Vector3(0f, 0.016f, 0.005f),
                    new Vector3(0f, 0.032f, 0.008f),
                    new Vector3(0f, 0.044f, 0.006f), 14);
                var filMesh = BuildTubeMesh(filPts, 0.0014f, 10, false, 0.0010f);
                var filGo = CreateMeshObject("Sapcik", stamenUnit, filMesh, filamentMat);
                RegisterOrganRenderer(3, filGo, new Vector3(0f, 0.025f, 0.005f), 0.012f);

                // Başçık (Anther — çift loblu altın polen kesesi)
                var antherPivot = new GameObject("Bascik").transform;
                antherPivot.SetParent(stamenUnit, false);
                antherPivot.localPosition = new Vector3(0f, 0.045f, 0.006f);
                antherPivot.localRotation = Quaternion.Euler(18f, 0f, 0f);

                var lobeL = CreateMeshObject("BascikLob_L", antherPivot, antherLobeMesh, antherMat);
                lobeL.transform.localPosition = new Vector3(-0.0018f, 0f, 0f);
                var lobeR = CreateMeshObject("BascikLob_R", antherPivot, antherLobeMesh, antherMat);
                lobeR.transform.localPosition = new Vector3(0.0018f, 0f, 0f);

                RegisterOrganRenderer(3, lobeL, Vector3.zero, 0.009f);
                RegisterOrganRenderer(3, lobeR, Vector3.zero, 0.009f);

                // Başçık üzerinde parlayan mikro polen tanecikleri
                for (int p = 0; p < 3; p++)
                {
                    var spore = CreateMeshObject($"Polen_{p}", antherPivot, pollenMesh, antherMat);
                    spore.transform.localPosition = new Vector3((p - 1) * 0.0022f, 0.0048f + (p % 2) * 0.0015f, 0.0018f);
                    spore.transform.localScale = Vector3.one * 0.0028f;
                    m_PollenSpores.Add(spore.transform);
                }

                Vector3 closedPos = new Vector3(0f, 0.053f, 0f) + radialDir * 0.0075f;
                Quaternion closedRot = rotY;
                Vector3 explodedPos = closedPos + radialDir * 0.017f + new Vector3(0f, 0.008f, 0f);
                Quaternion explodedRot = rotY * Quaternion.Euler(12f, 0f, 0f);

                stamenUnit.localPosition = closedPos;
                stamenUnit.localRotation = closedRot;

                m_Explodables.Add(new ExplodablePiece
                {
                    transform = stamenUnit,
                    closedLocalPos = closedPos,
                    closedLocalRot = closedRot,
                    explodedLocalPos = explodedPos,
                    explodedLocalRot = explodedRot
                });
            }
        }

        // =====================================================================
        // 5. DİŞİ ÜREME ORGANI (PİSTİL: TEPESİ + BORUSU + YUMURTALIK KESİTİ)
        // =====================================================================

        void BuildPistilCutaway()
        {
            var pistilOuterMat = CreateOrganicMaterial(
                new Color(0.42f, 0.78f, 0.28f),
                new Color(0.72f, 0.96f, 0.45f),
                0.60f,
                new Color(0.35f, 0.95f, 1.00f));

            var ovaryInnerMat = CreateOrganicMaterial(
                new Color(0.78f, 0.92f, 0.58f),
                new Color(0.92f, 0.98f, 0.75f),
                0.50f,
                new Color(0.35f, 0.95f, 1.00f));

            var ovuleMat = CreateOrganicMaterial(
                new Color(0.98f, 0.88f, 0.42f),
                new Color(1.00f, 0.96f, 0.70f),
                0.75f,
                new Color(0.40f, 1.00f, 0.90f));

            m_PistilGroup = new GameObject("PistilCenter").transform;
            m_PistilGroup.SetParent(m_FlowerRoot, false);
            m_PistilGroup.localPosition = new Vector3(0f, 0.052f, 0f);

            // Yumurtalık (Ovary — şişkin alt kısım)
            var ovaryGo = CreateMeshObject("Yumurtalik", m_PistilGroup,
                BuildDeformedSphereMesh("OvaryBulb", 20, 16, (dir, u, v) =>
                    new Vector3(dir.x * 0.0115f, dir.y * 0.0145f, dir.z * 0.0105f)),
                pistilOuterMat);
            ovaryGo.transform.localPosition = new Vector3(0f, 0.012f, 0f);
            RegisterOrganRenderer(4, ovaryGo, Vector3.zero, 0.015f);

            // Yumurtalık Ön Kesit Penceresi (İç oda + 4 adet Tohum Taslağı / Ovule)
            m_OvaryCutawayGroup = new GameObject("OvaryCutaway").transform;
            m_OvaryCutawayGroup.SetParent(m_PistilGroup, false);
            m_OvaryCutawayGroup.localPosition = new Vector3(0f, 0.012f, -0.0055f);

            var chamberGo = CreateMeshObject("YumurtalikIcKese", m_OvaryCutawayGroup,
                BuildDeformedSphereMesh("OvaryChamber", 16, 12, (dir, u, v) =>
                    new Vector3(dir.x * 0.0075f, dir.y * 0.0105f, dir.z * 0.0032f)),
                ovaryInnerMat);
            RegisterOrganRenderer(4, chamberGo, Vector3.zero, 0.010f);

            var ovuleMesh = BuildDeformedSphereMesh("Ovule", 12, 10, (dir, u, v) =>
                new Vector3(dir.x * 0.0024f, dir.y * 0.0030f, dir.z * 0.0022f));

            Vector3[] ovuleOffsets =
            {
                new(-0.0030f,  0.0038f, -0.0022f),
                new( 0.0030f,  0.0038f, -0.0022f),
                new(-0.0032f, -0.0032f, -0.0022f),
                new( 0.0032f, -0.0032f, -0.0022f)
            };
            for (int i = 0; i < ovuleOffsets.Length; i++)
            {
                var ovGo = CreateMeshObject($"TohumTaslagi_{i + 1}", m_OvaryCutawayGroup, ovuleMesh, ovuleMat);
                ovGo.transform.localPosition = ovuleOffsets[i];
                RegisterOrganRenderer(4, ovGo, Vector3.zero, 0.005f);
            }

            // Dişicik Borusu (Style — yumurtalıktan tepeye yükselen ince boyun)
            var stylePts = new Vector3[]
            {
                new(0f, 0.024f, 0f),
                new(0f, 0.036f, 0f),
                new(0f, 0.048f, 0f),
                new(0f, 0.058f, 0f)
            };
            var styleMesh = BuildTubeMesh(stylePts, 0.0036f, 14, false, 0.0026f);
            var styleGo = CreateMeshObject("DisicikBorusu", m_PistilGroup, styleMesh, pistilOuterMat);
            RegisterOrganRenderer(4, styleGo, new Vector3(0f, 0.042f, 0f), 0.010f);

            // Dişicik Tepesi (Stigma — polenlerin yapıştığı 3 loblu tepe)
            var stigmaMesh = BuildDeformedSphereMesh("StigmaCrown", 16, 12, (dir, u, v) =>
            {
                float lobes = 1f + 0.22f * Mathf.Cos(u * Mathf.PI * 6f);
                return new Vector3(dir.x * 0.0052f * lobes, dir.y * 0.0032f, dir.z * 0.0052f * lobes);
            });
            var stigmaGo = CreateMeshObject("DisicikTepesi", m_PistilGroup, stigmaMesh, ovuleMat);
            stigmaGo.transform.localPosition = new Vector3(0f, 0.059f, 0f);
            RegisterOrganRenderer(4, stigmaGo, Vector3.zero, 0.009f);
        }

        // =====================================================================
        // 6. KİTAP S. 89 GÖRSEL 3.1.6 BİLGİ KARTLARI (CALLOUT PINS)
        // =====================================================================

        void BuildCalloutPins()
        {
            // 0: Çiçek Sapı & Çiçek Tablası
            m_OrganGroups[0].pin = AddOrganPin(
                "Çiçek Sapı ve Tablası",
                "Çiçeği bitki gövdesine bağlar; çiçek tablası tüm kısımları üzerinde taşır.",
                new Vector3(0f, 0.025f, 0f),
                new Vector3(-0.072f, 0.012f, 0f),
                new Color(0.35f, 0.90f, 0.45f));

            // 1: Çanak Yaprak
            m_OrganGroups[1].pin = AddOrganPin(
                "Çanak Yaprak",
                "Çiçeğin en dış kısmıdır. Yeşil renklidir, çiçek tomurcuk hâlindeyken onu korur ve fotosentez yapar.",
                new Vector3(0.026f, 0.045f, 0f),
                new Vector3(0.082f, 0.028f, 0f),
                new Color(0.45f, 0.95f, 0.40f));

            // 2: Taç Yaprak
            m_OrganGroups[2].pin = AddOrganPin(
                "Taç Yaprak",
                "Çiçeğin renkli ve güzel kokulu kısmıdır. Böcek, arı ve kuşları kendine çekerek tozlaşmaya yardımcı olur.",
                new Vector3(-0.036f, 0.078f, 0.010f),
                new Vector3(-0.088f, 0.082f, 0f),
                new Color(1.00f, 0.42f, 0.72f));

            // 3: Erkek Organ (Başçık + Sapçık)
            m_OrganGroups[3].pin = AddOrganPin(
                "Erkek Organ (Başçık & Sapçık)",
                "Başçıkta polenler (çiçek tozları) üretilir; sapçık ise başçığı taşıyan ince kısımdır.",
                new Vector3(0.018f, 0.098f, 0f),
                new Vector3(0.086f, 0.095f, 0f),
                new Color(1.00f, 0.82f, 0.22f));

            // 4: Dişi Organ (Tepesi, Borusu, Yumurtalık)
            m_OrganGroups[4].pin = AddOrganPin(
                "Dişi Organ (Yumurtalık Kesiti)",
                "Dişicik tepesi poleni tutar, dişicik borusu yumurtalığa iletir. Yumurtalıkta tohum taslağı ve yumurta bulunur.",
                new Vector3(0f, 0.112f, 0f),
                new Vector3(0.000f, 0.145f, 0f),
                new Color(0.28f, 0.92f, 1.00f));
        }

        ARCalloutPin AddOrganPin(string title, string subtitle, Vector3 anchorLocal, Vector3 cardOffset, Color color)
        {
            return m_Callouts.AddPin(m_FlowerRoot, anchorLocal, cardOffset - anchorLocal, title, subtitle, color);
        }

        void RegisterOrganRenderer(int groupIndex, GameObject go, Vector3 colliderCenter, float colliderRadius)
        {
            var mr = go.GetComponent<MeshRenderer>();
            if (mr != null) m_OrganGroups[groupIndex].renderers.Add(mr);

            var col = go.AddComponent<SphereCollider>();
            col.center = colliderCenter;
            col.radius = colliderRadius;

            var proxy = go.AddComponent<OrganTapProxy>();
            proxy.groupIndex = groupIndex;
            proxy.onTapped = OnOrganTapped;
        }

        void OnOrganTapped(int groupIndex)
        {
            int next = (m_SelectedGroup == groupIndex) ? -1 : groupIndex;
            SelectOrganGroup(next);

            if (next >= 0 && next < m_OrganGroups.Count)
            {
                var pin = m_OrganGroups[next].pin;
                if (pin != null) pin.OnARTap(default);
            }
        }

        void SelectOrganGroup(int selectedIndex)
        {
            ApplyOrganGroupHighlight(selectedIndex >= 0 ? (1 << selectedIndex) : 0);
            m_SelectedGroup = selectedIndex;
        }

        /// <summary>Birden çok organ grubunu aynı anda vurgular (bit maskesi; 0 = hiçbiri seçili değil).</summary>
        void ApplyOrganGroupHighlight(int mask)
        {
            for (int i = 0; i < m_OrganGroups.Count; i++)
            {
                bool isSel = (mask & (1 << i)) != 0;
                float dim = (mask != 0 && !isSel) ? 0.52f : 0f;
                float hi = isSel ? 1f : 0f;

                foreach (var r in m_OrganGroups[i].renderers)
                {
                    if (r == null || r.sharedMaterial == null) continue;
                    r.sharedMaterial.SetFloat(s_HighlightId, hi);
                    r.sharedMaterial.SetFloat(s_DimId, dim);
                }
            }
        }

        // =====================================================================
        // PROSEDÜREL BOTANİK MESH ÜRETİCİLERİ
        // =====================================================================

        static Mesh BuildPetalMesh(string name, float length, float maxWidth, int lenSegs, int widSegs)
        {
            int vCount = (lenSegs + 1) * (widSegs + 1);
            var verts = new Vector3[vCount];
            var uvs = new Vector2[vCount];
            var tris = new int[lenSegs * widSegs * 6];

            int vi = 0;
            for (int y = 0; y <= lenSegs; y++)
            {
                float v = y / (float)lenSegs; // 0 taban -> 1 uç
                // Taç yaprak genişlik profili: tabanda dar, %65'te geniş, uçta hafif kalp/yuvarlak
                float widthProfile = Mathf.Sin(Mathf.Pow(v, 0.72f) * Mathf.PI);
                float halfW = 0.5f * maxWidth * widthProfile;

                // Boyuna kavis (yukarı ve dışa doğru zarif kase eğimi)
                float zPos = v * length;
                float yLift = Mathf.Sin(v * Mathf.PI * 0.82f) * (length * 0.52f);

                for (int x = 0; x <= widSegs; x++)
                {
                    float u = x / (float)widSegs;
                    float s = (u - 0.5f) * 2f; // -1..1
                    // Enine çanaklaşma + damar kıvrımı
                    float cupY = (1f - s * s) * 0.0038f * Mathf.Sin(v * Mathf.PI);
                    float tipNotch = (v > 0.85f) ? -Mathf.Exp(-s * s * 12f) * 0.0025f * ((v - 0.85f) / 0.15f) : 0f;

                    verts[vi] = new Vector3(s * halfW, yLift + cupY, zPos + tipNotch);
                    uvs[vi] = new Vector2(u, v);
                    vi++;
                }
            }

            int ti = 0;
            // Çift yüzlü (Double-sided) taç yaprak üçgenleri
            tris = new int[lenSegs * widSegs * 12];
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
            int vCount = (lenSegs + 1) * (widSegs + 1);
            var verts = new Vector3[vCount];
            var uvs = new Vector2[vCount];
            var tris = new int[lenSegs * widSegs * 12];

            int vi = 0;
            for (int y = 0; y <= lenSegs; y++)
            {
                float v = y / (float)lenSegs;
                float profile = Mathf.Sin(v * Mathf.PI) * (1f - 0.35f * v);
                float halfW = 0.5f * maxWidth * profile;
                float zPos = v * length;
                float yPos = Mathf.Sin(v * Mathf.PI * 0.6f) * 0.004f + v * v * droopY;

                for (int x = 0; x <= widSegs; x++)
                {
                    float u = x / (float)widSegs;
                    float s = (u - 0.5f) * 2f;
                    verts[vi] = new Vector3(s * halfW, yPos - Mathf.Abs(s) * 0.0018f, zPos);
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
                if (spindle) r *= Mathf.Sin(Mathf.Clamp(t, 0.08f, 0.92f) * Mathf.PI);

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

        Material CreateOrganicMaterial(Color baseCol, Color sssCol, float smoothness, Color highlightCol)
        {
            var mat = new Material(organicTemplate);
            mat.SetColor(s_BaseColorId, baseCol);
            mat.SetColor(s_SubsurfaceColId, sssCol);
            mat.SetFloat(s_SmoothnessId, smoothness);
            mat.SetColor(s_HighlightColId, highlightCol);
            return mat;
        }
    }
}
