using System.Linq;
using BeTheJudge.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TextCore.LowLevel;
using UnityEngine.TextCore.Text;
using UnityEngine.UIElements;

namespace BeTheJudge.EditorTools
{
    /// <summary>
    /// One-click scene wiring: PanelSettings asset, "Game" object with UIDocument + GameManager + UIController,
    /// and the case list. Runs automatically the first time (when PanelSettings is missing).
    /// Re-run any time from the menu: BeTheJudge > Setup Scene (also refreshes the case list).
    /// </summary>
    [InitializeOnLoad]
    public static class ProjectSetup
    {
        const string ScenePath = "Assets/Scenes/SampleScene.unity";
        const string PanelSettingsPath = "Assets/UI/PanelSettings.asset";
        const string ThemePath = "Assets/UI/DefaultTheme.tss";
        const string UxmlPath = "Assets/UI/main.uxml";
        const string CasesFolder = "Assets/Data/Cases";
        const string LawBookPath = "Assets/Data/LawBook.asset";
        // UI fonts. main.uss points at the two KoPub assets: Medium = default text, Bold = emphasis.
        // Noto Sans KR is only a fallback for any glyph KoPub lacks.
        const string FallbackFontPath = "Assets/Fonts/NotoSansKR-Regular.otf";
        const string FallbackFontAssetPath = "Assets/Fonts/NotoSansKR SDF.asset";
        const string MediumFontPath = "Assets/Fonts/KoPubWorld Batang Medium.ttf";
        const string MediumFontAssetPath = "Assets/Fonts/KoPubWorld Batang Medium SDF.asset";
        const string BoldFontPath = "Assets/Fonts/KoPubWorld Batang Bold.ttf";
        const string BoldFontAssetPath = "Assets/Fonts/KoPubWorld Batang Bold SDF.asset";

        static ProjectSetup()
        {
            EditorApplication.delayCall += () =>
            {
                if (Application.isBatchMode || EditorApplication.isPlayingOrWillChangePlaymode) return;
                // First run, or the UI font assets have not been made yet.
                if (AssetDatabase.LoadAssetAtPath<PanelSettings>(PanelSettingsPath) == null ||
                    AssetDatabase.LoadAssetAtPath<FontAsset>(MediumFontAssetPath) == null ||
                    AssetDatabase.LoadAssetAtPath<FontAsset>(BoldFontAssetPath) == null ||
                    LawBookNotWired()) Setup();
            };
        }

        /// <summary>True if the open scene's GameManager has no LawBook yet (added with the bench redesign).</summary>
        static bool LawBookNotWired()
        {
            var gm = Object.FindFirstObjectByType<GameManager>();
            return gm != null && gm.LawBook == null && AssetDatabase.LoadAssetAtPath<LawBook>(LawBookPath) != null;
        }

        [MenuItem("BeTheJudge/Setup Scene")]
        public static void Setup()
        {
            var panel = GetOrCreatePanelSettings();
            CreateFonts();
            var uxml = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(UxmlPath);

            var scene = SceneManager.GetActiveScene();
            if (scene.path != ScenePath)
            {
                if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
                scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            }

            var gm = Object.FindFirstObjectByType<GameManager>();
            GameObject go = gm != null ? gm.gameObject : new GameObject("Game");
            if (gm == null) gm = go.AddComponent<GameManager>();

            var doc = go.GetComponent<UIDocument>();
            if (doc == null) doc = go.AddComponent<UIDocument>();
            doc.panelSettings = panel;
            doc.visualTreeAsset = uxml;

            var ui = go.GetComponent<UIController>();
            if (ui == null) ui = go.AddComponent<UIController>();
            var uiSo = new SerializedObject(ui);
            uiSo.FindProperty("game").objectReferenceValue = gm;
            uiSo.ApplyModifiedPropertiesWithoutUndo();

            var cases = AssetDatabase.FindAssets("t:CaseModel", new[] { CasesFolder })
                .Select(g => AssetDatabase.LoadAssetAtPath<CaseModel>(AssetDatabase.GUIDToAssetPath(g)))
                .Where(c => c != null)
                .OrderBy(c => c.day).ThenBy(c => c.order)
                .ToList();
            var gmSo = new SerializedObject(gm);
            gmSo.FindProperty("lawBook").objectReferenceValue = AssetDatabase.LoadAssetAtPath<LawBook>(LawBookPath);
            var list = gmSo.FindProperty("cases");
            list.arraySize = cases.Count;
            for (int i = 0; i < cases.Count; i++) list.GetArrayElementAtIndex(i).objectReferenceValue = cases[i];
            gmSo.ApplyModifiedPropertiesWithoutUndo();

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);

