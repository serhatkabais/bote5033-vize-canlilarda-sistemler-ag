using System;
using UnityEngine;
using Vuforia;

namespace MuzafferHoca.AR.Vize
{
    /// <summary>
    /// Vize yonergesi geregi arayuzsuz ve sessiz Vuforia ImageTarget denetleyicisi.
    /// Sayfa (ImageTarget) tanindiginda ilgili 3B modulu sayfa uzerinde acar ve
    /// tanimli [loopStartT, loopEndT] araligini otomatik dongude oynatir.
    /// Isaretci kayboldugunda kisa bekleme (debounce) sonrasinda icerigi gizler.
    /// </summary>
    [DisallowMultipleComponent]
    public class VuforiaBookTargetController : MonoBehaviour
    {
        [Header("Hedef Kimligi")]
        [SerializeField] string targetId = "Target_01";
        [SerializeField] int bookPageNumber = 84;

        [Header("3B Modul ve Otomatik Animasyon")]
        [SerializeField] ARModuleBase modulePrefab;
        [SerializeField] int initialStep = 0;
        [Range(0f, 1f)] [SerializeField] float loopStartT = 0f;
        [Range(0f, 1f)] [SerializeField] float loopEndT = 1f;
        [SerializeField] float loopDurationSec = 18f;

        [Header("Sayfa Uzeri Konum ve Olcek")]
        [Tooltip("MEB sayfa genisligi 0.195m iken modul sahne olcegi (genelde 0.75-0.95).")]
        [SerializeField] float contentScale = 0.85f;
        [SerializeField] Vector3 localPositionOffset = Vector3.zero;
        [SerializeField] Vector3 localEulerOffset = Vector3.zero;

        [Header("Kararlilik")]
        [SerializeField] float lostDebounceSeconds = 0.45f;

        ObserverBehaviour m_Observer;
        Transform m_ContentRoot;
        ARModuleBase m_Instance;
        bool m_IsTracking;
        bool m_Subscribed;
        float m_LostTimer = -1f;
        float m_LoopT;

        public string TargetId => targetId;
        public int BookPageNumber => bookPageNumber;
        public ARModuleBase ModulePrefab => modulePrefab;

        public void Configure(
            string id,
            int bookPage,
            ARModuleBase prefab,
            int step,
            float startT,
            float endT,
            float durationSec,
            float scale = 0.85f)
        {
            targetId = id;
            bookPageNumber = bookPage;
            modulePrefab = prefab;
            initialStep = step;
            loopStartT = Mathf.Clamp01(startT);
            loopEndT = Mathf.Clamp01(endT);
            loopDurationSec = Mathf.Max(4f, durationSec);
            contentScale = Mathf.Max(0.1f, scale);
        }

        void Awake()
        {
            EnsureContentRoot();
            m_ContentRoot.gameObject.SetActive(false);
        }

        void Start() => EnsureSubscribed();

        void OnEnable() => EnsureSubscribed();

        void EnsureSubscribed()
        {
            if (m_Observer == null)
                m_Observer = GetComponent<ObserverBehaviour>();
            if (m_Observer != null && !m_Subscribed)
            {
                m_Observer.OnTargetStatusChanged += OnTargetStatusChanged;
                m_Subscribed = true;
                HandleStatus(m_Observer.TargetStatus.Status);
            }
        }

        void OnDisable()
        {
            if (m_Observer != null && m_Subscribed)
            {
                m_Observer.OnTargetStatusChanged -= OnTargetStatusChanged;
                m_Subscribed = false;
            }
        }

        void EnsureContentRoot()
        {
            if (m_ContentRoot != null) return;
            var existing = transform.Find("ARContentRoot");
            if (existing != null)
            {
                m_ContentRoot = existing;
            }
            else
            {
                var go = new GameObject("ARContentRoot");
                go.transform.SetParent(transform, false);
                m_ContentRoot = go.transform;
            }
            m_ContentRoot.localPosition = localPositionOffset;
            m_ContentRoot.localRotation = Quaternion.Euler(localEulerOffset);
            m_ContentRoot.localScale = Vector3.one * contentScale;
        }

        void OnTargetStatusChanged(ObserverBehaviour behaviour, TargetStatus targetStatus)
        {
            Debug.Log($"[VizeAR] {targetId} -> {targetStatus.Status} ({targetStatus.StatusInfo})");
            HandleStatus(targetStatus.Status);
        }

        void HandleStatus(Status status)
        {
            bool trackedNow = status == Status.TRACKED
                           || status == Status.EXTENDED_TRACKED
                           || status == Status.LIMITED;
            if (trackedNow)
            {
                m_LostTimer = -1f;
                if (!m_IsTracking)
                    ShowModule();
            }
            else if (m_IsTracking)
            {
                if (m_LostTimer < 0f)
                    m_LostTimer = lostDebounceSeconds;
            }
        }

        void ShowModule()
        {
            m_IsTracking = true;
            EnsureContentRoot();
            m_ContentRoot.gameObject.SetActive(true);

            if (m_Instance == null && modulePrefab != null)
            {
                m_Instance = Instantiate(modulePrefab, m_ContentRoot, false);
                m_Instance.name = $"{targetId}_{modulePrefab.name}";
                StripUnsupportedUIComponents(m_Instance.gameObject);
            }

            if (m_Instance != null)
            {
                m_Instance.InternalShow(initialStep);
                StripUnsupportedUIComponents(m_Instance.gameObject);
                m_Instance.Pause();
                m_LoopT = loopStartT;
                m_Instance.SetTimeline(m_LoopT, true);
            }
        }

        void HideModule()
        {
            m_IsTracking = false;
            m_LostTimer = -1f;
            if (m_Instance != null)
                m_Instance.InternalHide();
            if (m_ContentRoot != null)
                m_ContentRoot.gameObject.SetActive(false);
        }

        void Update()
        {
            if (!m_IsTracking) return;

            if (m_LostTimer >= 0f)
            {
                m_LostTimer -= Time.deltaTime;
                if (m_LostTimer <= 0f)
                {
                    HideModule();
                    return;
                }
            }

            if (m_Instance == null || !m_Instance.UsesTimeline) return;

            float span = Mathf.Max(0.02f, loopEndT - loopStartT);
            float stepDt = Time.deltaTime / Mathf.Max(2f, loopDurationSec);
            m_LoopT += stepDt * span;
            if (m_LoopT > loopEndT)
                m_LoopT = loopStartT;

            m_Instance.SetTimeline(m_LoopT, false);
        }

        static void StripUnsupportedUIComponents(GameObject root)
        {
            if (root == null) return;

            foreach (var canvas in root.GetComponentsInChildren<Canvas>(true))
                canvas.gameObject.SetActive(false);

            foreach (var tmp in root.GetComponentsInChildren<TMPro.TMP_Text>(true))
                tmp.gameObject.SetActive(false);

            foreach (var tm in root.GetComponentsInChildren<TextMesh>(true))
                tm.gameObject.SetActive(false);

            foreach (var audio in root.GetComponentsInChildren<AudioSource>(true))
            {
                audio.Stop();
                audio.enabled = false;
            }
        }
    }
}
