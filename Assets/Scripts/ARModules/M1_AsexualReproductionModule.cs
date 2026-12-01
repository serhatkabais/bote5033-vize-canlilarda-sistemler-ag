using System;
using System.Collections.Generic;
using UnityEngine;

namespace MuzafferHoca.AR
{
    /// <summary>
    /// Modül 1 — Eşeysiz Üreme Mikro-Laboratuvarı (Vejetatif, Bölünme, Tomurcuklanma, Rejenerasyon)
    /// Kitap Sayfaları: S. 84 (PDF 07, Görsel 3.1.1–3.1.4) ve S. 85 (PDF 08, Pekiştirme İstasyonu-1)
    ///
    /// 4 Anlatım Evresi + 0..1 Timeline + Dokunmatik Etkileşim:
    ///  1. Vejetatif Üreme (0.00–0.25): Çilekte sürünücü gövde ile yeni çilek fidesi oluşumu ve kesilen Gül dalından yeni gül gelişimi.
    ///  2. Bölünme ile Üreme (0.25–0.50): Tek hücreli Amip ve kamçılı Öglena'nın çekirdek ve sitoplazma bölünmesiyle iki yeni birey oluşturması.
    ///  3. Tomurcuklanma ile Üreme (0.50–0.75): Maya mantarı ve dokungaçlı Hidra'nın vücudundaki çıkıntıdan (tomurcuktan) yeni bireylerin gelişmesi.
    ///  4. Rejenerasyon (Yenilenme) ile Üreme (0.75–1.00): Yassı solucan (Planarya) 3 parçaya ve Denizyıldızı 2 parçaya ayrılıp eksik kısımlarını tamamlayarak yeni bireyler oluşturur!
    /// </summary>
    public class M1_AsexualReproductionModule : ARModuleBase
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
        static readonly int s_PulseCountId     = Shader.PropertyToID("_PulseCount");
        static readonly int s_SpeedId          = Shader.PropertyToID("_Speed");

        // 4 Alt Sahne Kökü
        Transform m_Stage1_VegetativeRoot;
        Transform m_Stage2_FissionRoot;
        Transform m_Stage3_BuddingRoot;
        Transform m_Stage4_RegenerationRoot;

        // Evre 1: Vejetatif Üreme (Çilek + Gül)
        Transform m_DaughterStrawberryPlant;
        Transform m_RoseCuttingNewShoot;
        Material m_RunnerFlowMat;

        // Evre 2: Bölünme ile Üreme (Amip + Öglena)
        Transform m_AmoebaDaughterL;
        Transform m_AmoebaDaughterR;
        Transform m_EuglenaDaughterL;
        Transform m_EuglenaDaughterR;

        // Evre 3: Tomurcuklanma ile Üreme (Maya + Hidra)
        Transform m_YeastBud;
        Transform m_HydraBud;