            if (!EditorBuildSettings.scenes.Any(s => s.path == ScenePath))
                EditorBuildSettings.scenes = EditorBuildSettings.scenes.Append(new EditorBuildSettingsScene(ScenePath, true)).ToArray();

            Debug.Log($"[BeTheJudge] Scene set up with {cases.Count} cases. Press Play.");
        }

        [MenuItem("BeTheJudge/Clear Save")]
        public static void ClearSave()
        {
            SaveData.Clear();
            Debug.Log("[BeTheJudge] Save cleared.");
        }

        /// <summary>Creates the dynamic SDF font assets used by main.uss (and the fallback). Safe to run again.</summary>
        [MenuItem("BeTheJudge/Create Font Assets")]
        public static void CreateFonts()
        {
            var fallback = GetOrCreateFontAsset(FallbackFontPath, FallbackFontAssetPath, null);
            var medium = GetOrCreateFontAsset(MediumFontPath, MediumFontAssetPath, fallback);
            var bold = GetOrCreateFontAsset(BoldFontPath, BoldFontAssetPath, fallback);
            if (medium != null && bold != null)
                AssetDatabase.ImportAsset("Assets/UI/main.uss", ImportAssetOptions.ForceUpdate); // re-resolve url() references
        }

        /// <summary>Dynamic SDF font asset from a font file. Glyphs are added to the atlas as they are used.</summary>
        static FontAsset GetOrCreateFontAsset(string fontPath, string assetPath, FontAsset fallback)
        {
            var existing = AssetDatabase.LoadAssetAtPath<FontAsset>(assetPath);
            if (existing != null) return existing;

            var source = AssetDatabase.LoadAssetAtPath<Font>(fontPath);
            if (source == null)
            {
                Debug.LogWarning($"[BeTheJudge] {fontPath} not found.");
                return null;
            }

            var fa = FontAsset.CreateFontAsset(source, 90, 9, GlyphRenderMode.SDFAA, 2048, 2048,
                AtlasPopulationMode.Dynamic, true);
            fa.name = System.IO.Path.GetFileNameWithoutExtension(assetPath);
            if (fallback != null) fa.fallbackFontAssetTable = new System.Collections.Generic.List<FontAsset> { fallback };
            AssetDatabase.CreateAsset(fa, assetPath);
            // The atlas texture and material must live inside the font asset file.
            foreach (var tex in fa.atlasTextures)
            {
                if (tex == null) continue;
                tex.name = fa.name + " Atlas";
                AssetDatabase.AddObjectToAsset(tex, fa);
            }
            if (fa.material != null)
            {
                fa.material.name = fa.name + " Material";
                AssetDatabase.AddObjectToAsset(fa.material, fa);
            }
            AssetDatabase.SaveAssets();
            return fa;
        }

        static PanelSettings GetOrCreatePanelSettings()
        {
            var panel = AssetDatabase.LoadAssetAtPath<PanelSettings>(PanelSettingsPath);
            if (panel != null) return panel;

            panel = ScriptableObject.CreateInstance<PanelSettings>();
            panel.themeStyleSheet = AssetDatabase.LoadAssetAtPath<ThemeStyleSheet>(ThemePath);
            panel.scaleMode = PanelScaleMode.ScaleWithScreenSize;
            panel.referenceResolution = new Vector2Int(1920, 1080);
            panel.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight;
            panel.match = 0.5f;
            AssetDatabase.CreateAsset(panel, PanelSettingsPath);
            AssetDatabase.SaveAssets();
            return panel;
        }
    }
}
