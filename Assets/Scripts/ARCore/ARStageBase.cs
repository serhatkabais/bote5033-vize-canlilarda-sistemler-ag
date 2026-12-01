using System;
using UnityEngine;

namespace MuzafferHoca.AR
{
    /// <summary>
    /// Her AR modülünün altında açılan standart holografik podyum.
    /// Hiyerarşi:  Stage (bu) ─┬─ Platform (StagePlatform shader quad)
    ///                          ├─ ShadowCatcher (gölge yakalayıcı quad, sayfa seviyesinde)
    ///                          └─ ContentLift ── ContentPivot (jest dönüş/ölçek) ── [Modül]
    /// Açılış: podyum radyal olarak açılır → içerik yaylı (OutBack) bir şekilde yükselir.
    /// </summary>
    [DisallowMultipleComponent]
    public class ARStageBase : MonoBehaviour
    {
        [Header("Boyut")]
        [SerializeField] bool showStageTray = false;
        [SerializeField] float radius = 0.075f;
        [Tooltip("Podyumun sayfadan yüksekliği (metre).")]
        [SerializeField] float platformHeight = 0f;
        [Tooltip("İçeriğin podyumdan yüksekliği (metre).")]
        [SerializeField] float contentHeight = 0f;
        [Tooltip("Gölge alanının podyuma oranı.")]
        [SerializeField] float shadowScale = 1.6f;

        [Header("Materyaller")]
        [SerializeField] Material platformMaterial;
        [SerializeField] Material shadowMaterial;

        [Header("Animasyon")]
        [SerializeField] float openDuration = 0.16f;
        [SerializeField] float contentDelay = 0f;
        [SerializeField] float contentRiseDuration = 0.18f;
        [SerializeField] float closeDuration = 0.22f;
        [Tooltip("Boşta hafif süzülme genliği (metre). 0 = kapalı.")]
        [SerializeField] float idleBobAmplitude = 0f;
        [SerializeField] float idleBobSpeed = 0.35f;

        static readonly int s_RevealId = Shader.PropertyToID("_Reveal");
        static Mesh s_Quad;

        Transform m_Platform, m_Shadow, m_ContentLift, m_ContentPivot;
        MeshRenderer m_PlatformRenderer, m_ShadowRenderer;
        MaterialPropertyBlock m_Mpb;
        float m_Reveal, m_ContentT;
        bool m_Built;

        public bool IsOpen { get; private set; }
        public bool IsAnimating { get; private set; }
        public float Radius => radius;

        /// <summary>Modül prefabının bağlanacağı düğüm (jest dönüşü/ölçeği bu düğüme uygulanır).</summary>
        public Transform ContentPivot { get { EnsureBuilt(); return m_ContentPivot; } }

        public void Configure(float stageRadius, Material platform, Material shadow)
        {
            radius = stageRadius;
            if (platform != null) platformMaterial = platform;
            if (shadow != null) shadowMaterial = shadow;
            if (m_Built) ApplyLayout();
        }

        void Awake() => EnsureBuilt();

        void EnsureBuilt()
        {
            if (m_Built) return;
            m_Built = true;
            m_Mpb = new MaterialPropertyBlock();

            if (s_Quad == null) s_Quad = BuildFlatQuad();

            m_Shadow = CreateQuad("ShadowCatcher", shadowMaterial, out m_ShadowRenderer);
            m_Platform = CreateQuad("Platform", platformMaterial, out m_PlatformRenderer);

            m_ContentLift = new GameObject("ContentLift").transform;
            m_ContentLift.SetParent(transform, false);
            m_ContentPivot = new GameObject("ContentPivot").transform;
            m_ContentPivot.SetParent(m_ContentLift, false);

            ApplyLayout();
            SetReveal(0f);
            SetContentT(0f);
        }

        Transform CreateQuad(string name, Material mat, out MeshRenderer mr)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = s_Quad;
            mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = name == "ShadowCatcher";
            mr.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            mr.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
            mr.enabled = mat != null;
            if (mat == null) Debug.LogWarning($"[ARStage] '{name}' için materyal atanmadı.", this);
            return go.transform;
        }

