using System;
using System.Collections.Generic;
using UnityEngine;

namespace MuzafferHoca.AR
{
    /// <summary>
    /// Modül 7 — Denetleyici ve Düzenleyici Sistemler: Sinir Sistemi ve Refleks Yayı
    /// Kitap Sayfaları: S. 109 (PDF 32), S. 111 (PDF 34), S. 112 (PDF 35), S. 113 (PDF 36)
    ///
    /// 4 Anlatım Evresi (Alt sahneler arası pürüzsüz geçiş + 0..1 Timeline + Dokunmatik Etkileşim):
    ///  1. Merkezî Sinir Sistemi (3D Beyin, Beyincik, Omurilik Soğanı, Omurilik — dokunulabilir bölgeler)
    ///  2. Sinir Hücresi (Nöron) — Dendrit, Hücre Gövdesi, Miyelinli Akson ve İmpuls Akışı
    ///  3. İnteraktif Diz Kapağı Refleks Yayı — Çekice/Dize dokununca Duyu -> Omurilik -> Motor -> Bacak Tepkisi
    ///  4. Merkezî & Çevresel Sinir Sistemi Bütünü (S. 113 Pekiştirme İstasyonu-7 I..VI numaralı şema karşılığı)
    /// </summary>
    public class M7_NervousSystemModule : ARModuleBase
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
        static readonly int s_SpeedId          = Shader.PropertyToID("_Speed");
        static readonly int s_PulseCountId     = Shader.PropertyToID("_PulseCount");

        // 4 alt sahne kökü
        Transform m_Stage1_BrainRoot;
        Transform m_Stage2_NeuronRoot;
        Transform m_Stage3_ReflexRoot;
        Transform m_Stage4_BodyRoot;

        // Evre 1: Beyin bölgeleri
        readonly List<BrainRegionPart> m_BrainParts = new();
        ARCalloutSystem m_BrainCallouts;
        int m_SelectedBrainRegion = -1;

        // Evre 2: Nöron
        ARCalloutSystem m_NeuronCallouts;
        Material m_NeuronImpulseMat;
        Transform m_NeuronNucleus;

        // Evre 3: Refleks yayı
        ARCalloutSystem m_ReflexCallouts;
        Transform m_HammerPivot;
        Transform m_LowerLegPivot;
        Transform m_QuadMuscle;
        MeshRenderer m_QuadRenderer;
        MeshRenderer m_SpinalGrayRenderer;
        Material m_SensoryImpulseMat;
        Material m_InterImpulseMat;
        Material m_MotorImpulseMat;
        float m_ReflexPhase;
        bool m_ManualReflexActive;
        float m_ManualReflexTimer;

        // Evre 4: Tüm vücut sinir ağı (S. 109 & 113)
        ARCalloutSystem m_BodyCallouts;

        bool m_Built;

        sealed class BrainRegionPart : MonoBehaviour, IARTappable
        {
            public int regionIndex;
            public string regionName;
            public MeshRenderer[] renderers;
            public ARCalloutPin pin;
            public Action<int> onTapped;

            public void OnARTap(RaycastHit hit) => onTapped?.Invoke(regionIndex);
        }

        sealed class ReflexTriggerTarget : MonoBehaviour, IARTappable
        {
            public Action onTriggered;
            public void OnARTap(RaycastHit hit) => onTriggered?.Invoke();
        }

        void Awake()
        {
            EnsureStepsConfigured();
            EnsureBuilt();
        }

        void EnsureStepsConfigured()
        {
            useTimeline = true;
            playDuration = 18f;
            stepSeekDuration = 0.75f;

            if (steps != null && steps.Count == 4) return;
            steps = new List<ARModuleStep>
            {
                new ARModuleStep
                {
                    title = "Merkezî Sinir Sistemi",
                    description = "Beyin, Beyincik, Omurilik Soğanı ve Omurilikten oluşur. Görevlerini görmek için 3D beyin bölgelerine dokunun!",
                    timelineStart = 0.00f
                },
                new ARModuleStep
                {
                    title = "Sinir Hücresi (Nöron)",
                    description = "Duyu organlarından gelen uyarılar dendritlerden alınır, hücre gövdesinden geçerek miyelinli akson boyunca elektrik impulsu olarak iletilir.",
                    timelineStart = 0.25f
                },
                new ARModuleStep
                {
                    title = "Diz Kapağı Refleksi",
                    description = "Refleks çekicine veya dize dokunun! Uyarı duyu nöronuyla Omuriliğe gider, beyne uğramadan motor nöronla bacak kasına ani tepki verir.",
                    timelineStart = 0.50f
                },
                new ARModuleStep
                {
                    title = "Merkezî ve Çevresel Ağ",
                    description = "Merkezî sinir sistemi (I-IV) yönetim merkezidir; Çevresel sinir sistemi (V-VI) tüm vücuda dağılan sinir ağıyla iletişimi sağlar.",
                    timelineStart = 0.75f
                }
            };
        }

        public void EnsureBuilt()
        {
            if (m_Built) return;
            m_Built = true;

            ResolveFallbackMaterials();

            m_Stage1_BrainRoot  = CreateSubStage("Stage1_BrainAnatomy");
            m_Stage2_NeuronRoot = CreateSubStage("Stage2_NeuronImpulse");
            m_Stage3_ReflexRoot = CreateSubStage("Stage3_ReflexArc");
            m_Stage4_BodyRoot   = CreateSubStage("Stage4_FullNervousSystem");

            BuildStage1_BrainAnatomy(m_Stage1_BrainRoot);
            BuildStage2_Neuron(m_Stage2_NeuronRoot);
            BuildStage3_ReflexArc(m_Stage3_ReflexRoot);
            BuildStage4_FullBodyNetwork(m_Stage4_BodyRoot);

            ActivateSubStage(0);
        }

        void ResolveFallbackMaterials()
        {
            if (organicTemplate == null)
            {
                var sh = Shader.Find("MuzafferHoca/ARStudio/OrganicSSS");
                if (sh == null) sh = Shader.Find("Universal Render Pipeline/Lit");
                if (sh != null) organicTemplate = new Material(sh);
            }
            if (hologramTemplate == null)
            {
                var sh = Shader.Find("MuzafferHoca/ARStudio/HologramXRay");
                if (sh == null) sh = Shader.Find("Sprites/Default");
                if (sh != null) hologramTemplate = new Material(sh);
            }
            if (impulseTemplate == null)
            {
                var sh = Shader.Find("MuzafferHoca/ARStudio/ImpulseFlow");
                if (sh == null) sh = Shader.Find("Sprites/Default");
                if (sh != null) impulseTemplate = new Material(sh);
            }
            if (calloutLineMaterial == null)
            {
                var sh = Shader.Find("Sprites/Default");
                if (sh != null)
                {
                    calloutLineMaterial = new Material(sh) { color = new Color(0.25f, 0.88f, 1f, 0.9f) };
                }
            }
        }

        Transform CreateSubStage(string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.transform.localPosition = Vector3.zero;
            go.transform.localRotation = Quaternion.identity;
            go.transform.localScale = Vector3.one;
            return go.transform;
        }

        // =====================================================================
        // EVRE 1: 3D BEYİN ANATOMİSİ (Beyin, Beyincik, Omurilik Soğanı, Omurilik)
        // =====================================================================

