using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Unity.AI.Navigation;
using UnityEngine;
using UnityEngine.AI;

public class MatchManager : MonoBehaviour
{
    public static MatchManager I;
    public const int TargetKills = 40;
    public const float MatchTime = 300f;
    public int blueScore, redScore; public float timeLeft = MatchTime;
    public bool Started, Ended, Paused;
    public float PlayerRespawnAt;
    readonly List<Transform> blueSpawns = new List<Transform>(), redSpawns = new List<Transform>();
    static readonly string[] BlueNames = { "Kartal", "Bozkurt", "Atmaca" };
    static readonly string[] RedNames = { "Kobra", "Akrep", "Çakal", "Engerek" };

    void Awake() { I = this; Time.timeScale = 1; Actor.All.Clear(); }

    IEnumerator Start()
    {
        foreach (Transform t in GameObject.Find("Spawns").transform) (t.name.StartsWith("Blue") ? blueSpawns : redSpawns).Add(t);
        var arena = GameObject.Find("Arena");
        var surf = arena.GetComponent<NavMeshSurface>();
        if (surf == null) surf = arena.AddComponent<NavMeshSurface>();
        surf.collectObjects = CollectObjects.Children; surf.useGeometry = UnityEngine.AI.NavMeshCollectGeometry.PhysicsColliders; surf.layerMask = 1 << 0;
        surf.BuildNavMesh();
        yield return null;

        var bs = blueSpawns[0];
        PlayerController.Create(bs.position, bs.rotation);
        for (int i = 0; i < 3; i++) SpawnBot(Team.Blue, BlueNames[i], blueSpawns[(i + 1) % blueSpawns.Count], i == 0 ? WeaponId.AK47 : WeaponId.M4A1, 0.55f + 0.1f * i);
        for (int i = 0; i < 4; i++) SpawnBot(Team.Red, RedNames[i], redSpawns[i % redSpawns.Count], i % 2 == 0 ? WeaponId.AK47 : WeaponId.M4A1, 0.5f + 0.1f * i);
        HUD.Create();
        for (int c = 3; c > 0; c--) { HUD.I.Message("MAÇ BAŞLIYOR  " + c, "4v4 TAKIM ÇATIŞMASI · 40 LEŞE İLK ULAŞAN KAZANIR", 1.2f); yield return new WaitForSeconds(1f); }
        HUD.I.Message("SAVAŞ!", "Depoyu ele geçir", 1.6f);
        Started = true;
    }

    void SpawnBot(Team t, string name, Transform sp, WeaponId w, float skill)
    {
        var go = new GameObject("Bot_" + name);
        Vector3 p = sp.position + new Vector3(Random.Range(-1.5f, 1.5f), 0, Random.Range(-1.5f, 1.5f));
        if (NavMesh.SamplePosition(p, out var h, 4f, NavMesh.AllAreas)) p = h.position;
        go.transform.SetPositionAndRotation(p, sp.rotation);
        var b = go.AddComponent<BotAI>();
        b.Init(t, name, w, skill);
        b.Respawn(p, sp.rotation);
        b.protectUntil = 0;
    }

    public Vector3 RandomPatrolPoint(Team team)
    {
        for (int i = 0; i < 20; i++)
        {
            float x = Random.Range(-26f, 26f);
            // lean towards the middle and the enemy half
            if (Random.value < 0.6f) x = team == Team.Blue ? Random.Range(-6f, 26f) : Random.Range(-26f, 6f);
            var p = new Vector3(x, 0, Random.Range(-17f, 17f));
            if (NavMesh.SamplePosition(p, out var h, 2.5f, NavMesh.AllAreas) && h.position.y < 0.6f) return h.position;
        }
        return Vector3.zero;
    }

    public void ReportKill(Actor killer, Actor victim, bool head, string weapon)
    {
        if (Ended) return;
        if (killer != null && killer != victim)
        {
            killer.kills++;
            if (killer.team == Team.Blue) blueScore++; else redScore++;
            if (killer.IsPlayer) Settings.TotalKills++;
        }
        if (HUD.I != null) HUD.I.KillFeed(killer, victim, head, string.IsNullOrEmpty(weapon) ? "—" : weapon);
        StartCoroutine(RespawnLater(victim, victim.IsPlayer ? 4f : 4.5f));
        if (blueScore >= TargetKills || redScore >= TargetKills) EndMatch();
    }

    IEnumerator RespawnLater(Actor a, float delay)
    {
        if (a.IsPlayer) PlayerRespawnAt = Time.time + delay;
        yield return new WaitForSeconds(delay);
        if (Ended) yield break;
        var list = a.team == Team.Blue ? blueSpawns : redSpawns;
        // pick the spawn with the most distance to living enemies
        Transform best = list[0]; float bd = -1;
        foreach (var s in list)
        {
            float md = float.MaxValue;
            foreach (var e in Actor.All) if (e.alive && e.team != a.team) md = Mathf.Min(md, Vector3.Distance(e.transform.position, s.position));
            md += Random.Range(0f, 4f);
            if (md > bd) { bd = md; best = s; }
        }
        a.Respawn(best.position + new Vector3(Random.Range(-1f, 1f), 0.05f, Random.Range(-1f, 1f)), best.rotation);
    }

    void Update()
    {
        if (!Started || Ended || Paused) return;
        timeLeft -= Time.deltaTime;
        if (timeLeft <= 0) { timeLeft = 0; EndMatch(); }
    }

    void EndMatch()
    {
        if (Ended) return;
        Ended = true;
        bool draw = blueScore == redScore, win = blueScore > redScore;
        if (win) Settings.Wins++;
        StartCoroutine(EndRoutine(win, draw));
    }

    IEnumerator EndRoutine(bool win, bool draw)
    {
        HUD.I.Message(draw ? "BERABERE" : win ? "ZAFER!" : "YENİLGİ", "Maç bitti", 1.5f);
        Time.timeScale = 0.35f;
        yield return new WaitForSecondsRealtime(1.6f);
        Time.timeScale = 1f;
        HUD.I.ShowEnd(win, draw);
    }

    public void SetPaused(bool p)
    {
        if (Ended) return;
        Paused = p; Time.timeScale = p ? 0f : 1f; AudioListener.pause = p;
        HUD.I.ShowPause(p);
    }

    void OnApplicationPause(bool pause) { if (pause && Started && !Ended && !Paused) SetPaused(true); }
    void OnDestroy() { AudioListener.pause = false; Time.timeScale = 1; }
}