        // Evre 4: Rejenerasyon ile Üreme (Planarya + Denizyıldızı — Dokununca Kesme/Yenilenme!)
        Transform m_PlanariaPieceHead;
        Transform m_PlanariaPieceMid;
        Transform m_PlanariaPieceTail;
        Transform m_PlanariaRegenHead;
        Transform m_PlanariaRegenMid;
        Transform m_PlanariaRegenTail;
        Transform m_StarfishSeveredArm;
        Transform m_StarfishRegrownBody;
        float m_ManualSliceTimer = -1f;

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
                    title = "1. Vejetatif Üreme: Çilek ve Gül (Görsel 3.1.1)",
                    description = "Bitkilerin kök, gövde veya yaprağından yeni bitkilerin oluşmasıdır. Çilek, gül, kavak, söğüt ve patates bitkilerinde görülür.",
                    timelineStart = 0.00f
                },
                new ARModuleStep
                {
                    title = "2. Bölünme ile Üreme: Amip ve Öglena (Görsel 3.1.2)",
                    description = "Tek hücreli bir canlı bölünerek birbiriyle aynı kalıtsal yapıda iki yeni canlı oluşturur. Amip, öglena, bakteri ve paramesyumda görülür.",
                    timelineStart = 0.25f
                },
                new ARModuleStep
                {
                    title = "3. Tomurcuklanma ile Üreme: Maya ve Hidra (Görsel 3.1.3)",
                    description = "Ana canlının vücudunda oluşan tomurcuk şeklindeki çıkıntının gelişerek yeni birey oluşturmasıdır. Bira mayası ve hidrada görülür.",
                    timelineStart = 0.50f
                },
                new ARModuleStep
                {
                    title = "4. Rejenerasyon ile Üreme: Planarya ve Denizyıldızı",
                    description = "Kopan parçaların kendilerini tamamlayarak yeni canlılar oluşturmasıdır. Planarya veya denizyıldızına dokunarak bölünmeyi başlatın!",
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
                m_Stage1_VegetativeRoot,
                m_Stage2_FissionRoot,
                m_Stage3_BuddingRoot,
                m_Stage4_RegenerationRoot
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
            if (targetStage == 0)
            {
                float subT = Mathf.Clamp01(normalizedTime / 0.25f);
                UpdateStage1Vegetative(Mathf.Max(0.75f, subT));
            }
            else if (targetStage == 1)
            {
                float subT = Mathf.Clamp01((normalizedTime - 0.25f) / 0.25f);
                UpdateStage2Fission(Mathf.Max(0.70f, subT));
            }
            else if (targetStage == 2)
            {
                float subT = Mathf.Clamp01((normalizedTime - 0.50f) / 0.25f);
                UpdateStage3Budding(Mathf.Max(0.75f, subT));
            }
            else if (targetStage == 3)
            {
                float subT = Mathf.Clamp01((normalizedTime - 0.75f) / 0.25f);
                UpdateStage4Regeneration(Mathf.Max(0.75f, subT));
            }
        }

        protected override void Update()
        {
            base.Update();
            if (!IsShown || !m_Built) return;
            float dt = Time.deltaTime;
            float t = Time.time;

            if (!IsPlaying && !IsUserScrubbing)
            {
                float osc = Mathf.SmoothStep(0.25f, 1.0f, Mathf.PingPong(t * 0.42f, 1f));
                if (m_Stage1_VegetativeRoot != null && m_Stage1_VegetativeRoot.gameObject.activeSelf)
                    UpdateStage1Vegetative(osc);
                else if (m_Stage2_FissionRoot != null && m_Stage2_FissionRoot.gameObject.activeSelf)
                    UpdateStage2Fission(osc);
                else if (m_Stage3_BuddingRoot != null && m_Stage3_BuddingRoot.gameObject.activeSelf)
                    UpdateStage3Budding(osc);
                else if (m_Stage4_RegenerationRoot != null && m_Stage4_RegenerationRoot.gameObject.activeSelf)
                {
                    if (m_ManualSliceTimer >= 0f)
                    {
                        m_ManualSliceTimer += dt * 0.48f;
                        if (m_ManualSliceTimer >= 1f)
                        {
                            UpdateStage4Regeneration(1f);
                            m_ManualSliceTimer = -1f;
                        }
                        else
                        {
                            UpdateStage4Regeneration(m_ManualSliceTimer);
                        }
                    }
                    else
                    {
                        UpdateStage4Regeneration(osc);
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

            BuildStage1_Vegetative();
            BuildStage2_BinaryFission();
            BuildStage3_Budding();
            BuildStage4_Regeneration();
        }

        // =====================================================================
        // EVRE 1: VEJETATİF ÜREME (ÇİLEK SÜRÜNÜCÜ GÖVDESİ & GÜL DALI — S. 84–85)
        // =====================================================================

        void BuildStage1_Vegetative()
        {
            m_Stage1_VegetativeRoot = new GameObject("Stage1_Vegetative").transform;
            m_Stage1_VegetativeRoot.SetParent(transform, false);

            var callouts = m_Stage1_VegetativeRoot.gameObject.AddComponent<ARCalloutSystem>();

            var soilMat = CreateOrganicMaterial(new Color(0.36f, 0.22f, 0.12f), new Color(0.54f, 0.34f, 0.18f), 0.38f, Color.yellow);
            var greenMat = CreateOrganicMaterial(new Color(0.20f, 0.74f, 0.26f), new Color(0.55f, 0.96f, 0.38f), 0.58f, Color.green);
            var berryRedMat = CreateOrganicMaterial(new Color(0.92f, 0.14f, 0.18f), new Color(1.00f, 0.45f, 0.30f), 0.72f, Color.red);
            var rosePinkMat = CreateOrganicMaterial(new Color(0.94f, 0.22f, 0.45f), new Color(1.00f, 0.60f, 0.75f), 0.65f, Color.magenta);
            var potMat = CreateOrganicMaterial(new Color(0.72f, 0.38f, 0.22f), new Color(0.88f, 0.54f, 0.32f), 0.45f, Color.yellow);

            // Sol Taraf: Çilekte Vejetatif Üreme (Görsel 3.1.1 — Ana Çilek + Sürünücü Gövde + Yeni Fide)
            var soilBed = CreateMeshObject("StrawberrySoil", m_Stage1_VegetativeRoot, BuildBoxMesh(0.072f, 0.022f, 0.034f), soilMat);
            soilBed.transform.localPosition = new Vector3(-0.022f, 0.012f, 0f);

            var motherPlant = BuildStrawberryPlant("MotherStrawberry", m_Stage1_VegetativeRoot, greenMat, berryRedMat, 1.0f, true);
            motherPlant.localPosition = new Vector3(-0.042f, 0.023f, 0f);

            m_DaughterStrawberryPlant = BuildStrawberryPlant("DaughterStrawberry", m_Stage1_VegetativeRoot, greenMat, berryRedMat, 0.75f, false);
            m_DaughterStrawberryPlant.localPosition = new Vector3(-0.002f, 0.023f, 0f);

            // Sürünücü gövde (Stolon) enerji hattı
            var runnerPts = SampleBezier(
                new Vector3(-0.042f, 0.028f, 0f),
                new Vector3(-0.028f, 0.039f, -0.005f),
                new Vector3(-0.014f, 0.037f, -0.005f),
                new Vector3(-0.002f, 0.025f, 0f), 18);
            m_RunnerFlowMat = CreateImpulseMaterial(new Color(0.45f, 0.98f, 0.38f), true, 4f, 2.0f);
            CreateFlowLine("StolonRunner", m_Stage1_VegetativeRoot, runnerPts, 0.0028f, m_RunnerFlowMat);

            // Sağ Taraf: Gülde Vejetatif Üreme (S. 85 Pekiştirme İstasyonu-1 — Kesilen Gül Dalından Yeni Gül)
            var rosePot = CreateMeshObject("RosePot", m_Stage1_VegetativeRoot,
                BuildTubeMesh(new Vector3[] { new(0.040f, 0.002f, 0f), new(0.040f, 0.028f, 0f) }, 0.013f, 14, 0.017f), potMat);

            m_RoseCuttingNewShoot = new GameObject("RoseShoot").transform;
            m_RoseCuttingNewShoot.SetParent(m_Stage1_VegetativeRoot, false);
            m_RoseCuttingNewShoot.localPosition = new Vector3(0.040f, 0.026f, 0f);

            var stemPts = new Vector3[] { Vector3.zero, new(0f, 0.026f, 0f), new(0f, 0.048f, 0f) };
            CreateMeshObject("RoseStem", m_RoseCuttingNewShoot, BuildTubeMesh(stemPts, 0.0024f, 8), greenMat);
            var leafMesh = BuildLeafBladeMesh("RoseLeaf", 0.018f, 0.010f, 8, 6);
            for (int i = -1; i <= 1; i += 2)
            {
                var rl = CreateMeshObject($"RoseLeaf_{i}", m_RoseCuttingNewShoot, leafMesh, greenMat);
                rl.transform.localPosition = new Vector3(0f, 0.026f, 0f);
                rl.transform.localRotation = Quaternion.Euler(-20f, i * 80f, 0f);
            }
            var roseBloom = ARStudioModelLibrary.SpawnSketchfabPBR(
                "SF_FlowerAnatomy", m_RoseCuttingNewShoot,
                new Vector3(0f, 0.050f, 0f), Quaternion.Euler(0f, 180f, 0f), 0.044f);
            if (roseBloom == null)
            {
                roseBloom = CreateMeshObject("RoseBloom", m_RoseCuttingNewShoot, BuildSphereMesh(0.0095f, 14, 12), rosePinkMat);
                roseBloom.transform.localPosition = new Vector3(0f, 0.050f, 0f);
            }

            callouts.AddPin(m_Stage1_VegetativeRoot,
                new Vector3(-0.022f, 0.036f, -0.004f),
                new Vector3(-0.034f, 0.054f, 0f),
                "Çilekte Sürünücü Gövde",
                "Çileğin gövdesinden uzanan kol toprağa değdiği yerde köklenerek ana bitkiyle aynı kalıtsal yapıda yeni çilek oluşturur.",
                new Color(0.42f, 0.98f, 0.52f));

            callouts.AddPin(m_Stage1_VegetativeRoot,
                new Vector3(0.040f, 0.072f, 0f),
                new Vector3(0.030f, 0.036f, 0f),
                "Kesilen Gül Dalından Üreme",
                "Gül, söğüt ve kavaktan koparılan bir dal toprağa dikildiğinde köklenerek yeni bir bitki oluşturur (Vejetatif Üreme).",
                new Color(1.00f, 0.45f, 0.72f));

            UpdateStage1Vegetative(0.95f);
        }

        void UpdateStage1Vegetative(float t)
        {
            if (m_RunnerFlowMat != null)
                m_RunnerFlowMat.SetFloat(s_ProgressId, Mathf.Clamp01(t / 0.65f));
            if (m_DaughterStrawberryPlant != null)
                m_DaughterStrawberryPlant.localScale = Vector3.one * (0.75f * Mathf.SmoothStep(0.25f, 1f, t));
            if (m_RoseCuttingNewShoot != null)
                m_RoseCuttingNewShoot.localScale = Vector3.one * Mathf.SmoothStep(0.35f, 1f, t);
        }

        Transform BuildStrawberryPlant(string name, Transform parent, Material greenMat, Material redMat, float scale, bool hasBerries)
        {
            var root = new GameObject(name).transform;
            root.SetParent(parent, false);
            root.localScale = Vector3.one * scale;

            var leafMesh = BuildLeafBladeMesh("BerryLeaf", 0.024f, 0.015f, 10, 8);
            for (int i = 0; i < 4; i++)
            {
                var lf = CreateMeshObject($"Leaf_{i}", root, leafMesh, greenMat);
                lf.transform.localPosition = new Vector3(0f, 0.016f, 0f);
                lf.transform.localRotation = Quaternion.Euler(-25f, i * 90f + 20f, 0f);
            }

            var stemPts = new Vector3[] { Vector3.zero, new(0f, 0.022f, 0f) };
            CreateMeshObject("ShortStem", root, BuildTubeMesh(stemPts, 0.0030f, 8), greenMat);

            if (hasBerries)
            {
                for (int b = -1; b <= 1; b += 2)
                {
                    var br = ARStudioModelLibrary.SpawnSketchfabPBR(
                        "SF_Strawberry", root,
                        new Vector3(b * 0.013f, 0.012f, -0.007f), Quaternion.Euler(0f, 180f + b * 18f, 0f), 0.023f)
                        ?? ARStudioModelLibrary.SpawnFitted(
                            "BotanyExtraPack", "StrawberryFruit",
                            root, new Vector3(b * 0.012f, 0.011f, -0.006f), Quaternion.Euler(15f * b, 0f, 0f), 0.017f, redMat);
                    if (br == null)
                    {
                        var berryMesh = BuildDeformedSphereMesh("StrawberryFruit", 14, 12, (dir, u, v) =>
                            new Vector3(dir.x * 0.0065f * Mathf.Lerp(0.45f, 1.15f, v), dir.y * 0.0085f, dir.z * 0.0065f * Mathf.Lerp(0.45f, 1.15f, v)));
                        br = CreateMeshObject($"Strawberry_{b}", root, berryMesh, redMat);
                        br.transform.localPosition = new Vector3(b * 0.012f, 0.012f, -0.006f);
                    }
                }
            }
            else
            {
                ARStudioModelLibrary.SpawnSketchfabPBR(
                    "SF_Strawberry", root,
                    new Vector3(0.008f, 0.011f, -0.006f), Quaternion.Euler(0f, 180f, 0f), 0.016f);
            }
            return root;
        }

        // =====================================================================
        // EVRE 2: BÖLÜNME İLE ÜREME (AMİP VE ÖGLENA — S. 84–85)
        // =====================================================================

        void BuildStage2_BinaryFission()
        {
            m_Stage2_FissionRoot = new GameObject("Stage2_BinaryFission").transform;
            m_Stage2_FissionRoot.SetParent(transform, false);

            var callouts = m_Stage2_FissionRoot.gameObject.AddComponent<ARCalloutSystem>();

            var amoebaCytoMat = CreateHologramMaterial(new Color(0.28f, 0.85f, 1.00f), 0.30f, 2.2f);
            var nucleusMat = CreateOrganicMaterial(new Color(0.55f, 0.24f, 0.86f), new Color(0.80f, 0.55f, 1.00f), 0.72f, Color.magenta);
            var euglenaMat = CreateOrganicMaterial(new Color(0.32f, 0.82f, 0.25f), new Color(0.68f, 0.98f, 0.42f), 0.65f, Color.green);
            var redSpotMat = CreateOrganicMaterial(new Color(0.95f, 0.20f, 0.18f), Color.red, 0.80f, Color.yellow);
            var sph = BuildSphereMesh(1f, 18, 14);

            // Sol Taraf: Amipte Bölünme ile Üreme (Gerçek PBR 3B Amip Hücresi!)
            m_AmoebaDaughterL = new GameObject("Amoeba_Left").transform;
            m_AmoebaDaughterL.SetParent(m_Stage2_FissionRoot, false);
            var realAmoebaL = ARStudioModelLibrary.SpawnSketchfabPBR("SF_Amoeba", m_AmoebaDaughterL, Vector3.zero, Quaternion.Euler(0f, 180f, 0f), 0.042f)
                ?? ARStudioModelLibrary.SpawnFitted("BotanyAndZoologyPack", "Amoeba", m_AmoebaDaughterL, Vector3.zero, Quaternion.Euler(-75f, 0f, 0f), 0.038f, amoebaCytoMat);
            if (realAmoebaL == null)
            {
                var amoebaMesh = BuildDeformedSphereMesh("AmoebaBlob", 24, 18, (dir, u, v) =>
                    new Vector3(dir.x * 0.018f, dir.y * 0.011f, dir.z * 0.018f));
                CreateMeshObject("CytoL", m_AmoebaDaughterL, amoebaMesh, amoebaCytoMat);
            }
            var nucL = CreateMeshObject("NucleusL", m_AmoebaDaughterL, sph, nucleusMat);
            nucL.transform.localPosition = new Vector3(0f, 0f, -0.008f);
            nucL.transform.localScale = Vector3.one * 0.0072f;

            m_AmoebaDaughterR = new GameObject("Amoeba_Right").transform;
            m_AmoebaDaughterR.SetParent(m_Stage2_FissionRoot, false);
            var realAmoebaR = ARStudioModelLibrary.SpawnSketchfabPBR("SF_Amoeba", m_AmoebaDaughterR, Vector3.zero, Quaternion.Euler(0f, 0f, 0f), 0.042f)
                ?? ARStudioModelLibrary.SpawnFitted("BotanyAndZoologyPack", "Amoeba", m_AmoebaDaughterR, Vector3.zero, Quaternion.Euler(-75f, 180f, 0f), 0.038f, amoebaCytoMat);
            if (realAmoebaR == null)
                CreateMeshObject("CytoR", m_AmoebaDaughterR, sph, amoebaCytoMat);
            var nucR = CreateMeshObject("NucleusR", m_AmoebaDaughterR, sph, nucleusMat);
            nucR.transform.localPosition = new Vector3(0f, 0f, -0.008f);
            nucR.transform.localScale = Vector3.one * 0.0072f;

            // Sağ Taraf: Öglenada Boyuna Bölünme (S. 85 Pekiştirme İstasyonu-1 — Kamçılı yeşil öglena)
            m_EuglenaDaughterL = BuildEuglenaCell("Euglena_L", m_Stage2_FissionRoot, euglenaMat, redSpotMat, sph);
            m_EuglenaDaughterR = BuildEuglenaCell("Euglena_R", m_Stage2_FissionRoot, euglenaMat, redSpotMat, sph);

            callouts.AddPin(m_Stage2_FissionRoot,
                new Vector3(-0.033f, 0.062f, 0f),
                new Vector3(-0.036f, 0.042f, 0f),
                "Amipte Bölünme ile Üreme",
                "Tek hücreli amip belirli bir büyüklüğe ulaştığında çekirdek ve sitoplazması bölünerek iki yeni amip oluşur.",
                new Color(0.32f, 0.90f, 1.00f));

            callouts.AddPin(m_Stage2_FissionRoot,
                new Vector3(0.030f, 0.065f, 0f),
                new Vector3(0.036f, 0.042f, 0f),
                "Öglenada Bölünme ile Üreme",
                "Kamçılı tek hücreli canlı olan öglena boyuna bölünerek kendisiyle aynı kalıtsal yapıda iki yeni öglena oluşturur.",
                new Color(0.45f, 0.98f, 0.42f));

            UpdateStage2Fission(0.85f);
        }

        Transform BuildEuglenaCell(string name, Transform parent, Material bodyMat, Material spotMat, Mesh sph)
        {
            var root = new GameObject(name).transform;
            root.SetParent(parent, false);

            var spindle = CreateMeshObject("EuglenaBody", root, sph, bodyMat);
            spindle.transform.localScale = new Vector3(0.009f, 0.024f, 0.008f);

            var nuc = CreateMeshObject("EuglenaNucleus", root, sph, spotMat);
            nuc.transform.localPosition = new Vector3(0f, -0.002f, -0.004f);
            nuc.transform.localScale = Vector3.one * 0.0038f;

            var flagPts = new Vector3[]
            {
                new(0f, 0.022f, 0f),
                new(0.004f, 0.032f, 0f),
                new(-0.003f, 0.042f, 0f)
            };
            CreateMeshObject("Flagellum", root, BuildTubeMesh(flagPts, 0.0009f, 6, 0.0003f), bodyMat);
            return root;
        }

        void UpdateStage2Fission(float t)
        {
            float sep = Mathf.Lerp(0.002f, 0.015f, t);
            if (m_AmoebaDaughterL != null) m_AmoebaDaughterL.localPosition = new Vector3(-0.033f - sep, 0.056f, 0f);
            if (m_AmoebaDaughterR != null) m_AmoebaDaughterR.localPosition = new Vector3(-0.033f + sep, 0.056f, 0f);

            float eugSep = Mathf.Lerp(0.001f, 0.012f, t);
            float tilt = Mathf.Sin(t * Mathf.PI) * 18f;
            if (m_EuglenaDaughterL != null)
            {
                m_EuglenaDaughterL.localPosition = new Vector3(0.030f - eugSep, 0.054f, 0f);
                m_EuglenaDaughterL.localRotation = Quaternion.Euler(0f, 0f, tilt);
            }
            if (m_EuglenaDaughterR != null)
            {
                m_EuglenaDaughterR.localPosition = new Vector3(0.030f + eugSep, 0.054f, 0f);
                m_EuglenaDaughterR.localRotation = Quaternion.Euler(0f, 0f, -tilt);
            }
        }

        // =====================================================================
        // EVRE 3: TOMURCUKLANMA İLE ÜREME (MAYA MANTARI VE HİDRA — S. 84–85)
        // =====================================================================

        void BuildStage3_Budding()
        {
            m_Stage3_BuddingRoot = new GameObject("Stage3_Budding").transform;
            m_Stage3_BuddingRoot.SetParent(transform, false);

            var callouts = m_Stage3_BuddingRoot.gameObject.AddComponent<ARCalloutSystem>();

            var yeastMat = CreateOrganicMaterial(new Color(0.55f, 0.85f, 0.24f), new Color(0.82f, 0.98f, 0.45f), 0.65f, Color.yellow);
            var hydraMat = CreateOrganicMaterial(new Color(0.22f, 0.78f, 0.36f), new Color(0.55f, 0.96f, 0.52f), 0.58f, Color.green);
            var sph = BuildSphereMesh(1f, 18, 14);

            // Sol Taraf: Maya Mantarında Tomurcuklanma (Görsel 3.1.3)
            var yeastMother = CreateMeshObject("YeastMother", m_Stage3_BuddingRoot, sph, yeastMat);
            yeastMother.transform.localPosition = new Vector3(-0.032f, 0.052f, 0f);
            yeastMother.transform.localScale = Vector3.one * 0.022f;

            m_YeastBud = CreateMeshObject("YeastBud", m_Stage3_BuddingRoot, sph, yeastMat).transform;

            // Sağ Taraf: Hidrada Tomurcuklanma (S. 85 Pekiştirme İstasyonu-1 — Gövdeden çıkan yavru hidra)
            var hydraMother = BuildHydraPolyp("MotherHydra", m_Stage3_BuddingRoot, hydraMat, 1.0f);
            hydraMother.localPosition = new Vector3(0.026f, 0.012f, 0f);

            m_HydraBud = BuildHydraPolyp("BudHydra", hydraMother, hydraMat, 0.45f);
            m_HydraBud.localPosition = new Vector3(0.006f, 0.026f, 0f);
            m_HydraBud.localRotation = Quaternion.Euler(0f, 0f, -42f);

            callouts.AddPin(m_Stage3_BuddingRoot,
                new Vector3(-0.022f, 0.066f, 0f),
                new Vector3(-0.038f, 0.040f, 0f),
                "Maya Mantarında Tomurcuklanma",
                "Tek hücreli maya mantarının üzerinde oluşan küçük çıkıntı (tomurcuk) büyüyerek yeni maya mantarını oluşturur.",
                new Color(0.75f, 0.98f, 0.35f));

            callouts.AddPin(m_Stage3_BuddingRoot,
                new Vector3(0.034f, 0.042f, 0f),
                new Vector3(0.038f, 0.054f, 0f),
                "Hidrada Tomurcuklanma",
                "Hidranın gövdesinde oluşan tomurcuk gelişip dokungaçlarını çıkarır ve ayrılarak yeni bir hidra olur.",
                new Color(0.32f, 0.96f, 0.62f));

            UpdateStage3Budding(0.85f);
        }

        Transform BuildHydraPolyp(string name, Transform parent, Material mat, float scale)
        {
            var root = new GameObject(name).transform;
            root.SetParent(parent, false);
            root.localScale = Vector3.one * scale;

            var pbrHydra = ARStudioModelLibrary.SpawnSketchfabPBR(
                "SF_HydraPolyp", root, Vector3.zero, Quaternion.Euler(0f, 180f, 0f), 0.068f, true);
            if (pbrHydra != null)
                return root;

            var realHydra = ARStudioModelLibrary.SpawnFitted(
                "BotanyExtraPack", "HydraBody",
                root, new Vector3(0f, 0.036f, 0f), Quaternion.identity, 0.074f, mat);
            if (realHydra != null)
                return root;

            var stalkPts = new Vector3[] { Vector3.zero, new(0f, 0.026f, 0f), new(0f, 0.052f, 0f) };
            CreateMeshObject("HydraStalk", root, BuildTubeMesh(stalkPts, 0.0052f, 12, 0.0042f), mat);
            return root;
        }

        void UpdateStage3Budding(float t)
        {
            if (m_YeastBud != null)
            {
                float budScale = Mathf.Lerp(0.004f, 0.015f, t);
                Vector3 offset = Vector3.Lerp(new Vector3(0.008f, 0.008f, 0f), new Vector3(0.017f, 0.017f, 0f), t);
                m_YeastBud.localPosition = new Vector3(-0.032f, 0.052f, 0f) + offset;
                m_YeastBud.localScale = Vector3.one * budScale;
            }
            if (m_HydraBud != null)
            {
                float hScale = Mathf.Lerp(0.12f, 0.52f, t);
                m_HydraBud.localScale = Vector3.one * hScale;
            }
        }

        // =====================================================================
        // EVRE 4: REJENERASYON (YENİLENME) İLE ÜREME (PLANARYA & DENİZYILDIZI)
        // =====================================================================

        void BuildStage4_Regeneration()
        {
            m_Stage4_RegenerationRoot = new GameObject("Stage4_Regeneration").transform;
            m_Stage4_RegenerationRoot.SetParent(transform, false);

            var callouts = m_Stage4_RegenerationRoot.gameObject.AddComponent<ARCalloutSystem>();

            var planariaMat = CreateOrganicMaterial(new Color(0.76f, 0.54f, 0.22f), new Color(0.95f, 0.78f, 0.38f), 0.58f, Color.yellow);
            var regenGlowMat = CreateHologramMaterial(new Color(0.35f, 0.98f, 0.68f), 0.35f, 2.2f);
            var starfishMat = CreateOrganicMaterial(new Color(0.98f, 0.48f, 0.14f), new Color(1.00f, 0.76f, 0.32f), 0.55f, Color.yellow);
            var sph = BuildSphereMesh(1f, 14, 10);

            // Sol Taraf: Planaryada Rejenerasyon (Görsel 3.1.4 — 3 parçaya bölünen yassı solucan 3 yeni AI_Planaria olur!)
            var planariaGroup = new GameObject("PlanariaGroup").transform;
            planariaGroup.SetParent(m_Stage4_RegenerationRoot, false);
            planariaGroup.localPosition = new Vector3(-0.032f, 0.052f, 0f);

            m_PlanariaPieceHead = new GameObject("Planaria_HeadPiece").transform;
            m_PlanariaPieceHead.SetParent(planariaGroup, false);
            m_PlanariaRegenHead = new GameObject("RegenWormTop").transform;
            m_PlanariaRegenHead.SetParent(m_PlanariaPieceHead, false);
            if (ARStudioModelLibrary.SpawnSketchfabPBR("AI_Planaria", m_PlanariaRegenHead, Vector3.zero, Quaternion.Euler(0f, 0f, -42f), 0.036f) == null)
            {
                var p1 = CreateMeshObject("FallbackP1", m_PlanariaRegenHead, sph, planariaMat);
                p1.transform.localScale = new Vector3(0.012f, 0.014f, 0.005f);
            }

            m_PlanariaPieceMid = new GameObject("Planaria_MidPiece").transform;
            m_PlanariaPieceMid.SetParent(planariaGroup, false);
            m_PlanariaRegenMid = new GameObject("RegenWormMid").transform;
            m_PlanariaRegenMid.SetParent(m_PlanariaPieceMid, false);
            if (ARStudioModelLibrary.SpawnSketchfabPBR("AI_Planaria", m_PlanariaRegenMid, Vector3.zero, Quaternion.Euler(0f, 0f, -42f), 0.036f) == null)
            {
                var p2 = CreateMeshObject("FallbackP2", m_PlanariaRegenMid, sph, planariaMat);
                p2.transform.localScale = new Vector3(0.012f, 0.012f, 0.005f);
            }

            m_PlanariaPieceTail = new GameObject("Planaria_TailPiece").transform;
            m_PlanariaPieceTail.SetParent(planariaGroup, false);
            m_PlanariaRegenTail = new GameObject("RegenWormBot").transform;
            m_PlanariaRegenTail.SetParent(m_PlanariaPieceTail, false);
            if (ARStudioModelLibrary.SpawnSketchfabPBR("AI_Planaria", m_PlanariaRegenTail, Vector3.zero, Quaternion.Euler(0f, 0f, -42f), 0.036f) == null)
            {
                var p3 = CreateMeshObject("FallbackP3", m_PlanariaRegenTail, sph, planariaMat);
                p3.transform.localScale = new Vector3(0.011f, 0.014f, 0.005f);
            }

            // Sağ Taraf: Denizyıldızında Rejenerasyon (S. 85 Pekiştirme İstasyonu-1 — Kopan koldan yeni denizyıldızı)
            var starMother = Build5ArmStarfish("StarfishMain", m_Stage4_RegenerationRoot, starfishMat, regenGlowMat, out m_StarfishSeveredArm, out m_StarfishRegrownBody);
            starMother.localPosition = new Vector3(0.028f, 0.052f, 0f);

            // Dokununca kesme ve rejenerasyon animasyonunu baştan oynat
            var col = m_Stage4_RegenerationRoot.gameObject.AddComponent<SphereCollider>();
            col.center = new Vector3(0f, 0.052f, 0f);
            col.radius = 0.062f;
            var tap = m_Stage4_RegenerationRoot.gameObject.AddComponent<TapProxy>();
            tap.onTap = () => m_ManualSliceTimer = 0f;

            callouts.AddPin(m_Stage4_RegenerationRoot,
                new Vector3(-0.032f, 0.072f, 0f),
                new Vector3(-0.036f, 0.036f, 0f),
                "Planaryada Rejenerasyon (3 Birey)",
                "Yassı solucan (planarya) 3 parçaya ayrıldığında her parça eksik kısmını tamamlayarak 3 yeni planarya oluşturur.",
                new Color(0.35f, 0.98f, 0.68f));

            callouts.AddPin(m_Stage4_RegenerationRoot,
                new Vector3(0.028f, 0.068f, 0f),
                new Vector3(0.036f, 0.038f, 0f),
                "Denizyıldızında Rejenerasyon",
                "Merkez diskiyle birlikte kopan denizyıldızı kolu kendini tamamlar ve 2 yeni denizyıldızı meydana gelir.",
                new Color(1.00f, 0.62f, 0.22f));

            UpdateStage4Regeneration(0.88f);
        }

        Transform Build5ArmStarfish(string name, Transform parent, Material starMat, Material regenMat, out Transform severedArm, out Transform regrownBody)
        {
            var root = new GameObject(name).transform;
            root.SetParent(parent, false);

            var mainStar = ARStudioModelLibrary.SpawnSketchfabPBR(
                "SF_Starfish", root, Vector3.zero, Quaternion.Euler(0f, 180f, 0f), 0.058f)
                ?? ARStudioModelLibrary.SpawnFitted(
                    "BotanyAndZoologyPack", "Starfish",
                    root, Vector3.zero, Quaternion.Euler(-80f, 0f, 0f), 0.052f, starMat);

            severedArm = new GameObject("SeveredArmUnit").transform;
            severedArm.SetParent(root, false);

            regrownBody = new GameObject("RegrownOther4Arms").transform;
            regrownBody.SetParent(severedArm, false);

            var regenStar = ARStudioModelLibrary.SpawnSketchfabPBR(
                "SF_Starfish", regrownBody, Vector3.zero, Quaternion.Euler(0f, 180f, 36f), 0.050f)
                ?? ARStudioModelLibrary.SpawnFitted(
                    "BotanyAndZoologyPack", "Starfish",
                    regrownBody, Vector3.zero, Quaternion.Euler(-80f, 36f, 0f), 0.048f, regenMat);
            if (mainStar == null || regenStar == null)
            {
                var armMesh = BuildLeafBladeMesh("StarArm", 0.022f, 0.009f, 10, 6);
                for (int i = 0; i < 5; i++)
                {
                    var arm = CreateMeshObject($"Arm_{i}", root, armMesh, starMat);
                    arm.transform.localRotation = Quaternion.Euler(i * 72f, 90f, -90f);
                }
            }

            return root;
        }

        void UpdateStage4Regeneration(float t)
        {
            float sep = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / 0.55f));
            float regrow = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - 0.35f) / 0.65f));

            if (m_PlanariaPieceHead != null) m_PlanariaPieceHead.localPosition = new Vector3(0f, Mathf.Lerp(0.009f, 0.022f, sep), 0f);
            if (m_PlanariaPieceMid != null)  m_PlanariaPieceMid.localPosition  = Vector3.zero;
            if (m_PlanariaPieceTail != null) m_PlanariaPieceTail.localPosition = new Vector3(0f, Mathf.Lerp(-0.009f, -0.022f, sep), 0f);

            float wormGrow = Mathf.Lerp(0.52f, 1.0f, regrow);
            if (m_PlanariaRegenHead != null) m_PlanariaRegenHead.localScale = Vector3.one * wormGrow;
            if (m_PlanariaRegenMid != null)  m_PlanariaRegenMid.localScale  = Vector3.one * wormGrow;
            if (m_PlanariaRegenTail != null) m_PlanariaRegenTail.localScale = Vector3.one * wormGrow;

            if (m_StarfishSeveredArm != null)
                m_StarfishSeveredArm.localPosition = new Vector3(0.018f * sep, -0.020f * sep, 0f);
            if (m_StarfishRegrownBody != null)
                m_StarfishRegrownBody.localScale = Vector3.one * (0.78f * regrow);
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
                float halfW = 0.5f * maxWidth * Mathf.Sin(Mathf.Pow(v, 0.65f) * Mathf.PI);
                float zPos = v * length;

                for (int x = 0; x <= widSegs; x++)
                {
                    float u = x / (float)widSegs;
                    float s = (u - 0.5f) * 2f;
                    verts[vi] = new Vector3(s * halfW, (1f - s * s) * 0.0020f, zPos);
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
                name = "Box",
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