        void BuildStage1_BrainAnatomy(Transform root)
        {
            var holder = new GameObject("BrainAssembly").transform;
            holder.SetParent(root, false);
            holder.localPosition = new Vector3(0f, 0.068f, 0f);

            var cerebrumMat = CreateOrganicMaterial(
                new Color(0.95f, 0.62f, 0.66f, 1f),
                new Color(0.92f, 0.24f, 0.28f, 1f),
                0.56f,
                new Color(0.25f, 0.92f, 1f, 1f));

            var cerebellumMat = CreateOrganicMaterial(
                new Color(0.84f, 0.48f, 0.58f, 1f),
                new Color(0.85f, 0.20f, 0.30f, 1f),
                0.52f,
                new Color(0.35f, 1.0f, 0.55f, 1f));

            var medullaMat = CreateOrganicMaterial(
                new Color(0.96f, 0.78f, 0.74f, 1f),
                new Color(0.95f, 0.35f, 0.30f, 1f),
                0.62f,
                new Color(0.20f, 0.85f, 1.0f, 1f));

            var spinalMat = CreateOrganicMaterial(
                new Color(0.98f, 0.84f, 0.65f, 1f),
                new Color(0.95f, 0.45f, 0.20f, 1f),
                0.60f,
                new Color(1.0f, 0.72f, 0.22f, 1f));

            GameObject cerebrumGo = null, cerebellumGo = null, medullaGo = null, spinalGo = null;
            MeshRenderer[] cerebrumRenderers = null;
            MeshRenderer[] cerebellumRenderers = null;

            // Gerçek PBR Dokulu & Normal-Map'li Sketchfab İnsan Beyni (SF_BrainVascular — 3/4 yan profil)
            var pbrBrain = ARStudioModelLibrary.SpawnSketchfabPBR(
                "SF_BrainVascular",
                holder,
                new Vector3(0f, 0.012f, 0f),
                Quaternion.Euler(0f, 118f, 0f),
                0.098f);

            Vector3 cPos, cbPos, mPos, sPos;

            if (pbrBrain != null)
            {
                var cList = new List<MeshRenderer>();
                var cbList = new List<MeshRenderer>();
                foreach (var r in pbrBrain.GetComponentsInChildren<MeshRenderer>(true))
                {
                    if (r == null) continue;
                    // Kalıcı PBR .mat dosyalarını bozmamak için çalışma zamanı kopyası oluştur (Highlight/Dim destekli OrganicSSS!)
                    var mats = r.sharedMaterials;
                    if (mats != null && mats.Length > 0)
                    {
                        var cloned = new Material[mats.Length];
                        for (int mi = 0; mi < mats.Length; mi++)
                            cloned[mi] = mats[mi] != null ? new Material(mats[mi]) : null;
                        r.sharedMaterials = cloned;
                    }

                    string rn = r.gameObject.name;
                    if (rn.IndexOf("Cerebllum", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        rn.IndexOf("Cerebellum", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        cbList.Add(r);
                    }
                    else
                    {
                        cList.Add(r);
                    }
                }
                cerebrumRenderers = cList.ToArray();
                cerebellumRenderers = cbList.ToArray();

                Bounds brainB = ARStudioModelLibrary.GetBoundsInSpace(pbrBrain, holder);
                cPos = brainB.center + new Vector3(-0.004f, brainB.extents.y * 0.28f, 0.004f);
                cbPos = cbList.Count > 0
                    ? ARStudioModelLibrary.GetBoundsCenterInSpace(cbList[0].gameObject, holder)
                    : brainB.center + new Vector3(0.016f, -brainB.extents.y * 0.56f, -0.010f);

                cerebrumGo = new GameObject("Beyin_CerebrumProxy");
                cerebrumGo.transform.SetParent(holder, false);
                cerebrumGo.transform.localPosition = cPos;
                AddSphereCollider(cerebrumGo, Vector3.zero, 0.036f);

                cerebellumGo = new GameObject("Beyincik_CerebellumProxy");
                cerebellumGo.transform.SetParent(holder, false);
                cerebellumGo.transform.localPosition = cbPos;
                AddSphereCollider(cerebellumGo, Vector3.zero, 0.020f);

                // Beyin tabanından aşağı inen Omurilik Soğanı + Omurilik sütunu
                mPos = new Vector3(brainB.center.x + 0.002f, brainB.min.y + 0.004f, brainB.center.z - 0.002f);
                medullaGo = CreateMeshObject("OmurilikSogani_Medulla", holder, BuildMedullaMesh(), medullaMat);
                medullaGo.transform.localPosition = mPos;
                medullaGo.transform.localScale = Vector3.one * 0.88f;
                AddSphereCollider(medullaGo, Vector3.zero, 0.014f);

                Vector3 scTop = mPos + new Vector3(0.001f, -0.005f, 0.001f);
                Vector3 scMid = scTop + new Vector3(0.0015f, -0.014f, 0.0015f);
                Vector3 scBot = scTop + new Vector3(0.003f, -0.028f, 0.003f);
                var scCurve = SampleCatmullCurve(scTop, scTop + new Vector3(0.001f, -0.008f, 0.001f), scMid, scBot, 16);
                spinalGo = CreateMeshObject("OmurilikColumn", holder, BuildTubeMesh(scCurve, 0.0046f, 14, false, 0.0028f), spinalMat);
                AddSphereCollider(spinalGo, scMid, 0.016f);
                sPos = Vector3.Lerp(scTop, scBot, 0.50f);
            }
            else
            {
                cerebrumGo = CreateMeshObject("Beyin_Cerebrum", holder, BuildCerebrumMesh(), cerebrumMat);
                AddSphereCollider(cerebrumGo, new Vector3(0f, 0.008f, 0f), 0.036f);
                cerebellumGo = CreateMeshObject("Beyincik_Cerebellum", holder, BuildCerebellumMesh(), cerebellumMat);
                cerebellumGo.transform.localPosition = new Vector3(0f, -0.017f, -0.022f);
                AddSphereCollider(cerebellumGo, Vector3.zero, 0.018f);
                medullaGo = CreateMeshObject("OmurilikSogani_Medulla", holder, BuildMedullaMesh(), medullaMat);
                medullaGo.transform.localPosition = new Vector3(0f, -0.022f, -0.005f);
                AddSphereCollider(medullaGo, Vector3.zero, 0.013f);
                spinalGo = CreateMeshObject("Omurilik_SpinalCord", holder, BuildSpinalCordMesh(), spinalMat);
                spinalGo.transform.localPosition = new Vector3(0f, -0.044f, -0.007f);
                AddSphereCollider(spinalGo, new Vector3(0f, 0.002f, 0f), 0.016f);

                cPos = ARStudioModelLibrary.GetBoundsCenterInSpace(cerebrumGo, holder);
                cbPos = ARStudioModelLibrary.GetBoundsCenterInSpace(cerebellumGo, holder);
                mPos = ARStudioModelLibrary.GetBoundsCenterInSpace(medullaGo, holder);
                sPos = ARStudioModelLibrary.GetBoundsCenterInSpace(spinalGo, holder);
            }

            // Callout Sistemi (S. 112'deki renk kodlarıyla birebir uyumlu!)
            m_BrainCallouts = root.gameObject.AddComponent<ARCalloutSystem>();
            var pinBeyin = m_BrainCallouts.AddPin(
                holder,
                cPos + new Vector3(-0.006f, 0.014f, -0.008f),
                new Vector3(-0.055f, 0.042f, 0f),
                "Beyin",
                "Öğrenme, hafıza ve yönetim merkezidir. Duyu organlarını, istemli hareketleri, kan basıncını ve vücut sıcaklığını düzenler.",
                new Color(0.96f, 0.45f, 0.68f, 1f));

            var pinBeyincik = m_BrainCallouts.AddPin(
                holder,
                cbPos + new Vector3(0.006f, 0.0f, -0.004f),
                new Vector3(0.058f, 0.022f, 0f),
                "Beyincik",
                "Vücudun denge ve hareket merkezidir. Bilinçli kas hareketlerinin uyumlu (koordineli) yapılmasını sağlar.",
                new Color(0.45f, 0.88f, 0.42f, 1f));

            var pinMedulla = m_BrainCallouts.AddPin(
                holder,
                mPos,
                new Vector3(-0.058f, -0.005f, 0f),
                "Omurilik Soğanı",
                "Solunum, dolaşım, sindirim ve boşaltım sistemlerini; yutma, çiğneme, öksürme ve hapşırma olaylarını düzenler.",
                new Color(0.18f, 0.82f, 0.96f, 1f));

            var pinOmurilik = m_BrainCallouts.AddPin(
                holder,
                sPos,
                new Vector3(0.052f, -0.020f, 0f),
                "Omurilik",
                "Refleks davranışlarını yönetir. Merkezî sinir sistemi ile vücut organları arasındaki bağlantıyı sağlar.",
                new Color(0.98f, 0.64f, 0.24f, 1f));

            RegisterBrainPart(cerebrumGo,   0, "Beyin",           pinBeyin,    cerebrumRenderers);
            RegisterBrainPart(cerebellumGo, 1, "Beyincik",        pinBeyincik, cerebellumRenderers);
            RegisterBrainPart(medullaGo,    2, "Omurilik Soğanı", pinMedulla);
            RegisterBrainPart(spinalGo,     3, "Omurilik",        pinOmurilik);
        }

        void RegisterBrainPart(GameObject go, int index, string partName, ARCalloutPin pin, MeshRenderer[] explicitRenderers = null)
        {
            var part = go.AddComponent<BrainRegionPart>();
            part.regionIndex = index;
            part.regionName = partName;
            part.renderers = explicitRenderers ?? go.GetComponentsInChildren<MeshRenderer>();
            part.pin = pin;
            part.onTapped = SelectBrainRegion;
            pin.Selected += _ => SelectBrainRegion(index, false);
            m_BrainParts.Add(part);
        }

        public void SelectBrainRegion(int index) => SelectBrainRegion(index, true);

        void SelectBrainRegion(int index, bool expandPin)
        {
            if (m_SelectedBrainRegion == index && expandPin)
                index = -1; // İkinci dokunuşta tüm bölgeleri normale döndür

            m_SelectedBrainRegion = index;

            for (int i = 0; i < m_BrainParts.Count; i++)
            {
                var p = m_BrainParts[i];
                bool selected = (index == i);
                float hl = selected ? 1f : 0f;
                float dim = (index >= 0 && !selected) ? 0.52f : 0f;

                foreach (var r in p.renderers)
                {
                    if (r == null || r.sharedMaterial == null) continue;
                    r.sharedMaterial.SetFloat(s_HighlightId, hl);
                    r.sharedMaterial.SetFloat(s_DimId, dim);
                }

                if (expandPin && p.pin != null)
                    p.pin.SetExpanded(selected);
            }
        }

        // =====================================================================
        // EVRE 2: SİNİR HÜCRESİ (NÖRON) VE İMPULS AKIŞI (S. 111, Görsel 3.2.4)
        // =====================================================================

        void BuildStage2_Neuron(Transform root)
        {
            var holder = new GameObject("NeuronAssembly").transform;
            holder.SetParent(root, false);
            holder.localPosition = new Vector3(0f, 0.042f, 0f);

            var somaMat = CreateOrganicMaterial(
                new Color(0.48f, 0.36f, 0.88f, 1f),
                new Color(0.85f, 0.28f, 0.68f, 1f),
                0.65f,
                new Color(0.35f, 0.92f, 1f, 1f));

            var myelinMat = CreateOrganicMaterial(
                new Color(0.98f, 0.80f, 0.32f, 1f),
                new Color(1.0f, 0.55f, 0.15f, 1f),
                0.72f,
                new Color(1f, 0.9f, 0.4f, 1f));

            var nucleusMat = CreateHologramMaterial(new Color(0.95f, 0.45f, 0.85f, 1f), 0.35f, 1.8f);

            // Gerçek PBR Dokulu Sketchfab Nöron Modeli (SF_Neuron — Soma, Çekirdek, Dendritler ve Miyelinli Akson)
            Vector3 somaPos = new Vector3(-0.042f, 0.006f, 0f);
            Vector3 axonStart = somaPos + new Vector3(0.012f, 0f, 0f);
            Vector3 axonEnd   = new Vector3(0.048f, -0.004f, 0f);

            var pbrNeuron = ARStudioModelLibrary.SpawnSketchfabPBR(
                "SF_Neuron",
                holder,
                new Vector3(0f, 0.004f, 0f),
                Quaternion.Euler(0f, 180f, 0f),
                0.132f);

            GameObject somaGo;
            Vector3[] axonCurve;

            if (pbrNeuron != null)
            {
                // En uzun ekseni yatay (X) eksenine hizala ki soldan sağa impuls akışı net okunsun
                Bounds nb = ARStudioModelLibrary.GetBoundsInSpace(pbrNeuron, holder);
                if (nb.size.y > nb.size.x * 1.18f && nb.size.y >= nb.size.z)
                {
                    pbrNeuron.transform.localRotation = Quaternion.Euler(0f, 180f, -90f);
                    nb = ARStudioModelLibrary.GetBoundsInSpace(pbrNeuron, holder);
                }
                else if (nb.size.z > nb.size.x * 1.18f)
                {
                    pbrNeuron.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);
                    nb = ARStudioModelLibrary.GetBoundsInSpace(pbrNeuron, holder);
                }

                somaPos = new Vector3(nb.min.x + nb.size.x * 0.28f, nb.center.y - 0.004f, nb.center.z);
                axonStart = new Vector3(nb.center.x + 0.002f, nb.center.y + 0.006f, nb.center.z - 0.004f);
                axonEnd = new Vector3(nb.max.x - 0.003f, nb.max.y - 0.004f, nb.center.z - 0.004f);

                somaGo = new GameObject("SomaAnchor");
                somaGo.transform.SetParent(holder, false);
                somaGo.transform.localPosition = somaPos;

                var nucGo = CreateMeshObject("Nucleus", somaGo.transform, BuildSphereMesh(0.0045f, 16, 12), nucleusMat);
                m_NeuronNucleus = nucGo.transform;

                axonCurve = SampleCatmullCurve(
                    axonStart,
                    Vector3.Lerp(axonStart, axonEnd, 0.35f),
                    Vector3.Lerp(axonStart, axonEnd, 0.70f),
                    axonEnd, 28);
            }
            else
            {
                somaGo = CreateMeshObject("Soma", holder, BuildNeuronSomaMesh(), somaMat);
                somaGo.transform.localPosition = somaPos;
                Vector3[] dendriteDirs =
                {
                    new(-0.9f,  0.45f,  0.2f), new(-0.95f, 0.05f, -0.3f),
                    new(-0.8f, -0.50f,  0.25f), new(-0.5f,  0.80f, -0.2f),
                    new(-0.45f,-0.80f, -0.25f), new(-0.7f,  0.30f,  0.65f),
                    new(-0.7f, -0.25f, -0.68f)
                };
                foreach (var dir in dendriteDirs)
                {
                    var dMesh = BuildTaperedBranchMesh(Vector3.zero, dir.normalized * 0.026f, 0.0032f, 0.0006f);
                    CreateMeshObject("Dendrite", somaGo.transform, dMesh, somaMat);
                }

                var nucGo = CreateMeshObject("Nucleus", somaGo.transform, BuildSphereMesh(0.0075f, 16, 12), nucleusMat);
                m_NeuronNucleus = nucGo.transform;

                axonCurve = SampleCatmullCurve(
                    axonStart,
                    new Vector3(-0.012f, 0.012f, 0.008f),
                    new Vector3(0.020f, -0.010f, -0.006f),
                    axonEnd, 28);

                CreateMeshObject("AxonCore", holder, BuildTubeMesh(axonCurve, 0.0022f, 10), somaMat);

                const int sheathCount = 5;
                for (int s = 0; s < sheathCount; s++)
                {
                    float t0 = Mathf.Lerp(0.08f, 0.88f, s / (float)sheathCount) + 0.015f;
                    float t1 = Mathf.Lerp(0.08f, 0.88f, (s + 1) / (float)sheathCount) - 0.015f;
                    var segPts = SlicePolyline(axonCurve, t0, t1);
                    CreateMeshObject($"Myelin_{s + 1}", holder, BuildTubeMesh(segPts, 0.0048f, 12, true), myelinMat);
                }

                Vector3[] termOffsets =
                {
                    new(0.018f,  0.012f,  0.008f),
                    new(0.020f,  0.000f, -0.010f),
                    new(0.017f, -0.013f,  0.005f)
                };
                foreach (var off in termOffsets)
                {
                    var tMesh = BuildTaperedBranchMesh(axonEnd, axonEnd + off, 0.0022f, 0.0010f);
                    CreateMeshObject("AxonTerminal", holder, tMesh, somaMat);
                    var bulb = CreateMeshObject("SynapseBulb", holder, BuildSphereMesh(0.0024f, 10, 8), myelinMat);
                    bulb.transform.localPosition = axonEnd + off;
                }
            }

            // Canlı İmpuls Hattı (ImpulseFlow.shader — Döngü modu)
            m_NeuronImpulseMat = CreateImpulseMaterial(new Color(0.20f, 0.90f, 1.0f, 1f), false, 3f, 0.85f);
            CreateFlowLine("ActionPotentialWave", holder, axonCurve, 0.0065f, m_NeuronImpulseMat);

            // Callout Pinleri
            m_NeuronCallouts = root.gameObject.AddComponent<ARCalloutSystem>();
            m_NeuronCallouts.AddPin(
                somaGo.transform,
                new Vector3(-0.008f, 0.010f, 0f),
                new Vector3(-0.025f, 0.038f, 0f),
                "Dendrit & Hücre Gövdesi",
                "Uyarıları diğer hücrelerden alıp elektrik impulsuna dönüştüren çekirdekli merkezdir.",
                new Color(0.65f, 0.48f, 1.0f, 1f));

            m_NeuronCallouts.AddPin(
                holder,
                Vector3.Lerp(axonStart, axonEnd, 0.5f) + new Vector3(0f, 0.006f, 0f),
                new Vector3(0.0f, 0.044f, 0f),
                "Miyelinli Akson",
                "Miyelin kılıf, sinirsel uyarıların (impulsların) akson boyunca çok daha hızlı iletilmesini sağlar.",
                new Color(1.0f, 0.82f, 0.28f, 1f));

            m_NeuronCallouts.AddPin(
                holder,
                axonEnd + new Vector3(0.008f, 0f, 0f),
                new Vector3(0.028f, 0.036f, 0f),
                "Akson Ucu (Sinaps)",
                "Elektriksel uyarının bir sonraki sinir hücresine veya hedef organa aktarıldığı uç kısımdır.",
                new Color(0.22f, 0.92f, 1.0f, 1f));
        }

        // =====================================================================
        // EVRE 3: İNTERAKTİF DİZ KAPAĞI REFLEKS YAYI (S. 111, Görsel 3.2.2)
        // =====================================================================

        void BuildStage3_ReflexArc(Transform root)
        {
            var holder = new GameObject("ReflexArcAssembly").transform;
            holder.SetParent(root, false);
            holder.localPosition = new Vector3(0f, 0.012f, 0f);

            var skinHolMat = CreateHologramMaterial(new Color(0.28f, 0.78f, 1.0f, 1f), 0.05f, 1.15f);
            var boneMat = CreateOrganicMaterial(
                new Color(0.95f, 0.92f, 0.84f, 1f),
                new Color(0.90f, 0.70f, 0.55f, 1f),
                0.45f,
                new Color(1f, 0.9f, 0.6f, 1f));
            var muscleMat = CreateOrganicMaterial(
                new Color(0.86f, 0.26f, 0.30f, 1f),
                new Color(0.95f, 0.15f, 0.18f, 1f),
                0.55f,
                new Color(1.0f, 0.42f, 0.25f, 1f));
            var spinalWhiteMat = CreateOrganicMaterial(
                new Color(0.95f, 0.90f, 0.82f, 1f),
                new Color(0.90f, 0.65f, 0.55f, 1f),
                0.50f,
                new Color(1f, 0.85f, 0.4f, 1f));
            var spinalGrayMat = CreateOrganicMaterial(
                new Color(0.76f, 0.52f, 0.62f, 1f),
                new Color(0.90f, 0.30f, 0.45f, 1f),
                0.55f,
                new Color(1.0f, 0.82f, 0.22f, 1f));

            // 1. Üst Bacak (NIH Visible Human Gerçek Femur Kemiği + Quadriceps Kası)
            Vector3 hipPos  = new Vector3(-0.028f, 0.044f, 0f);
            Vector3 kneePos = new Vector3(0.016f,  0.044f, 0f);

            CreateMeshObject("ThighHologram", holder,
                BuildTaperedBranchMesh(hipPos, kneePos, 0.016f, 0.013f), skinHolMat);

            Quaternion femurRot = Quaternion.FromToRotation(Vector3.up, (hipPos - kneePos).normalized);
            var realFemur = ARStudioModelLibrary.SpawnFitted(
                "M7_KneeAnatomy", "FemurGroup",
                holder, (hipPos + kneePos) * 0.5f, femurRot, 0.046f, boneMat);
            if (realFemur == null)
                CreateMeshObject("FemurBone", holder, BuildTaperedBranchMesh(hipPos, kneePos, 0.0055f, 0.0050f), boneMat);

            var quadGo = CreateMeshObject("QuadricepsMuscle", holder,
                BuildSpindleMuscleMesh(hipPos + new Vector3(0.005f, 0.007f, 0f), kneePos + new Vector3(-0.005f, 0.006f, 0f), 0.0075f), muscleMat);
            m_QuadMuscle = quadGo.transform;
            m_QuadRenderer = quadGo.GetComponent<MeshRenderer>();

            // Diz Kapağı (NIH Visible Human Patella) + Tendon (Dokunulabilir!)
            var patellaGo = ARStudioModelLibrary.SpawnFitted(
                "M7_KneeAnatomy", "Patella",
                holder, kneePos + new Vector3(0.005f, 0.002f, 0f), Quaternion.Euler(0f, 90f, 0f), 0.013f, boneMat)
                ?? CreateMeshObject("Patella", holder, BuildSphereMesh(0.0065f, 12, 10), boneMat);
            patellaGo.transform.localPosition = kneePos + new Vector3(0.005f, 0.002f, 0f);
            AddSphereCollider(patellaGo, Vector3.zero, 0.016f);
            patellaGo.AddComponent<ReflexTriggerTarget>().onTriggered = TriggerManualReflex;

            // 2. Alt Bacak Pivotu (NIH Visible Human Tibia + Fibula — Dizden tekmeyle kalkacak kısım)
            m_LowerLegPivot = new GameObject("LowerLegPivot").transform;
            m_LowerLegPivot.SetParent(holder, false);
            m_LowerLegPivot.localPosition = kneePos;

            Vector3 ankleLocal = new Vector3(0.002f, -0.038f, 0f);
            Vector3 toeLocal   = new Vector3(0.018f, -0.040f, 0f);
            CreateMeshObject("CalfHologram", m_LowerLegPivot,
                BuildTaperedBranchMesh(Vector3.zero, ankleLocal, 0.012f, 0.008f), skinHolMat);

            var realTibia = ARStudioModelLibrary.SpawnFitted(
                "M7_KneeAnatomy", "LowerLegGroup",
                m_LowerLegPivot, new Vector3(0.001f, -0.020f, 0f), Quaternion.Euler(0f, 90f, 0f), 0.040f, boneMat);
            if (realTibia == null)
                CreateMeshObject("TibiaBone", m_LowerLegPivot, BuildTaperedBranchMesh(Vector3.zero, ankleLocal, 0.0045f, 0.0035f), boneMat);

            CreateMeshObject("FootBone", m_LowerLegPivot,
                BuildTaperedBranchMesh(ankleLocal, toeLocal, 0.0045f, 0.0030f), boneMat);

            // 3. Omurilik Enine Kesiti (Kelebek şeklinde Boz Madde + Ak Madde)
            Vector3 spinalCenter = new Vector3(-0.038f, 0.092f, 0f);
            var cordDisc = CreateMeshObject("SpinalCordDisc", holder, BuildDiscMesh(0.016f, 0.005f, 24), spinalWhiteMat);
            cordDisc.transform.localPosition = spinalCenter;
            cordDisc.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);

            var grayButterfly = CreateMeshObject("SpinalGrayButterfly", holder, BuildButterflyGrayMatterMesh(), spinalGrayMat);
            grayButterfly.transform.localPosition = spinalCenter + new Vector3(0f, 0f, 0.003f);
            m_SpinalGrayRenderer = grayButterfly.GetComponent<MeshRenderer>();

            // 4. 3D Refleks Çekici (Dokunulabilir!)
            m_HammerPivot = new GameObject("ReflexHammerPivot").transform;
            m_HammerPivot.SetParent(holder, false);
            m_HammerPivot.localPosition = kneePos + new Vector3(0.034f, 0.018f, 0f);

            var hammerHandleMat = CreateOrganicMaterial(new Color(0.75f, 0.82f, 0.90f, 1f), Color.white, 0.8f, Color.cyan);
            var hammerRubberMat = CreateOrganicMaterial(new Color(0.95f, 0.32f, 0.22f, 1f), Color.red, 0.5f, Color.yellow);
            var handleGo = CreateMeshObject("HammerHandle", m_HammerPivot,
                BuildTaperedBranchMesh(Vector3.zero, new Vector3(-0.022f, -0.012f, 0f), 0.0018f, 0.0018f), hammerHandleMat);
            var headGo = CreateMeshObject("HammerRubberHead", m_HammerPivot,
                BuildTaperedBranchMesh(new Vector3(-0.022f, -0.018f, 0f), new Vector3(-0.022f, -0.004f, 0f), 0.0048f, 0.0032f), hammerRubberMat);
            AddSphereCollider(headGo, Vector3.zero, 0.016f);
            headGo.AddComponent<ReflexTriggerTarget>().onTriggered = TriggerManualReflex;

            // 5. Sinir Hatları (Duyu = Mavi, Ara = Altın, Motor = Kırmızı — Mode 1 Progress)
            var sensoryPts = SampleCatmullCurve(
                kneePos + new Vector3(0.005f, 0.002f, 0f),
                new Vector3(0.006f, 0.068f, 0.010f),
                new Vector3(-0.018f, 0.088f, 0.008f),
                spinalCenter + new Vector3(0.006f, 0.006f, 0.004f), 24);

            var interPts = new Vector3[]
            {
                spinalCenter + new Vector3(0.006f,  0.006f, 0.004f),
                spinalCenter + new Vector3(0.000f,  0.000f, 0.005f),
                spinalCenter + new Vector3(0.006f, -0.006f, 0.004f)
            };

            var motorPts = SampleCatmullCurve(
                spinalCenter + new Vector3(0.006f, -0.006f, 0.004f),
                new Vector3(-0.022f, 0.072f, -0.006f),
                new Vector3(-0.012f, 0.056f, -0.004f),
                hipPos + new Vector3(0.022f, 0.007f, 0f), 24);

            m_SensoryImpulseMat = CreateImpulseMaterial(new Color(0.18f, 0.78f, 1.0f, 1f), true, 1f, 1f);
            m_InterImpulseMat   = CreateImpulseMaterial(new Color(1.00f, 0.86f, 0.22f, 1f), true, 1f, 1f);
            m_MotorImpulseMat   = CreateImpulseMaterial(new Color(1.00f, 0.28f, 0.24f, 1f), true, 1f, 1f);

            CreateFlowLine("SensoryNeuronLine", holder, sensoryPts, 0.0042f, m_SensoryImpulseMat);
            CreateFlowLine("InterNeuronLine",   holder, interPts,   0.0045f, m_InterImpulseMat);
            CreateFlowLine("MotorNeuronLine",   holder, motorPts,   0.0042f, m_MotorImpulseMat);

            // Callout Pinleri
            m_ReflexCallouts = root.gameObject.AddComponent<ARCalloutSystem>();
            var hammerPin = m_ReflexCallouts.AddPin(
                patellaGo.transform,
                Vector3.zero,
                new Vector3(0.046f, 0.012f, 0f),
                "1. Uyarı (Dokun & Test Et!)",
                "Diz kapağı kirişine vurulduğunda duyu almaçları uyarılır ve mavi duyu nöronuyla Omuriliğe sinyal gider.",
                new Color(0.22f, 0.85f, 1.0f, 1f));
            hammerPin.Selected += _ => TriggerManualReflex();

            m_ReflexCallouts.AddPin(
                cordDisc.transform,
                Vector3.zero,
                new Vector3(-0.042f, 0.024f, 0f),
                "2. Omurilik (Refleks Merkezi)",
                "Doğuştan gelen diz kapağı refleksi BEYNE UĞRAMADAN doğrudan Omurilikte değerlendirilir!",
                new Color(1.0f, 0.82f, 0.25f, 1f));

            m_ReflexCallouts.AddPin(
                holder,
                (hipPos + kneePos) * 0.5f + new Vector3(0f, 0.008f, 0f),
                new Vector3(-0.044f, -0.022f, 0f),
                "3. Motor Tepki (Kasılma)",
                "Omurilikten çıkan kırmızı motor nöron bacak kasını kasar ve ayak istemsizce yukarı kalkar.",
                new Color(1.0f, 0.35f, 0.30f, 1f));

            ApplyReflexPose(0f);
        }

