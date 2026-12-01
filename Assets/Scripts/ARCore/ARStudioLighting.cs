using UnityEngine;
using UnityEngine.Rendering;

namespace MuzafferHoca.AR
{
    /// <summary>
    /// AR sahnesine profesyonel 3 noktalı medikal/botanik stüdyo ışıklandırması
    /// (Key + Rim + Fill), dengeli üç-tonlu ortam aydınlatması ve prosedürel
    /// Softbox Stüdyo Yansıma Küresi (Cubemap) kurar.
    /// </summary>
    [DisallowMultipleComponent]
    public class ARStudioLighting : MonoBehaviour
    {
        static Cubemap s_StudioCubemap;
        bool m_Configured;

        void Awake() => ConfigureStudio();

        public void ConfigureStudio()
        {
            if (m_Configured) return;
            m_Configured = true;

            // 1. Üç tonlu yumuşak ortam ışığı (çamurlu siyah gölgeleri önler)
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor     = new Color(0.42f, 0.52f, 0.68f, 1f);
            RenderSettings.ambientEquatorColor = new Color(0.28f, 0.34f, 0.44f, 1f);
            RenderSettings.ambientGroundColor  = new Color(0.16f, 0.19f, 0.26f, 1f);

            // 2. Prosedürel Softbox Yansıma Küresi (ıslak doku, kornea, cam ve metal parlamaları için)
            if (s_StudioCubemap == null)
                s_StudioCubemap = BuildStudioSoftboxCubemap(64);
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
            RenderSettings.customReflectionTexture = s_StudioCubemap;
            RenderSettings.reflectionIntensity = 0.85f;

            // 3. Sahnedeki ana ışığı iyileştir
            Light keyLight = FindMainDirectionalLight();
            if (keyLight != null)
            {
                keyLight.color = new Color(1.00f, 0.97f, 0.93f, 1f);
                keyLight.intensity = 1.22f;
                keyLight.shadows = LightShadows.Soft;
                keyLight.shadowStrength = 0.62f;
                keyLight.transform.rotation = Quaternion.Euler(48f, -34f, 0f);
            }

            // 4. Soğuk Arka Kenar Işığı (Rim Light — objeyi kamera arka planından net ayırır)
            CreateAuxDirectional("Studio_RimLight", Quaternion.Euler(24f, 152f, 0f),
                new Color(0.42f, 0.82f, 1.00f, 1f), 0.78f);

            // 5. Yumuşak Yan Dolgu Işığı (Fill Light)
            CreateAuxDirectional("Studio_FillLight", Quaternion.Euler(16f, 68f, 0f),
                new Color(0.92f, 0.95f, 1.00f, 1f), 0.38f);
        }

        static Light FindMainDirectionalLight()
        {
            var lights = FindObjectsByType<Light>(FindObjectsSortMode.None);
            foreach (var l in lights)
            {
                if (l != null && l.type == LightType.Directional)
                    return l;
            }
            return null;
        }

        void CreateAuxDirectional(string objName, Quaternion rot, Color col, float intensity)
        {
            if (transform.Find(objName) != null) return;
            var go = new GameObject(objName);
            go.transform.SetParent(transform, false);
            go.transform.rotation = rot;
            var l = go.AddComponent<Light>();
            l.type = LightType.Directional;
            l.color = col;
            l.intensity = intensity;
            l.shadows = LightShadows.None;
        }

        static Cubemap BuildStudioSoftboxCubemap(int size)
        {
            var cube = new Cubemap(size, TextureFormat.RGBA32, true)
            {
                name = "ARStudio_SoftboxEnv",
                hideFlags = HideFlags.DontSave
            };

            Vector3 softbox1 = new Vector3(-0.45f, 0.78f, -0.42f).normalized;
            Vector3 softbox2 = new Vector3( 0.58f, 0.52f,  0.62f).normalized;

            CubemapFace[] faces =
            {
                CubemapFace.PositiveX, CubemapFace.NegativeX,
                CubemapFace.PositiveY, CubemapFace.NegativeY,
                CubemapFace.PositiveZ, CubemapFace.NegativeZ
            };

            var pixels = new Color[size * size];
            for (int f = 0; f < faces.Length; f++)
            {
                for (int y = 0; y < size; y++)
                {
                    float v = (y + 0.5f) / size * 2f - 1f;
                    for (int x = 0; x < size; x++)
                    {
                        float u = (x + 0.5f) / size * 2f - 1f;
                        Vector3 dir = FaceUVToDir(faces[f], u, v).normalized;

                        // Gökyüzü - ufuk - zemin stüdyo gradyanı
                        float upT = Mathf.Clamp01(dir.y * 0.5f + 0.5f);
                        Color baseEnv = Color.Lerp(
                            new Color(0.06f, 0.09f, 0.15f, 1f),
                            new Color(0.24f, 0.36f, 0.52f, 1f),
                            Mathf.SmoothStep(0f, 1f, upT));

                        // İki parlak stüdyo softbox yansıması
                        float sb1 = Mathf.Pow(Mathf.Clamp01(Vector3.Dot(dir, softbox1)), 9f) * 1.35f;
                        float sb2 = Mathf.Pow(Mathf.Clamp01(Vector3.Dot(dir, softbox2)), 12f) * 0.95f;
                        float horizonGlow = Mathf.Pow(1f - Mathf.Abs(dir.y), 5f) * 0.18f;

                        Color c = baseEnv
                                + new Color(1.00f, 0.98f, 0.95f, 0f) * sb1
                                + new Color(0.45f, 0.86f, 1.00f, 0f) * (sb2 + horizonGlow);
                        c.a = 1f;
                        pixels[y * size + x] = c;
                    }
                }
                cube.SetPixels(pixels, faces[f]);
            }
            cube.Apply(true, true);
            return cube;
        }

        static Vector3 FaceUVToDir(CubemapFace face, float u, float v)
        {
            return face switch
            {
                CubemapFace.PositiveX => new Vector3( 1f, -v, -u),
                CubemapFace.NegativeX => new Vector3(-1f, -v,  u),
                CubemapFace.PositiveY => new Vector3( u,  1f,  v),
                CubemapFace.NegativeY => new Vector3( u, -1f, -v),
                CubemapFace.PositiveZ => new Vector3( u, -v,  1f),
                _                     => new Vector3(-u, -v, -1f),
            };
        }
    }
}
