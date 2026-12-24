// Signatures minimales de paquets absents de NuGet (uGUI, URP). Sert SEULEMENT à la vérification de types hors éditeur.
using System;
using UnityEngine;
using UnityEngine.Events;
namespace UnityEngine.EventSystems
{
    public class PointerEventData { public Vector2 position, delta; public Camera pressEventCamera => null; }
    public interface IPointerDownHandler { void OnPointerDown(PointerEventData e); } public interface IPointerUpHandler { void OnPointerUp(PointerEventData e); } public interface IDragHandler { void OnDrag(PointerEventData e); }
    public class EventSystem : MonoBehaviour { public static EventSystem current => null; } public class StandaloneInputModule : MonoBehaviour { }
}
namespace UnityEngine.UI
{
    public class Graphic : MonoBehaviour { public Color color { get; set; } public bool raycastTarget { get; set; } public RectTransform rectTransform => null; }
    public class Image : Graphic { public Sprite sprite { get; set; } } public class RawImage : Graphic { public Texture texture { get; set; } public Rect uvRect { get; set; } }
    public class Text : Graphic { public Font font { get; set; } public int fontSize { get; set; } public TextAnchor alignment { get; set; } public string text { get; set; } public FontStyle fontStyle { get; set; } public HorizontalWrapMode horizontalOverflow { get; set; } public VerticalWrapMode verticalOverflow { get; set; } }
    public class Shadow : MonoBehaviour { public Color effectColor { get; set; } public Vector2 effectDistance { get; set; } } public class RectMask2D : MonoBehaviour { } public class GraphicRaycaster : MonoBehaviour { }
    public class CanvasScaler : MonoBehaviour { public enum ScaleMode { ConstantPixelSize, ScaleWithScreenSize } public ScaleMode uiScaleMode { get; set; } public Vector2 referenceResolution { get; set; } public float matchWidthOrHeight { get; set; } }
    public class Button : MonoBehaviour { public Graphic targetGraphic { get; set; } public UnityEvent onClick => null; }
}
namespace UnityEngine.Rendering { public static class ResourceReloader { public static void ReloadAllNullIn(object o, string p) { } } }
namespace UnityEngine.Rendering.Universal
{
    public class ScriptableRendererData : ScriptableObject { } public class PostProcessData : ScriptableObject { } public class UniversalRendererData : ScriptableRendererData { public PostProcessData postProcessData; }
    public class UniversalRenderPipelineAsset : RenderPipelineAsset { public static UniversalRenderPipelineAsset Create(ScriptableRendererData d) => null; public float renderScale { get; set; } public int msaaSampleCount { get; set; } public float shadowDistance { get; set; } public bool supportsHDR { get; set; } public bool supportsCameraDepthTexture { get; set; } public bool supportsCameraOpaqueTexture { get; set; } public bool useSRPBatcher { get; set; } public override RenderPipeline CreatePipeline() => null; }
}