        public void TriggerManualReflex()
        {
            m_ManualReflexActive = true;
            m_ManualReflexTimer = 0f;
        }

        void ApplyReflexPose(float phase01)
        {
            m_ReflexPhase = Mathf.Clamp01(phase01);

            // A) Çekiç vuruşu (0.00 -> 0.22 vuruş, 0.22 -> 0.40 geri çekilme)
            float hammerAngle;
            if (m_ReflexPhase < 0.22f)
            {
                float k = m_ReflexPhase / 0.22f;
                hammerAngle = Mathf.Lerp(28f, -14f, ARTween.Evaluate(ARE.InCubic, k));
            }
            else if (m_ReflexPhase < 0.45f)
            {
                float k = (m_ReflexPhase - 0.22f) / 0.23f;
                hammerAngle = Mathf.Lerp(-14f, 22f, ARTween.Evaluate(ARE.OutCubic, k));
            }
            else hammerAngle = 22f;

            if (m_HammerPivot != null)
                m_HammerPivot.localRotation = Quaternion.Euler(0f, 0f, hammerAngle);

            // B) Mavi Duyu Nöronu İmpulsu (0.18 -> 0.50)
            float sensoryP = Mathf.InverseLerp(0.18f, 0.50f, m_ReflexPhase);
            if (m_SensoryImpulseMat != null) m_SensoryImpulseMat.SetFloat(s_ProgressId, sensoryP);

            // C) Omurilik Ara Nöron (0.46 -> 0.64)
            float interP = Mathf.InverseLerp(0.46f, 0.64f, m_ReflexPhase);
            if (m_InterImpulseMat != null) m_InterImpulseMat.SetFloat(s_ProgressId, interP);
            if (m_SpinalGrayRenderer != null && m_SpinalGrayRenderer.sharedMaterial != null)
            {
                float grayGlow = Mathf.Sin(interP * Mathf.PI);
                m_SpinalGrayRenderer.sharedMaterial.SetFloat(s_HighlightId, grayGlow);
            }

            // D) Kırmızı Motor Nöron (0.58 -> 0.84) + Kas Kasılması & Bacak Tekmesi (0.72 -> 1.00)
            float motorP = Mathf.InverseLerp(0.58f, 0.84f, m_ReflexPhase);
            if (m_MotorImpulseMat != null) m_MotorImpulseMat.SetFloat(s_ProgressId, motorP);

            float kickWindow = Mathf.InverseLerp(0.72f, 1.0f, m_ReflexPhase);
            float kickCurve = Mathf.Sin(kickWindow * Mathf.PI); // 0 -> 1 -> 0
            if (m_LowerLegPivot != null)
                m_LowerLegPivot.localRotation = Quaternion.Euler(0f, 0f, kickCurve * 38f);

            if (m_QuadMuscle != null)
                m_QuadMuscle.localScale = new Vector3(1f, 1f + kickCurve * 0.28f, 1f + kickCurve * 0.22f);
            if (m_QuadRenderer != null && m_QuadRenderer.sharedMaterial != null)
                m_QuadRenderer.sharedMaterial.SetFloat(s_HighlightId, kickCurve);
        }

