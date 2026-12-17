using System.Collections.Generic;
using UnityEngine;

public class FX : MonoBehaviour
{
    static FX _i;
    public static FX I { get { if (_i == null) { var go = new GameObject("FX"); _i = go.AddComponent<FX>(); _i.Init(); } return _i; } }

    ParticleSystem sparks, dust, blood, embers;
    readonly List<TracerObj> tracers = new List<TracerObj>();

    class TracerObj { public LineRenderer lr; public Vector3 a, b, dir; public float len, traveled, total; public bool active; }

    void Init()
    {
        var A = GameAssets.I;
        sparks = MakePS("Sparks", A.sparkMat, true, 1.4f, 600);
        dust = MakePS("Dust", A.smokeMat, false, -0.05f, 300);
        blood = MakePS("Blood", A.bloodMat, false, 0.6f, 300);
        embers = MakePS("Glow", A.glowMat, false, 0f, 200);
    }

    ParticleSystem MakePS(string name, Material m, bool stretch, float gravity, int max)
    {
        var go = new GameObject(name); go.transform.SetParent(transform, false);
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main; main.playOnAwake = false; main.loop = true; main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = max; main.gravityModifier = gravity; main.startLifetime = 0.5f; main.startSpeed = 0f; main.duration = 1f;
        var em = ps.emission; em.enabled = false;
        var sh = ps.shape; sh.enabled = false;
        var col = ps.colorOverLifetime; col.enabled = true;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) }, new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(0.8f, 0.4f), new GradientAlphaKey(0, 1) });
        col.color = g;
        var sz = ps.sizeOverLifetime; sz.enabled = true;
        sz.size = new ParticleSystem.MinMaxCurve(1f, stretch ? AnimationCurve.Linear(0, 1, 1, 0.3f) : AnimationCurve.EaseInOut(0, 0.5f, 1, 1.6f));
        var r = go.GetComponent<ParticleSystemRenderer>();
        r.sharedMaterial = m; r.renderMode = stretch ? ParticleSystemRenderMode.Stretch : ParticleSystemRenderMode.Billboard;
        r.velocityScale = 0.025f; r.lengthScale = 1.2f; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
        r.minParticleSize = 0f; r.maxParticleSize = 2f;
        ps.Play();
        return ps;
    }

    public void Impact(Vector3 p, Vector3 n, bool flesh)
    {
        var ep = new ParticleSystem.EmitParams();
        if (flesh)
        {
            for (int i = 0; i < 6; i++)
            {
                ep.position = p; ep.velocity = (n * 0.8f + Random.insideUnitSphere * 0.9f);
                ep.startLifetime = Random.Range(0.25f, 0.45f); ep.startSize = Random.Range(0.12f, 0.28f);
                ep.startColor = new Color(0.55f, 0.04f, 0.03f, 0.9f); blood.Emit(ep, 1);
            }
            return;
        }
        int ns = Random.Range(7, 13);
        for (int i = 0; i < ns; i++)
        {
            var v = (n + Random.insideUnitSphere * 0.85f).normalized * Random.Range(3f, 9f);
            ep.position = p + n * 0.02f; ep.velocity = v; ep.startLifetime = Random.Range(0.15f, 0.45f);
            ep.startSize = Random.Range(0.012f, 0.03f); ep.startColor = new Color(1f, Random.Range(0.6f, 0.85f), 0.35f, 1f);
            sparks.Emit(ep, 1);
        }
        for (int i = 0; i < 3; i++)
        {
            ep.position = p + n * 0.05f; ep.velocity = n * Random.Range(0.4f, 1.1f) + Random.insideUnitSphere * 0.3f;
            ep.startLifetime = Random.Range(0.7f, 1.3f); ep.startSize = Random.Range(0.25f, 0.5f);
            ep.startColor = new Color(0.62f, 0.56f, 0.48f, 0.55f); ep.rotation = Random.Range(0, 360f);
            dust.Emit(ep, 1);
        }
        ep.position = p + n * 0.03f; ep.velocity = Vector3.zero; ep.startLifetime = 0.08f; ep.startSize = 0.35f; ep.startColor = new Color(1f, 0.75f, 0.4f, 1f);
        embers.Emit(ep, 1);
    }

    public void Tracer(Vector3 a, Vector3 b, float width = 0.022f)
    {
        TracerObj t = null;
        foreach (var x in tracers) if (!x.active) { t = x; break; }
        if (t == null)
        {
            var go = new GameObject("Tracer"); go.transform.SetParent(transform, false);
            var lr = go.AddComponent<LineRenderer>();
            lr.sharedMaterial = GameAssets.I.tracerMat; lr.positionCount = 2; lr.textureMode = LineTextureMode.Stretch;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; lr.receiveShadows = false; lr.alignment = LineAlignment.View;
            lr.numCapVertices = 0; lr.useWorldSpace = true;
            t = new TracerObj { lr = lr }; tracers.Add(t);
        }
        t.a = a; t.b = b; t.total = Vector3.Distance(a, b); t.dir = (b - a) / Mathf.Max(0.001f, t.total);
        t.len = Mathf.Min(7f, t.total); t.traveled = Mathf.Min(1.5f, t.total * 0.2f); t.active = true;
        t.lr.startWidth = width * 0.4f; t.lr.endWidth = width; t.lr.enabled = true;
        UpdateTracer(t);
    }

    void UpdateTracer(TracerObj t)
    {
        float head = Mathf.Min(t.traveled, t.total);
        float tail = Mathf.Max(0, head - t.len);
        t.lr.SetPosition(0, t.a + t.dir * tail);
        t.lr.SetPosition(1, t.a + t.dir * head);
    }

    void Update()
    {
        float dt = Time.deltaTime;
        foreach (var t in tracers)
        {
            if (!t.active) continue;
            t.traveled += 420f * dt;
            if (t.traveled - t.len > t.total) { t.active = false; t.lr.enabled = false; continue; }
            UpdateTracer(t);
        }
    }
}

