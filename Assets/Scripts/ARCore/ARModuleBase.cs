using System;
using System.Collections.Generic;
using UnityEngine;

namespace MuzafferHoca.AR
{
    /// <summary>Dokunulabilir 3D nesneler (callout etiketleri, beyin bölgeleri, butonlar...).</summary>
    public interface IARTappable
    {
        void OnARTap(RaycastHit hit);
    }

    /// <summary>Bir modülün anlatım adımı (evresi).</summary>
    [Serializable]
    public class ARModuleStep
    {
        public string title = "Adım";
        [TextArea(2, 5)] public string description = "";
        [Tooltip("Bu adımın zaman çizelgesindeki başlangıcı (0-1). Zaman çizelgesi kullanmayan modüllerde yok sayılır.")]
        [Range(0f, 1f)] public float timelineStart;
        public AudioClip narration;
        public AudioClip narrationEN;

        public AudioClip GetNarrationClip()
        {
            return (ARLocalization.IsEnglish && narrationEN != null) ? narrationEN : narration;
        }
    }

    /// <summary>
    /// Tüm AR modüllerinin (Modül 1..8) temel sınıfı.
    /// Sağladıkları: adım (evre) yönetimi, 0-1 zaman çizelgesi + otomatik oynatma,
    /// göster/gizle yaşam döngüsü ve UI'ın dinlediği olaylar.
    /// Alt sınıflar sadece OnStepEntered / OnTimelineChanged / OnModuleShown vb. metodları doldurur.
    /// </summary>
    public abstract class ARModuleBase : MonoBehaviour
    {
        [Header("Anlatım Adımları")]
        [SerializeField] protected List<ARModuleStep> steps = new();

        [Header("Zaman Çizelgesi")]
        [Tooltip("Modül 0-1 arası bir zaman çizelgesi (evre kaydırıcısı) kullanıyor mu?")]
        [SerializeField] protected bool useTimeline = true;
        [Tooltip("Zaman çizelgesinin baştan sona oynatılma süresi (sn).")]
        [SerializeField] protected float playDuration = 12f;
        [Tooltip("Modül açılınca otomatik oynat.")]
        [SerializeField] protected bool autoPlayOnShow = false;
        [Tooltip("Adım değiştirince zaman çizelgesinin hedefe kayma süresi (sn).")]
        [SerializeField] protected float stepSeekDuration = 0.9f;

        public event Action<int> StepChanged;
        public event Action<float> TimelineChanged;
        public event Action StateChanged;

        public IReadOnlyList<ARModuleStep> Steps => steps;
        public int StepCount => steps.Count;
        public int CurrentStep { get; private set; } = -1;
        public bool UsesTimeline => useTimeline;
        public float Timeline { get; private set; }
        public bool IsPlaying { get; private set; }
        public bool IsShown { get; private set; }
        public bool IsXRayMode { get; private set; }

        int m_SeekTween;

        // ------------------------------------------------------------------ Yaşam döngüsü (yönetici çağırır)

        internal void InternalShow(int initialStep = 0)
        {
            IsShown = true;
            ARLocalization.LanguageChanged -= OnLanguageChanged;
            ARLocalization.LanguageChanged += OnLanguageChanged;
            OnModuleShown();
            if (StepCount > 0) GoToStep(Mathf.Clamp(initialStep, 0, StepCount - 1), true);
            else SetTimeline(0f, true);
            if (autoPlayOnShow && useTimeline) Play();
            StateChanged?.Invoke();
        }

        internal void InternalHide()
        {
            ARLocalization.LanguageChanged -= OnLanguageChanged;
            Pause();
            IsShown = false;
            OnModuleHidden();
            StateChanged?.Invoke();
        }

        protected virtual void OnDestroy()
        {
            ARLocalization.LanguageChanged -= OnLanguageChanged;
        }

        void OnLanguageChanged(ARLanguage lang)
        {
            if (!IsShown) return;
        }

        // ------------------------------------------------------------------ Genel API (UI çağırır)

        public void GoToStep(int index, bool instant = true)
        {
            if (StepCount == 0) return;
            index = Mathf.Clamp(index, 0, StepCount - 1);
            IsUserScrubbing = false;

            if (useTimeline)
            {
                ARTween.Kill(m_SeekTween);
                Pause();
                float target = steps[index].timelineStart;
                SetStepInternal(index, true);
                SetTimeline(target, true, false);
            }
            else
            {
                SetStepInternal(index, true);
            }
        }

        public void NextStep() => GoToStep(CurrentStep + 1);
        public void PreviousStep() => GoToStep(CurrentStep - 1);

        /// <summary>Zaman çizelgesini ayarlar. updateStep=true ise uygun adım otomatik seçilir.</summary>
        public void SetTimeline(float t, bool instant = false, bool updateStep = true)
        {
            t = Mathf.Clamp01(t);
            Timeline = t;
            if (updateStep && StepCount > 0 && useTimeline)
            {
                int s = StepIndexForTimeline(t);
                if (s != CurrentStep) SetStepInternal(s, instant);
            }
            OnTimelineChanged(t, instant);
            TimelineChanged?.Invoke(t);
        }

