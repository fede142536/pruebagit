// Interfaz (uGUI) para la versión web: lienzos, imágenes y textos. El dibujo lo arma UiPainter.
using System;
using System.Collections.Generic;
using Football.Web;

namespace UnityEngine
{
    public enum RenderMode { ScreenSpaceOverlay, ScreenSpaceCamera, WorldSpace }
    public enum FontStyle { Normal, Bold, Italic, BoldAndItalic }
    public enum TextAnchor { UpperLeft, UpperCenter, UpperRight, MiddleLeft, MiddleCenter, MiddleRight, LowerLeft, LowerCenter, LowerRight }
    public enum HorizontalWrapMode { Wrap, Overflow }
    public enum VerticalWrapMode { Truncate, Overflow }

    /// <summary>Tipografía: 0 Barlow, 1 Barlow Condensed, 2 Barlow Condensed cursiva.</summary>
    public sealed class Font : Object { internal readonly int Face; public Font(int face) { Face = face; } }

    /// <summary>Lienzo de la interfaz: ocupa toda la pantalla.</summary>
    public sealed class Canvas : Behaviour
    {
        internal static readonly List<Canvas> All = new List<Canvas>();
        internal UI.CanvasScaler Scaler;
        public RenderMode renderMode { get; set; }
        public int sortingOrder { get; set; }
        public bool overrideSorting { get; set; }
        public bool pixelPerfect { get; set; }
        public float scaleFactor => Scaler is null ? 1f : Scaler.Factor;
        internal Vector2 Size { get { float s = scaleFactor; return new Vector2(Screen.width / s, Screen.height / s); } }
        internal override void Attached() { All.Add(this); ((RectTransform)transform).OwnCanvas = this; }
        internal override void Release() { Destroyed = true; All.Remove(this); }
    }

    /// <summary>Transparencia de todo un grupo.</summary>
    public sealed class CanvasGroup : Behaviour { public float alpha { get; set; } = 1f; public bool interactable { get; set; } = true; public bool blocksRaycasts { get; set; } = true; }
}

namespace UnityEngine.UI
{
    /// <summary>Escala del lienzo según la resolución de referencia.</summary>
    public sealed class CanvasScaler : Behaviour
    {
        public enum ScaleMode { ConstantPixelSize, ScaleWithScreenSize }
        public enum ScreenMatchMode { MatchWidthOrHeight, Expand, Shrink }
        public ScaleMode uiScaleMode { get; set; }
        public Vector2 referenceResolution { get; set; } = new Vector2(800f, 600f);
        public ScreenMatchMode screenMatchMode { get; set; }
        public float matchWidthOrHeight { get; set; }
        internal float Factor => uiScaleMode == ScaleMode.ConstantPixelSize ? 1f : Mathf.Min(Screen.width / referenceResolution.x, Screen.height / referenceResolution.y);
        internal override void Attached() => gameObject.GetComponent<Canvas>().Scaler = this;
    }

    /// <summary>Elemento que se dibuja.</summary>
    public abstract class Graphic : Behaviour
    {
        internal Shadow Effect;
        public Color color { get; set; } = Color.white;
        public bool raycastTarget { get; set; }
        public Material material { get; set; }
        public RectTransform rectTransform => (RectTransform)transform;
        public void SetAllDirty() { }
        public void SetVerticesDirty() { }
    }

    /// <summary>Imagen: lisa, estirada por tramos o llena en parte.</summary>
    public sealed class Image : Graphic
    {
        public enum Type { Simple, Sliced, Tiled, Filled }
        public enum FillMethod { Horizontal, Vertical, Radial90, Radial180, Radial360 }
        public enum Origin360 { Bottom, Right, Top, Left }
        public enum OriginHorizontal { Left, Right }
        public enum OriginVertical { Bottom, Top }
        public Sprite sprite { get; set; }
        public Type type { get; set; }
        public FillMethod fillMethod { get; set; } = FillMethod.Radial360;
        public int fillOrigin { get; set; }
        public bool fillClockwise { get; set; } = true;
        public bool preserveAspect { get; set; }
        public bool fillCenter { get; set; } = true;
        public float fillAmount { get; set; } = 1f;
        public float pixelsPerUnitMultiplier { get; set; } = 1f;
    }

    /// <summary>Textura directa.</summary>
    public sealed class RawImage : Graphic { public Texture texture { get; set; } public Rect uvRect { get; set; } = new Rect(0f, 0f, 1f, 1f); }

    /// <summary>Sombra: una copia corrida.</summary>
    public class Shadow : Behaviour
    {
        public Color effectColor { get; set; } = new Color(0f, 0f, 0f, 0.5f);
        public Vector2 effectDistance { get; set; } = new Vector2(1f, -1f);
        public bool useGraphicAlpha { get; set; } = true;
        internal override void Attached() { Graphic g = gameObject.GetComponent<Graphic>(); if (g != null) g.Effect = this; }
    }

    /// <summary>Contorno: cuatro copias corridas.</summary>
    public sealed class Outline : Shadow { }

    /// <summary>Recorta a sus hijos con su rectángulo.</summary>
    public sealed class RectMask2D : Behaviour { }

    /// <summary>Texto con ajuste automático de tamaño, corte de línea y etiquetas &lt;b&gt;, &lt;i&gt;, &lt;color&gt; y &lt;size&gt;.</summary>
    public sealed class Text : Graphic
    {
        private string _text = string.Empty;
        private Font _font;
        private int _size = 14, _min = 10, _max = 40;
        private FontStyle _style;
        private TextAnchor _anchor;
        private HorizontalWrapMode _h;
        private VerticalWrapMode _v;
        private bool _fit, _rich = true;
        private float _spacing = 1f;
        internal bool Stale = true;
        internal readonly TextLayout Layout = new TextLayout();

        public string text { get => _text; set { value ??= string.Empty; if (!string.Equals(_text, value)) { _text = value; Stale = true; } } }
        public Font font { get => _font; set { _font = value; Stale = true; } }
        public int fontSize { get => _size; set { if (_size != value) { _size = value; Stale = true; } } }
        public int resizeTextMinSize { get => _min; set { if (_min != value) { _min = value; Stale = true; } } }
        public int resizeTextMaxSize { get => _max; set { if (_max != value) { _max = value; Stale = true; } } }
        public FontStyle fontStyle { get => _style; set { _style = value; Stale = true; } }
        public TextAnchor alignment { get => _anchor; set { if (_anchor != value) { _anchor = value; Stale = true; } } }
        public HorizontalWrapMode horizontalOverflow { get => _h; set { _h = value; Stale = true; } }
        public VerticalWrapMode verticalOverflow { get => _v; set { _v = value; Stale = true; } }
        public bool resizeTextForBestFit { get => _fit; set { _fit = value; Stale = true; } }
        public bool supportRichText { get => _rich; set { _rich = value; Stale = true; } }
        public float lineSpacing { get => _spacing; set { _spacing = value; Stale = true; } }
        public float preferredWidth => TextLayout.WidthOf(this);
        public float preferredHeight => TextLayout.HeightOf(this);
    }
}
