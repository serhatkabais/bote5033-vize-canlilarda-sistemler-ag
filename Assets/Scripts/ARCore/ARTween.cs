using System;
using System.Collections.Generic;
using UnityEngine;

namespace MuzafferHoca.AR
{
    /// <summary>Yumuşatma eğrileri.</summary>
    public enum ARE
    {
        Linear, OutQuad, InOutQuad, OutCubic, InCubic, InOutCubic, OutQuint, OutBack, OutElastic, InBack
    }

    /// <summary>
    /// Harici bağımlılık (DOTween vb.) gerektirmeyen hafif tween motoru.
    /// Tüm stüdyo animasyonları (podyum açılışı, etiketler, UI geçişleri) bunu kullanır.
    /// Ölçeksiz zaman (unscaled) ile çalışır; sahibi (owner) yok edilirse tween kendiliğinden düşer.
    /// </summary>
    public sealed class ARTween : MonoBehaviour
    {
        sealed class Tween
        {
            public int id;
            public UnityEngine.Object owner;
            public bool hasOwner;
            public float from, to, duration, delay, elapsed;
            public ARE ease;
            public Action<float> onUpdate;
            public Action onComplete;
        }

        static ARTween s_Instance;
        static int s_NextId = 1;
        readonly List<Tween> m_Tweens = new();
        readonly List<Tween> m_Pending = new();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            s_Instance = null;
            s_NextId = 1;
        }

        static ARTween Instance
        {
            get
            {
                if (s_Instance == null)
                {
                    var go = new GameObject("[ARTween]") { hideFlags = HideFlags.HideAndDontSave };
                    if (Application.isPlaying) DontDestroyOnLoad(go);
                    s_Instance = go.AddComponent<ARTween>();
                }
                return s_Instance;
            }
        }

        /// <summary>from→to arası değer tween'i başlatır. Dönen id ile <see cref="Kill(int)"/> yapılabilir.</summary>
        public static int Float(float from, float to, float duration, Action<float> onUpdate,
            ARE ease = ARE.OutCubic, float delay = 0f, Action onComplete = null, UnityEngine.Object owner = null)
        {
            var t = new Tween
            {
                id = s_NextId++, owner = owner, hasOwner = owner != null,
                from = from, to = to, duration = Mathf.Max(0.0001f, duration), delay = Mathf.Max(0f, delay),
                ease = ease, onUpdate = onUpdate, onComplete = onComplete
            };
            Instance.m_Pending.Add(t);
            return t.id;
        }

        /// <summary>Belirli bir sahibe ait tüm tween'leri durdurur (tamamlanma çağrılmaz).</summary>
        public static void Kill(UnityEngine.Object owner)
        {
            if (s_Instance == null || owner == null) return;
            s_Instance.m_Tweens.RemoveAll(t => t.owner == owner);
            s_Instance.m_Pending.RemoveAll(t => t.owner == owner);
        }

        public static void Kill(int id)
        {
            if (s_Instance == null || id == 0) return;
            s_Instance.m_Tweens.RemoveAll(t => t.id == id);
            s_Instance.m_Pending.RemoveAll(t => t.id == id);
        }

        void Update()
        {
            if (m_Pending.Count > 0) { m_Tweens.AddRange(m_Pending); m_Pending.Clear(); }
            float dt = Time.unscaledDeltaTime;

            for (int i = m_Tweens.Count - 1; i >= 0; i--)
            {
                if (i >= m_Tweens.Count) continue;
                var t = m_Tweens[i];
                if (t.hasOwner && t.owner == null) { m_Tweens.RemoveAt(i); continue; }

                float step = dt;
                if (t.delay > 0f) { t.delay -= step; if (t.delay > 0f) continue; step = -t.delay; t.delay = 0f; }
                t.elapsed += step;
                float k = Mathf.Clamp01(t.elapsed / t.duration);
                float v = Mathf.LerpUnclamped(t.from, t.to, Evaluate(t.ease, k));
                try { t.onUpdate?.Invoke(v); }
                catch (Exception e) { Debug.LogException(e); m_Tweens.Remove(t); continue; }

                if (k >= 1f)
                {
                    m_Tweens.Remove(t);
                    try { t.onComplete?.Invoke(); } catch (Exception e) { Debug.LogException(e); }
                }
            }
        }

        public static float Evaluate(ARE e, float t)
        {
            switch (e)
            {
                case ARE.Linear: return t;
                case ARE.OutQuad: return 1f - (1f - t) * (1f - t);
                case ARE.InOutQuad: return t < 0.5f ? 2f * t * t : 1f - Mathf.Pow(-2f * t + 2f, 2f) / 2f;
                case ARE.OutCubic: return 1f - Mathf.Pow(1f - t, 3f);
                case ARE.InCubic: return t * t * t;
                case ARE.InOutCubic: return t < 0.5f ? 4f * t * t * t : 1f - Mathf.Pow(-2f * t + 2f, 3f) / 2f;
                case ARE.OutQuint: return 1f - Mathf.Pow(1f - t, 5f);
                case ARE.OutBack:
                {
                    const float c1 = 1.70158f, c3 = c1 + 1f;
                    return 1f + c3 * Mathf.Pow(t - 1f, 3f) + c1 * Mathf.Pow(t - 1f, 2f);
                }
                case ARE.InBack:
                {
                    const float c1 = 1.70158f, c3 = c1 + 1f;
                    return c3 * t * t * t - c1 * t * t;
                }
                case ARE.OutElastic:
                {
                    if (t <= 0f) return 0f;
                    if (t >= 1f) return 1f;
                    const float c4 = (2f * Mathf.PI) / 3f;
                    return Mathf.Pow(2f, -10f * t) * Mathf.Sin((t * 10f - 0.75f) * c4) + 1f;
                }
            }
            return t;
        }
    }

    /// <summary>Kritik sönümlü yay yardımcıları — organik hareket için.</summary>
    public static class ARSmooth
    {
        /// <summary>Kare-hızdan bağımsız üstel yaklaşım katsayısı.</summary>
        public static float Factor(float sharpness, float dt) => 1f - Mathf.Exp(-sharpness * dt);

        /// <summary>Yarı-örtük yay entegrasyonu (frekans Hz, sönüm oranı ζ).</summary>
        public static float Spring(float current, ref float velocity, float target, float frequency, float damping, float dt)
        {
            float omega = 2f * Mathf.PI * frequency;
            float f = 1f + 2f * dt * damping * omega;
            float oo = omega * omega;
            float hoo = dt * oo;
            float hhoo = dt * hoo;
            float detInv = 1f / (f + hhoo);
            float x = (f * current + dt * velocity + hhoo * target) * detInv;
            velocity = (velocity + hoo * (target - current)) * detInv;
            return x;
        }
    }
}
