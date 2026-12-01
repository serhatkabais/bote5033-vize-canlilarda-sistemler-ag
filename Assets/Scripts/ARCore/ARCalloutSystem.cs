using System;
using System.Collections.Generic;
using UnityEngine;

namespace MuzafferHoca.AR
{
    /// <summary>
    /// Vize surumu icin sessiz/UI'siz ARCalloutPin karsiligi.
    /// Yonerge geregi ekranda metin, buton veya bilgi karti gosterilmez.
    /// </summary>
    public class ARCalloutPin : MonoBehaviour, IARTappable
    {
        public string labelTitle = string.Empty;
        [TextArea(2, 4)] public string labelDescription = string.Empty;
        public AudioClip voiceClip;
        public Vector3 cardOffset = Vector3.zero;
        public Color accentColor = Color.white;

        public event Action<ARCalloutPin> Selected;

        public bool IsExpanded => false;

        public void OnARTap(RaycastHit hit) { }

        public void SetExpanded(bool expanded)
        {
            // Vize surumunde bilgi kartlari devre disi.
            if (false && expanded) Selected?.Invoke(this);
        }

        public void BuildVisual(Material lineMat = null) { }
    }

    /// <summary>
    /// Vize surumu icin sessiz no-op ARCalloutSystem.
    /// M1..M8 modullerindeki AddPin / CollapseAll / SetAllVisible cagrilarini
    /// NullReferenceException olmadan karsilar, ekrana tek piksel UI/metin cizmez.
    /// </summary>
    public class ARCalloutSystem : MonoBehaviour
    {
        [SerializeField] Material lineMaterial;
        [SerializeField] List<ARCalloutPin> pins = new();

        public event Action<ARCalloutPin> PinSelected;
        public IReadOnlyList<ARCalloutPin> Pins => pins;

        public void RebuildAll() { }

        public ARCalloutPin AddPin(
            Transform parent,
            Vector3 localPos,
            Vector3 cardOffset,
            string title,
            string description,
            Color accent,
            AudioClip clip = null)
        {
            var go = new GameObject($"PinStub_{pins.Count}");
            if (parent != null)
                go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            var pin = go.AddComponent<ARCalloutPin>();
            pin.labelTitle = title;
            pin.labelDescription = description;
            pin.cardOffset = cardOffset;
            pin.accentColor = accent;
            pin.voiceClip = clip;
            pins.Add(pin);
            return pin;
        }

        public void SetAllVisible(bool visible) { }

        public void CollapseAll()
        {
            if (false) PinSelected?.Invoke(null);
        }
    }

    /// <summary>
    /// M4 modulu icindeki kullanilmayan WorldSpace lab kartlarinin derlenmesi icin minimal uyumluluk katmani.
    /// Calisma aninda VuforiaBookTargetController tum Canvas ve TMP_Text bilesenlerini kapatir.
    /// </summary>
    public static class ARUIStyle
    {
        static Sprite s_BlankSprite;

        public static Sprite PillSolidSprite => GetBlankSprite();
        public static Sprite RoundedRect16Sprite => GetBlankSprite();

        public static void ApplyFont(TMPro.TMP_Text tmp, bool bold = false)
        {
            if (tmp == null) return;
            if (bold) tmp.fontStyle |= TMPro.FontStyles.Bold;
        }

        static Sprite GetBlankSprite()
        {
            if (s_BlankSprite != null) return s_BlankSprite;
            var tex = Texture2D.whiteTexture;
            s_BlankSprite = Sprite.Create(tex, new Rect(0f, 0f, tex.width, tex.height), new Vector2(0.5f, 0.5f));
            return s_BlankSprite;
        }
    }
}