        // =====================================================================
        // EVRE 4: MERKEZÎ VE ÇEVRESEL SİNİR SİSTEMİ BÜTÜNÜ (S. 109 & S. 113)
        // =====================================================================

        void BuildStage4_FullBodyNetwork(Transform root)
        {
            var holder = new GameObject("FullBodyAssembly").transform;
            holder.SetParent(root, false);
            holder.localPosition = new Vector3(0f, 0.006f, 0f);

            var bodyHolMat = CreateHologramMaterial(new Color(0.24f, 0.80f, 1.0f, 1f), 0.22f, 1.85f);
            var cnsMat = CreateOrganicMaterial(
                new Color(0.98f, 0.42f, 0.48f, 1f),
                new Color(1.0f, 0.20f, 0.25f, 1f),
                0.65f,
                new Color(1f, 0.75f, 0.25f, 1f));
            cnsMat.SetFloat(s_HighlightId, 0.45f);

            var pnsFlowMat = CreateImpulseMaterial(new Color(0.22f, 0.92f, 1.0f, 1f), false, 4f, 0.7f);

            // Gerçek PBR Tüm Vücut Sinir Ağı (SF_NervousBody) — aşırı soluk dış vücut silüet hayaleti olmadan net gösterim
            var pbrNervousBody = ARStudioModelLibrary.SpawnSketchfabPBR(
                "SF_NervousBody",
                holder,
                new Vector3(0f, 0.002f, 0f),
                Quaternion.Euler(0f, 180f, 0f),
                0.130f,
                bottomAlignY: true);

            if (pbrNervousBody == null)
            {
                var realBody = ARStudioModelLibrary.SpawnAlignedAssembly(
                    "HumanBodyShell",
                    null,
                    holder,
                    Vector3.zero,
                    Quaternion.Euler(0f, 180f, 0f),
                    0.130f,
                    _ => bodyHolMat,
                    out _,
                    bottomAlignY: true);
                if (realBody == null)
                    CreateMeshObject("BodyTorsoHead", holder, BuildHumanSilhouetteMesh(), bodyHolMat);
            }

            // Merkezî Sinir Sistemi (PBR SF_BrainVascular kafa içi minyatürü!)
            var pbrCnsBrain = ARStudioModelLibrary.SpawnSketchfabPBR(
                "SF_BrainVascular",
                holder,
                new Vector3(0f, 0.116f, 0f),
                Quaternion.Euler(0f, 180f, 0f),
                0.025f);
            if (pbrCnsBrain == null && pbrNervousBody == null)
            {
                var brainMini = CreateMeshObject("CNS_Brain", holder, BuildSphereMesh(0.011f, 16, 12), cnsMat);
                brainMini.transform.localPosition = new Vector3(0f, 0.112f, 0f);
                var spinalAxis = new Vector3[]
                {
                    new(0f, 0.106f, -0.002f),
                    new(0f, 0.084f, -0.002f),
                    new(0f, 0.056f, -0.001f)
                };
                CreateMeshObject("CNS_SpinalCord", holder, BuildTubeMesh(spinalAxis, 0.0022f, 10), cnsMat);
            }

            // Çevresel Sinir Sistemi Ağları (Kollar = V, Gövde ve Bacaklar = VI — gövdeyi sıkı sarar)
            Vector3[][] pnsBranches =
            {
                // Sol & Sağ Kol Sinirleri
                new Vector3[] { new(0f, 0.090f, 0f), new(-0.015f, 0.085f, 0f), new(-0.025f, 0.068f, 0.002f), new(-0.028f, 0.052f, 0.004f) },
                new Vector3[] { new(0f, 0.090f, 0f), new( 0.015f, 0.085f, 0f), new( 0.025f, 0.068f, 0.002f), new( 0.028f, 0.052f, 0.004f) },
                // Göğüs / Kaburga Sinirleri
                new Vector3[] { new(0f, 0.078f, 0f), new(-0.012f, 0.072f, 0.004f), new(-0.016f, 0.064f, 0.005f) },
                new Vector3[] { new(0f, 0.078f, 0f), new( 0.012f, 0.072f, 0.004f), new( 0.016f, 0.064f, 0.005f) },
                new Vector3[] { new(0f, 0.066f, 0f), new(-0.012f, 0.060f, 0.004f), new(-0.015f, 0.052f, 0.004f) },
                new Vector3[] { new(0f, 0.066f, 0f), new( 0.012f, 0.060f, 0.004f), new( 0.015f, 0.052f, 0.004f) },
                // Sol & Sağ Bacak (Siyatik) Sinirleri
                new Vector3[] { new(0f, 0.052f, 0f), new(-0.009f, 0.038f, 0f), new(-0.010f, 0.024f, 0.002f), new(-0.011f, 0.012f, 0.003f) },
                new Vector3[] { new(0f, 0.052f, 0f), new( 0.009f, 0.038f, 0f), new( 0.010f, 0.024f, 0.002f), new( 0.011f, 0.012f, 0.003f) }
            };

            for (int b = 0; b < pnsBranches.Length; b++)
                CreateFlowLine($"PNS_Branch_{b}", holder, pnsBranches[b], 0.0022f, pnsFlowMat);

            // S. 113 Pekiştirme İstasyonu-7 Numaralı Etiketleri (I..VI)
            m_BodyCallouts = root.gameObject.AddComponent<ARCalloutSystem>();
            m_BodyCallouts.AddPin(
                holder,
                new Vector3(0f, 0.114f, 0f),
                new Vector3(0.048f, 0.014f, 0f),
                "I - II - III: Beyin Bölümleri",
                "Merkezî Sinir Sistemi: I-Beyin (Yönetim/Hafıza), II-Omurilik Soğanı (İç Sistemler), III-Beyincik (Denge).",
                new Color(1.0f, 0.45f, 0.52f, 1f));

            m_BodyCallouts.AddPin(
                holder,
                new Vector3(0f, 0.072f, 0f),
                new Vector3(0.050f, -0.004f, 0f),
                "IV: Omurilik (Merkezî)",
                "Merkezî sinir sisteminin omurga içindeki bölümüdür; refleks davranışlarını yönetir (I, II, III ve IV Merkezîdir).",
                new Color(1.0f, 0.72f, 0.25f, 1f));

            m_BodyCallouts.AddPin(
                holder,
                new Vector3(-0.025f, 0.064f, 0f),
                new Vector3(-0.048f, 0.006f, 0f),
                "V - VI: Çevresel Sinir Sistemi",
                "Tüm vücuda (kollara V, bacaklara VI) dağılan sinir ağıdır; merkezî sinir sistemi ile organlar arasındaki iletişimi sağlar.",
                new Color(0.22f, 0.90f, 1.0f, 1f));
        }

