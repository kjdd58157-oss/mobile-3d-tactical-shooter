using UnityEngine;
using UnityEngine.Rendering.Universal;

public class PlayerController : Actor
{
    public static PlayerController I;
    public Transform pivot; public Camera cam, vmCam; public PlayerWeapon weapon;
    CharacterController cc; AudioSource stepSrc, uiSrc;
    float yaw, pitch; Vector3 vel; public bool crouching, grounded = true, sprinting;
    float camH = 1.62f, stepDist; public float recoilPitch, moveSpeed;
    public Actor lastAttacker; public float deathTime;
    Vector3 deathCamFrom;
    public const float BaseFov = 62f;
    public override Vector3 Velocity => cc != null ? cc.velocity : Vector3.zero;
    public override Vector3 AimPoint => transform.position + Vector3.up * (crouching ? 0.85f : 1.25f);
    public override Vector3 HeadPoint => pivot.position;

    public static PlayerController Create(Vector3 pos, Quaternion rot)
    {
        var go = new GameObject("Player"); go.layer = Combat.ActorLayer;
        go.transform.SetPositionAndRotation(pos, rot);
        var cc = go.AddComponent<CharacterController>(); cc.height = 1.8f; cc.radius = 0.36f; cc.center = new Vector3(0, 0.9f, 0); cc.stepOffset = 0.45f; cc.slopeLimit = 50; cc.skinWidth = 0.04f;
        var pc = go.AddComponent<PlayerController>();
        pc.cc = cc; pc.team = Team.Blue; pc.displayName = "Sen"; pc.IsPlayer = true;
        go.AddComponent<HitZone>().owner = pc;
        pc.pivot = new GameObject("Pivot").transform; pc.pivot.SetParent(go.transform, false); pc.pivot.localPosition = new Vector3(0, 1.62f, 0);
        var head = new GameObject("HeadZone"); head.layer = Combat.ActorLayer; head.transform.SetParent(pc.pivot, false); head.transform.localPosition = new Vector3(0, 0.02f, 0);
        var hs = head.AddComponent<SphereCollider>(); hs.isTrigger = true; hs.radius = 0.16f; var hz = head.AddComponent<HitZone>(); hz.owner = pc; hz.head = true;

        var camGo = new GameObject("MainCamera"); camGo.tag = "MainCamera"; camGo.transform.SetParent(pc.pivot, false);
        pc.cam = camGo.AddComponent<Camera>(); pc.cam.fieldOfView = BaseFov; pc.cam.nearClipPlane = 0.05f; pc.cam.farClipPlane = 220f;
        pc.cam.cullingMask = ~(1 << Combat.ViewmodelLayer);
        camGo.AddComponent<AudioListener>();
        var data = pc.cam.GetUniversalAdditionalCameraData(); data.renderPostProcessing = true; data.renderShadows = true; data.antialiasing = AntialiasingMode.None;

        var vmGo = new GameObject("ViewmodelCamera"); vmGo.transform.SetParent(camGo.transform, false);
        pc.vmCam = vmGo.AddComponent<Camera>(); pc.vmCam.fieldOfView = 52f; pc.vmCam.nearClipPlane = 0.01f; pc.vmCam.farClipPlane = 6f;
        pc.vmCam.cullingMask = 1 << Combat.ViewmodelLayer; pc.vmCam.clearFlags = CameraClearFlags.Depth;
        var vd = pc.vmCam.GetUniversalAdditionalCameraData(); vd.renderType = CameraRenderType.Overlay; vd.renderShadows = false; vd.renderPostProcessing = true;
        data.cameraStack.Add(pc.vmCam);

        pc.stepSrc = go.AddComponent<AudioSource>(); pc.stepSrc.playOnAwake = false; pc.stepSrc.spatialBlend = 0; pc.stepSrc.volume = 0.5f;
        pc.uiSrc = camGo.AddComponent<AudioSource>(); pc.uiSrc.playOnAwake = false; pc.uiSrc.spatialBlend = 0;
        var amb = camGo.AddComponent<AudioSource>(); amb.clip = GameAssets.I.ambient; amb.loop = true; amb.volume = 0.32f; amb.spatialBlend = 0; amb.Play();

        var wgo = new GameObject("Weapon"); wgo.transform.SetParent(camGo.transform, false);
        pc.weapon = wgo.AddComponent<PlayerWeapon>(); pc.weapon.Init(pc);
        pc.yaw = rot.eulerAngles.y;
        I = pc;
        return pc;
    }

    public void PlayUI(AudioClip c, float v = 1f) { if (c) uiSrc.PlayOneShot(c, v); }

    public void AddRecoil(float p, float y) { recoilPitch += p; yaw += y; }
    public void ToggleCrouch() { if (!alive) return; crouching = !crouching; }
    bool jumpReq;
    public void Jump() { jumpReq = true; }

    public override void Respawn(Vector3 pos, Quaternion rot)
    {
        cc.enabled = false; transform.SetPositionAndRotation(pos, Quaternion.Euler(0, rot.eulerAngles.y, 0)); cc.enabled = true;
        yaw = rot.eulerAngles.y; pitch = 0; recoilPitch = 0; vel = Vector3.zero; crouching = false;
        hp = maxHp; alive = true; protectUntil = Time.time + 2.5f;
        pivot.localPosition = new Vector3(0, 1.62f, 0); pivot.localRotation = Quaternion.identity; cam.transform.localPosition = Vector3.zero; cam.transform.localRotation = Quaternion.identity;
        weapon.OnRespawn();
    }

    protected override void OnDamaged(Actor attacker, float dmg, Vector3 dir)
    {
        lastAttacker = attacker;
        if (HUD.I != null) HUD.I.OnPlayerDamaged(attacker, dmg);
    }

