using Opti.Game.Config;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace Opti.Game.UI
{
    /// <summary>
    /// Crea la jerarquía de la UI por código, solo al iniciar (nunca durante el gameplay).
    /// Reglas que aplica en todos los elementos para que la UI sea barata:
    /// sin LayoutGroups ni ContentSizeFitters (las posiciones son fijas, no hay recálculo de layout),
    /// <c>raycastTarget</c> apagado salvo en los botones (el GraphicRaycaster recorre menos gráficos)
    /// y todas las imágenes con sprites del mismo atlas y el material por defecto (se agrupan en un batch).
    /// </summary>
    public sealed class UiFactory
    {
        private readonly UiSkin _skin;
        private readonly TMP_FontAsset _titleFont;
        private readonly TMP_FontAsset _bodyFont;

        public UiFactory(UiSkin skin)
        {
            _skin = skin;
            Sprites = new UiSprites(skin.sprites);
            _titleFont = skin.titleFont != null ? skin.titleFont : TMP_Settings.defaultFontAsset;
            _bodyFont = skin.bodyFont != null ? skin.bodyFont : TMP_Settings.defaultFontAsset;
        }

        public UiSprites Sprites { get; }
        public UiPalette Palette => _skin.palette;
        public UiSkin Skin => _skin;

        /// <summary>
        /// Canvas raíz de una pantalla. Cada pantalla tiene el suyo: cuando algo cambia solo se reconstruye
        /// ese Canvas, y ocultarla es apagar el componente (ver <see cref="UiScreen"/>).
        /// </summary>
        public Canvas RootCanvas(string name, Transform parent, int sortingOrder, bool interactive)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = sortingOrder;
            canvas.pixelPerfect = false;

            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = _skin.referenceResolution;
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            // Solo las pantallas con botones reciben clics: el HUD no tiene GraphicRaycaster.
            if (interactive)
                go.AddComponent<GraphicRaycaster>();

            canvas.enabled = false;
            return canvas;
        }

        /// <summary>
        /// Canvas anidado, que ocupa toda la pantalla del padre. Separa lo que cambia seguido
        /// (barras, reloj, avisos) de lo estático: modificar un hijo solo reconstruye su Canvas.
        /// </summary>
        public Canvas NestedCanvas(string name, Transform parent)
        {
            var rect = Stretch(name, parent);
            var canvas = rect.gameObject.AddComponent<Canvas>();
            canvas.enabled = false;
            return canvas;
        }

        public RectTransform Rect(string name, Transform parent, Vector2 anchor, Vector2 position, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            rect.anchorMin = anchor;
            rect.anchorMax = anchor;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            return rect;
        }

        public RectTransform Stretch(string name, Transform parent)
        {
            var rect = Rect(name, parent, Vector2.zero, Vector2.zero, Vector2.zero);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            return rect;
        }

        public Image Image(string name, Transform parent, UiSpriteId sprite, Color color,
            Vector2 anchor, Vector2 position, Vector2 size)
        {
            var rect = Rect(name, parent, anchor, position, size);
            return SetupImage(rect.gameObject.AddComponent<Image>(), sprite, color);
        }

        /// <summary>Imagen con un sprite que no está en <see cref="UiSpriteId"/> (por ejemplo el plano de un mapa).</summary>
        public Image Image(string name, Transform parent, Sprite sprite, Color color, Vector2 anchor, Vector2 position, Vector2 size)
        {
            var image = Rect(name, parent, anchor, position, size).gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.color = color;
            image.raycastTarget = false;
            image.preserveAspect = true;
            return image;
        }

        public Image StretchImage(string name, Transform parent, UiSpriteId sprite, Color color)
        {
            var rect = Stretch(name, parent);
            return SetupImage(rect.gameObject.AddComponent<Image>(), sprite, color);
        }

        /// <summary>Barra que se llena de izquierda a derecha. Cambiar fillAmount no recalcula layout.</summary>
        public Image Fill(string name, Transform parent, Color color, Vector2 anchor, Vector2 position, Vector2 size)
        {
            var image = Image(name, parent, UiSpriteId.White, color, anchor, position, size);
            image.type = UnityEngine.UI.Image.Type.Filled;
            image.fillMethod = UnityEngine.UI.Image.FillMethod.Horizontal;
            image.fillOrigin = (int)UnityEngine.UI.Image.OriginHorizontal.Left;
            image.fillAmount = 1f;
            return image;
        }

        public TextMeshProUGUI Text(string name, Transform parent, string text, bool title, float size, Color color,
            TextAlignmentOptions alignment, Vector2 anchor, Vector2 position, Vector2 box)
        {
            var rect = Rect(name, parent, anchor, position, box);
            var label = rect.gameObject.AddComponent<TextMeshProUGUI>();
            label.font = title ? _titleFont : _bodyFont;
            label.fontSize = size;
            label.color = color;
            label.alignment = alignment;
            label.textWrappingMode = TextWrappingModes.Normal;
            label.overflowMode = TextOverflowModes.Overflow;
            label.raycastTarget = false;
            label.richText = false;
            label.text = text;
            return label;
        }

        /// <summary>
        /// Botón con tinte de color en hover/clic. La transición ColorTint cambia el color del
        /// CanvasRenderer, no la malla, así que pasar el mouse no reconstruye el Canvas.
        /// <para>
        /// El tinte <b>multiplica</b> el color del gráfico y el resultado se recorta a 1: un tinte "más claro que
        /// blanco" no se ve. Por eso el estado normal está un poco oscurecido y el hover lo lleva a blanco.
        /// </para>
        /// </summary>
        public Button Button(string name, Transform parent, UiSpriteId sprite, Color color,
            Vector2 anchor, Vector2 position, Vector2 size, UnityAction onClick)
        {
            var image = Image(name, parent, sprite, color, anchor, position, size);
            image.raycastTarget = true;
            var button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.transition = Selectable.Transition.ColorTint;
            button.colors = Tints(new Color(0.88f, 0.88f, 0.88f, 1f), Color.white, new Color(0.62f, 0.6f, 0.58f, 1f));
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            if (onClick != null)
                button.onClick.AddListener(onClick);
            return button;
        }

        /// <summary>
        /// Colores de un botón. "Seleccionado" queda igual que normal: con el mouse, el EventSystem deja
        /// seleccionado el último botón clickeado y si no se vería "prendido" para siempre.
        /// </summary>
        private static ColorBlock Tints(Color normal, Color highlighted, Color pressed)
        {
            var colors = ColorBlock.defaultColorBlock;
            colors.normalColor = normal;
            colors.highlightedColor = highlighted;
            colors.selectedColor = normal;
            colors.pressedColor = pressed;
            colors.disabledColor = new Color(normal.r, normal.g, normal.b, 0.4f);
            colors.colorMultiplier = 1f;
            colors.fadeDuration = 0.08f;
            return colors;
        }

        /// <summary>Botón principal: píldora de lacre rojo con texto claro.</summary>
        public Button WaxButton(string name, Transform parent, string text, Vector2 anchor, Vector2 position, Vector2 size,
            float fontSize, UnityAction onClick)
        {
            var button = Button(name, parent, UiSpriteId.WaxButton, Palette.waxRed, anchor, position, size, onClick);
            ((Image)button.targetGraphic).type = UnityEngine.UI.Image.Type.Sliced;
            Text("Label", button.transform, text, true, fontSize, Palette.sealText, TextAlignmentOptions.Center,
                new Vector2(0.5f, 0.5f), new Vector2(0f, 2f), size);
            return button;
        }

        /// <summary>Botón secundario: texto en tinta subrayado. El fondo es transparente pero recibe el clic.</summary>
        public Button InkButton(string name, Transform parent, string text, Vector2 anchor, Vector2 position, Vector2 size,
            float fontSize, UnityAction onClick)
        {
            var button = Button(name, parent, UiSpriteId.White, Palette.ink, anchor, position, size, onClick);
            var hit = (Image)button.targetGraphic;
            // Alpha 0 con raycastTarget: recibe el clic. El hover tiñe el texto, que es otro gráfico.
            hit.color = new Color(1f, 1f, 1f, 0f);
            // El texto es blanco y el tinte le da el color: tinta en reposo, lacre rojo con el mouse encima.
            var label = Text("Label", button.transform, text, true, fontSize, Color.white, TextAlignmentOptions.Center,
                new Vector2(0.5f, 0.5f), new Vector2(0f, 2f), size);
            Image("Underline", button.transform, UiSpriteId.White, Palette.inkMuted,
                new Vector2(0.5f, 0f), new Vector2(0f, 1f), new Vector2(size.x, 2f));
            button.targetGraphic = label;
            var red = Palette.waxRed;
            button.colors = Tints(Palette.ink, red, new Color(red.r * 0.7f, red.g * 0.7f, red.b * 0.7f, 1f));
            return button;
        }

        private Image SetupImage(Image image, UiSpriteId sprite, Color color)
        {
            image.sprite = Sprites.Get(sprite);
            image.color = color;
            image.raycastTarget = false;
            image.type = IsSliced(sprite) ? UnityEngine.UI.Image.Type.Sliced : UnityEngine.UI.Image.Type.Simple;
            image.preserveAspect = false;
            return image;
        }

        private static bool IsSliced(UiSpriteId id) =>
            id == UiSpriteId.Parchment || id == UiSpriteId.Banner || id == UiSpriteId.InkFrame || id == UiSpriteId.WaxButton;
    }
}
