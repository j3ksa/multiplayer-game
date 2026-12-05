using System.IO;
using MultiplayerGame.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace MultiplayerGame.Editor
{
    /// <summary>
    /// Builds the assets the Age of Chess UI needs at runtime: PanelSettings (1920x1080 reference) and the prefab
    /// Resources/AgeOfChessUI (UIDocument + AgeOfChessUIBridge) that the bridge spawns in scenes with a ConnectionHUD.
    /// Run once after changing the UXML/USS; the generated assets are committed.
    /// </summary>
    public static class AgeOfChessUISetup
    {
        private const string Root = "Assets/UI/AgeOfChess";
        private const string PanelSettingsPath = Root + "/AgeOfChessPanelSettings.asset";
        private const string PrefabPath = Root + "/Resources/AgeOfChessUI.prefab";

        [MenuItem("Tools/Multiplayer/Age of Chess UI/Rebuild UI prefab")]
        public static void Build()
        {
            foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { Root + "/Textures" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var importer = (TextureImporter)AssetImporter.GetAtPath(path);
                if (importer == null)
                {
                    continue;
                }

                importer.textureType = TextureImporterType.Default;
                importer.mipmapEnabled = false;
                importer.npotScale = TextureImporterNPOTScale.None;
                importer.alphaIsTransparency = true;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.SaveAndReimport();
            }

            var settings = AssetDatabase.LoadAssetAtPath<PanelSettings>(PanelSettingsPath);
            if (settings == null)
            {
                settings = ScriptableObject.CreateInstance<PanelSettings>();
                AssetDatabase.CreateAsset(settings, PanelSettingsPath);
            }

            settings.themeStyleSheet = AssetDatabase.LoadAssetAtPath<ThemeStyleSheet>(Root + "/AgeOfChessTheme.tss");
            settings.scaleMode = PanelScaleMode.ScaleWithScreenSize;
            settings.referenceResolution = new Vector2Int(1920, 1080);
            settings.screenMatchMode = PanelScreenMatchMode.Expand;
            EditorUtility.SetDirty(settings);
            AssetDatabase.SaveAssets();

            Directory.CreateDirectory(Root + "/Resources");
            var go = new GameObject("AgeOfChessUI");
            var document = go.AddComponent<UIDocument>();
            document.panelSettings = settings;
            document.visualTreeAsset = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(Root + "/AgeOfChess.uxml");
            go.AddComponent<AgeOfChessUIBridge>();
            PrefabUtility.SaveAsPrefabAsset(go, PrefabPath);
            Object.DestroyImmediate(go);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[AgeOfChessUI] Prefab rebuilt: " + PrefabPath);
        }
    }
}
