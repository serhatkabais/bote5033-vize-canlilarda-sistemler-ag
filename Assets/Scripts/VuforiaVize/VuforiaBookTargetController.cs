using System;
using UnityEngine;
using Vuforia;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem.EnhancedTouch;
using Touch = UnityEngine.InputSystem.EnhancedTouch.Touch;
using TouchPhase = UnityEngine.InputSystem.TouchPhase;
#endif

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
        [SerializeField] float lostDebounceSeconds = 0.25f;

        static VuforiaBookTargetController s_ActiveController;

        ObserverBehaviour m_Observer;
        Transform m_ContentRoot;
        ARModuleBase m_Instance;
        bool m_IsTracking;
        bool m_Subscribed;
        float m_LostTimer = -1f;
        float m_LoopT;

        // Kullanici dokunmatik jest durumu (1 parmak dondurme, 2 parmak olcekleme, cift dokunus sifirlama)
        float m_TargetYawDeg;
        float m_TargetPitchDeg;
        float m_TargetScaleMul = 1f;
        float m_CurrentYawDeg;
        float m_CurrentPitchDeg;
        float m_CurrentScaleMul = 1f;
        int m_PrevTouchCount;
        float m_TapStartTime = -10f;
        Vector2 m_TapStartPos;
        float m_LastTapTime = -10f;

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

        void OnEnable()
        {
#if ENABLE_INPUT_SYSTEM
            if (!EnhancedTouchSupport.enabled)
                EnhancedTouchSupport.Enable();
#endif
            EnsureSubscribed();
        }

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
            if (s_ActiveController == this)
                s_ActiveController = null;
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
            bool trackedNow = status == Status.TRACKED;
            if (trackedNow)
            {
                m_LostTimer = -1f;
                if (!m_IsTracking)
                {
                    ShowModule();
                }
                else if (s_ActiveController != this)
                {
                    if (s_ActiveController != null)
                        s_ActiveController.HideModule();
                    s_ActiveController = this;
                }
            }
            else if (m_IsTracking)
            {
                if (m_LostTimer < 0f)
                    m_LostTimer = lostDebounceSeconds;
            }
        }

        void ShowModule()
        {
            if (s_ActiveController != null && s_ActiveController != this)
                s_ActiveController.HideModule();

            m_IsTracking = true;
            s_ActiveController = this;
            EnsureContentRoot();
            ResetUserTransform(true);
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
            if (s_ActiveController == this)
                s_ActiveController = null;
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

            if (s_ActiveController == this)
            {
                UpdateTouchGestures();
                ApplySmoothedTransform();
            }

            if (m_Instance == null || !m_Instance.UsesTimeline) return;

            float span = Mathf.Max(0.02f, loopEndT - loopStartT);
            float stepDt = Time.deltaTime / Mathf.Max(2f, loopDurationSec);
            m_LoopT += stepDt * span;
            if (m_LoopT > loopEndT)
                m_LoopT = loopStartT;

            m_Instance.SetTimeline(m_LoopT, false);
        }

        void ResetUserTransform(bool instant)
        {
            m_TargetYawDeg = 0f;
            m_TargetPitchDeg = 0f;
            m_TargetScaleMul = 1f;
            m_PrevTouchCount = 0;

            if (instant)
            {
                m_CurrentYawDeg = 0f;
                m_CurrentPitchDeg = 0f;
                m_CurrentScaleMul = 1f;
                if (m_ContentRoot != null)
                {
                    m_ContentRoot.localRotation = Quaternion.Euler(localEulerOffset);
                    m_ContentRoot.localScale = Vector3.one * contentScale;
                }
            }
        }

        void UpdateTouchGestures()
        {
#if ENABLE_INPUT_SYSTEM
            var touches = Touch.activeTouches;
            int count = touches.Count;

            if (count >= 2)
            {
                var t0 = touches[0];
                var t1 = touches[1];
                Vector2 p0 = t0.screenPosition;
                Vector2 p1 = t1.screenPosition;
                Vector2 prev0 = p0 - t0.delta;
                Vector2 prev1 = p1 - t1.delta;

                float currDist = Vector2.Distance(p0, p1);
                float prevDist = Vector2.Distance(prev0, prev1);
                if (prevDist > 12f && currDist > 12f)
                    m_TargetScaleMul = Mathf.Clamp(m_TargetScaleMul * (currDist / prevDist), 0.35f, 3.0f);

                m_TapStartTime = -10f;
                m_PrevTouchCount = count;
                return;
            }

            if (count == 1)
            {
                var t = touches[0];
                if (t.phase == TouchPhase.Began)
                {
                    m_TapStartTime = Time.unscaledTime;
                    m_TapStartPos = t.screenPosition;
                }
                else if (t.phase == TouchPhase.Ended)
                {
                    if (m_PrevTouchCount < 2 &&
                        Time.unscaledTime - m_TapStartTime < 0.25f &&
                        Vector2.Distance(t.screenPosition, m_TapStartPos) < 25f)
                    {
                        if (Time.unscaledTime - m_LastTapTime < 0.32f)
                        {
                            ResetUserTransform(false);
                            m_LastTapTime = -10f;
                        }
                        else
                        {
                            m_LastTapTime = Time.unscaledTime;
                        }
                    }
                    m_TapStartTime = -10f;
                }
                else if (m_PrevTouchCount < 2 && t.phase == TouchPhase.Moved)
                {
                    Vector2 delta = t.delta;
                    m_TargetYawDeg -= (delta.x / Mathf.Max(1f, Screen.width)) * 280f;
                    m_TargetPitchDeg = Mathf.Clamp(
                        m_TargetPitchDeg + (delta.y / Mathf.Max(1f, Screen.height)) * 160f,
                        -45f, 45f);
                }
            }

            m_PrevTouchCount = count;
#endif
        }

        void ApplySmoothedTransform()
        {
            if (m_ContentRoot == null) return;
            float lerpT = Mathf.Clamp01(18f * Time.deltaTime);
            m_CurrentYawDeg = Mathf.Lerp(m_CurrentYawDeg, m_TargetYawDeg, lerpT);
            m_CurrentPitchDeg = Mathf.Lerp(m_CurrentPitchDeg, m_TargetPitchDeg, lerpT);
            m_CurrentScaleMul = Mathf.Lerp(m_CurrentScaleMul, m_TargetScaleMul, lerpT);

            m_ContentRoot.localRotation =
                Quaternion.Euler(localEulerOffset) *
                Quaternion.Euler(m_CurrentPitchDeg, m_CurrentYawDeg, 0f);
            m_ContentRoot.localScale = Vector3.one * (contentScale * m_CurrentScaleMul);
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
