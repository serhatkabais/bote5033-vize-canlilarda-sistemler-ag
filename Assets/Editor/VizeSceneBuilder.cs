using System;
using System.IO;
using System.Linq;
using System.Xml.Linq;
using UnityEditor;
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

        [MenuItem("Vize AR/2. Bind Imported Vuforia Database")]
        public static void BindImportedVuforiaDatabase()
        {
            const string vuforiaStreamDir = "Assets/StreamingAssets/Vuforia";
            if (!Directory.Exists(vuforiaStreamDir))
            {
                Debug.LogError("[VizeSceneBuilder] Assets/StreamingAssets/Vuforia bulunamadi. Once Vuforia Target Manager'dan indirdiginiz .unitypackage dosyasini ice aktarin.");
                return;
            }

            var xmlPath = Directory.GetFiles(vuforiaStreamDir, "*.xml").FirstOrDefault();
            if (string.IsNullOrEmpty(xmlPath))
            {
                Debug.LogError("[VizeSceneBuilder] Vuforia XML dosyasi bulunamadi.");
                return;
            }

            string dbName = Path.GetFileNameWithoutExtension(xmlPath);
            var doc = XDocument.Load(xmlPath);
            var targetNames = doc.Descendants("ImageTarget")
                .Select(e => e.Attribute("name")?.Value)
                .Where(n => !string.IsNullOrEmpty(n))
                .ToArray();

            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var controllers = UnityEngine.Object.FindObjectsByType<VuforiaBookTargetController>();

            int boundCount = 0;
            foreach (var ctrl in controllers)
            {
                if (!targetNames.Contains(ctrl.TargetId))
                {
                    Debug.LogWarning($"[VizeSceneBuilder] Veritabaninda eslesmeyen hedef: {ctrl.TargetId}");
                    continue;
                }

                var itb = ctrl.GetComponent<ImageTargetBehaviour>();
                if (itb == null)
                    itb = ctrl.gameObject.AddComponent<ImageTargetBehaviour>();

                var so = new SerializedObject(itb);
                SetProp(so, "mDatabaseName", dbName);
                SetProp(so, "mTargetName", ctrl.TargetId);
                SetProp(so, "mType", 0);
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(itb);
                boundCount++;
            }

            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.SaveAssets();
            Debug.Log($"[VizeSceneBuilder] Vuforia veritabani baglandi: {dbName} | Baglanan hedef: {boundCount}/{controllers.Length}");
        }

        static void SetProp(SerializedObject so, string propName, string val)
        {
            var p = so.FindProperty(propName);
            if (p != null) p.stringValue = val;
        }

        static void SetProp(SerializedObject so, string propName, int val)
        {
            var p = so.FindProperty(propName);
            if (p != null) p.intValue = val;
        }
    }
}