    protected override void OnDied(Actor killer, Vector3 dir)
    {
        deathTime = Time.time; lastAttacker = killer; weapon.OnDeath();
        deathCamFrom = pivot.position;
    }

    Actor assistTarget;
    void FindAssist()
    {
        assistTarget = null; if (!Settings.AimAssist) return;
        float best = 0.075f * Screen.height;
        Vector2 c = new Vector2(Screen.width / 2f, Screen.height / 2f);
        foreach (var a in Actor.All)
        {
            if (a.team == team || !a.alive) continue;
            Vector3 sp = cam.WorldToScreenPoint(a.AimPoint);
            if (sp.z <= 0 || sp.z > 70f) continue;
            float d = Vector2.Distance(sp, c);
            if (d < best && Combat.LineOfSight(cam.transform.position, a.AimPoint)) { best = d; assistTarget = a; }
        }
    }

    void Update()
    {
        var mm = MatchManager.I;
        if (mm != null && (mm.Paused)) return;
        float dt = Time.deltaTime;
        if (!alive)
        {
            float k = Mathf.Clamp01((Time.time - deathTime) / 1.2f);
            Vector3 lookAt = lastAttacker != null ? lastAttacker.AimPoint : transform.position + transform.forward * 5;
            pivot.position = Vector3.Lerp(deathCamFrom, transform.position + Vector3.up * 0.4f - transform.forward * 0.3f, k);
            pivot.rotation = Quaternion.Slerp(pivot.rotation, Quaternion.LookRotation(lookAt - pivot.position) * Quaternion.Euler(0, 0, 18f * k), dt * 3f);
            return;
        }
        if (mm != null && (mm.Ended || !mm.Started)) { vel = Vector3.zero; ApplyView(); return; }

        // ---- look
        float fovScale = cam.fieldOfView / BaseFov;
        float sens = Settings.Sensitivity * (weapon.AdsAmount > 0.5f ? Settings.AdsSensitivity * Mathf.Lerp(1f, fovScale, 0.85f) : 1f);
        Vector2 look = TouchControls.Look * (180f / Mathf.Max(400, Screen.height)) * 0.62f * sens;
        FindAssist();
        if (assistTarget != null)
        {
            look *= 0.62f; // friction near targets
            bool active = TouchControls.Move.sqrMagnitude > 0.05f || look.sqrMagnitude > 0.0001f || TouchControls.Fire;
            if (active)
            {
                Vector3 to = assistTarget.AimPoint - cam.transform.position;
                float wantYaw = Quaternion.LookRotation(to).eulerAngles.y;
                float wantPitch = -Mathf.Atan2(to.y, new Vector2(to.x, to.z).magnitude) * Mathf.Rad2Deg;
                float pull = 7f * dt * (TouchControls.Fire ? 1.4f : 1f);
                yaw = Mathf.MoveTowardsAngle(yaw, wantYaw, pull);
                pitch = Mathf.MoveTowards(pitch, wantPitch + recoilPitch, pull * 0.6f);
            }
        }
        yaw += look.x; pitch = Mathf.Clamp(pitch - look.y, -80f, 80f);
        recoilPitch = Mathf.Lerp(recoilPitch, 0, dt * (TouchControls.Fire ? 2.5f : 7f));

        // ---- move
        Vector2 m = TouchControls.Move;
        sprinting = TouchControls.Sprint && !crouching && weapon.AdsAmount < 0.3f && !TouchControls.Fire && m.y > 0.4f;
        if (sprinting && weapon.Ads) weapon.SetAds(false);
        float spd = crouching ? 2.5f : sprinting ? 6.9f : 4.7f;
        spd *= Mathf.Lerp(1f, 0.55f, weapon.AdsAmount) * weapon.MoveMult;
        Vector3 wish = transform.right * m.x + transform.forward * (sprinting ? 1f : m.y);
        if (wish.sqrMagnitude > 1f) wish.Normalize();
        Vector3 h = Vector3.MoveTowards(new Vector3(vel.x, 0, vel.z), wish * spd, (grounded ? 38f : 7f) * dt);
        vel.x = h.x; vel.z = h.z;
        if (grounded && vel.y < 0) vel.y = -2f;
        vel.y -= 22f * dt;
        if (jumpReq) { jumpReq = false; if (grounded) { if (crouching) crouching = false; else vel.y = 6.8f; } }
        cc.Move(vel * dt);
        grounded = cc.isGrounded;
        moveSpeed = h.magnitude;

        float targetH = crouching ? 1.2f : 1.8f;
        cc.height = Mathf.Lerp(cc.height, targetH, dt * 12f); cc.center = new Vector3(0, cc.height / 2f, 0);
        camH = Mathf.Lerp(camH, crouching ? 1.08f : 1.62f, dt * 12f);

        if (grounded && moveSpeed > 1.4f)
        {
            stepDist += moveSpeed * dt;
            if (stepDist > (sprinting ? 2.2f : 2.6f))
            {
                stepDist = 0; var fs = GameAssets.I.footsteps;
                stepSrc.pitch = Random.Range(0.9f, 1.1f); stepSrc.PlayOneShot(fs[Random.Range(0, fs.Length)], crouching ? 0.22f : 0.5f);
            }
        }
        if (Time.time - lastDamageTime > 5f && hp < maxHp) hp = Mathf.Min(maxHp, hp + 14f * dt);
        if (transform.position.y < -10f) TakeDamage(999, null, false, Vector3.down, "");
        ApplyView();
    }

    void ApplyView()
    {
        transform.rotation = Quaternion.Euler(0, yaw, 0);
        pivot.localPosition = new Vector3(0, camH, 0);
        pivot.localRotation = Quaternion.Euler(pitch - recoilPitch, 0, 0);
    }
}
