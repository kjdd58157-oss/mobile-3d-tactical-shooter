using UnityEngine;

public class PlayerWeapon : MonoBehaviour
{
    class VM
    {
        public WeaponDef def; public Transform root, model, muzzle; public int ammo, reserve; public MuzzleFlash flash;
        public Vector3 hipPos, adsPos; public Renderer[] rends;
    }
    PlayerController pc; VM[] vms = new VM[3]; public int cur;
    public WeaponDef Def => vms[cur].def;
    public int Ammo => vms[cur].ammo; public int Reserve => vms[cur].reserve;
    public bool Ads; public float AdsAmount; public bool Reloading => reloadT >= 0; public float ReloadProgress => reloadT < 0 ? 0 : reloadT / Def.reload;
    public bool Scoped => Def.scope && AdsAmount > 0.92f;
    public int scopeZoom; // AWM 0 = 4x, 1 = 8x
    public float Spread { get; private set; }
    public float MoveMult => cur == 2 ? 0.9f : 1f;
    float nextFire, reloadT = -1, switchT = 1, boltT = -1, bloom;
    bool magOutPlayed, magInPlayed, boltPlayed, triggerReleased = true;
    Vector3 kickPos, swayPos, bobPos; Vector3 kickRot, swayRot; float bobPhase;
    AudioSource srcA, srcB, srcMech; bool flip;

    public void Init(PlayerController owner)
    {
        pc = owner;
        srcA = gameObject.AddComponent<AudioSource>(); srcB = gameObject.AddComponent<AudioSource>(); srcMech = gameObject.AddComponent<AudioSource>();
        foreach (var s in new[] { srcA, srcB, srcMech }) { s.playOnAwake = false; s.spatialBlend = 0; }
        for (int i = 0; i < 3; i++) vms[i] = BuildVM(WeaponDef.All[i]);
        cur = Mathf.Clamp(Settings.Weapon, 0, 2);
        for (int i = 0; i < 3; i++) vms[i].root.gameObject.SetActive(i == cur);
        switchT = 0.6f;
    }

    VM BuildVM(WeaponDef d)
    {
        var vm = new VM { def = d, ammo = d.mag, reserve = d.reserve };
        vm.root = new GameObject(d.name + "_VM").transform; vm.root.SetParent(transform, false);
        vm.model = PlaceModel(d, vm.root);
        var b = Combat.LocalBounds(vm.model, vm.root);
        vm.muzzle = new GameObject("Muzzle").transform; vm.muzzle.SetParent(vm.root, false);
        vm.muzzle.localPosition = new Vector3(0, -d.muzzleY * b.size.y, b.max.z + 0.01f);
        Combat.SetLayerRecursive(vm.root.gameObject, Combat.ViewmodelLayer);
        vm.rends = vm.root.GetComponentsInChildren<Renderer>();
        foreach (var r in vm.rends) { r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = true; }
        vm.flash = MuzzleFlash.Create(vm.muzzle, Combat.ViewmodelLayer, d.id == WeaponId.AWM ? 0.2f : 0.13f, true);
        vm.hipPos = new Vector3(0.14f, -0.125f, 0.40f);
        vm.adsPos = new Vector3(0f, -0.034f, 0.26f);
        if (d.id == WeaponId.AWM) vm.hipPos = new Vector3(0.15f, -0.135f, 0.46f);
        return vm;
    }

    public static Transform PlaceModel(WeaponDef d, Transform root)
    {
        var orient = new GameObject("Orient").transform; orient.SetParent(root, false);
        var model = Instantiate(d.Prefab, orient).transform;
        model.localPosition = Vector3.zero; model.localRotation = Quaternion.Euler(d.modelEuler) * d.Prefab.transform.localRotation; model.localScale = d.Prefab.transform.localScale;
        var b = Combat.LocalBounds(model, orient);
        float s = d.length / Mathf.Max(0.001f, b.size.z);
        orient.localScale = Vector3.one * s;
        b = Combat.LocalBounds(model, root);
        // top of the weapon at y=0, centred on x, rear ~36% behind the grip origin
        orient.localPosition = new Vector3(-b.center.x, -b.max.y, -(b.min.z + d.length * 0.30f));
        return model;
    }

    public void OnRespawn()
    {
        foreach (var v in vms) { v.ammo = v.def.mag; v.reserve = v.def.reserve; }
        reloadT = -1; boltT = -1; SetAds(false); switchT = 0.5f; gameObject.SetActive(true);
    }
    public void OnDeath() { SetAds(false); reloadT = -1; gameObject.SetActive(false); }

    public void SetAds(bool on) { Ads = on && !Reloading; }
    public void ToggleAds() { if (!pc.alive) return; if (Ads && Def.scope) { scopeZoom = 1 - scopeZoom; if (scopeZoom == 0) SetAds(false); return; } SetAds(!Ads); if (Ads && Def.scope) scopeZoom = 0; }

