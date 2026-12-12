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

        const string PlayerSource = "Assets/CharacterKit/Generated/CharacterScaled.prefab", PlayerOut = "Assets/Resources/Player";

        /// <summary>
        /// Copies the character kit's prefab into Resources with URP materials (the kit ships Built-in pipeline shaders,
        /// which this project's renderer does not draw).
        /// </summary>
        [MenuItem("Newport/Build player prefab")]
        public static void BuildPlayer()
        {
            var source = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerSource);
            if (source == null) { Debug.Log("Player: no character kit at " + PlayerSource); return; }
            Directory.CreateDirectory(PlayerOut + "/Materials");
            var lit = Shader.Find("Universal Render Pipeline/Lit");
            var done = new System.Collections.Generic.Dictionary<Material, Material>();
            var inst = Object.Instantiate(source);
            inst.name = "Character";
            // the kit's animation-preview script is not part of this project
            foreach (Transform t in inst.GetComponentsInChildren<Transform>(true)) GameObjectUtility.RemoveMonoBehavioursWithMissingScript(t.gameObject);
            var bounds = new Bounds(); bool any = false;
            foreach (var r in inst.GetComponentsInChildren<Renderer>(true))
            {
                if (any) bounds.Encapsulate(r.bounds); else { bounds = r.bounds; any = true; }
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    Material m = mats[i], n;
                    if (m == null) continue;
                    if (!done.TryGetValue(m, out n))
                    {
                        n = new Material(lit) { name = m.name };
                        bool hair = m.name.Contains("Hair"), cloth = m.name.Contains("Dress") || m.name.Contains("Fabric");
                        Texture tex = m.HasProperty("_MainTex") ? m.GetTexture("_MainTex") : null;
                        if (tex != null) n.SetTexture("_BaseMap", tex);
                        n.SetColor("_BaseColor", m.HasProperty("_Color") ? m.GetColor("_Color") : Color.white);
                        Texture bump = m.HasProperty("_BumpMap") ? m.GetTexture("_BumpMap") : null;
                        if (bump != null) { n.SetTexture("_BumpMap", bump); n.EnableKeyword("_NORMALMAP"); }
                        n.SetFloat("_Smoothness", hair ? 0.35f : cloth ? 0.1f : 0.3f);
                        if (m.HasProperty("_Mode") && Mathf.Approximately(m.GetFloat("_Mode"), 1f))
                        {
                            n.SetFloat("_AlphaClip", 1f); n.SetFloat("_Cutoff", m.HasProperty("_Cutoff") ? m.GetFloat("_Cutoff") : 0.5f);
                            n.EnableKeyword("_ALPHATEST_ON"); n.renderQueue = 2450;
                        }
                        if (hair || cloth) { n.SetFloat("_Cull", 0f); n.doubleSidedGI = true; }
                        string path = PlayerOut + "/Materials/" + m.name + ".mat";
                        AssetDatabase.DeleteAsset(path);
                        AssetDatabase.CreateAsset(n, path);
                        done[m] = n;
                    }
                    mats[i] = n;
                }
                r.sharedMaterials = mats;
            }
            PrefabUtility.SaveAsPrefabAsset(inst, PlayerOut + "/Character.prefab");
            Object.DestroyImmediate(inst);
            AssetDatabase.SaveAssets();
            Debug.Log("Player prefab: " + done.Count + " materials, bounds centre " + bounds.center + " size " + bounds.size);
        }

        [MenuItem("Newport/Configure project")]
        public static void Configure()
        {
            BuildPlayer();
            foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets/Resources/Map" }))
            {
                var ti = AssetImporter.GetAtPath(AssetDatabase.GUIDToAssetPath(guid)) as TextureImporter;
                if (ti == null || ti.assetPath.EndsWith("trees.png") || (ti.maxTextureSize == 4096 && ti.wrapMode == TextureWrapMode.Clamp)) continue;
                ti.maxTextureSize = 4096; ti.wrapMode = TextureWrapMode.Clamp; ti.anisoLevel = 8; ti.mipmapEnabled = true;
                ti.textureCompression = TextureImporterCompression.Compressed;
                ti.SaveAndReimport();
            }
            Directory.CreateDirectory("Assets/Resources/Materials");
            MakeMaterial("Lit", Color.white, 0.05f);
            MakeMaterial("Water", new Color(0.10f, 0.25f, 0.34f), 0.93f);
            if (AssetDatabase.LoadAssetAtPath<Material>("Assets/Resources/Materials/Cloud.mat") == null)
            {
                // see-through, unlit, drawn from both sides; the puff texture is generated at start-up
                var cloud = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
                cloud.SetFloat("_Surface", 1f); cloud.SetFloat("_Blend", 0f); cloud.SetFloat("_ZWrite", 0f); cloud.SetFloat("_Cull", 0f);
                cloud.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha); cloud.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                cloud.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); cloud.SetOverrideTag("RenderType", "Transparent");
                cloud.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
                AssetDatabase.CreateAsset(cloud, "Assets/Resources/Materials/Cloud.mat");
            }

            // tree atlas: cut-out foliage that keeps its fullness as it shrinks into the distance
            const string treeTex = "Assets/Resources/Map/trees.png";
            var tti = AssetImporter.GetAtPath(treeTex) as TextureImporter;
            if (tti != null)
            {
                if (!tti.mipMapsPreserveCoverage || tti.maxTextureSize != 2048)
                {
                    tti.maxTextureSize = 2048; tti.alphaIsTransparency = true; tti.mipmapEnabled = true; tti.wrapMode = TextureWrapMode.Clamp;
                    tti.mipMapsPreserveCoverage = true; tti.alphaTestReferenceValue = 0.4f; tti.anisoLevel = 4;
                    tti.textureCompression = TextureImporterCompression.Compressed;
                    tti.SaveAndReimport();
                }
                AssetDatabase.DeleteAsset("Assets/Resources/Materials/Tree.mat");
                var tree = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                tree.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(treeTex));
                tree.SetFloat("_AlphaClip", 1f); tree.SetFloat("_Cutoff", 0.4f); tree.EnableKeyword("_ALPHATEST_ON");
                tree.SetFloat("_Smoothness", 0.05f); tree.SetFloat("_SpecularHighlights", 0f); tree.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
                tree.renderQueue = (int)UnityEngine.Rendering.RenderQueue.AlphaTest;
                AssetDatabase.CreateAsset(tree, "Assets/Resources/Materials/Tree.mat");
            }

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
