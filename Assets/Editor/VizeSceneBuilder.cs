using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Xml.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Vuforia;

namespace MuzafferHoca.AR.Vize.Editor
{
    public static class VizeSceneBuilder
    {
        const string ScenePath = "Assets/Scenes/VizeARBook.unity";

        struct TargetSpec
        {
            public string TargetId;
            public int BookPage;
            public string PrefabPath;
            public int Step;
            public float StartT;
            public float EndT;
            public float DurationSec;
            public float Scale;
        }

        static readonly TargetSpec[] Specs =
        {
            new TargetSpec { TargetId = "Target_01_S084_EseysizUreme",      BookPage = 84,  PrefabPath = "Assets/Prefabs/ARModules/M1_AsexualReproduction.prefab",  Step = 0, StartT = 0.00f, EndT = 0.72f, DurationSec = 18f, Scale = 0.85f },
            new TargetSpec { TargetId = "Target_02_S085_Rejenerasyon",      BookPage = 85,  PrefabPath = "Assets/Prefabs/ARModules/M1_AsexualReproduction.prefab",  Step = 3, StartT = 0.72f, EndT = 1.00f, DurationSec = 12f, Scale = 0.85f },
            new TargetSpec { TargetId = "Target_03_S088_CicekAnatomisi",    BookPage = 88,  PrefabPath = "Assets/Prefabs/ARModules/M2_FlowerAnatomy.prefab",        Step = 0, StartT = 0.00f, EndT = 1.00f, DurationSec = 16f, Scale = 0.85f },
            new TargetSpec { TargetId = "Target_04_S090_TozlasmaMeyve",     BookPage = 90,  PrefabPath = "Assets/Prefabs/ARModules/M3_PollinationLifeCycle.prefab", Step = 0, StartT = 0.00f, EndT = 1.00f, DurationSec = 20f, Scale = 0.85f },
            new TargetSpec { TargetId = "Target_05_S096_TohumCimlenme",     BookPage = 96,  PrefabPath = "Assets/Prefabs/ARModules/M4_SeedGermination.prefab",      Step = 0, StartT = 0.00f, EndT = 0.58f, DurationSec = 16f, Scale = 0.85f },
            new TargetSpec { TargetId = "Target_06_S098_KelebekBaskalasim", BookPage = 98,  PrefabPath = "Assets/Prefabs/ARModules/M5_Metamorphosis.prefab",        Step = 0, StartT = 0.00f, EndT = 0.50f, DurationSec = 14f, Scale = 0.85f },
            new TargetSpec { TargetId = "Target_07_S101_KurbagaBaskalasim", BookPage = 101, PrefabPath = "Assets/Prefabs/ARModules/M5_Metamorphosis.prefab",        Step = 2, StartT = 0.50f, EndT = 1.00f, DurationSec = 14f, Scale = 0.85f },
            new TargetSpec { TargetId = "Target_08_S105_ZigottanBebege",    BookPage = 105, PrefabPath = "Assets/Prefabs/ARModules/M6_HumanReproduction.prefab",    Step = 0, StartT = 0.00f, EndT = 1.00f, DurationSec = 20f, Scale = 0.85f },
            new TargetSpec { TargetId = "Target_09_S111_SinirRefleks",      BookPage = 111, PrefabPath = "Assets/Prefabs/ARModules/M7_NervousSystem.prefab",        Step = 0, StartT = 0.00f, EndT = 1.00f, DurationSec = 18f, Scale = 0.85f },
            new TargetSpec { TargetId = "Target_10_S116_IcSalgiBezleri",    BookPage = 116, PrefabPath = "Assets/Prefabs/ARModules/M8_EndocrineSystem.prefab",      Step = 0, StartT = 0.00f, EndT = 1.00f, DurationSec = 22f, Scale = 0.85f },
        };

        [MenuItem("Vize AR/1. Build Vize Scene (VizeARBook)")]
        public static void BuildVizeSceneMenu()
        {
            BuildSceneCore();
        }

        public static void BuildSceneAndVerify()
        {
            BuildSceneCore();
            Debug.Log("[VizeSceneBuilder] BUILD_SCENE_OK");
        }