    public void Switch(int i)
    {
        if (i == cur || !pc.alive) return;
        vms[cur].root.gameObject.SetActive(false); cur = i; vms[cur].root.gameObject.SetActive(true);
        reloadT = -1; boltT = -1; switchT = 0; SetAds(false); Settings.Weapon = i;
        pc.PlayUI(GameAssets.I.magIn, 0.6f);
    }
    public void Next() { Switch((cur + 1) % 3); }

    public void Reload()
    {
        var v = vms[cur];
        if (Reloading || v.ammo >= v.def.mag || v.reserve <= 0 || !pc.alive) return;
        reloadT = 0; magOutPlayed = magInPlayed = boltPlayed = false; SetAds(false);
    }

    void Update()
    {
        var mm = MatchManager.I;
        if (mm != null && mm.Paused) return;
        float dt = Time.deltaTime; var v = vms[cur]; var d = v.def;
        bool canAct = pc.alive && (mm == null || (mm.Started && !mm.Ended));
        switchT += dt;

        // reload timeline
        if (reloadT >= 0)
        {
            reloadT += dt; float k = reloadT / d.reload;
            if (!magOutPlayed && k > 0.12f) { magOutPlayed = true; srcMech.PlayOneShot(GameAssets.I.magOut, 0.9f); }
            if (!magInPlayed && k > 0.62f) { magInPlayed = true; srcMech.PlayOneShot(GameAssets.I.magIn, 0.9f); }
            if (!boltPlayed && k > 0.85f) { boltPlayed = true; srcMech.PlayOneShot(GameAssets.I.bolt, 0.8f); }
            if (k >= 1f) { int need = d.mag - v.ammo; int take = Mathf.Min(need, v.reserve); v.ammo += take; v.reserve -= take; reloadT = -1; }
        }
        if (boltT >= 0)
        {
            boltT += dt;
            if (!boltPlayed && boltT > 0.35f) { boltPlayed = true; srcMech.PlayOneShot(GameAssets.I.bolt, 0.9f); }
            if (boltT >= d.bolt) boltT = -1;
        }

        // fire
        bool fire = TouchControls.Fire && canAct;
        if (!fire) triggerReleased = true;
        if (fire && switchT > 0.4f && reloadT < 0 && boltT < 0 && Time.time >= nextFire && (d.auto || triggerReleased))
        {
            if (v.ammo > 0) Shoot(v);
            else { triggerReleased = false; nextFire = Time.time + 0.3f; srcMech.PlayOneShot(GameAssets.I.emptyClick, 0.7f); if (v.reserve > 0) Reload(); }
        }
        if (v.ammo == 0 && v.reserve > 0 && reloadT < 0 && canAct && !fire) Reload();

        // ADS & fov
        AdsAmount = Mathf.MoveTowards(AdsAmount, Ads && switchT > 0.3f ? 1f : 0f, dt * (d.scope ? 4.5f : 6.5f));
        float adsFov = d.scope ? (scopeZoom == 0 ? d.adsFov : d.adsFov2) : d.adsFov;
        float targetFov = Mathf.Lerp(PlayerController.BaseFov, adsFov, Smooth(AdsAmount));
        if (pc.sprinting) targetFov += 4f;
        pc.cam.fieldOfView = Mathf.Lerp(pc.cam.fieldOfView, targetFov, dt * 14f);
        bool hideVm = Scoped;
        foreach (var r in v.rends) r.enabled = !hideVm;

        // spread
        float move = pc.moveSpeed / 4.7f;
        float baseSpread = Mathf.Lerp(d.hipSpread, d.adsSpread, AdsAmount);
        bloom = Mathf.MoveTowards(bloom, 0, dt * 6f);
        Spread = baseSpread * (1f + move * 0.9f + (pc.grounded ? 0 : 2f)) * (pc.crouching ? 0.75f : 1f) + bloom;

        // procedural viewmodel motion
        Vector2 look = TouchControls.Look * (180f / Mathf.Max(400, Screen.height));
        Vector3 swayTarget = new Vector3(-look.y * 1.6f, look.x * 1.6f, -look.x * 1.2f) * (1f - AdsAmount * 0.8f);
        swayTarget = Vector3.ClampMagnitude(swayTarget, 5f);
        swayRot = Vector3.Lerp(swayRot, swayTarget, dt * 10f);
        if (pc.grounded && pc.moveSpeed > 0.5f) bobPhase += dt * pc.moveSpeed * 2.1f;
        float bobAmt = Mathf.Clamp01(pc.moveSpeed / 4.7f) * (1f - AdsAmount * 0.85f);
        bobPos = new Vector3(Mathf.Sin(bobPhase) * 0.011f, -Mathf.Abs(Mathf.Cos(bobPhase)) * 0.009f, 0) * bobAmt;
        kickPos = Vector3.Lerp(kickPos, Vector3.zero, dt * 14f);
        kickRot = Vector3.Lerp(kickRot, Vector3.zero, dt * 12f);

        Vector3 pos = Vector3.Lerp(v.hipPos, v.adsPos, Smooth(AdsAmount)) + bobPos + kickPos;
        Vector3 rot = swayRot + kickRot;
        if (pc.sprinting) { pos += new Vector3(-0.04f, -0.04f, -0.03f); rot += new Vector3(14f, -28f, 8f); }
        if (switchT < 0.4f) { float k = 1f - Smooth(switchT / 0.4f); pos += new Vector3(0, -0.25f * k, 0); rot += new Vector3(35f * k, 0, 0); }
        if (reloadT >= 0) { float k = Mathf.Sin(Mathf.Clamp01(reloadT / d.reload) * Mathf.PI); pos += new Vector3(-0.03f * k, -0.08f * k, 0); rot += new Vector3(12f * k, -8f * k, 28f * k); }
        if (boltT >= 0) { float k = Mathf.Sin(Mathf.Clamp01(boltT / d.bolt) * Mathf.PI); rot += new Vector3(6f * k, 0, 14f * k); pos += new Vector3(0, -0.02f * k, 0); }
        v.root.localPosition = pos;
        v.root.localRotation = Quaternion.Euler(rot);
        // keep the overlay camera's fov in step with ads so the gun stays planted
        pc.vmCam.fieldOfView = Mathf.Lerp(52f, 40f, AdsAmount);
    }

