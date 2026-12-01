using System;
using System.Collections.Generic;
using UnityEngine;

namespace MuzafferHoca.AR
{
    public enum ARLanguage
    {
        TR = 0,
        EN = 1
    }

    /// <summary>
    /// Canlı Türkçe / İngilizce (TR / EN) çift dil yöneticisi.
    /// Kaynak dil Türkçedir: kodda ve katalogda yazan Türkçe metin anahtar olarak kullanılır,
    /// İngilizce karşılığı Resources/ARLocalization/strings_en.json dosyasından okunur.
    /// Dil değişince LanguageChanged olayı tetiklenir; HUD, 3B bilgi kartları, deney tabelaları
    /// ve sesli anlatımlar kendini anında günceller.
    /// </summary>
    public static class ARLocalization
    {
        const string k_PrefKey = "ARStudio.Language";
        const string k_ResourcePath = "ARLocalization/strings_en";

        [Serializable] class Entry { public string tr; public string en; }
        [Serializable] class EntryList { public List<Entry> entries = new(); }

        static Dictionary<string, string> s_TrToEn;
        static HashSet<string> s_ReportedMissing;
        static bool s_PrefLoaded;
        static ARLanguage s_Current = ARLanguage.TR;

        public static event Action<ARLanguage> LanguageChanged;

        public static ARLanguage Current
        {
            get
            {
                if (!s_PrefLoaded)
                {
                    s_PrefLoaded = true;
                    s_Current = (ARLanguage)PlayerPrefs.GetInt(k_PrefKey, (int)ARLanguage.TR);
                }
                return s_Current;
            }
        }

        public static bool IsEnglish => Current == ARLanguage.EN;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            // Domain Reload kapalıyken bile Play Mode her açılışta temiz başlasın.
            LanguageChanged = null;
            s_TrToEn = null;
            s_ReportedMissing = null;
            s_PrefLoaded = false;
        }

        public static void SetLanguage(ARLanguage lang)
        {
            if (Current == lang) return;
            s_Current = lang;
            PlayerPrefs.SetInt(k_PrefKey, (int)lang);
            PlayerPrefs.Save();
            LanguageChanged?.Invoke(s_Current);
        }

        public static void ToggleLanguage()
        {
            SetLanguage(IsEnglish ? ARLanguage.TR : ARLanguage.EN);
        }

        /// <summary>Kod içinde doğrudan iki dilli verilen kısa UI metinleri için.</summary>
        public static string GetUI(string tr, string en) => IsEnglish ? en : tr;

        /// <summary>Türkçe kaynak metnin aktif dildeki karşılığı. Çeviri yoksa Türkçe döner.</summary>
        public static string Get(string trText)
        {
            if (string.IsNullOrEmpty(trText) || !IsEnglish)
                return trText;

            EnsureLoaded();
            if (s_TrToEn.TryGetValue(trText, out string en) && !string.IsNullOrEmpty(en))
                return en;

            ReportMissing(trText);
            return trText;
        }

        static void EnsureLoaded()
        {
            if (s_TrToEn != null) return;
            s_TrToEn = new Dictionary<string, string>(StringComparer.Ordinal);

            var asset = Resources.Load<TextAsset>(k_ResourcePath);
            if (asset == null)
            {
                Debug.LogWarning($"[ARLocalization] Resources/{k_ResourcePath}.json bulunamadı; İngilizce metinler Türkçe gösterilecek.");
                return;
            }

            var list = JsonUtility.FromJson<EntryList>(asset.text);
            if (list?.entries == null) return;
            foreach (var e in list.entries)
            {
                if (e == null || string.IsNullOrEmpty(e.tr)) continue;
                s_TrToEn[e.tr] = e.en;
            }
        }

        static void ReportMissing(string trText)
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            s_ReportedMissing ??= new HashSet<string>(StringComparer.Ordinal);
            if (s_ReportedMissing.Add(trText))
                Debug.LogWarning($"[ARLocalization] İngilizce çevirisi eksik: \"{trText}\"");
#endif
        }
    }
}
