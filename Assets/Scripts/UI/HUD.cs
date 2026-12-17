using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class HUD : MonoBehaviour
{
    public static HUD I;
    GameAssets A; Canvas canvas; RectTransform safe, root, overlayRoot;
    TouchControls touch;
    Text blueScore, redScore, timer, ammoText, reserveText, weaponName, hpText, centerMsg, centerSub, respawnText, fpsText;
    Image blueBar, redBar, hpFill, hitmarker, vignette, dmgVignette, scope, reddot, adsDot, reloadRing, headshotIcon;
    RectTransform crosshair; Image[] chLines = new Image[4]; Image chDot;
    RectTransform radar, radarRot; readonly List<Image> radarDots = new List<Image>();
    RectTransform killFeed; readonly List<(GameObject go, float t)> feed = new List<(GameObject, float)>();
    readonly List<(Text t, Vector3 w, float born)> dmgNums = new List<(Text, Vector3, float)>();
    readonly List<Text> dmgPool = new List<Text>();
    readonly Dictionary<Actor, (RectTransform r, Text name, Image icon)> markers = new Dictionary<Actor, (RectTransform, Text, Image)>();
    RectTransform dmgArrow; float dmgArrowT = -9; Actor dmgFrom;
    GameObject deathPanel, pausePanel, endPanel, scopeRoot;
    Image[] slotBg = new Image[3]; Text[] slotAmmo = new Text[3];
    float hitT = -9, centerT = -9, headT = -9, fpsAcc; int fpsFrames; bool hitKill;
    UIAudio uiAudio;

    public static HUD Create() { var go = new GameObject("HUD"); I = go.AddComponent<HUD>(); I.Build(); return I; }

    void Build()
    {
        A = GameAssets.I;
        canvas = UIF.MakeCanvas("HUDCanvas", 10); canvas.transform.SetParent(transform, false);
        uiAudio = canvas.gameObject.AddComponent<UIAudio>();
        // full-screen overlays (outside safe area)
        overlayRoot = UIF.Rect("Overlays", canvas.transform);
        dmgVignette = UIF.Img(overlayRoot, "DamageVignette", A.vignette, new Color(0.8f, 0.05f, 0.03f, 0)); dmgVignette.rectTransform.Stretch();
        scopeRoot = UIF.Rect("Scope", overlayRoot).gameObject;
        var sL = UIF.Img(scopeRoot.transform, "L", null, Color.black); var sR = UIF.Img(scopeRoot.transform, "R", null, Color.black);
        scope = UIF.Img(scopeRoot.transform, "ScopeImg", A.scope, Color.white); scope.preserveAspect = true; scope.rectTransform.Stretch();
        sL.rectTransform.anchorMin = new Vector2(0, 0); sL.rectTransform.anchorMax = new Vector2(0.5f, 1); sL.rectTransform.offsetMin = Vector2.zero; sL.rectTransform.offsetMax = new Vector2(-940, 0);
        sR.rectTransform.anchorMin = new Vector2(0.5f, 0); sR.rectTransform.anchorMax = new Vector2(1, 1); sR.rectTransform.offsetMin = new Vector2(940, 0); sR.rectTransform.offsetMax = Vector2.zero;
        scopeRoot.SetActive(false);

        safe = UIF.SafeArea(canvas.transform);
        root = UIF.Rect("HUD", safe);

        // ---- crosshair
        crosshair = UIF.Rect("Crosshair", root).Place(new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(10, 10));
        for (int i = 0; i < 4; i++) { chLines[i] = UIF.Img(crosshair, "L" + i, null, new Color(1, 1, 1, 0.92f)); chLines[i].gameObject.AddComponent<Outline>().effectColor = new Color(0, 0, 0, 0.45f); }
        chDot = UIF.Img(crosshair, "Dot", A.circle, new Color(1, 1, 1, 0.95f)); chDot.rectTransform.Place(new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(7, 7));
        reddot = UIF.Img(root, "RedDot", A.reddot, Color.white); reddot.rectTransform.Place(new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(64, 64));
        adsDot = UIF.Img(root, "AdsDot", A.circle, new Color(1f, 0.95f, 0.85f, 0.95f)); adsDot.rectTransform.Place(new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(9, 9));
        hitmarker = UIF.Img(root, "Hitmarker", A.hitmarker, new Color(1, 1, 1, 0)); hitmarker.rectTransform.Place(new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(70, 70));
        headshotIcon = UIF.Img(root, "Headshot", A.icHeadshot, new Color(1, 0.3f, 0.25f, 0)); headshotIcon.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0, 90), new Vector2(64, 64));
        reloadRing = UIF.Img(root, "ReloadRing", A.ring, new Color(1f, 0.75f, 0.3f, 0.9f)); reloadRing.rectTransform.Place(new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(96, 96));
        reloadRing.type = Image.Type.Filled; reloadRing.fillMethod = Image.FillMethod.Radial360; reloadRing.fillOrigin = 2; reloadRing.fillClockwise = true;

        dmgArrow = UIF.Rect("DmgArrowPivot", root).Place(new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(10, 10));
        var arrow = UIF.Img(dmgArrow, "Arrow", A.softdot, new Color(1f, 0.15f, 0.1f, 0.9f)); arrow.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0, 210), new Vector2(120, 46));

        // ---- top score bar
        var score = UIF.Glass(root, "ScoreBar", 0.62f); score.rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0, -16), new Vector2(640, 108));
        var bTag = UIF.Img(score.transform, "BlueTag", A.round, new Color(0.18f, 0.45f, 0.95f, 0.85f), true); bTag.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(10, 6), new Vector2(190, 76));
        var rTag = UIF.Img(score.transform, "RedTag", A.round, new Color(0.9f, 0.2f, 0.18f, 0.85f), true); rTag.rectTransform.Place(new Vector2(1, 0.5f), new Vector2(-10, 6), new Vector2(190, 76));
        UIF.Label(bTag.transform, "t", "MAVİ", 22, new Color(1, 1, 1, 0.85f), TextAnchor.UpperCenter, A.fontMedium).rectTransform.Stretch(0, 0, 0, 2);
        UIF.Label(rTag.transform, "t", "KIRMIZI", 22, new Color(1, 1, 1, 0.85f), TextAnchor.UpperCenter, A.fontMedium).rectTransform.Stretch(0, 0, 0, 2);
        blueScore = UIF.Label(bTag.transform, "s", "0", 52, Color.white, TextAnchor.LowerCenter, A.fontBold); blueScore.rectTransform.Stretch(0, -4, 0, 0);
        redScore = UIF.Label(rTag.transform, "s", "0", 52, Color.white, TextAnchor.LowerCenter, A.fontBold); redScore.rectTransform.Stretch(0, -4, 0, 0);
        timer = UIF.Label(score.transform, "Timer", "05:00", 50, Color.white, TextAnchor.MiddleCenter, A.fontBold); timer.rectTransform.Stretch(0, 20, 0, 0);
        UIF.Label(score.transform, "Goal", "40 LEŞ · TDM", 20, UIF.Gold, TextAnchor.LowerCenter, A.fontMedium).rectTransform.Stretch(0, 14, 0, 0);
        var barBg = UIF.Img(score.transform, "BarBg", null, new Color(0, 0, 0, 0.4f)); barBg.rectTransform.Place(new Vector2(0.5f, 0), new Vector2(0, 2), new Vector2(600, 6));
        blueBar = UIF.Img(barBg.transform, "B", null, UIF.Blue); blueBar.rectTransform.anchorMin = new Vector2(0, 0); blueBar.rectTransform.anchorMax = new Vector2(0, 1); blueBar.rectTransform.pivot = new Vector2(0, 0.5f); blueBar.rectTransform.offsetMin = blueBar.rectTransform.offsetMax = Vector2.zero;
        redBar = UIF.Img(barBg.transform, "R", null, UIF.Red); redBar.rectTransform.anchorMin = new Vector2(1, 0); redBar.rectTransform.anchorMax = new Vector2(1, 1); redBar.rectTransform.pivot = new Vector2(1, 0.5f); redBar.rectTransform.offsetMin = redBar.rectTransform.offsetMax = Vector2.zero;

        // ---- radar (top-left)
        var rbg = UIF.Img(root, "Radar", A.circle, new Color(0.04f, 0.05f, 0.07f, 0.6f)); rbg.rectTransform.Place(new Vector2(0, 1), new Vector2(34, -24), new Vector2(250, 250));
        radar = rbg.rectTransform;
        var ring = UIF.Img(radar, "Ring", A.ring, new Color(1, 1, 1, 0.18f)); ring.rectTransform.Stretch();
        var ring2 = UIF.Img(radar, "Ring2", A.ring, new Color(1, 1, 1, 0.08f)); ring2.rectTransform.Place(new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(125, 125));
        radarRot = UIF.Rect("Rot", radar); radarRot.Stretch();
        var me = UIF.Img(radar, "Me", A.icSprint, UIF.Gold); me.sprite = null; me.rectTransform.Place(new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(14, 22));
        var cone = UIF.Img(radar, "Cone", A.softdot, new Color(1f, 0.85f, 0.5f, 0.12f)); cone.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0, 46), new Vector2(110, 110));

        // ---- kill feed & pause (top-right)
        killFeed = UIF.Rect("KillFeed", root).Place(new Vector2(1, 1), new Vector2(-30, -130), new Vector2(560, 300));
        var pause = MakeRoundButton(root, "Pause", A.icPause, null, new Vector2(1, 1), new Vector2(-70, -66), 86);
        fpsText = UIF.Label(root, "FPS", "", 20, UIF.Dim, TextAnchor.UpperRight, A.fontMedium); fpsText.rectTransform.Place(new Vector2(1, 1), new Vector2(-130, -40), new Vector2(200, 30));

        // ---- center messages
        centerMsg = UIF.Label(root, "Center", "", 54, Color.white, TextAnchor.MiddleCenter, A.fontBold); centerMsg.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0, 250), new Vector2(1200, 80));
        centerSub = UIF.Label(root, "CenterSub", "", 30, UIF.Gold, TextAnchor.MiddleCenter, A.fontSemi); centerSub.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0, 196), new Vector2(1200, 50));

        // ---- bottom: health + weapon slots
        var hpBg = UIF.Glass(root, "Health", 0.55f); hpBg.rectTransform.Place(new Vector2(0.5f, 0), new Vector2(0, 26), new Vector2(560, 40));
        hpFill = UIF.Img(hpBg.transform, "Fill", A.round, new Color(0.92f, 0.95f, 0.98f, 0.92f), true); hpFill.rectTransform.anchorMin = new Vector2(0, 0); hpFill.rectTransform.anchorMax = new Vector2(1, 1); hpFill.rectTransform.offsetMin = new Vector2(6, 6); hpFill.rectTransform.offsetMax = new Vector2(-6, -6);
        hpText = UIF.Label(hpBg.transform, "Hp", "100", 26, new Color(0.1f, 0.1f, 0.12f), TextAnchor.MiddleCenter, A.fontBold, false); hpText.rectTransform.Stretch();
        for (int i = 0; i < 3; i++)
        {
            int idx = i;
            var slot = UIF.Glass(root, "Slot" + i, 0.55f); slot.rectTransform.Place(new Vector2(0.5f, 0), new Vector2((i - 1) * 205, 80), new Vector2(195, 92));
            slotBg[i] = slot;
            var ic = UIF.Img(slot.transform, "Icon", WeaponDef.All[i].Icon, Color.white); ic.preserveAspect = true; ic.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0, -6), new Vector2(120, 52));
            var nm = UIF.Label(slot.transform, "Name", WeaponDef.All[i].name, 22, UIF.Txt, TextAnchor.LowerLeft, A.fontSemi); nm.rectTransform.Stretch(14, 6, 0, 0);
            slotAmmo[i] = UIF.Label(slot.transform, "Ammo", "", 22, UIF.Gold, TextAnchor.LowerRight, A.fontBold); slotAmmo[i].rectTransform.Stretch(0, 6, 14, 0);
        }

        // ---- ammo (right, above buttons)
        var ammoBox = UIF.Glass(root, "AmmoBox", 0.5f); ammoBox.rectTransform.Place(new Vector2(1, 0), new Vector2(-560, 26), new Vector2(250, 92));
        ammoText = UIF.Label(ammoBox.transform, "Ammo", "30", 60, Color.white, TextAnchor.MiddleLeft, A.fontBold); ammoText.rectTransform.Stretch(20, 0, 0, 4);
        reserveText = UIF.Label(ammoBox.transform, "Res", "/ 150", 30, UIF.Dim, TextAnchor.MiddleLeft, A.fontSemi); reserveText.rectTransform.Stretch(112, 0, 0, -8);
        weaponName = UIF.Label(ammoBox.transform, "WName", "M4A1", 20, UIF.Gold, TextAnchor.UpperRight, A.fontMedium); weaponName.rectTransform.Stretch(0, 0, 14, 8);

        // ---- touch controls
        var tc = new GameObject("TouchControls"); tc.transform.SetParent(transform, false);
        touch = tc.AddComponent<TouchControls>(); touch.canvas = canvas;
        var joyArea = UIF.Rect("JoyArea", root);
        var jb = UIF.Img(joyArea, "JoyBase", A.circle, new Color(0.05f, 0.06f, 0.08f, 0.38f)); jb.rectTransform.Place(new Vector2(0, 0), new Vector2(300, 270), new Vector2(280, 280), new Vector2(0.5f, 0.5f));
        var jr = UIF.Img(jb.transform, "Ring", A.ring, new Color(1, 1, 1, 0.22f)); jr.rectTransform.Stretch();
        var jk = UIF.Img(jb.transform, "Knob", A.circle, new Color(1, 1, 1, 0.5f)); jk.rectTransform.Place(new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(118, 118));
        var sprint = UIF.Img(jb.transform, "SprintHint", A.icSprint, UIF.Gold); sprint.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0, 210), new Vector2(70, 70));
        UIF.Label(sprint.transform, "t", "KOŞU", 22, UIF.Gold, TextAnchor.MiddleCenter, A.fontBold).rectTransform.Place(new Vector2(0.5f, 0), new Vector2(0, -16), new Vector2(120, 30));
        touch.joyBase = jb.rectTransform; touch.joyKnob = jk.rectTransform; touch.sprintHint = sprint.rectTransform;

        var fire = MakeRoundButton(root, "Fire", A.icFire, "ATEŞ", new Vector2(1, 0), new Vector2(-270, 290), 236);
        var fireL = MakeRoundButton(root, "FireL", A.icFire, null, new Vector2(0, 0.5f), new Vector2(300, 170), 128);
        var ads = MakeRoundButton(root, "Ads", A.icAds, "NİŞAN", new Vector2(1, 0), new Vector2(-520, 240), 140);
        var reload = MakeRoundButton(root, "Reload", A.icReload, "ŞARJÖR", new Vector2(1, 0), new Vector2(-300, 530), 112);
        var jump = MakeRoundButton(root, "Jump", A.icJump, "ZIPLA", new Vector2(1, 0), new Vector2(-110, 520), 116);
        var crouch = MakeRoundButton(root, "Crouch", A.icCrouch, "EĞİL", new Vector2(1, 0), new Vector2(-92, 150), 112);
        var pc = PlayerController.I;
        touch.fireBtnA = touch.Add(fire.r, fire.bg, fire.icon, true, true, null);
        touch.fireBtnB = touch.Add(fireL.r, fireL.bg, fireL.icon, true, false, null);
        touch.Add(ads.r, ads.bg, ads.icon, false, true, () => pc.weapon.ToggleAds());
        touch.Add(reload.r, reload.bg, reload.icon, false, false, () => pc.weapon.Reload());
        touch.Add(jump.r, jump.bg, jump.icon, false, false, () => pc.Jump());
        var cb = touch.Add(crouch.r, crouch.bg, crouch.icon, false, false, () => pc.ToggleCrouch());
        touch.Add(pause.r, pause.bg, pause.icon, false, false, () => MatchManager.I.SetPaused(true));
        for (int i = 0; i < 3; i++) { int idx = i; var r = slotBg[i].rectTransform; touch.Add(r, null, null, false, false, () => pc.weapon.Switch(idx)).radiusMul = 0.6f; }

        // death panel
        deathPanel = UIF.Rect("Death", root).gameObject;
        var dp = UIF.Glass(deathPanel.transform, "Card", 0.7f); dp.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0, -170), new Vector2(720, 170));
        UIF.Label(dp.transform, "T", "ETKİSİZ HALE GETİRİLDİN", 44, UIF.Red, TextAnchor.UpperCenter, A.fontBold).rectTransform.Stretch(0, 0, 0, 18);
        respawnText = UIF.Label(dp.transform, "R", "", 30, UIF.Txt, TextAnchor.LowerCenter, A.fontSemi); respawnText.rectTransform.Stretch(0, 22, 0, 0);
        deathPanel.SetActive(false);

        vignette = null;
    }

    (RectTransform r, Image bg, Image icon) MakeRoundButton(Transform p, string name, Sprite icon, string label, Vector2 anchor, Vector2 pos, float size)
    {
        var bg = UIF.Img(p, name, A.circle, new Color(0.07f, 0.08f, 0.1f, 0.5f)); bg.rectTransform.Place(anchor, pos, new Vector2(size, size), new Vector2(0.5f, 0.5f));
        var ring = UIF.Img(bg.transform, "Ring", A.ring, new Color(1, 1, 1, 0.28f)); ring.rectTransform.Stretch();
        Image ic = null;
        if (icon) { ic = UIF.Img(bg.transform, "Icon", icon, new Color(1, 1, 1, 0.92f)); ic.preserveAspect = true; ic.rectTransform.Place(new Vector2(0.5f, 0.5f), label != null ? new Vector2(0, size * 0.06f) : Vector2.zero, new Vector2(size * 0.5f, size * 0.5f)); }
        if (label != null) { var t = UIF.Label(bg.transform, "Label", label, Mathf.RoundToInt(Mathf.Clamp(size * 0.15f, 18, 30)), new Color(1, 1, 1, 0.9f), TextAnchor.LowerCenter, A.fontBold); t.rectTransform.Stretch(0, size * 0.1f, 0, 0); }
        return (bg.rectTransform, bg, ic);
    }

    // ===================== events
    public void OnHit(Vector3 world, float dmg, bool head, bool kill)
    {
        hitT = Time.time; hitKill = kill || head;
        if (head) headT = Time.time;
        Text t = dmgPool.FirstOrDefault(x => !x.gameObject.activeSelf);
        if (t == null) { t = UIF.Label(root, "Dmg", "", 38, Color.white, TextAnchor.MiddleCenter, A.fontBold); t.rectTransform.sizeDelta = new Vector2(200, 60); dmgPool.Add(t); }
        t.gameObject.SetActive(true); t.text = Mathf.RoundToInt(dmg).ToString(); t.color = head ? new Color(1f, 0.85f, 0.2f) : Color.white; t.fontSize = head ? 46 : 36;
        dmgNums.Add((t, world + Random.insideUnitSphere * 0.15f, Time.time));
    }

    public void OnPlayerDamaged(Actor from, float dmg)
    {
        dmgArrowT = Time.time; dmgFrom = from;
        var c = dmgVignette.color; c.a = Mathf.Min(0.85f, c.a + dmg / 60f); dmgVignette.color = c;
    }

    public void KillFeed(Actor killer, Actor victim, bool head, string weapon)
    {
        var row = UIF.Glass(killFeed, "Row", 0.5f, false);
        row.rectTransform.anchorMin = row.rectTransform.anchorMax = new Vector2(1, 1); row.rectTransform.pivot = new Vector2(1, 1); row.rectTransform.sizeDelta = new Vector2(540, 46);
        string kn = killer != null ? killer.displayName : "Çevre";
        Color kc = killer == null ? UIF.Dim : killer.team == Team.Blue ? UIF.Blue : UIF.Red;
        Color vc = victim.team == Team.Blue ? UIF.Blue : UIF.Red;
        var t = UIF.Label(row.transform, "T", "", 26, Color.white, TextAnchor.MiddleRight, A.fontSemi); t.rectTransform.Stretch(10, 0, 14, 0); t.supportRichText = true;
        t.text = "<color=#" + ColorUtility.ToHtmlStringRGB(kc) + ">" + kn + "</color>  <color=#D9D9D9>[" + weapon + "]</color>" + (head ? "  <color=#FFC34D>✚ KAFA</color>" : "") + "  <color=#" + ColorUtility.ToHtmlStringRGB(vc) + ">" + victim.displayName + "</color>";
        if ((killer != null && killer.IsPlayer) || victim.IsPlayer) row.color = new Color(0.25f, 0.18f, 0.05f, 0.65f);
        feed.Insert(0, (row.gameObject, Time.time));
        while (feed.Count > 5) { Destroy(feed[feed.Count - 1].go); feed.RemoveAt(feed.Count - 1); }
        if (killer != null && killer.IsPlayer)
        {
            centerMsg.text = "ETKİSİZ HALE GETİRİLDİ: " + victim.displayName.ToUpper(new System.Globalization.CultureInfo("tr-TR"));
            centerSub.text = head ? "KAFADAN VURUŞ  +150" : "+100"; centerT = Time.time;
            uiAudio.Play(A.killConfirm, 0.9f);
        }
    }

    public void Message(string main, string sub, float dur = 2f) { centerMsg.text = main; centerSub.text = sub; centerT = Time.time + dur - 2f; }

    // ===================== per frame
    void LateUpdate()
    {
        var mm = MatchManager.I; var pc = PlayerController.I; if (mm == null || pc == null) return;
        var w = pc.weapon;
        blueScore.text = mm.blueScore.ToString(); redScore.text = mm.redScore.ToString();
        int tl = Mathf.CeilToInt(Mathf.Max(0, mm.timeLeft)); timer.text = (tl / 60).ToString("00") + ":" + (tl % 60).ToString("00");
        timer.color = tl <= 30 ? UIF.Red : Color.white;
        blueBar.rectTransform.sizeDelta = new Vector2(300f * mm.blueScore / MatchManager.TargetKills, 0);
        redBar.rectTransform.sizeDelta = new Vector2(300f * mm.redScore / MatchManager.TargetKills, 0);

        // fps
        fpsAcc += Time.unscaledDeltaTime; fpsFrames++; if (fpsAcc > 0.5f) { fpsText.text = Mathf.RoundToInt(fpsFrames / fpsAcc) + " FPS"; fpsAcc = 0; fpsFrames = 0; }

        // health
        float hp01 = pc.hp / pc.maxHp;
        hpFill.rectTransform.anchorMax = new Vector2(Mathf.Max(0.02f, hp01), 1);
        hpFill.color = hp01 > 0.5f ? new Color(0.92f, 0.95f, 0.98f, 0.92f) : hp01 > 0.25f ? new Color(1f, 0.75f, 0.3f, 0.95f) : new Color(1f, 0.3f, 0.25f, 0.95f);
        hpText.text = Mathf.CeilToInt(pc.hp).ToString();

        // ammo + slots
        ammoText.text = w.Ammo.ToString(); reserveText.text = "/ " + w.Reserve; weaponName.text = w.Def.name + (w.Def.scope && w.Ads ? (w.scopeZoom == 0 ? "  4x" : "  8x") : "");
        ammoText.color = w.Ammo <= w.Def.mag * 0.2f ? UIF.Red : Color.white;
        for (int i = 0; i < 3; i++) { slotBg[i].color = i == w.cur ? new Color(0.35f, 0.25f, 0.06f, 0.78f) : new Color(0.05f, 0.06f, 0.08f, 0.5f); slotAmmo[i].text = i == w.cur ? w.Ammo + "" : ""; }

        // crosshair / ads overlays
        bool scoped = w.Scoped && pc.alive;
        scopeRoot.SetActive(scoped);
        float ads = w.AdsAmount;
        crosshair.gameObject.SetActive(ads < 0.5f && pc.alive && !pc.sprinting);
        float gap = 12f + w.Spread * 9f;
        for (int i = 0; i < 4; i++)
        {
            var r = chLines[i].rectTransform; bool vert = i < 2;
            r.sizeDelta = vert ? new Vector2(4, 20) : new Vector2(20, 4);
            r.anchoredPosition = i == 0 ? new Vector2(0, gap + 10) : i == 1 ? new Vector2(0, -gap - 10) : i == 2 ? new Vector2(gap + 10, 0) : new Vector2(-gap - 10, 0);
        }
        reddot.gameObject.SetActive(ads > 0.8f && w.Def.id == WeaponId.M4A1 && pc.alive);
        adsDot.gameObject.SetActive(ads > 0.8f && w.Def.id == WeaponId.AK47 && pc.alive);
        reloadRing.gameObject.SetActive(w.Reloading); reloadRing.fillAmount = w.ReloadProgress;

        float hk = 1f - Mathf.Clamp01((Time.time - hitT) / 0.22f);
        hitmarker.color = hitKill ? new Color(1f, 0.25f, 0.2f, hk) : new Color(1, 1, 1, hk);
        hitmarker.rectTransform.sizeDelta = Vector2.one * (60 + 26 * hk);
        float hs = 1f - Mathf.Clamp01((Time.time - headT) / 0.8f); headshotIcon.color = new Color(1f, 0.35f, 0.25f, hs);

        var dv = dmgVignette.color; dv.a = Mathf.MoveTowards(dv.a, pc.hp < 30 && pc.alive ? 0.35f + 0.1f * Mathf.Sin(Time.time * 6) : 0f, Time.deltaTime * 0.8f); dmgVignette.color = dv;

        // damage direction
        float ak = 1f - Mathf.Clamp01((Time.time - dmgArrowT) / 1.4f);
        dmgArrow.gameObject.SetActive(ak > 0 && dmgFrom != null && pc.alive);
        if (dmgFrom != null && ak > 0)
        {
            Vector3 to = dmgFrom.transform.position - pc.transform.position; to.y = 0;
            float ang = Vector3.SignedAngle(pc.transform.forward, to, Vector3.up);
            dmgArrow.localRotation = Quaternion.Euler(0, 0, -ang);
            dmgArrow.GetChild(0).GetComponent<Image>().color = new Color(1f, 0.15f, 0.1f, ak * 0.9f);
        }

        // center message fade
        float ck = 1f - Mathf.Clamp01((Time.time - centerT - 1.4f) / 0.6f);
        centerMsg.color = new Color(1, 1, 1, ck); centerSub.color = new Color(UIF.Gold.r, UIF.Gold.g, UIF.Gold.b, ck);

        // kill feed layout/fade
        for (int i = feed.Count - 1; i >= 0; i--)
        {
            var (go, t) = feed[i]; float age = Time.time - t;
            if (age > 6f) { Destroy(go); feed.RemoveAt(i); continue; }
            ((RectTransform)go.transform).anchoredPosition = new Vector2(0, -i * 52);
        }

        // damage numbers
        for (int i = dmgNums.Count - 1; i >= 0; i--)
        {
            var (t, wpos, born) = dmgNums[i]; float age = Time.time - born;
            if (age > 0.8f) { t.gameObject.SetActive(false); dmgNums.RemoveAt(i); continue; }
            Vector3 sp = pc.cam.WorldToScreenPoint(wpos + Vector3.up * (0.3f + age * 0.8f));
            if (sp.z < 0) { t.gameObject.SetActive(false); continue; }
            RectTransformUtility.ScreenPointToLocalPointInRectangle(root, sp, null, out var lp);
            t.rectTransform.anchorMin = t.rectTransform.anchorMax = new Vector2(0.5f, 0.5f); t.rectTransform.anchoredPosition = lp + root.rect.size * 0f;
            var c = t.color; c.a = 1f - Mathf.Clamp01((age - 0.4f) / 0.4f); t.color = c;
        }

        UpdateRadar(pc);
        UpdateMarkers(pc);

        // death panel
        deathPanel.SetActive(!pc.alive && !mm.Ended);
        if (!pc.alive)
        {
            string k = pc.lastAttacker != null ? pc.lastAttacker.displayName + "  [" + pc.lastAttacker.lastWeaponName + "]" : "";
            respawnText.text = (k != "" ? "Vuran: " + k + "     " : "") + "Yeniden doğuş: " + Mathf.CeilToInt(Mathf.Max(0, mm.PlayerRespawnAt - Time.time));
        }
        TouchControls.Enabled = pc.alive && !mm.Paused && !mm.Ended && mm.Started;
    }

    void UpdateRadar(PlayerController pc)
    {
        const float range = 34f, rad = 115f;
        radarRot.localRotation = Quaternion.identity;
        int n = 0;
        foreach (var a in Actor.All)
        {
            if (a == pc || !a.alive) continue;
            bool show = a.team == pc.team || Time.time < a.spottedUntil;
            if (!show) continue;
            Vector3 rel = pc.transform.InverseTransformDirection(a.transform.position - pc.transform.position);
            Vector2 p = new Vector2(rel.x, rel.z) / range * rad;
            if (p.magnitude > rad) p = p.normalized * rad;
            if (n >= radarDots.Count) { var d = UIF.Img(radarRot, "Dot", A.circle, Color.white); d.rectTransform.Place(new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(18, 18)); radarDots.Add(d); }
            var dot = radarDots[n++]; dot.gameObject.SetActive(true);
            dot.rectTransform.anchoredPosition = p; dot.color = a.team == Team.Blue ? UIF.Blue : UIF.Red;
        }
        for (int i = n; i < radarDots.Count; i++) radarDots[i].gameObject.SetActive(false);
    }

    void UpdateMarkers(PlayerController pc)
    {
        foreach (var a in Actor.All)
        {
            if (a == pc) continue;
            if (!markers.TryGetValue(a, out var m))
            {
                var r = UIF.Rect("Marker", root).Place(new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(200, 70));
                var icon = UIF.Img(r, "Icon", A.circle, a.team == Team.Blue ? UIF.Blue : UIF.Red); icon.rectTransform.Place(new Vector2(0.5f, 0), new Vector2(0, 6), new Vector2(16, 16));
                icon.transform.localRotation = Quaternion.Euler(0, 0, 45); icon.sprite = null;
                var name = UIF.Label(r, "Name", a.displayName, 24, a.team == Team.Blue ? new Color(0.75f, 0.88f, 1f) : new Color(1f, 0.75f, 0.72f), TextAnchor.LowerCenter, A.fontSemi); name.rectTransform.Stretch(0, 26, 0, 0);
                m = (r, name, icon); markers[a] = m;
            }
            bool vis = a.alive;
            Vector3 sp = pc.cam.WorldToScreenPoint(a.HeadPoint + Vector3.up * 0.45f);
            if (sp.z < 0.5f) vis = false;
            float dist = sp.z;
            if (a.team != pc.team) { vis &= Time.time < a.spottedUntil && dist < 45f && Combat.LineOfSight(pc.cam.transform.position, a.AimPoint); m.name.enabled = false; }
            else m.name.enabled = dist < 30f;
            m.r.gameObject.SetActive(vis);
            if (!vis) continue;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(root, sp, null, out var lp);
            m.r.anchoredPosition = lp;
            float s = Mathf.Clamp(14f / Mathf.Max(1f, dist), 0.55f, 1f); m.r.localScale = Vector3.one * s;
        }
    }

    // ===================== pause & end
    public void ShowPause(bool on)
    {
        if (pausePanel != null) Destroy(pausePanel);
        if (!on) return;
        var mm = MatchManager.I;
        pausePanel = UIF.Rect("Pause", canvas.transform).gameObject;
        var dim = UIF.Img(pausePanel.transform, "Dim", null, new Color(0, 0, 0, 0.55f)); dim.raycastTarget = true; dim.rectTransform.Stretch();
        var card = UIF.Glass(pausePanel.transform, "Card", 0.82f); card.rectTransform.Place(new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(820, 700));
        UIF.Label(card.transform, "T", "DURAKLATILDI", 60, Color.white, TextAnchor.UpperCenter, A.fontBold).rectTransform.Stretch(0, 0, 0, 36);
        UIF.Label(card.transform, "S1", "HASSASİYET", 28, UIF.Dim, TextAnchor.UpperLeft, A.fontSemi).rectTransform.Stretch(70, 0, 70, 150);
        var s1 = UIF.MakeSlider(card.transform, "Sens", 0.3f, 2.5f, Settings.Sensitivity, v => Settings.Sensitivity = v); ((RectTransform)s1.transform).Place(new Vector2(0.5f, 1), new Vector2(0, -230), new Vector2(680, 70));
        UIF.Label(card.transform, "S2", "NİŞAN HASSASİYETİ", 28, UIF.Dim, TextAnchor.UpperLeft, A.fontSemi).rectTransform.Stretch(70, 0, 70, 280);
        var s2 = UIF.MakeSlider(card.transform, "AdsSens", 0.3f, 2f, Settings.AdsSensitivity, v => Settings.AdsSensitivity = v); ((RectTransform)s2.transform).Place(new Vector2(0.5f, 1), new Vector2(0, -360), new Vector2(680, 70));
        var b1 = UIF.Btn(card.transform, "Resume", "DEVAM ET", UIF.Gold, () => mm.SetPaused(false), 40, true); ((RectTransform)b1.transform).Place(new Vector2(0.5f, 0), new Vector2(-180, 50), new Vector2(330, 100));
        var b2 = UIF.Btn(card.transform, "Lobby", "LOBİYE DÖN", UIF.Red, () => { Time.timeScale = 1; SceneManager.LoadScene("LobbyScene"); }, 40); ((RectTransform)b2.transform).Place(new Vector2(0.5f, 0), new Vector2(180, 50), new Vector2(330, 100));
    }

    public void ShowEnd(bool victory, bool draw)
    {
        var mm = MatchManager.I;
        endPanel = UIF.Rect("End", canvas.transform).gameObject;
        var dim = UIF.Img(endPanel.transform, "Dim", A.vignette, new Color(0, 0, 0, 0.9f)); dim.raycastTarget = true; dim.rectTransform.Stretch();
        var dim2 = UIF.Img(endPanel.transform, "Dim2", null, new Color(0.02f, 0.02f, 0.03f, 0.55f)); dim2.rectTransform.Stretch();
        Color tc = draw ? UIF.Gold : victory ? UIF.Gold : UIF.Red;
        var title = UIF.Label(endPanel.transform, "Title", draw ? "BERABERE" : victory ? "ZAFER" : "YENİLGİ", 150, tc, TextAnchor.MiddleCenter, A.fontBold);
        title.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0, -140), new Vector2(1400, 180));
        var sc = UIF.Label(endPanel.transform, "Score", "<color=#4DA3FF>MAVİ " + mm.blueScore + "</color>   —   <color=#FF4D45>" + mm.redScore + " KIRMIZI</color>", 52, Color.white, TextAnchor.MiddleCenter, A.fontBold);
        sc.supportRichText = true; sc.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0, -260), new Vector2(1400, 70));
        var card = UIF.Glass(endPanel.transform, "Table", 0.72f); card.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0, -60), new Vector2(1500, 520));
        var actors = Actor.All.OrderBy(a => a.team).ThenByDescending(a => a.kills).ToList();
        string[] cols = { "OYUNCU", "LEŞ", "ÖLÜM", "K/D", "KAFA" };
        float[] xs = { 60, 760, 960, 1160, 1340 };
        for (int c = 0; c < cols.Length; c++) { var h = UIF.Label(card.transform, "H" + c, cols[c], 26, UIF.Dim, TextAnchor.UpperLeft, A.fontSemi); h.rectTransform.Stretch(xs[c], 0, 0, 26); }
        for (int i = 0; i < actors.Count; i++)
        {
            var a = actors[i]; float y = 76 + i * 52;
            Color col = a.IsPlayer ? UIF.Gold : a.team == Team.Blue ? UIF.Blue : UIF.Red;
            string kd = a.deaths == 0 ? a.kills.ToString("0.0") : ((float)a.kills / a.deaths).ToString("0.00");
            string[] vals = { (a.IsPlayer ? "★ " : "") + a.displayName, a.kills.ToString(), a.deaths.ToString(), kd, a.headshots.ToString() };
            for (int c = 0; c < vals.Length; c++) { var t = UIF.Label(card.transform, "V", vals[c], 32, c == 0 ? col : Color.white, TextAnchor.UpperLeft, c == 0 ? A.fontBold : A.fontSemi); t.rectTransform.Stretch(xs[c], 0, 0, y); }
        }
        var again = UIF.Btn(endPanel.transform, "Again", "TEKRAR OYNA", UIF.Gold, () => { Time.timeScale = 1; SceneManager.LoadScene("WarehouseTDM"); }, 46, true);
        ((RectTransform)again.transform).Place(new Vector2(0.5f, 0), new Vector2(-230, 60), new Vector2(420, 112));
        var lobby = UIF.Btn(endPanel.transform, "Lobby", "LOBİ", UIF.Blue, () => { Time.timeScale = 1; SceneManager.LoadScene("LobbyScene"); }, 46);
        ((RectTransform)lobby.transform).Place(new Vector2(0.5f, 0), new Vector2(230, 60), new Vector2(420, 112));
        root.gameObject.SetActive(false); scopeRoot.SetActive(false);
    }
}