/// Muzzle flash: crossed additive quads + flash light, attached to a muzzle transform.
public class MuzzleFlash : MonoBehaviour
{
    Transform[] quads; Light light; float until; MeshRenderer[] rends;
    public float scale = 0.22f;

    public static MuzzleFlash Create(Transform muzzle, int layer, float scale, bool withLight)
    {
        var go = new GameObject("MuzzleFlash"); go.transform.SetParent(muzzle, false);
        go.layer = layer;
        var mf = go.AddComponent<MuzzleFlash>(); mf.scale = scale;
        var A = GameAssets.I;
        mf.quads = new Transform[3]; mf.rends = new MeshRenderer[3];
        for (int i = 0; i < 3; i++)
        {
            var q = new GameObject("q" + i); q.layer = layer; q.transform.SetParent(go.transform, false);
            q.AddComponent<MeshFilter>().sharedMesh = A.quad;
            var r = q.AddComponent<MeshRenderer>(); r.sharedMaterial = A.muzzleMat; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
            mf.quads[i] = q.transform; mf.rends[i] = r;
        }
        mf.quads[0].localRotation = Quaternion.identity; // facing forward (seen from behind)
        mf.quads[1].localRotation = Quaternion.Euler(0, 90, 0);
        mf.quads[2].localRotation = Quaternion.Euler(90, 0, 0);
        if (withLight)
        {
            var lgo = new GameObject("FlashLight"); lgo.transform.SetParent(go.transform, false); lgo.transform.localPosition = new Vector3(0, 0, 0.1f);
            mf.light = lgo.AddComponent<Light>(); mf.light.type = LightType.Point; mf.light.range = 10f; mf.light.intensity = 14f;
            mf.light.color = new Color(1f, 0.72f, 0.4f); mf.light.shadows = LightShadows.None; mf.light.enabled = false;
        }
        mf.Show(false);
        return mf;
    }

    void Show(bool on) { foreach (var r in rends) r.enabled = on; if (light) light.enabled = on; }

    public void Fire()
    {
        until = Time.time + 0.05f;
        float s = scale * Random.Range(0.8f, 1.25f);
        quads[0].localScale = Vector3.one * s * 1.1f;
        quads[0].localRotation = Quaternion.Euler(0, 0, Random.Range(0, 360f));
        quads[1].localScale = new Vector3(s * 2.2f, s, 1); quads[1].localPosition = new Vector3(0, 0, s * 0.8f);
        quads[2].localScale = new Vector3(s, s * 2.2f, 1); quads[2].localPosition = new Vector3(0, 0, s * 0.8f);
        Show(true);
    }

    void LateUpdate() { if (until > 0 && Time.time > until) { until = 0; Show(false); } }
}
