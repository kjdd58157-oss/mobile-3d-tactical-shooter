using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class LobbyController : MonoBehaviour
{
    Camera cam; GameAssets A; Canvas canvas; RectTransform safe; GameObject settingsPanel, loading;
    Image[] wCards = new Image[3]; Image[][] statBars = new Image[3][]; UIAudio ui; float orbit;
    SoldierVisual hero;

    void Start()
    {
        A = GameAssets.I; Time.timeScale = 1; Settings.Apply();
        cam = Camera.main;
        // showcase operator in front of the camera (blue accents)
        var h = new GameObject("Hero"); h.transform.position = new Vector3(-24.5f, 0, 0); h.transform.rotation = Quaternion.Euler(0, 250, 0);
        hero = h.AddComponent<SoldierVisual>(); hero.Setup(Team.Blue, false); hero.combat = false;
        var amb = cam.gameObject.AddComponent<AudioSource>(); amb.clip = A.ambient; amb.loop = true; amb.volume = 0.28f; amb.Play();
        BuildUI();
    }

    void Update()
    {
        orbit += Time.deltaTime * 2.2f;
        float a = (200f + Mathf.Sin(orbit * 0.05f) * 14f) * Mathf.Deg2Rad;
        Vector3 focus = new Vector3(-24.5f, 1.15f, 0);
        Vector3 camPos = focus + new Vector3(Mathf.Cos(a) * 4.2f, 0.45f + Mathf.Sin(orbit * 0.08f) * 0.15f, Mathf.Sin(a) * 4.2f);
        cam.transform.position = camPos;
        cam.transform.LookAt(focus + new Vector3(0, 0, 1.2f) + cam.transform.right * 0f);
        // shift framing so the hero sits on the left third
        cam.transform.position += cam.transform.right * 1.25f;
    }

    void BuildUI()
    {
        canvas = UIF.MakeCanvas("LobbyCanvas", 5);
        ui = canvas.gameObject.AddComponent<UIAudio>();
        var vig = UIF.Img(canvas.transform, "Vignette", A.vignette, new Color(0, 0, 0, 0.75f)); vig.rectTransform.Stretch();
        safe = UIF.SafeArea(canvas.transform);

        var title = UIF.Label(safe, "Title", "DEPO OPERASYONU", 96, Color.white, TextAnchor.UpperLeft, A.fontBold); title.rectTransform.Place(new Vector2(0, 1), new Vector2(70, -40), new Vector2(1200, 120));
        var sub = UIF.Label(safe, "Sub", "TAKTİK TDM  ·  4v4  ·  UNITY 6 URP", 34, UIF.Gold, TextAnchor.UpperLeft, A.fontSemi); sub.rectTransform.Place(new Vector2(0, 1), new Vector2(76, -150), new Vector2(1200, 50));
        var stats = UIF.Glass(safe, "Profile", 0.55f); stats.rectTransform.Place(new Vector2(1, 1), new Vector2(-150, -40), new Vector2(420, 96));
        UIF.Label(stats.transform, "T", "TOPLAM LEŞ  " + Settings.TotalKills + "    ZAFER  " + Settings.Wins, 28, UIF.Txt, TextAnchor.MiddleCenter, A.fontSemi).rectTransform.Stretch();
        var setBtn = UIF.Btn(safe, "SettingsBtn", "", UIF.Gold, ToggleSettings); ((RectTransform)setBtn.transform).Place(new Vector2(1, 1), new Vector2(-40, -40), new Vector2(96, 96));
        var gear = UIF.Img(setBtn.transform, "Gear", A.icSettings, Color.white); gear.preserveAspect = true; gear.rectTransform.Stretch(18, 18, 18, 18);

        // weapon cards (right column)
        var head = UIF.Label(safe, "WH", "SİLAH SEÇ", 34, UIF.Dim, TextAnchor.LowerLeft, A.fontSemi); head.rectTransform.Place(new Vector2(1, 0.5f), new Vector2(-760, 330), new Vector2(700, 50), new Vector2(0, 0.5f));
        for (int i = 0; i < 3; i++)
        {
            int idx = i; var d = WeaponDef.All[i];
            var card = UIF.Glass(safe, "W" + i, 0.6f); card.raycastTarget = true; card.rectTransform.Place(new Vector2(1, 0.5f), new Vector2(-60, 200 - i * 190), new Vector2(720, 172), new Vector2(1, 0.5f));
            var btn = card.gameObject.AddComponent<Button>(); btn.targetGraphic = card; btn.onClick.AddListener(() => { Settings.Weapon = idx; ui.Click(); RefreshCards(); });
            var ic = UIF.Img(card.transform, "Icon", d.Icon, Color.white); ic.preserveAspect = true; ic.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(26, 0), new Vector2(210, 120), new Vector2(0, 0.5f));
            UIF.Label(card.transform, "Name", d.name, 46, Color.white, TextAnchor.UpperLeft, A.fontBold).rectTransform.Stretch(260, 0, 0, 12);
            UIF.Label(card.transform, "Desc", d.desc, 24, UIF.Dim, TextAnchor.UpperLeft, A.fontMedium).rectTransform.Stretch(262, 0, 0, 66);
            string[] sn = { "HASAR", "HIZ", "MENZİL", "KONTROL" }; float[] sv = { d.statDmg, d.statRate, d.statRange, d.statControl };
            statBars[i] = new Image[4];
            for (int s = 0; s < 4; s++)
            {
                float x = 262 + s * 108;
                var l = UIF.Label(card.transform, "SL", sn[s], 18, UIF.Dim, TextAnchor.LowerLeft, A.fontMedium); l.rectTransform.Place(new Vector2(0, 0), new Vector2(x, 34), new Vector2(100, 24), new Vector2(0, 0));
                var bg = UIF.Img(card.transform, "SB", null, new Color(1, 1, 1, 0.12f)); bg.rectTransform.Place(new Vector2(0, 0), new Vector2(x, 22), new Vector2(96, 8), new Vector2(0, 0));
                var f = UIF.Img(bg.transform, "F", null, UIF.Gold); f.rectTransform.anchorMin = Vector2.zero; f.rectTransform.anchorMax = new Vector2(sv[s], 1); f.rectTransform.offsetMin = f.rectTransform.offsetMax = Vector2.zero;
                statBars[i][s] = f;
            }
            wCards[i] = card;
        }
        RefreshCards();

        var play = UIF.Btn(safe, "Play", "MAÇA BAŞLA", UIF.Gold, StartMatch, 60, true);
        ((RectTransform)play.transform).Place(new Vector2(1, 0), new Vector2(-60, 50), new Vector2(720, 140), new Vector2(1, 0));
        var mode = UIF.Label(safe, "Mode", "HARİTA: DEPO  ·  5 DK  ·  40 LEŞ", 28, UIF.Txt, TextAnchor.LowerLeft, A.fontSemi); mode.rectTransform.Place(new Vector2(0, 0), new Vector2(76, 60), new Vector2(900, 40), new Vector2(0, 0));
        var credits = UIF.Label(safe, "Credits", "3D modeller: Sketchfab CC BY 4.0 · Poly Haven CC0 · Sesler CC0", 20, new Color(1, 1, 1, 0.45f), TextAnchor.LowerLeft, A.fontMedium); credits.rectTransform.Place(new Vector2(0, 0), new Vector2(76, 24), new Vector2(1200, 30), new Vector2(0, 0));
    }

    void RefreshCards()
    {
        for (int i = 0; i < 3; i++)
        {
            bool sel = Settings.Weapon == i;
            wCards[i].color = sel ? new Color(0.32f, 0.23f, 0.06f, 0.82f) : new Color(0.05f, 0.06f, 0.08f, 0.6f);
            wCards[i].transform.localScale = Vector3.one * (sel ? 1.0f : 0.96f);
        }
    }

    void ToggleSettings()
    {
        if (settingsPanel != null) { Destroy(settingsPanel); settingsPanel = null; return; }
        settingsPanel = UIF.Rect("Settings", canvas.transform).gameObject;
        var dim = UIF.Img(settingsPanel.transform, "Dim", null, new Color(0, 0, 0, 0.6f)); dim.raycastTarget = true; dim.rectTransform.Stretch();
        var card = UIF.Glass(settingsPanel.transform, "Card", 0.85f); card.rectTransform.Place(new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1100, 860));
        UIF.Label(card.transform, "T", "AYARLAR", 64, Color.white, TextAnchor.UpperCenter, A.fontBold).rectTransform.Stretch(0, 0, 0, 30);
        Row(card.transform, "HASSASİYET", 150); var s1 = UIF.MakeSlider(card.transform, "Sens", 0.3f, 2.5f, Settings.Sensitivity, v => Settings.Sensitivity = v); ((RectTransform)s1.transform).Place(new Vector2(0.5f, 1), new Vector2(150, -170), new Vector2(620, 70));
        Row(card.transform, "NİŞAN HASSASİYETİ", 260); var s2 = UIF.MakeSlider(card.transform, "Ads", 0.3f, 2f, Settings.AdsSensitivity, v => Settings.AdsSensitivity = v); ((RectTransform)s2.transform).Place(new Vector2(0.5f, 1), new Vector2(150, -280), new Vector2(620, 70));
        Row(card.transform, "GRAFİK KALİTESİ", 380);
        for (int q = 0; q < 3; q++) { int qq = q; var b = UIF.Btn(card.transform, "Q" + q, Settings.QualityNames[q], UIF.Gold, () => { Settings.Quality = qq; Settings.Apply(); ToggleSettings(); ToggleSettings(); }, 32, Settings.Quality == q); ((RectTransform)b.transform).Place(new Vector2(0.5f, 1), new Vector2(-60 + q * 210, -400), new Vector2(195, 84)); }
        Row(card.transform, "FPS", 500);
        int[] fps = { 60, 90, 120 };
        for (int f = 0; f < 3; f++) { int ff = fps[f]; var b = UIF.Btn(card.transform, "F" + f, ff + " FPS", UIF.Gold, () => { Settings.Fps = ff; Settings.Apply(); ToggleSettings(); ToggleSettings(); }, 32, Settings.Fps == ff); ((RectTransform)b.transform).Place(new Vector2(0.5f, 1), new Vector2(-60 + f * 210, -520), new Vector2(195, 84)); }
        Row(card.transform, "NİŞAN YARDIMI", 620);
        var aa = UIF.Btn(card.transform, "AA", Settings.AimAssist ? "AÇIK" : "KAPALI", UIF.Gold, () => { Settings.AimAssist = !Settings.AimAssist; ToggleSettings(); ToggleSettings(); }, 32, Settings.AimAssist); ((RectTransform)aa.transform).Place(new Vector2(0.5f, 1), new Vector2(150, -640), new Vector2(400, 84));
        var close = UIF.Btn(card.transform, "Close", "KAPAT", UIF.Gold, ToggleSettings, 40); ((RectTransform)close.transform).Place(new Vector2(0.5f, 0), new Vector2(0, 40), new Vector2(360, 96));
    }

    void Row(Transform p, string label, float y) { UIF.Label(p, "L", label, 32, UIF.Dim, TextAnchor.MiddleLeft, A.fontSemi).rectTransform.Place(new Vector2(0, 1), new Vector2(70, -y - 20), new Vector2(400, 60), new Vector2(0, 0.5f)); }

    void StartMatch()
    {
        if (loading != null) return;
        ui.Play(A.uiPlay, 0.9f);
        loading = UIF.Rect("Loading", canvas.transform).gameObject;
        var dim = UIF.Img(loading.transform, "Dim", null, new Color(0.02f, 0.02f, 0.03f, 0.92f)); dim.raycastTarget = true; dim.rectTransform.Stretch();
        UIF.Label(loading.transform, "T", "YÜKLENİYOR...", 64, UIF.Gold, TextAnchor.MiddleCenter, A.fontBold).rectTransform.Stretch();
        StartCoroutine(Load());
    }

    IEnumerator Load() { yield return null; var op = SceneManager.LoadSceneAsync("WarehouseTDM"); while (!op.isDone) yield return null; }
}
