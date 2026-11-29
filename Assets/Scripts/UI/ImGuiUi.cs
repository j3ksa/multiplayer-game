using UnityEngine;

namespace MultiplayerGame.UI
{
    /// <summary>
    /// IMGUI helpers without Unity rich-text markup (tags show literally when rich text is off).
    /// </summary>
    internal static class ImGuiUi
    {
        private static GUIStyle boldLabel;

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
            GUI.DrawTexture(fillRect, Texture2D.whiteTexture);
            GUI.color = prev;
        }
    }
}