        // =====================================================================
        // YAŞAM DÖNGÜSÜ VE TIMELINE KANCALARI (ARModuleBase)
        // =====================================================================

        protected override void OnModuleShown()
        {
            EnsureStepsConfigured();
            EnsureBuilt();
            SelectBrainRegion(-1, false);
        }

        protected override void OnStepEntered(int index, bool instant)
        {
            EnsureBuilt();
            ActivateSubStage(index);
            if (index == 2) TriggerManualReflex();
        }

        protected override void OnTimelineChanged(float t, bool instant)
        {
            EnsureBuilt();

            // Evre 3 (0.50..0.75) içindeyken zaman çizelgesi refleks animasyonunu sürer
            if (CurrentStep == 2 && !m_ManualReflexActive)
            {
                float localT = Mathf.InverseLerp(0.50f, 0.75f, t);
                ApplyReflexPose(localT);
            }
        }

        protected override void OnModuleReset()
        {
            SelectBrainRegion(-1);
            m_ManualReflexActive = false;
            ApplyReflexPose(0f);
        }

        protected override void Update()
        {
            base.Update();
            if (!IsShown) return;

            // Evre 2: Nöron çekirdeği hafif nabız
            if (m_NeuronNucleus != null && m_Stage2_NeuronRoot.gameObject.activeSelf)
            {
                float s = 1f + 0.08f * Mathf.Sin(Time.time * 3.2f);
                m_NeuronNucleus.localScale = new Vector3(s, s, s);
            }

            // Evre 3: Dokunmayla tetiklenen refleks animasyonu (2.4 sn)
            if (m_ManualReflexActive && m_Stage3_ReflexRoot.gameObject.activeSelf)
            {
                m_ManualReflexTimer += Time.deltaTime;
                float p = Mathf.Clamp01(m_ManualReflexTimer / 2.4f);
                ApplyReflexPose(p);
                if (p >= 1f)
                {
                    m_ManualReflexActive = false;
                    ApplyReflexPose(0f);
                }
            }
        }