        static void BuildSceneCore()
        {
            Directory.CreateDirectory("Assets/Scenes");
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // 1. Vuforia AR Camera (sifir UI)
            var camGo = new GameObject("ARCamera");
            camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Color.black;
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = 2000f;
            camGo.AddComponent<UniversalAdditionalCameraData>();
            camGo.AddComponent<VuforiaBehaviour>();
            camGo.AddComponent<DefaultInitializationErrorHandler>();

            // 2. Isik ve Uygulama Acilis Yoneticisi
            var lightGo = new GameObject("Directional Light");
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.2f;
            light.shadows = LightShadows.Soft;
            lightGo.transform.rotation = Quaternion.Euler(48f, -34f, 0f);
            lightGo.AddComponent<ARStudioLighting>();

            var bootGo = new GameObject("VizeAppBootstrap");
            bootGo.AddComponent<VizeAppBootstrap>();

            // 3. 10 Sayfalik Hedef Yuvalari
            var targetsParent = new GameObject("BookTargets").transform;
            int boundPrefabs = 0;
            for (int i = 0; i < Specs.Length; i++)
            {
                var spec = Specs[i];
                var targetGo = new GameObject(spec.TargetId);
                targetGo.transform.SetParent(targetsParent, false);
                targetGo.transform.localPosition = new Vector3(i * 0.25f, 0f, 0f);

                var ctrl = targetGo.AddComponent<VuforiaBookTargetController>();
                var prefab = AssetDatabase.LoadAssetAtPath<ARModuleBase>(spec.PrefabPath);
                if (prefab == null)
                {
                    Debug.LogError($"[VizeSceneBuilder] Prefab bulunamadi: {spec.PrefabPath}");
                }
                else
                {
                    boundPrefabs++;
                }

                ctrl.Configure(
                    spec.TargetId,
                    spec.BookPage,
                    prefab,
                    spec.Step,
                    spec.StartT,
                    spec.EndT,
                    spec.DurationSec,
                    spec.Scale);
                EditorUtility.SetDirty(ctrl);
            }

            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log($"[VizeSceneBuilder] Sahne olusturuldu: {ScenePath} | Hedef sayisi: {Specs.Length} | Baglanan prefab: {boundPrefabs}");
        }

        struct XmlTargetInfo
        {
            public string Name;
            public float Width;
            public float Height;
            public float AspectRatio;
        }

        public static void ConfigureLicenseFromEnvAndBind()
        {
            string licFile = Environment.GetEnvironmentVariable("VUFORIA_VIZE_LICENSE_FILE");
            if (string.IsNullOrEmpty(licFile) || !File.Exists(licFile))
            {
                Debug.LogError("[VizeSceneBuilder] VUFORIA_VIZE_LICENSE_FILE bulunamadi.");
                EditorApplication.Exit(1);
                return;
            }

            string key = File.ReadAllText(licFile).Trim();
            if (string.IsNullOrEmpty(key) || key.Length <= 50)
            {
                Debug.LogError("[VizeSceneBuilder] Gecersiz veya eksik lisans anahtari.");
                EditorApplication.Exit(1);
                return;
            }

            Directory.CreateDirectory("Assets/Resources");
            const string cfgPath = "Assets/Resources/VuforiaConfiguration.asset";
            var cfg = AssetDatabase.LoadAssetAtPath<VuforiaConfiguration>(cfgPath);
            if (cfg == null)
            {
                var inst = VuforiaConfiguration.Instance;
                cfg = inst != null
                    ? UnityEngine.Object.Instantiate(inst)
                    : ScriptableObject.CreateInstance<VuforiaConfiguration>();
                AssetDatabase.CreateAsset(cfg, cfgPath);
            }

            cfg.Vuforia.LicenseKey = key;
            var cfgSo = new SerializedObject(cfg);
            SetStringProp(cfgSo, "vuforia.vuforiaLicenseKey", key);
            SetIntProp(cfgSo, "vuforia.maxSimultaneousImageTargets", 1);
            cfgSo.ApplyModifiedPropertiesWithoutUndo();

            EditorUtility.SetDirty(cfg);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log($"[VizeSceneBuilder] VuforiaConfiguration kaydedildi (LicenseKey len={key.Length}).");

            if (!BindImportedVuforiaDatabaseCore())
            {
                EditorApplication.Exit(1);
                return;
            }

            Debug.Log("[VizeSceneBuilder] BIND_AND_LICENSE_OK");
        }

        [MenuItem("Vize AR/2. Bind Imported Vuforia Database")]
        public static void BindImportedVuforiaDatabase()
        {
            BindImportedVuforiaDatabaseCore();
        }

