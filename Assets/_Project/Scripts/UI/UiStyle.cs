using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace BillionCansFactory.UI
{
    /// <summary>
    /// Shared look for the code-built UI (improvement batch 3): panels,
    /// discs, accent lines and two-tone buttons, all from plain-colour
    /// Images and CircleGraphic discs. No sprites or generated textures:
    /// builds #11-#13 proved those do not render in the player, while
    /// plain-colour graphics always do.
    ///
    /// A two-tone button is a darker base rect with a lighter face rect
    /// inset from the bottom edge, so it reads as a raised key. The
    /// Button's ColorTint transition multiplies the face: brighter on
    /// highlight, darker while pressed, greyed when disabled.
    /// </summary>
    public static class UiStyle
    {
        public static readonly Color PanelDark = new Color(0.07f, 0.09f, 0.12f, 0.97f);
        public static readonly Color HeaderDark = new Color(0.11f, 0.14f, 0.19f, 1f);
        public static readonly Color BarTranslucent = new Color(0.05f, 0.07f, 0.10f, 0.62f);
        public static readonly Color PillDark = new Color(0.05f, 0.07f, 0.10f, 0.72f);
        public static readonly Color AccentGold = new Color(0.95f, 0.72f, 0.25f, 0.9f);
        public static readonly Color CoinGold = new Color(0.98f, 0.76f, 0.22f, 1f);
        public static readonly Color CoinGoldLight = new Color(1f, 0.88f, 0.45f, 1f);
        public static readonly Color TextSoft = new Color(0.82f, 0.86f, 0.92f, 1f);

        /// <summary>Plain-colour rect. Never raycastable unless asked:
        /// decoration must not eat touches meant for the look area.</summary>
        public static RectTransform Panel(Transform parent, string name,
            Vector2 anchorMin, Vector2 anchorMax, Vector2 anchoredPos, Vector2 size,
            Color color, bool raycast = false)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rect = go.AddComponent<RectTransform>();
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.anchoredPosition = anchoredPos;
            rect.sizeDelta = size;
            var image = go.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = raycast;
            return rect;
        }

        /// <summary>Filled disc (CircleGraphic mesh), centred on its anchor point.</summary>
        public static RectTransform Disc(Transform parent, string name,
            Vector2 anchor, Vector2 anchoredPos, float diameter, Color color)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rect = go.AddComponent<RectTransform>();
            rect.anchorMin = anchor;
            rect.anchorMax = anchor;
            rect.anchoredPosition = anchoredPos;
            rect.sizeDelta = new Vector2(diameter, diameter);
            var disc = go.AddComponent<CircleGraphic>();
            disc.color = color;
            disc.raycastTarget = false;
            return rect;
        }

        /// <summary>Thin gold rule stretched across the parent's width at a
        /// distance below its top edge.</summary>
        public static void AccentLine(Transform parent, float belowTop, float thickness = 3f)
        {
            var rect = Panel(parent, "AccentLine", new Vector2(0f, 1f), new Vector2(1f, 1f),
                Vector2.zero, Vector2.zero, AccentGold);
            rect.offsetMin = new Vector2(0f, -belowTop - thickness);
            rect.offsetMax = new Vector2(0f, -belowTop);
        }

        /// <summary>Two-tone raised button with pressed/disabled feedback.</summary>
        public static GameObject CreateButton(Transform parent, Font font, string name,
            string label, Vector2 anchor, Vector2 size, Vector2 anchoredPos,
            Color color, UnityAction onClick, int fontSize = 28)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rect = go.AddComponent<RectTransform>();
            rect.anchorMin = anchor;
            rect.anchorMax = anchor;
            rect.sizeDelta = size;
            rect.anchoredPosition = anchoredPos;

            // Darker base = the key's side wall; it is also the raycast
            // target, so the whole button rect stays tappable.
            var baseImage = go.AddComponent<Image>();
            baseImage.color = Shade(color, 0.5f);

            var faceGO = new GameObject("Face");
            faceGO.transform.SetParent(go.transform, false);
            var faceRect = faceGO.AddComponent<RectTransform>();
            faceRect.anchorMin = Vector2.zero;
            faceRect.anchorMax = Vector2.one;
            faceRect.offsetMin = new Vector2(0f, 7f);
            faceRect.offsetMax = Vector2.zero;
            var faceImage = faceGO.AddComponent<Image>();
            faceImage.color = color;
            faceImage.raycastTarget = false;

            // Soft top highlight strip.
            var shineGO = new GameObject("Shine");
            shineGO.transform.SetParent(faceGO.transform, false);
            var shineRect = shineGO.AddComponent<RectTransform>();
            shineRect.anchorMin = new Vector2(0f, 1f);
            shineRect.anchorMax = new Vector2(1f, 1f);
            shineRect.offsetMin = new Vector2(6f, -10f);
            shineRect.offsetMax = new Vector2(-6f, -3f);
            var shine = shineGO.AddComponent<Image>();
            shine.color = new Color(1f, 1f, 1f, 0.16f);
            shine.raycastTarget = false;

            var button = go.AddComponent<Button>();
            button.targetGraphic = faceImage;
            button.transition = Selectable.Transition.ColorTint;
            var colors = button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1.18f, 1.18f, 1.18f, 1f);
            colors.pressedColor = new Color(0.68f, 0.68f, 0.68f, 1f);
            colors.selectedColor = Color.white;
            colors.disabledColor = new Color(0.45f, 0.45f, 0.45f, 0.75f);
            colors.fadeDuration = 0.08f;
            button.colors = colors;
            if (onClick != null) button.onClick.AddListener(onClick);

            var textGO = new GameObject("Label");
            textGO.transform.SetParent(go.transform, false);
            var textRect = textGO.AddComponent<RectTransform>();
            textRect.anchorMin = Vector2.zero;
            textRect.anchorMax = Vector2.one;
            textRect.offsetMin = new Vector2(4f, 7f);
            textRect.offsetMax = new Vector2(-4f, 0f);
            var text = textGO.AddComponent<Text>();
            text.font = font;
            text.fontSize = fontSize;
            text.alignment = TextAnchor.MiddleCenter;
            text.color = Color.white;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.raycastTarget = false;
            var shadow = textGO.AddComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.55f);
            shadow.effectDistance = new Vector2(1.5f, -1.5f);
            text.text = label;
            return go;
        }

        /// <summary>Recolour a two-tone button (base + face) in place,
        /// e.g. shop buy states or the selected quality button.</summary>
        public static void SetButtonColor(GameObject buttonGO, Color color)
        {
            if (buttonGO == null) return;
            var baseImage = buttonGO.GetComponent<Image>();
            if (baseImage != null) baseImage.color = Shade(color, 0.5f);
            var face = buttonGO.transform.Find("Face");
            var faceImage = face != null ? face.GetComponent<Image>() : null;
            if (faceImage != null) faceImage.color = color;
        }

        /// <summary>
        /// Round two-tone button (batch 4 contextual actions): darker
        /// base disc (the raycast target) + lighter face disc raised
        /// 5px + soft shine disc. Icon and label are added by the
        /// caller as children; SetRoundButtonColor recolours in place
        /// when the context changes.
        /// </summary>
        public static GameObject CreateRoundButton(Transform parent, string name,
            Vector2 anchor, float diameter, Vector2 anchoredPos, Color color,
            UnityAction onClick)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rect = go.AddComponent<RectTransform>();
            rect.anchorMin = anchor;
            rect.anchorMax = anchor;
            rect.sizeDelta = new Vector2(diameter, diameter);
            rect.anchoredPosition = anchoredPos;

            var baseDisc = go.AddComponent<CircleGraphic>();
            baseDisc.name = "Base";
            baseDisc.color = Shade(color, 0.5f);

            var faceGO = new GameObject("Face");
            faceGO.transform.SetParent(go.transform, false);
            var faceRect = faceGO.AddComponent<RectTransform>();
            faceRect.anchorMin = new Vector2(0.5f, 0.5f);
            faceRect.anchorMax = new Vector2(0.5f, 0.5f);
            faceRect.sizeDelta = new Vector2(diameter - 12f, diameter - 12f);
            faceRect.anchoredPosition = new Vector2(0f, 5f);
            var faceDisc = faceGO.AddComponent<CircleGraphic>();
            faceDisc.color = color;
            faceDisc.raycastTarget = false;

            var shineGO = new GameObject("Shine");
            shineGO.transform.SetParent(faceGO.transform, false);
            var shineRect = shineGO.AddComponent<RectTransform>();
            shineRect.anchorMin = new Vector2(0.5f, 0.5f);
            shineRect.anchorMax = new Vector2(0.5f, 0.5f);
            shineRect.sizeDelta = new Vector2(diameter * 0.52f, diameter * 0.52f);
            shineRect.anchoredPosition = new Vector2(0f, diameter * 0.2f);
            var shine = shineGO.AddComponent<CircleGraphic>();
            shine.color = new Color(1f, 1f, 1f, 0.14f);
            shine.raycastTarget = false;

            var button = go.AddComponent<Button>();
            button.targetGraphic = faceDisc;
            button.transition = Selectable.Transition.ColorTint;
            var colors = button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1.18f, 1.18f, 1.18f, 1f);
            colors.pressedColor = new Color(0.68f, 0.68f, 0.68f, 1f);
            colors.selectedColor = Color.white;
            colors.disabledColor = new Color(1f, 1f, 1f, 1f);
            colors.fadeDuration = 0.08f;
            button.colors = colors;
            if (onClick != null) button.onClick.AddListener(onClick);
            return go;
        }

        /// <summary>Recolour a round button's base + face discs.</summary>
        public static void SetRoundButtonColor(GameObject buttonGO, Color color)
        {
            if (buttonGO == null) return;
            var baseDisc = buttonGO.GetComponent<CircleGraphic>();
            if (baseDisc != null) baseDisc.color = Shade(color, 0.5f);
            var face = buttonGO.transform.Find("Face");
            var faceDisc = face != null ? face.GetComponent<CircleGraphic>() : null;
            if (faceDisc != null) faceDisc.color = color;
        }

        private static Color Shade(Color color, float factor) =>
            new Color(color.r * factor, color.g * factor, color.b * factor, color.a);
    }
}
