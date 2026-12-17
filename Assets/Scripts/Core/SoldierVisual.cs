using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

/// Rigged S.W.A.T. operator: native idle/combat clips through a Playable mixer, plus a procedural locomotion/aim layer.
public class SoldierVisual : MonoBehaviour
{
    public Transform model, muzzle;
    public Transform hips, spine, spine1, spine2, neck, head, lUpLeg, rUpLeg, lLeg, rLeg, lFoot, rFoot, lArm, rArm;
    public float speed, crouch, aimPitch; public bool combat;
    public MuzzleFlash flash;
    PlayableGraph graph; AnimationMixerPlayable mixer; float combatW, phase;
    float deathT = -1; Vector3 deathAxis;
    Renderer[] rends;

    public void Setup(Team team, bool withMuzzleLight)
    {
        var A = GameAssets.I;
        model = Instantiate(A.soldierPrefab, transform).transform;
        model.localPosition = Vector3.zero; model.localRotation = Quaternion.identity;
        var animator = model.GetComponentInChildren<Animator>();
        if (animator == null) animator = model.gameObject.AddComponent<Animator>();
        animator.runtimeAnimatorController = null; animator.applyRootMotion = false; animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        graph = PlayableGraph.Create("soldier");
        graph.SetTimeUpdateMode(DirectorUpdateMode.GameTime);
        var output = AnimationPlayableOutput.Create(graph, "anim", animator);
        mixer = AnimationMixerPlayable.Create(graph, 2);
        var a = AnimationClipPlayable.Create(graph, A.idleClip);
        var b = AnimationClipPlayable.Create(graph, A.combatClip);
        graph.Connect(a, 0, mixer, 0); graph.Connect(b, 0, mixer, 1);
        mixer.SetInputWeight(0, 1); mixer.SetInputWeight(1, 0);
        a.SetTime(Random.Range(0f, 3f)); b.SetTime(Random.Range(0f, 2f));
        output.SetSourcePlayable(mixer);
        graph.Play();

        foreach (var t in model.GetComponentsInChildren<Transform>(true))
        {
            string n = t.name;
            if (!n.StartsWith("mixamorig")) { if (n == "SoldierMuzzle") muzzle = t; continue; }
            int c = n.IndexOf(':'); string s = c >= 0 ? n.Substring(c + 1) : n.Substring(9);
            int u = s.LastIndexOf('_'); if (u > 0) s = s.Substring(0, u);
            switch (s)
            {
                case "Hips": hips = t; break; case "Spine": spine = t; break; case "Spine1": spine1 = t; break; case "Spine2": spine2 = t; break;
                case "Neck": neck = t; break; case "Head": head = t; break;
                case "LeftUpLeg": lUpLeg = t; break; case "RightUpLeg": rUpLeg = t; break; case "LeftLeg": lLeg = t; break; case "RightLeg": rLeg = t; break;
                case "LeftFoot": lFoot = t; break; case "RightFoot": rFoot = t; break; case "LeftArm": lArm = t; break; case "RightArm": rArm = t; break;
            }
        }
        if (muzzle == null) { muzzle = new GameObject("SoldierMuzzle").transform; muzzle.SetParent(rArm ? rArm : model, false); }
        flash = MuzzleFlash.Create(muzzle, 0, 0.3f, withMuzzleLight);

        // team accents: emissive armbands + helmet strip
        var acc = team == Team.Blue ? A.blueAccent : A.redAccent;
        if (lArm) Accent(lArm, PrimitiveType.Cylinder, new Vector3(0.13f, 0.025f, 0.13f), new Vector3(0, 0.12f, 0), acc);
        if (rArm) Accent(rArm, PrimitiveType.Cylinder, new Vector3(0.13f, 0.025f, 0.13f), new Vector3(0, 0.12f, 0), acc);
        if (head) Accent(head, PrimitiveType.Cube, new Vector3(0.2f, 0.025f, 0.05f), new Vector3(0, 0.2f, 0.06f), acc);
        if (spine2) Accent(spine2, PrimitiveType.Cube, new Vector3(0.16f, 0.05f, 0.02f), new Vector3(0, 0.12f, -0.16f), acc);
        rends = model.GetComponentsInChildren<Renderer>();
        foreach (var r in rends) { r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On; if (r is SkinnedMeshRenderer smr) smr.updateWhenOffscreen = false; }
    }