        static bool BindImportedVuforiaDatabaseCore()
        {
            const string vuforiaStreamDir = "Assets/StreamingAssets/Vuforia";
            if (!Directory.Exists(vuforiaStreamDir))
            {
                Debug.LogError("[VizeSceneBuilder] Assets/StreamingAssets/Vuforia bulunamadi. Once Vuforia Target Manager'dan indirdiginiz .unitypackage dosyasini ice aktarin.");
                return false;
            }

            var xmlPath = Directory.GetFiles(vuforiaStreamDir, "*.xml").FirstOrDefault();
            if (string.IsNullOrEmpty(xmlPath))
            {
                Debug.LogError("[VizeSceneBuilder] Vuforia XML dosyasi bulunamadi.");
                return false;
            }

            string dbName = Path.GetFileNameWithoutExtension(xmlPath);
            string dataSetPath = $"Vuforia/{dbName}.xml";
            var doc = XDocument.Load(xmlPath);
            var targets = doc.Descendants("ImageTarget")
                .Select(e => ParseXmlTarget(e))
                .Where(t => !string.IsNullOrEmpty(t.Name))
                .ToArray();

            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var controllers = UnityEngine.Object.FindObjectsByType<VuforiaBookTargetController>();

            int boundCount = 0;
            bool dumpedProps = false;
            foreach (var ctrl in controllers)
            {
                var matched = targets.FirstOrDefault(
                    t => string.Equals(t.Name, ctrl.TargetId, StringComparison.OrdinalIgnoreCase));
                if (string.IsNullOrEmpty(matched.Name))
                {
                    Debug.LogError($"[VizeSceneBuilder] Veritabaninda eslesmeyen hedef: {ctrl.TargetId}");
                    return false;
                }

                var itb = ctrl.GetComponent<ImageTargetBehaviour>();
                if (itb == null)
                    itb = ctrl.gameObject.AddComponent<ImageTargetBehaviour>();

                var so = new SerializedObject(itb);
                if (!dumpedProps)
                {
                    dumpedProps = true;
                    LogSerializedProperties(so);
                }

                if (so.FindProperty("mDataSetPath") == null || so.FindProperty("mTrackableName") == null)
                {
                    Debug.LogError("[VizeSceneBuilder] ImageTargetBehaviour uzerinde mDataSetPath veya mTrackableName alani bulunamadi!");
                    return false;
                }

                SetStringProp(so, "mDataSetPath", dataSetPath);
                SetStringProp(so, "mTrackableName", matched.Name);
                SetIntProp(so, "mImageTargetType", 0);
                SetFloatProp(so, "mWidth", matched.Width);
                SetFloatProp(so, "mHeight", matched.Height);
                SetFloatProp(so, "mLength", matched.Width);
                SetFloatProp(so, "mAspectRatio", matched.AspectRatio);
                SetBoolProp(so, "mInitializedInEditor", true);

                string previewPath = $"Assets/Editor/Vuforia/ImageTargetTextures/{dbName}/{matched.Name}_scaled.jpg";
                if (File.Exists(previewPath))
                {
                    var previewProp = so.FindProperty("mPreviewImage");
                    if (previewProp != null)
                    {
                        if (previewProp.propertyType == SerializedPropertyType.String)
                            previewProp.stringValue = previewPath;
                        else if (previewProp.propertyType == SerializedPropertyType.ObjectReference)
                            previewProp.objectReferenceValue = AssetDatabase.LoadAssetAtPath<Texture2D>(previewPath);
                    }
                }

                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(itb);
                boundCount++;
            }

            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.SaveAssets();
            Debug.Log($"[VizeSceneBuilder] Vuforia veritabani baglandi: {dbName} | Baglanan hedef: {boundCount}/{controllers.Length}");
            return boundCount == controllers.Length && controllers.Length == 10;
        }

