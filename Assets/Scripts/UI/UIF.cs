using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// Small UGUI factory for the dark glassmorphic Turkish UI.
public static class UIF
{
    public static readonly Color Gold = new Color(1f, 0.74f, 0.28f), Blue = new Color(0.3f, 0.64f, 1f), Red = new Color(1f, 0.28f, 0.26f);
    public static readonly Color GlassCol = new Color(0.05f, 0.06f, 0.08f, 0.58f), Txt = new Color(0.94f, 0.95f, 0.97f), Dim = new Color(0.68f, 0.71f, 0.76f);
    static GameAssets A => GameAssets.I;

    public static Canvas MakeCanvas(string name, int order)
    {
        var go = new GameObject(name);
        var c = go.AddComponent<Canvas>(); c.renderMode = RenderMode.ScreenSpaceOverlay; c.sortingOrder = order;
        var cs = go.AddComponent<CanvasScaler>(); cs.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; cs.referenceResolution = new Vector2(2400, 1080); cs.matchWidthOrHeight = 1f;
        go.AddComponent<GraphicRaycaster>();
        if (Object.FindFirstObjectByType<EventSystem>() == null) { var es = new GameObject("EventSystem"); es.AddComponent<EventSystem>(); es.AddComponent<StandaloneInputModule>(); }
        return c;
    }

    public static RectTransform SafeArea(Transform canvas)
    {
        var r = Rect("SafeArea", canvas); r.gameObject.AddComponent<SafeAreaFitter>(); return r;
    }