        void ActivateSubStage(int stepIndex)
        {
            if (m_Stage1_BrainRoot != null)  m_Stage1_BrainRoot.gameObject.SetActive(stepIndex == 0);
            if (m_Stage2_NeuronRoot != null) m_Stage2_NeuronRoot.gameObject.SetActive(stepIndex == 1);
            if (m_Stage3_ReflexRoot != null) m_Stage3_ReflexRoot.gameObject.SetActive(stepIndex == 2);
            if (m_Stage4_BodyRoot != null)   m_Stage4_BodyRoot.gameObject.SetActive(stepIndex == 3);
        }

        // =====================================================================
        // PROSEDÜREL ANATOMİK MESH ÜRETİCİLERİ (GYRI/SULCI, FOLIA, NÖRON, KELEBEK KESİT)
        // =====================================================================

        static Mesh BuildCerebrumMesh()
        {
            // Sağ ve sol yarımküre + boyuna yarık (longitudinal fissure) + 3D kortikal kıvrımlar (gyri/sulci)
            return BuildDeformedSphereMesh("BrainCerebrum", 42, 28, (dir, u, v) =>
            {
                Vector3 p = new Vector3(dir.x * 0.030f, dir.y * 0.023f, dir.z * 0.038f);

                // Orta yarık (interhemispheric fissure) — üst ve ön/arkada belirgin
                float midline = Mathf.Exp(-Mathf.Abs(dir.x) * 14f) * Mathf.Clamp01(dir.y + 0.35f);
                p.y -= midline * 0.0055f;
                p.x += Mathf.Sign(dir.x) * (1f - midline) * 0.0015f;

                // Alt yüzeyi düzleştir ve temporal lob çıkıntısı ver
                if (dir.y < -0.15f)
                    p.y *= 0.62f;
                float temporal = Mathf.Clamp01(-dir.y * 1.4f) * Mathf.Clamp01(Mathf.Abs(dir.x) - 0.3f) * Mathf.Clamp01(dir.z + 0.2f);
                p.y -= temporal * 0.005f;

                // Kortikal kıvrımlar (Gyri / Sulci — 3 oktav 3D sinüzoidal alan)
                float f1 = Mathf.Sin(dir.x * 26f + Mathf.Cos(dir.z * 22f) * 1.6f) * Mathf.Cos(dir.y * 24f + Mathf.Sin(dir.x * 19f));
                float f2 = Mathf.Sin((dir.z + dir.y) * 34f - Mathf.Cos(dir.x * 28f));
                float sulci = -Mathf.Abs(f1 * 0.65f + f2 * 0.35f); // Keskin sulkus olukları, yuvarlak girus tepeleri
                p += dir * (sulci * 0.0024f);

                return p;
            });
        }

