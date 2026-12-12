using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Newport.EditorTools
{
    /// <summary>One-off project configuration and the web build entry point.</summary>
    public static class NewportSetup
    {
        const string Scene = "Assets/Scenes/SampleScene.unity";

        [MenuItem("Newport/Configure project")]
        public static void Configure()
        {
            foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets/Resources/Map" }))
            {
                var ti = AssetImporter.GetAtPath(AssetDatabase.GUIDToAssetPath(guid)) as TextureImporter;
                if (ti == null || (ti.maxTextureSize == 4096 && ti.wrapMode == TextureWrapMode.Clamp)) continue;
                ti.maxTextureSize = 4096; ti.wrapMode = TextureWrapMode.Clamp; ti.anisoLevel = 8; ti.mipmapEnabled = true;
                ti.textureCompression = TextureImporterCompression.Compressed;
                ti.SaveAndReimport();
            }
            Directory.CreateDirectory("Assets/Resources/Materials");
            MakeMaterial("Lit", Color.white, 0.05f);
            MakeMaterial("Water", new Color(0.10f, 0.25f, 0.34f), 0.93f);

            var scene = EditorSceneManager.OpenScene(Scene);
            RenderSettings.fog = true; RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogDensity = 0.00042f; RenderSettings.fogColor = new Color(0.72f, 0.8f, 0.88f);
            if (GameObject.Find("Game") == null) new GameObject("Game").AddComponent<Game>();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(Scene, true) };

            PlayerSettings.productName = "Newport Drive";
            PlayerSettings.companyName = "Newport Drive";
            PlayerSettings.runInBackground = true;
            PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Gzip;
            PlayerSettings.WebGL.decompressionFallback = true;
            PlayerSettings.WebGL.exceptionSupport = WebGLExceptionSupport.None;
            AssetDatabase.SaveAssets();
        }

        static void MakeMaterial(string name, Color color, float smoothness)
        {
            string path = "Assets/Resources/Materials/" + name + ".mat";
            if (AssetDatabase.LoadAssetAtPath<Material>(path) != null) return;
            var m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            m.SetColor("_BaseColor", color); m.SetFloat("_Smoothness", smoothness);
            AssetDatabase.CreateAsset(m, path);
        }

        [MenuItem("Newport/Build for web")]
        public static void BuildWeb()
        {
            Configure();
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { Scene }, locationPathName = "Build/web", target = BuildTarget.WebGL, options = BuildOptions.None
            });
            Debug.Log("Web build: " + report.summary.result + ", " + report.summary.totalSize / (1024 * 1024) + " MB");
            if (Application.isBatchMode) EditorApplication.Exit(report.summary.result == UnityEditor.Build.Reporting.BuildResult.Succeeded ? 0 : 1);
        }
    }
}