    public static RectTransform Rect(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform)); go.transform.SetParent(parent, false);
        var r = (RectTransform)go.transform; r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = r.offsetMax = Vector2.zero; return r;
    }

    public static RectTransform Place(this RectTransform r, Vector2 anchor, Vector2 pos, Vector2 size, Vector2? pivot = null)
    {
        r.anchorMin = r.anchorMax = anchor; r.pivot = pivot ?? anchor; r.anchoredPosition = pos; r.sizeDelta = size; return r;
    }
    public static RectTransform Stretch(this RectTransform r, float l = 0, float b = 0, float rr = 0, float t = 0)
    { r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = new Vector2(l, b); r.offsetMax = new Vector2(-rr, -t); return r; }

    public static Image Img(Transform p, string name, Sprite s, Color c, bool sliced = false)
    {
        var r = Rect(name, p); var i = r.gameObject.AddComponent<Image>(); i.sprite = s; i.color = c; i.raycastTarget = false;
        if (sliced && s != null) { i.type = Image.Type.Sliced; i.pixelsPerUnitMultiplier = 2.2f; }
        return i;
    }

    public static Image Glass(Transform p, string name, float alpha = 0.58f, bool border = true)
    {
        var bg = Img(p, name, A.round, new Color(GlassCol.r, GlassCol.g, GlassCol.b, alpha), true);
        var hl = Img(bg.transform, "Sheen", A.round, new Color(1, 1, 1, 0.045f), true); hl.rectTransform.Stretch(2, 0, 2, 2); hl.rectTransform.anchorMin = new Vector2(0, 0.5f);
        if (border) { var b = Img(bg.transform, "Border", A.roundBorder, new Color(1, 1, 1, 0.13f), true); b.rectTransform.Stretch(); }
        return bg;
    }

    public static Text Label(Transform p, string name, string s, int size, Color c, TextAnchor a = TextAnchor.MiddleCenter, Font f = null, bool shadow = true)
    {
        var r = Rect(name, p); var t = r.gameObject.AddComponent<Text>();
        t.font = f ? f : A.fontSemi; t.text = s; t.fontSize = size; t.color = c; t.alignment = a; t.raycastTarget = false;
        t.horizontalOverflow = HorizontalWrapMode.Overflow; t.verticalOverflow = VerticalWrapMode.Overflow;
        if (shadow) { var sh = r.gameObject.AddComponent<Shadow>(); sh.effectColor = new Color(0, 0, 0, 0.6f); sh.effectDistance = new Vector2(1.5f, -2f); }
        return t;
    }

    public static Button Btn(Transform p, string name, string label, Color accent, UnityAction onClick, int fontSize = 40, bool filled = false)
    {
        var bg = Glass(p, name, filled ? 0.9f : 0.62f);
        if (filled) bg.color = new Color(accent.r * 0.9f, accent.g * 0.9f, accent.b * 0.9f, 0.95f);
        bg.raycastTarget = true;
        var bar = Img(bg.transform, "Accent", A.round, accent, true); bar.rectTransform.anchorMin = new Vector2(0, 0); bar.rectTransform.anchorMax = new Vector2(0, 1);
        bar.rectTransform.offsetMin = new Vector2(0, 10); bar.rectTransform.offsetMax = new Vector2(8, -10); bar.enabled = !filled;
        var t = Label(bg.transform, "Label", label, fontSize, filled ? new Color(0.08f, 0.06f, 0.03f) : Txt, TextAnchor.MiddleCenter, A.fontBold, !filled);
        t.rectTransform.Stretch();
        var b = bg.gameObject.AddComponent<Button>(); b.targetGraphic = bg;
        var cb = b.colors; cb.highlightedColor = Color.white; cb.pressedColor = new Color(0.8f, 0.8f, 0.8f); cb.fadeDuration = 0.06f; b.colors = cb;
        b.onClick.AddListener(() => { var pc = PlayerController.I; var src = Object.FindFirstObjectByType<UIAudio>(); if (src) src.Click(); });
        b.onClick.AddListener(onClick);
        return b;
    }

    public static Slider MakeSlider(Transform p, string name, float min, float max, float val, UnityAction<float> onChange)
    {
        var root = Rect(name, p);
        var bg = Img(root, "Track", A.round, new Color(1, 1, 1, 0.12f), true); bg.rectTransform.Stretch(0, 20, 0, 20);
        var fillArea = Rect("FillArea", root); fillArea.Stretch(0, 20, 0, 20);
        var fill = Img(fillArea, "Fill", A.round, Gold, true);
        var handleArea = Rect("HandleArea", root); handleArea.Stretch(20, 0, 20, 0);
        var handle = Img(handleArea, "Handle", A.circle, Color.white); handle.rectTransform.sizeDelta = new Vector2(52, 0); handle.raycastTarget = true;
        var s = root.gameObject.AddComponent<Slider>(); s.fillRect = fill.rectTransform; s.handleRect = handle.rectTransform; s.targetGraphic = handle;
        s.minValue = min; s.maxValue = max; s.value = val; s.onValueChanged.AddListener(onChange);
        return s;
    }
}

public class SafeAreaFitter : MonoBehaviour
{
    Rect last; RectTransform rt;
    void Awake() { rt = (RectTransform)transform; Apply(); }
    void Update() { if (Screen.safeArea != last) Apply(); }
    void Apply()
    {
        last = Screen.safeArea; if (Screen.width <= 0) return;
        var min = last.position; var max = last.position + last.size;
        min.x /= Screen.width; min.y /= Screen.height; max.x /= Screen.width; max.y /= Screen.height;
        // keep a small symmetric margin so the punch-hole side and the other side line up
        rt.anchorMin = min; rt.anchorMax = max; rt.offsetMin = rt.offsetMax = Vector2.zero;
    }
}

public class UIAudio : MonoBehaviour
{
    AudioSource s;
    void Awake() { s = gameObject.AddComponent<AudioSource>(); s.playOnAwake = false; s.spatialBlend = 0; }
    public void Click() { if (GameAssets.I.uiClick) s.PlayOneShot(GameAssets.I.uiClick, 0.6f); }
    public void Play(AudioClip c, float v = 1) { if (c) s.PlayOneShot(c, v); }
}
