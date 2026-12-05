using UnityEngine;
using UnityEngine.UI;

namespace MultiplayerGame.UI
{
    /// <summary>
    /// IMGUI helpers without Unity rich-text markup (tags show literally when rich text is off).
    /// </summary>
    internal static class ImGuiUi
    {
        private const float PanelAlpha = 0.9f;
        private const float DimAlpha = 0.55f;

        private static GUIStyle boldLabel;
        private static GUIStyle opaqueBox;
        private static GUIStyle opaqueWindow;
        private static Texture2D whitePixel;

        public static GUIStyle BoldLabel
        {
            get
            {
                if (boldLabel == null)
                {
                    boldLabel = new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold };
                }

                return boldLabel;
            }
        }

        public static void LabelMuted(string text, params GUILayoutOption[] options)
        {
            Color prev = GUI.color;
            GUI.color = new Color(0.62f, 0.62f, 0.62f);
            GUILayout.Label(text, options);
            GUI.color = prev;
        }

        public static void LabelBold(string text, params GUILayoutOption[] options)
        {
            GUILayout.Label(text, BoldLabel, options);
        }

        public static void LabelColored(string text, Color color, params GUILayoutOption[] options)
        {
            Color prev = GUI.color;
            GUI.color = color;
            GUILayout.Label(text, options);
            GUI.color = prev;
        }

        public static void DrawFilledBar(Rect rect, float fill01, Color fillColor)
        {
            GUI.Box(rect, GUIContent.none);
            fill01 = Mathf.Clamp01(fill01);
            if (fill01 <= 0f)
            {
                return;
            }

            var fillRect = new Rect(rect.x + 2f, rect.y + 2f, (rect.width - 4f) * fill01, rect.height - 4f);
            Color prev = GUI.color;
            GUI.color = fillColor;
            GUI.DrawTexture(fillRect, GetWhitePixel());
            GUI.color = prev;
        }

        public static void DrawScreenDim(float alpha = DimAlpha)
        {
            Color prev = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, Mathf.Clamp01(alpha));
            GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), GetWhitePixel());
            GUI.color = prev;
        }

        public static void BeginOpaquePanel()
        {
            Color prevBg = GUI.backgroundColor;
            GUI.backgroundColor = new Color(prevBg.r, prevBg.g, prevBg.b, PanelAlpha);
            GUILayout.BeginVertical(OpaqueBoxStyle);
        }

        public static void EndOpaquePanel()
        {
            GUILayout.EndVertical();
            GUI.backgroundColor = Color.white;
        }

        public static void BeginOpaqueWindowArea(Rect rect, string title)
        {
            Color prevBg = GUI.backgroundColor;
            GUI.backgroundColor = new Color(0.14f, 0.14f, 0.16f, PanelAlpha);
            GUILayout.BeginArea(rect, title, OpaqueWindowStyle);
        }

        public static void EndOpaqueWindowArea()
        {
            GUILayout.EndArea();
            GUI.backgroundColor = Color.white;
        }

        private static GUIStyle OpaqueBoxStyle
        {
            get
            {
                if (opaqueBox == null)
                {
                    opaqueBox = new GUIStyle(GUI.skin.box);
                }

                return opaqueBox;
            }
        }

        private static GUIStyle OpaqueWindowStyle
        {
            get
            {
                if (opaqueWindow == null)
                {
                    opaqueWindow = new GUIStyle(GUI.skin.window);
                }

                return opaqueWindow;
            }
        }

        private static Texture2D GetWhitePixel()
        {
            if (whitePixel == null)
            {
                whitePixel = Texture2D.whiteTexture;
            }

            return whitePixel;
        }

        public static void EnsureCanvasOpacity(GameObject panelRoot)
        {
            if (panelRoot == null)
            {
                return;
            }

            var group = panelRoot.GetComponent<CanvasGroup>();
            if (group == null)
            {
                group = panelRoot.AddComponent<CanvasGroup>();
            }

            group.alpha = PanelAlpha;

            Image rootImage = panelRoot.GetComponent<Image>();
            if (rootImage != null)
            {
                Color color = rootImage.color;
                color.a = Mathf.Max(color.a, PanelAlpha);
                rootImage.color = color;
            }
        }
    }
}