        void ApplyLayout()
        {
            if (!showStageTray)
            {
                if (m_Platform != null) m_Platform.gameObject.SetActive(false);
                if (m_Shadow != null) m_Shadow.gameObject.SetActive(false);
                if (m_PlatformRenderer != null) m_PlatformRenderer.enabled = false;
                if (m_ShadowRenderer != null) m_ShadowRenderer.enabled = false;
                return;
            }

            if (m_Platform != null) m_Platform.gameObject.SetActive(true);
            if (m_Shadow != null) m_Shadow.gameObject.SetActive(true);
            float d = radius * 2f;
            m_Platform.localPosition = new Vector3(0f, platformHeight, 0f);
            m_Platform.localScale = new Vector3(d, 1f, d);
            m_Shadow.localPosition = new Vector3(0f, 0.0005f, 0f);
            m_Shadow.localScale = new Vector3(d * shadowScale, 1f, d * shadowScale);
            if (m_PlatformRenderer) { m_PlatformRenderer.sharedMaterial = platformMaterial; m_PlatformRenderer.enabled = platformMaterial; }
            if (m_ShadowRenderer) { m_ShadowRenderer.sharedMaterial = shadowMaterial; m_ShadowRenderer.enabled = shadowMaterial; }
        }

        // ------------------------------------------------------------------ Aç / Kapat

        public void Open(Action onOpened = null, bool instant = false)
        {
            EnsureBuilt();
            ARTween.Kill(this);
            IsOpen = true;
            gameObject.SetActive(true);

            if (instant) { SetReveal(showStageTray ? 1f : 0f); SetContentT(1f); IsAnimating = false; onOpened?.Invoke(); return; }

            IsAnimating = true;
            if (showStageTray)
                ARTween.Float(m_Reveal, 1f, openDuration * (1f - m_Reveal * 0.7f), SetReveal, ARE.OutCubic, owner: this);
            else
                SetReveal(0f);

            float startScale = showStageTray ? 0.02f : 0.45f;
            ARTween.Float(startScale, 1f, contentRiseDuration, SetContentT, ARE.OutCubic, contentDelay,
                () => { IsAnimating = false; onOpened?.Invoke(); }, this);
            SetContentT(startScale);
        }

        public void Close(Action onClosed = null, bool instant = false)
        {
            EnsureBuilt();
            ARTween.Kill(this);
            IsOpen = false;

            if (instant) { SetReveal(0f); SetContentT(0f); IsAnimating = false; onClosed?.Invoke(); return; }

            IsAnimating = true;
            ARTween.Float(m_ContentT, 0f, closeDuration, SetContentT, ARE.InBack, owner: this);
            ARTween.Float(m_Reveal, 0f, closeDuration, SetReveal, ARE.InCubic, closeDuration * 0.55f,
                () => { IsAnimating = false; onClosed?.Invoke(); }, this);
        }

        void SetReveal(float v)
        {
            m_Reveal = v;
            if (m_Mpb == null) return;
            m_Mpb.SetFloat(s_RevealId, v);
            if (m_PlatformRenderer) m_PlatformRenderer.SetPropertyBlock(m_Mpb);
            if (m_ShadowRenderer) m_ShadowRenderer.SetPropertyBlock(m_Mpb);
        }

        void SetContentT(float v)
        {
            m_ContentT = v;
            if (m_ContentLift == null) return;
            float s = Mathf.Max(0.0001f, v);
            m_ContentLift.localScale = new Vector3(s, s, s);
            m_ContentLift.gameObject.SetActive(v > 0.001f);
        }

        void LateUpdate()
        {
            if (m_ContentLift == null) return;
            float bob = IsOpen && !IsAnimating && idleBobAmplitude > 0f
                ? Mathf.Sin(Time.time * idleBobSpeed * Mathf.PI * 2f) * idleBobAmplitude
                : 0f;
            float rise = Mathf.LerpUnclamped(-0.01f, contentHeight, m_ContentT);
            m_ContentLift.localPosition = new Vector3(0f, platformHeight + rise + bob, 0f);
        }

        void OnDestroy() => ARTween.Kill(this);

        /// <summary>XZ düzleminde, +Y'ye bakan, 1x1 metre, UV'li quad.</summary>
        static Mesh BuildFlatQuad()
        {
            var m = new Mesh { name = "ARStage_FlatQuad" };
            m.vertices = new[]
            {
                new Vector3(-0.5f, 0f, -0.5f), new Vector3(0.5f, 0f, -0.5f),
                new Vector3(-0.5f, 0f, 0.5f), new Vector3(0.5f, 0f, 0.5f)
            };
            m.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 1), new Vector2(1, 1) };
            m.normals = new[] { Vector3.up, Vector3.up, Vector3.up, Vector3.up };
            m.triangles = new[] { 0, 2, 1, 2, 3, 1 };
            m.RecalculateBounds();
            return m;
        }
    }
}
