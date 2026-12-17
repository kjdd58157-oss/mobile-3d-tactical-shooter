using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class TouchButton
{
    public RectTransform rect; public Image bg; public Image icon; public bool hold; public bool lookDrag;
    public Action onPress; public Action onRelease; public bool pressed; public float radiusMul = 1.12f;
    public Color idle = new Color(0.07f, 0.08f, 0.1f, 0.5f), active = new Color(1f, 0.72f, 0.25f, 0.55f);
    public void SetPressed(bool p)
    {
        pressed = p;
        if (bg) bg.color = p ? active : idle;
        if (rect) rect.localScale = Vector3.one * (p ? 0.92f : 1f);
    }
}

/// Raw multi-touch controls: floating left joystick, right-half look, held/tap buttons (fire button also drags the camera).
[DefaultExecutionOrder(-50)]
public class TouchControls : MonoBehaviour
{
    public static Vector2 Move, Look; public static bool Fire, Sprint;
    public static bool Enabled = true;
    public RectTransform joyBase, joyKnob, sprintHint; public Canvas canvas;
    public readonly List<TouchButton> buttons = new List<TouchButton>();
    Vector2 joyDefault;
    int joyTouch = -1, lookTouch = -1; Vector2 joyOrigin, lastLook;
    readonly Dictionary<int, TouchButton> btnTouches = new Dictionary<int, TouchButton>();
    readonly Dictionary<int, Vector2> btnLast = new Dictionary<int, Vector2>();
    Vector2 lastMouse; bool mouseLook;

    public TouchButton Add(RectTransform r, Image bg, Image icon, bool hold, bool lookDrag, Action press, Action release = null)
    {
        var b = new TouchButton { rect = r, bg = bg, icon = icon, hold = hold, lookDrag = lookDrag, onPress = press, onRelease = release };
        b.SetPressed(false); buttons.Add(b); return b;
    }

    void Start() { if (joyBase) joyDefault = joyBase.anchoredPosition; }

    float Scale => canvas ? canvas.scaleFactor : 1f;

    TouchButton HitButton(Vector2 pos)
    {
        TouchButton best = null; float bd = float.MaxValue;
        foreach (var b in buttons)
        {
            if (b.rect == null || !b.rect.gameObject.activeInHierarchy) continue;
            Vector2 c = b.rect.position; // overlay canvas: world == screen
            float rad = b.rect.rect.width * 0.5f * b.rect.lossyScale.x * b.radiusMul;
            float d = Vector2.Distance(pos, c);
            if (d < rad && d < bd) { bd = d; best = b; }
        }
        return best;
    }

    public void ResetAll()
    {
        foreach (var kv in btnTouches) { kv.Value.SetPressed(false); kv.Value.onRelease?.Invoke(); }
        btnTouches.Clear(); btnLast.Clear(); joyTouch = -1; lookTouch = -1; Move = Vector2.zero; Fire = false; Sprint = false;
        if (joyBase) joyBase.anchoredPosition = joyDefault; if (joyKnob) joyKnob.anchoredPosition = Vector2.zero;
    }

    void Update()
    {
        Look = Vector2.zero; Fire = false;
        if (!Enabled) { if (btnTouches.Count > 0 || joyTouch >= 0) ResetAll(); return; }
        float joyRadius = 120f * Scale;
        for (int i = 0; i < Input.touchCount; i++)
        {
            var t = Input.GetTouch(i);
            int id = t.fingerId;
            switch (t.phase)
            {
                case TouchPhase.Began:
                    {
                        var b = HitButton(t.position);
                        if (b != null) { btnTouches[id] = b; btnLast[id] = t.position; b.SetPressed(true); b.onPress?.Invoke(); }
                        else if (t.position.x < Screen.width * 0.42f && joyTouch < 0)
                        {
                            joyTouch = id; joyOrigin = t.position;
                            if (joyBase) { RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)joyBase.parent, t.position, null, out var lp); joyBase.localPosition = lp; }
                        }
                        else if (lookTouch < 0 && t.position.x >= Screen.width * 0.35f) { lookTouch = id; lastLook = t.position; }
                        break;
                    }
                case TouchPhase.Moved:
                case TouchPhase.Stationary:
                    if (id == joyTouch)
                    {
                        Vector2 d = (t.position - joyOrigin) / joyRadius;
                        Sprint = d.y > 1.25f && Mathf.Abs(d.x) < 0.8f || (d.magnitude > 0.97f && d.y > 0.9f);
                        if (d.magnitude > 1f) d.Normalize();
                        Move = d;
                        if (joyKnob) joyKnob.anchoredPosition = d * 120f;
                    }
                    else if (id == lookTouch) { Look += t.position - lastLook; lastLook = t.position; }
                    else if (btnTouches.TryGetValue(id, out var bt))
                    {
                        if (bt.lookDrag) { Look += t.position - btnLast[id]; }
                        btnLast[id] = t.position;
                    }
                    break;
                case TouchPhase.Ended:
                case TouchPhase.Canceled:
                    if (id == joyTouch) { joyTouch = -1; Move = Vector2.zero; Sprint = false; if (joyBase) joyBase.anchoredPosition = joyDefault; if (joyKnob) joyKnob.anchoredPosition = Vector2.zero; }
                    else if (id == lookTouch) lookTouch = -1;
                    else if (btnTouches.TryGetValue(id, out var be)) { be.SetPressed(false); be.onRelease?.Invoke(); btnTouches.Remove(id); btnLast.Remove(id); }
                    break;
            }
        }
        foreach (var kv in btnTouches) if (kv.Value == fireBtnA || kv.Value == fireBtnB) Fire = true;
        if (sprintHint) sprintHint.gameObject.SetActive(Sprint);
#if UNITY_EDITOR || UNITY_STANDALONE
        if (Input.touchCount == 0)
        {
            var mv = new Vector2((Input.GetKey(KeyCode.D) ? 1 : 0) - (Input.GetKey(KeyCode.A) ? 1 : 0), (Input.GetKey(KeyCode.W) ? 1 : 0) - (Input.GetKey(KeyCode.S) ? 1 : 0));
            if (mv != Vector2.zero || joyTouch < 0) Move = mv;
            Sprint = Input.GetKey(KeyCode.LeftShift);
            if (Input.GetMouseButton(1)) { if (mouseLook) Look += (Vector2)Input.mousePosition - lastMouse; mouseLook = true; lastMouse = Input.mousePosition; } else mouseLook = false;
            if (Input.GetMouseButton(0)) Fire = true;
        }
#endif
    }

    public TouchButton fireBtnA, fireBtnB;
}
