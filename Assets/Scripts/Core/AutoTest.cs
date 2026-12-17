using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

/// Headless smoke test, only active with the -autotest command-line flag (never on a normal phone launch).
[DefaultExecutionOrder(-40)]
public class AutoTest : MonoBehaviour
{
    static string dir; int errors; float fireUntil;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Init()
    {
        var args = System.Environment.GetCommandLineArgs();
        if (System.Array.IndexOf(args, "-autotest") < 0) return;
        dir = "/workspace/unity-depo/autotest/";
        System.IO.Directory.CreateDirectory(dir);
        var go = new GameObject("AutoTest"); DontDestroyOnLoad(go); go.AddComponent<AutoTest>();
    }
    void Awake() { Application.logMessageReceived += (c, s, t) => { if (t == LogType.Exception || t == LogType.Error) { errors++; Debug.Log("AUTOTEST_ERR " + c + " | " + s); } }; }
    IEnumerator Start()
    {
        yield return new WaitForSeconds(3f);
        ScreenCapture.CaptureScreenshot(dir + "lobby.png"); yield return null;
        Debug.Log("AUTOTEST lobby ok, scene=" + SceneManager.GetActiveScene().name);
        SceneManager.LoadScene("WarehouseTDM");
        yield return new WaitForSeconds(6f);
        ScreenCapture.CaptureScreenshot(dir + "match_0.png");
        for (int i = 1; i <= 6; i++)
        {
            fireUntil = Time.time + 2.5f;
            yield return new WaitForSeconds(5f);
            ScreenCapture.CaptureScreenshot(dir + "match_" + i + ".png");
            var mm = MatchManager.I; var pc = PlayerController.I;
            Debug.Log("AUTOTEST t=" + i * 5 + " blue=" + mm.blueScore + " red=" + mm.redScore + " playerHp=" + (pc ? pc.hp : -1) + " alive=" + (pc ? pc.alive : false) + " ammo=" + (pc ? pc.weapon.Ammo : -1) + " actors=" + Actor.All.Count + " fps=" + (1f / Time.smoothDeltaTime).ToString("F0") + " errors=" + errors);
        }
        // pause menu + scope screenshot
        if (PlayerController.I != null && PlayerController.I.alive) { PlayerController.I.weapon.Switch(2); yield return new WaitForSeconds(0.6f); PlayerController.I.weapon.ToggleAds(); yield return new WaitForSeconds(0.8f); ScreenCapture.CaptureScreenshot(dir + "scope.png"); yield return null; PlayerController.I.weapon.ToggleAds(); PlayerController.I.weapon.ToggleAds(); }
        yield return new WaitForSeconds(0.5f);
        MatchManager.I.SetPaused(true); yield return new WaitForSecondsRealtime(0.5f); ScreenCapture.CaptureScreenshot(dir + "pause.png"); yield return new WaitForSecondsRealtime(0.3f); MatchManager.I.SetPaused(false);
        MatchManager.I.timeLeft = 0.5f;
        yield return new WaitForSeconds(4f);
        ScreenCapture.CaptureScreenshot(dir + "end.png"); yield return null; yield return null;
        Debug.Log("AUTOTEST DONE errors=" + errors);
        Application.Quit();
    }
    void Update()
    {
        // drive the player a little: strafe + look around + fire bursts
        if (PlayerController.I == null) return;
        TouchControls.Move = new Vector2(Mathf.Sin(Time.time * 0.7f) * 0.6f, 0.5f);
        TouchControls.Look = new Vector2(Mathf.Sin(Time.time * 0.5f) * 4f, 0);
        TouchControls.Fire = Time.time < fireUntil;
    }
}