        static Mesh BuildCerebellumMesh()
        {
            // İki loblu beyincik + ince yatay yaprakçık (folia) çizgileri
            return BuildDeformedSphereMesh("BrainCerebellum", 32, 22, (dir, u, v) =>
            {
                Vector3 p = new Vector3(dir.x * 0.018f, dir.y * 0.011f, dir.z * 0.013f);
                float vermis = Mathf.Exp(-Mathf.Abs(dir.x) * 12f);
                p.z += vermis * 0.002f;
                float folia = Mathf.Sin(dir.y * 75f + dir.z * 12f);
                p += dir * (folia * 0.0007f);
                return p;
            });
        }

        static Mesh BuildMedullaMesh()
        {
            // Pons şişkinliği + Omurilik soğanı konisi
            return BuildDeformedSphereMesh("BrainMedulla", 22, 16, (dir, u, v) =>
            {
                float h = dir.y; // -1..1
                float radius = Mathf.Lerp(0.0055f, 0.0095f, Mathf.Clamp01((h + 1f) * 0.5f));
                float ponsBulge = Mathf.Exp(-h * h * 4f) * Mathf.Clamp01(dir.z) * 0.0035f;
                return new Vector3(dir.x * radius, h * 0.013f, dir.z * radius + ponsBulge);
            });
        }