    static void Accent(Transform bone, PrimitiveType type, Vector3 worldSize, Vector3 localOffsetWorld, Material m)
    {
        var go = GameObject.CreatePrimitive(type);
        Destroy(go.GetComponent<Collider>());
        go.GetComponent<Renderer>().sharedMaterial = m;
        go.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        go.transform.SetParent(bone, false);
        var ls = bone.lossyScale; float s = Mathf.Max(0.0001f, ls.x);
        go.transform.localScale = worldSize / s;
        go.transform.localPosition = localOffsetWorld / s;
    }

    public void SetVisible(bool v) { if (rends != null) foreach (var r in rends) r.enabled = v; }

    public void Die(Vector3 dir)
    {
        deathT = 0;
        var flat = Vector3.ProjectOnPlane(dir, Vector3.up); if (flat.sqrMagnitude < 0.01f) flat = -transform.forward;
        deathAxis = Vector3.Cross(Vector3.up, flat.normalized);
    }

    public void ResetPose() { deathT = -1; model.localPosition = Vector3.zero; model.localRotation = Quaternion.identity; SetVisible(true); }

    void Update()
    {
        if (deathT >= 0)
        {
            deathT += Time.deltaTime;
            float k = Mathf.Clamp01(deathT / 0.55f); k = 1 - (1 - k) * (1 - k);
            model.rotation = Quaternion.AngleAxis(88f * k, deathAxis) * transform.rotation;
            model.position = transform.position + Vector3.up * (0.12f * Mathf.Sin(k * Mathf.PI)) - Vector3.up * Mathf.Max(0, deathT - 2.5f) * 0.3f;
        }
        combatW = Mathf.MoveTowards(combatW, combat ? 1 : 0, Time.deltaTime * 3f);
        if (mixer.IsValid()) { mixer.SetInputWeight(0, 1 - combatW); mixer.SetInputWeight(1, combatW); }
    }

    void Rot(Transform b, Vector3 axis, float rad) { if (b) b.rotation = Quaternion.AngleAxis(rad * Mathf.Rad2Deg, axis) * b.rotation; }

    void LateUpdate()
    {
        if (deathT >= 0 || hips == null) return;
        var right = transform.right;
        float moveAmt = Mathf.Clamp01(speed / 3.5f);
        phase += Time.deltaTime * (5.5f + speed * 1.6f);
        float sw = Mathf.Sin(phase) * 0.62f * moveAmt;
        float cr = crouch;
        Rot(lUpLeg, right, -sw - cr * 1.25f);
        Rot(rUpLeg, right, sw - cr * 1.25f);
        Rot(lLeg, right, Mathf.Max(0, Mathf.Sin(phase + 1.1f)) * 1.0f * moveAmt + cr * 2.1f);
        Rot(rLeg, right, Mathf.Max(0, Mathf.Sin(phase + Mathf.PI + 1.1f)) * 1.0f * moveAmt + cr * 2.1f);
        Rot(lFoot, right, -cr * 0.75f); Rot(rFoot, right, -cr * 0.75f);
        if (cr > 0.01f) hips.position -= Vector3.up * cr * 0.42f;
        float ap = -aimPitch * Mathf.Deg2Rad;
        Rot(spine, right, 0.12f * moveAmt + ap * 0.5f + cr * 0.25f);
        Rot(spine1, right, ap * 0.5f);
    }

    void OnDestroy() { if (graph.IsValid()) graph.Destroy(); }
}