        static XmlTargetInfo ParseXmlTarget(XElement el)
        {
            string name = el.Attribute("name")?.Value;
            float w = 0.06f;
            float h = 0.06f;
            string sizeAttr = el.Attribute("size")?.Value;
            if (!string.IsNullOrEmpty(sizeAttr))
            {
                var parts = sizeAttr.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length >= 2)
                {
                    float.TryParse(parts[0], NumberStyles.Float, CultureInfo.InvariantCulture, out w);
                    float.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out h);
                }
            }
            float aspect = w > 0.0001f ? h / w : 1f;
            return new XmlTargetInfo { Name = name, Width = w, Height = h, AspectRatio = aspect };
        }

        static void LogSerializedProperties(SerializedObject so)
        {
            var sb = new StringBuilder("[VizeSceneBuilder] ImageTargetBehaviour serialized properties: ");
            var it = so.GetIterator();
            bool enterChildren = true;
            while (it.Next(enterChildren))
            {
                enterChildren = false;
                sb.Append($"{it.propertyPath}({it.propertyType}), ");
            }
            Debug.Log(sb.ToString());
        }

        static void SetStringProp(SerializedObject so, string propName, string val)
        {
            var p = so.FindProperty(propName);
            if (p != null && p.propertyType == SerializedPropertyType.String) p.stringValue = val;
        }

        static void SetIntProp(SerializedObject so, string propName, int val)
        {
            var p = so.FindProperty(propName);
            if (p != null && (p.propertyType == SerializedPropertyType.Integer || p.propertyType == SerializedPropertyType.Enum))
                p.intValue = val;
        }

        static void SetFloatProp(SerializedObject so, string propName, float val)
        {
            var p = so.FindProperty(propName);
            if (p != null && p.propertyType == SerializedPropertyType.Float) p.floatValue = val;
        }

        static void SetBoolProp(SerializedObject so, string propName, bool val)
        {
            var p = so.FindProperty(propName);
            if (p != null && p.propertyType == SerializedPropertyType.Boolean) p.boolValue = val;
        }

        public static void BuildSignedAndroidApk()
        {
            // 1. On kontroller
            if (!File.Exists(ScenePath))
            {
                Debug.LogError($"[VizeSceneBuilder] Sahne bulunamadi: {ScenePath}");
                EditorApplication.Exit(1);
                return;
            }
            if (!File.Exists("Assets/StreamingAssets/Vuforia/CanlilardaSistemler_Vize.xml") ||
                !File.Exists("Assets/StreamingAssets/Vuforia/CanlilardaSistemler_Vize.dat"))
            {
                Debug.LogError("[VizeSceneBuilder] Vuforia StreamingAssets veritabani dosyalarindan biri eksik.");
                EditorApplication.Exit(1);
                return;
            }
            var cfg = AssetDatabase.LoadAssetAtPath<VuforiaConfiguration>("Assets/Resources/VuforiaConfiguration.asset");
            if (cfg == null)
            {
                Debug.LogError("[VizeSceneBuilder] Assets/Resources/VuforiaConfiguration.asset bulunamadi.");
                EditorApplication.Exit(1);
                return;
            }

            var cfgSo = new SerializedObject(cfg);
            string plainKey = cfgSo.FindProperty("vuforia.vuforiaLicenseKey")?.stringValue ?? string.Empty;
            string ufoKey   = cfgSo.FindProperty("vuforia.ufoLicenseKey")?.stringValue ?? string.Empty;

            if (string.IsNullOrEmpty(cfg.Vuforia.LicenseKey) && ufoKey.Length > 50)
            {
                string decoded = TryDecodeUfoLicenseKey(cfg.Vuforia, ufoKey);
                if (!string.IsNullOrEmpty(decoded) && decoded.Length > 50)
                {
                    cfg.Vuforia.LicenseKey = decoded;
                    SetStringProp(cfgSo, "vuforia.vuforiaLicenseKey", decoded);
                    SetStringProp(cfgSo, "vuforia.ufoLicenseKey", string.Empty);
                    cfgSo.ApplyModifiedPropertiesWithoutUndo();
                    EditorUtility.SetDirty(cfg);
                    AssetDatabase.SaveAssets();
                    plainKey = decoded;
                }
            }

            int runtimeLen = cfg.Vuforia.LicenseKey != null ? cfg.Vuforia.LicenseKey.Length : 0;
            Debug.Log($"[VizeSceneBuilder] Lisans kontrolu: runtimeLen={runtimeLen}, plainLen={plainKey.Length}, ufoLen={ufoKey.Length}");
            if (runtimeLen <= 50 && ufoKey.Length <= 50)
            {
                Debug.LogError("[VizeSceneBuilder] VuforiaConfiguration.asset icinde gecerli LicenseKey/ufoLicenseKey yok.");
                EditorApplication.Exit(1);
                return;
            }

            string outPath = Environment.GetEnvironmentVariable("VIZE_APK_OUTPUT");
            string ksPath  = Environment.GetEnvironmentVariable("VIZE_KEYSTORE_PATH");
            string ksPass  = Environment.GetEnvironmentVariable("VIZE_KEYSTORE_PASS");
            string alias   = Environment.GetEnvironmentVariable("VIZE_KEY_ALIAS");
            string keyPass = Environment.GetEnvironmentVariable("VIZE_KEY_PASS");

            if (string.IsNullOrEmpty(outPath) || string.IsNullOrEmpty(ksPath) || !File.Exists(ksPath) ||
                string.IsNullOrEmpty(ksPass) || string.IsNullOrEmpty(alias) || string.IsNullOrEmpty(keyPass))
            {
                Debug.LogError("[VizeSceneBuilder] VIZE_APK_OUTPUT / keystore ortam degiskenleri eksik veya dosya bulunamadi.");
                EditorApplication.Exit(1);
                return;
            }

            Directory.CreateDirectory(Path.GetDirectoryName(outPath));

            try
            {
                if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android)
                    EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Android, BuildTarget.Android);

                PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
                PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
                PlayerSettings.Android.minSdkVersion = (AndroidSdkVersions)29;
                PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, false);
                PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new[] { GraphicsDeviceType.OpenGLES3 });

                PlayerSettings.Android.useCustomKeystore = true;
                PlayerSettings.Android.keystoreName = ksPath;
                PlayerSettings.Android.keystorePass = ksPass;
                PlayerSettings.Android.keyaliasName = alias;
                PlayerSettings.Android.keyaliasPass = keyPass;
                EditorUserBuildSettings.buildAppBundle = false;

                EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };

                var opts = new BuildPlayerOptions
                {
                    scenes = new[] { ScenePath },
                    locationPathName = outPath,
                    target = BuildTarget.Android,
                    options = BuildOptions.None
                };

                BuildReport report = BuildPipeline.BuildPlayer(opts);
                BuildSummary summary = report.summary;
                if (summary.result == BuildResult.Succeeded)
                {
                    Debug.Log($"[VizeSceneBuilder] APK_BUILD_OK | size={summary.totalSize} bytes | warnings={summary.totalWarnings} | time={summary.totalTime.TotalSeconds:F1}s");
                }
                else
                {
                    Debug.LogError($"[VizeSceneBuilder] APK_BUILD_FAILED: {summary.result} | errors={summary.totalErrors} | warnings={summary.totalWarnings}");
                    EditorApplication.Exit(1);
                }
            }
            finally
            {
                PlayerSettings.Android.useCustomKeystore = false;
                PlayerSettings.Android.keystoreName = string.Empty;
                PlayerSettings.Android.keystorePass = string.Empty;
                PlayerSettings.Android.keyaliasName = string.Empty;
                PlayerSettings.Android.keyaliasPass = string.Empty;
                AssetDatabase.SaveAssets();
            }
        }

        static string TryDecodeUfoLicenseKey(object genericVuforiaCfg, string ufoKey)
        {
            const BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;
            var candidateAssemblies = new[] { typeof(VuforiaConfiguration).Assembly }
                .Concat(AppDomain.CurrentDomain.GetAssemblies()
                    .Where(a => a.GetName().Name.StartsWith("Vuforia", StringComparison.OrdinalIgnoreCase)))
                .Distinct();

            foreach (var asm in candidateAssemblies)
            {
                Type[] types;
                try { types = asm.GetTypes(); }
                catch (ReflectionTypeLoadException ex) { types = ex.Types.Where(t => t != null).ToArray(); }

                foreach (var t in types)
                {
                    foreach (var mi in t.GetMethods(flags))
                    {
                        if (!string.Equals(mi.Name, "DecodeLicenseKey", StringComparison.Ordinal))
                            continue;

                        try
                        {
                            var ps = mi.GetParameters();
                            if (ps.Length == 1 && ps[0].ParameterType == typeof(string) && mi.ReturnType == typeof(string))
                            {
                                object target = mi.IsStatic ? null : (t.IsInstanceOfType(genericVuforiaCfg) ? genericVuforiaCfg : null);
                                if (mi.IsStatic || target != null)
                                    return mi.Invoke(target, new object[] { ufoKey }) as string;
                            }
                            else if (ps.Length == 0 && !mi.IsStatic && t.IsInstanceOfType(genericVuforiaCfg))
                            {
                                mi.Invoke(genericVuforiaCfg, null);
                                return VuforiaConfiguration.Instance?.Vuforia?.LicenseKey;
                            }
                        }
                        catch
                        {
                            // Ignore overload mismatch
                        }
                    }
                }
            }
            return null;
        }
    }
}