        static Mesh BuildSpinalCordMesh()
        {
            var pts = new Vector3[]
            {
                new(0f,  0.012f,  0.000f),
                new(0f,  0.002f, -0.002f),
                new(0f, -0.009f, -0.001f),
                new(0f, -0.020f,  0.001f)
            };
            return BuildTubeMesh(pts, 0.0042f, 14);
        }

        static Mesh BuildCranialShellMesh()
        {
            return BuildDeformedSphereMesh("CranialShell", 24, 18, (dir, u, v) =>
            {
                Vector3 p = new Vector3(dir.x * 0.032f, dir.y * 0.026f, dir.z * 0.040f);
                if (dir.y < -0.2f) p.y *= 0.7f;
                return p;
            });
        }

        static Mesh BuildNeuronSomaMesh()
        {
            return BuildDeformedSphereMesh("NeuronSoma", 26, 20, (dir, u, v) =>
            {
                float star = Mathf.Sin(dir.x * 9f) * Mathf.Cos(dir.y * 9f) * Mathf.Sin(dir.z * 9f);
                float r = 0.013f + star * 0.0032f;
                return dir * r;
            });
        }

        static Mesh BuildSpindleMuscleMesh(Vector3 a, Vector3 b, float maxRadius)
        {
            var pts = new Vector3[12];
            for (int i = 0; i < pts.Length; i++)
                pts[i] = Vector3.Lerp(a, b, i / (float)(pts.Length - 1));
            return BuildTubeMesh(pts, maxRadius, 12, true);
        }

        static Mesh BuildButterflyGrayMatterMesh()
        {
            return BuildDeformedSphereMesh("ButterflyGray", 24, 12, (dir, u, v) =>
            {
                float angle = Mathf.Atan2(dir.y, dir.x);
                float wings = 0.55f + 0.45f * Mathf.Cos(angle * 2f) + 0.22f * Mathf.Cos(angle * 4f);
                float r = 0.0095f * Mathf.Max(0.25f, wings);
                return new Vector3(Mathf.Cos(angle) * r, Mathf.Sin(angle) * r, dir.z * 0.0018f);
            });
        }

        static Mesh BuildHumanSilhouetteMesh()
        {
            // Zarif yarı saydam medikal gövde + baş + uzuv silüeti (birleşik mesh)
            var combine = new List<CombineInstance>();

            void AddPart(Mesh m, Vector3 pos, Vector3 scale)
            {
                combine.Add(new CombineInstance
                {
                    mesh = m,
                    transform = Matrix4x4.TRS(pos, Quaternion.identity, scale)
                });
            }

            var sph = BuildSphereMesh(1f, 16, 12);
            AddPart(sph, new Vector3(0f, 0.111f, 0f), new Vector3(0.014f, 0.016f, 0.015f)); // Baş
            AddPart(sph, new Vector3(0f, 0.094f, 0f), new Vector3(0.006f, 0.006f, 0.006f)); // Boyun
            AddPart(sph, new Vector3(0f, 0.070f, 0f), new Vector3(0.022f, 0.026f, 0.012f)); // Gövde

            AddPart(BuildTaperedBranchMesh(new Vector3(-0.020f, 0.088f, 0f), new Vector3(-0.042f, 0.044f, 0.004f), 0.0065f, 0.0045f), Vector3.zero, Vector3.one);
            AddPart(BuildTaperedBranchMesh(new Vector3( 0.020f, 0.088f, 0f), new Vector3( 0.042f, 0.044f, 0.004f), 0.0065f, 0.0045f), Vector3.zero, Vector3.one);
            AddPart(BuildTaperedBranchMesh(new Vector3(-0.011f, 0.048f, 0f), new Vector3(-0.015f, 0.002f, 0.003f), 0.0085f, 0.0055f), Vector3.zero, Vector3.one);
            AddPart(BuildTaperedBranchMesh(new Vector3( 0.011f, 0.048f, 0f), new Vector3( 0.015f, 0.002f, 0.003f), 0.0085f, 0.0055f), Vector3.zero, Vector3.one);

            var finalMesh = new Mesh { name = "HumanHologramSilhouette" };
            finalMesh.CombineMeshes(combine.ToArray(), true, true);
            ARMeshUtil.RecalculateNormalsDoubleSided(finalMesh);
            finalMesh.RecalculateBounds();
            return finalMesh;
        }

        // =====================================================================
        // GENEL GEOMETRİ VE MATERYAL YARDIMCILARI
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
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            return mesh;
        }

        static Mesh BuildTaperedBranchMesh(Vector3 start, Vector3 end, float r0, float r1)
        {
            var pts = new Vector3[] { start, Vector3.Lerp(start, end, 0.5f), end };
            return BuildTubeMesh(pts, r0, 10, false, r1);
        }

        static Mesh BuildTubeMesh(IReadOnlyList<Vector3> path, float radius, int radialSegs, bool spindleProfile = false, float endRadius = -1f)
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
                if (spindleProfile) r *= Mathf.Sin(Mathf.Clamp(t, 0.08f, 0.92f) * Mathf.PI);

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

            var mesh = new Mesh { name = "ProceduralTube" };
            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.triangles = tris;
            ARMeshUtil.RecalculateNormalsDoubleSided(mesh);
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            return mesh;
        }

        static Mesh BuildDiscMesh(float radius, float height, int segs)
        {
            var path = new Vector3[] { new(0f, -height * 0.5f, 0f), new(0f, height * 0.5f, 0f) };
            return BuildTubeMesh(path, radius, segs);
        }

        static Vector3[] SampleCatmullCurve(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, int samples)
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

        static Vector3[] SlicePolyline(Vector3[] src, float t0, float t1)
        {
            int i0 = Mathf.Clamp(Mathf.RoundToInt(t0 * (src.Length - 1)), 0, src.Length - 2);
            int i1 = Mathf.Clamp(Mathf.RoundToInt(t1 * (src.Length - 1)), i0 + 1, src.Length - 1);
            var sub = new Vector3[i1 - i0 + 1];
            Array.Copy(src, i0, sub, 0, sub.Length);
            return sub;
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

        static void AddSphereCollider(GameObject go, Vector3 center, float radius)
        {
            var sc = go.AddComponent<SphereCollider>();
            sc.center = center;
            sc.radius = radius;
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