        /// <summary>Kullanıcı kaydırıcıyı sürüklediğinde.</summary>
        public void ScrubTimeline(float t)
        {
            ARTween.Kill(m_SeekTween);
            Pause();
            IsUserScrubbing = true;
            SetTimeline(t, true);
        }

        /// <summary>
        /// Kullanıcı zaman çizelgesini elle kaydırdı: modüllerin "duraklatılmış boşta" animasyonları
        /// seçilen pozu ezmesin. Oynat, evre sekmesi veya sıfırlama ile temizlenir.
        /// </summary>
        public bool IsUserScrubbing { get; private set; }

        public void Play()
        {
            if (!useTimeline) return;
            ARTween.Kill(m_SeekTween);
            IsUserScrubbing = false;
            if (Timeline >= 0.999f) SetTimeline(0f, true);
            IsPlaying = true;
            StateChanged?.Invoke();
        }

        public void Pause()
        {
            if (!IsPlaying) return;
            IsPlaying = false;
            StateChanged?.Invoke();
        }

        public void TogglePlay() { if (IsPlaying) Pause(); else Play(); }

        public void ResetModule()
        {
            ARTween.Kill(m_SeekTween);
            Pause();
            SetXRayMode(false);
            OnModuleReset();
            if (StepCount > 0) GoToStep(0, true); else SetTimeline(0f, true);
            StateChanged?.Invoke();
        }

        /// <summary>
        /// Evrensel X-Ray / Kesit Görünümü: Dış kabuk/gövde katmanlarını soluklaştırır,
        /// iç organ, damar, sinir ve çekirdek yapılarını vurgular.
        /// </summary>
        public void SetXRayMode(bool active)
        {
            if (IsXRayMode == active) return;
            IsXRayMode = active;
            ApplyDefaultXRayEffect(active);
            OnXRayModeChanged(active);
            StateChanged?.Invoke();
        }

        static readonly int s_DimId = Shader.PropertyToID("_Dim");
        static readonly int s_HiId = Shader.PropertyToID("_Highlight");
        // Yalnızca tam parça eşleşmesi: "EuglenaBody", "ActionPotentialWave" gibi ana öğeler soluklaşmasın.
        static readonly System.Text.RegularExpressions.Regex s_ShellRegex = new(
            @"(Shell|Skull|Skin|Soil|Coat|Outer|Pot|Petal|BodyTorso)s?(?=$|[_\s\.\-\(0-9A-Z])",
            System.Text.RegularExpressions.RegexOptions.CultureInvariant);

        void ApplyDefaultXRayEffect(bool active)
        {
            var mpb = new MaterialPropertyBlock();
            var renderers = GetComponentsInChildren<MeshRenderer>(true);
            foreach (var r in renderers)
            {
                if (r == null || r.sharedMaterial == null) continue;
                if (!active)
                {
                    // Bloğu tamamen kaldır: aksi halde modüllerin sharedMaterial üzerinden sürdüğü
                    // _Highlight/_Dim değerleri (organ seçimi, refleks parlaması) kalıcı olarak ezilir.
                    r.SetPropertyBlock(null);
                    continue;
                }
                var mat = r.sharedMaterial;
                if (!mat.HasProperty(s_DimId) && !mat.HasProperty(s_HiId)) continue;
                bool isOuterShell = s_ShellRegex.IsMatch(r.gameObject.name);
                r.GetPropertyBlock(mpb);
                mpb.SetFloat(s_DimId, isOuterShell ? 0.68f : 0f);
                mpb.SetFloat(s_HiId,  isOuterShell ? 0f    : 0.38f);
                r.SetPropertyBlock(mpb);
            }
        }

        public int StepIndexForTimeline(float t)
        {
            int idx = 0;
            for (int i = 0; i < steps.Count; i++)
                if (t + 1e-4f >= steps[i].timelineStart) idx = i;
            return idx;
        }

        protected virtual void Update()
        {
            if (!IsShown || !IsPlaying) return;
            float next = Timeline + Time.deltaTime / Mathf.Max(0.1f, playDuration);
            if (next >= 1f) { SetTimeline(1f); Pause(); }
            else SetTimeline(next);
        }

        void SetStepInternal(int index, bool instant)
        {
            CurrentStep = index;
            OnStepEntered(index, instant);
            StepChanged?.Invoke(index);
        }

        // ------------------------------------------------------------------ Alt sınıfların dolduracağı kancalar

        /// <summary>Podyum açıldıktan hemen sonra.</summary>
        protected virtual void OnModuleShown() { }
        /// <summary>Sayfa kaybolup podyum kapanırken.</summary>
        protected virtual void OnModuleHidden() { }
        /// <summary>Yeni adıma girildi. instant=true ise animasyonsuz uygula.</summary>
        protected virtual void OnStepEntered(int index, bool instant) { }
        /// <summary>Zaman çizelgesi (0-1) değişti. Evre animasyonlarını buradan sürün.</summary>
        protected virtual void OnTimelineChanged(float t, bool instant) { }
        /// <summary>"Sıfırla" butonu.</summary>
        protected virtual void OnModuleReset() { }
        /// <summary>X-Ray / Kesit modu açılıp kapandığında.</summary>
        protected virtual void OnXRayModeChanged(bool active) { }
    }
}