    static float Smooth(float x) { x = Mathf.Clamp01(x); return x * x * (3 - 2 * x); }

    void Shoot(VM v)
    {
        var d = v.def;
        v.ammo--; nextFire = Time.time + 60f / d.rpm; triggerReleased = false;
        var cam = pc.cam.transform;
        Vector3 dir = Combat.Spread(cam.forward, Spread);
        var res = Combat.Trace(cam.position, dir, 250f, pc);
        // tracer from the visible muzzle (hip) or just under the crosshair (ads)
        Vector3 from = AdsAmount > 0.5f ? cam.position + cam.forward * 0.8f - cam.up * 0.06f : MuzzleWorld(v);
        if (!(d.scope && AdsAmount > 0.9f)) FX.I.Tracer(from, res.point, d.id == WeaponId.AWM ? 0.045f : 0.026f);
        v.flash.Fire();
        var src = flip ? srcA : srcB; flip = !flip;
        src.pitch = Random.Range(0.95f, 1.05f); src.PlayOneShot(d.Shot, 0.95f);
        float adsK = Mathf.Lerp(1f, 0.65f, AdsAmount) * (pc.crouching ? 0.8f : 1f);
        pc.AddRecoil(d.recoilPitch * adsK * Random.Range(0.85f, 1.15f), Random.Range(-d.recoilYaw, d.recoilYaw) * adsK);
        bloom = Mathf.Min(bloom + (d.auto ? 0.35f : 2f) * (1f - AdsAmount * 0.6f), 4f);
        kickPos += new Vector3(0, 0.004f, d.id == WeaponId.AWM ? -0.09f : -0.04f);
        kickRot += new Vector3(d.id == WeaponId.AWM ? -9f : -3.2f, Random.Range(-0.8f, 0.8f), Random.Range(-1.5f, 1.5f));
        if (d.id == WeaponId.AWM) { boltT = 0; boltPlayed = false; }
        if (res.hit && !res.friendly)
        {
            if (res.victim != null)
            {
                float dmg = d.damage * (res.head ? d.headMult : 1f);
                bool wasAlive = res.victim.alive;
                if (res.victim.TakeDamage(dmg, pc, res.head, dir, d.name))
                {
                    bool killed = wasAlive && !res.victim.alive;
                    FX.I.Impact(res.point, -dir, true);
                    if (HUD.I != null) HUD.I.OnHit(res.point, dmg, res.head, killed);
                    pc.PlayUI(res.head ? GameAssets.I.hitHead : GameAssets.I.hitBody, 0.75f);
                }
            }
            else FX.I.Impact(res.point, res.normal, false);
        }
    }

    Vector3 MuzzleWorld(VM v)
    {
        // convert the viewmodel muzzle (drawn with the overlay camera's fov) into the main camera's view
        var vmc = pc.vmCam; var mc = pc.cam;
        Vector3 vp = vmc.WorldToViewportPoint(v.muzzle.position);
        return mc.ViewportToWorldPoint(new Vector3(vp.x, vp.y, Mathf.Max(0.3f, vp.z)));
    }
}
