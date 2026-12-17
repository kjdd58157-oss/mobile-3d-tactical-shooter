using UnityEngine;
using UnityEngine.AI;

/// Cover-aware TDM bot: patrol / engage (strafe + burst fire) / hunt last known / retreat to cover.
public class BotAI : Actor
{
    enum State { Patrol, Engage, Hunt, Retreat }
    NavMeshAgent agent; public SoldierVisual vis; AudioSource src, stepSrc; WeaponDef def;
    Actor target; bool canSee; float seenSince, lastSeen; Vector3 lastKnown;
    float nextThink, nextFire, reactionUntil, strafeUntil, retreatUntil, crouchUntil; int burstLeft;
    State state; float yaw; float stepDist; float skill;
    CapsuleCollider body; Transform headZone;
    public override Vector3 Velocity => agent != null && agent.enabled ? agent.velocity : Vector3.zero;
    public override Vector3 HeadPoint => headZone ? headZone.position : base.HeadPoint;
    public override Vector3 AimPoint => transform.position + Vector3.up * (vis != null && vis.crouch > 0.5f ? 0.85f : 1.25f);

    public void Init(Team t, string name, WeaponId w, float skillLevel)
    {
        team = t; displayName = name; def = WeaponDef.All[(int)w]; lastWeaponName = def.name; skill = skillLevel;
        gameObject.layer = Combat.ActorLayer;
        agent = gameObject.AddComponent<NavMeshAgent>();
        agent.radius = 0.38f; agent.height = 1.8f; agent.speed = 4.2f; agent.acceleration = 20f; agent.angularSpeed = 0; agent.updateRotation = false;
        agent.stoppingDistance = 0.3f; agent.autoBraking = true; agent.obstacleAvoidanceType = ObstacleAvoidanceType.LowQualityObstacleAvoidance;
        var vgo = new GameObject("Visual"); vgo.transform.SetParent(transform, false);
        vis = vgo.AddComponent<SoldierVisual>(); vis.Setup(t, true);
        body = gameObject.AddComponent<CapsuleCollider>(); body.isTrigger = true; body.radius = 0.36f; body.height = 1.75f; body.center = new Vector3(0, 0.88f, 0);
        gameObject.AddComponent<HitZone>().owner = this;
        var h = new GameObject("HeadZone"); h.layer = Combat.ActorLayer;
        h.transform.SetParent(vis.head != null ? vis.head : transform, false);
        var hs = vis.head != null ? vis.head.lossyScale.x : 1f;
        h.transform.localPosition = vis.head != null ? new Vector3(0, 0.09f, 0.02f) / hs : new Vector3(0, 1.65f, 0);
        var sc = h.AddComponent<SphereCollider>(); sc.isTrigger = true; sc.radius = 0.15f / hs;
        h.AddComponent<HitZone>().owner = this; h.GetComponent<HitZone>().head = true; headZone = h.transform;
        var rb = gameObject.AddComponent<Rigidbody>(); rb.isKinematic = true; rb.useGravity = false;
        src = gameObject.AddComponent<AudioSource>(); Setup3D(src, 90f, 1f);
        stepSrc = gameObject.AddComponent<AudioSource>(); Setup3D(stepSrc, 22f, 0.55f);
    }

    static void Setup3D(AudioSource s, float max, float vol)
    {
        s.playOnAwake = false; s.spatialBlend = 1f; s.rolloffMode = AudioRolloffMode.Logarithmic; s.minDistance = 3f; s.maxDistance = max; s.volume = vol; s.dopplerLevel = 0; s.spread = 30;
    }

    public override void Respawn(Vector3 pos, Quaternion rot)
    {
        if (NavMesh.SamplePosition(pos, out var hit, 3f, NavMesh.AllAreas)) pos = hit.position;
        transform.position = pos; transform.rotation = rot; yaw = rot.eulerAngles.y;
        agent.enabled = true; agent.Warp(pos); agent.isStopped = false;
        hp = maxHp; alive = true; protectUntil = Time.time + 2.5f; target = null; state = State.Patrol; burstLeft = 0;
        body.enabled = true; headZone.GetComponent<Collider>().enabled = true;
        vis.ResetPose(); vis.crouch = 0; PickPatrol();
    }

    protected override void OnDied(Actor killer, Vector3 dir)
    {
        if (agent.enabled) { agent.isStopped = true; agent.enabled = false; }
        body.enabled = false; headZone.GetComponent<Collider>().enabled = false;
        vis.Die(dir);
    }

    protected override void OnDamaged(Actor attacker, float dmg, Vector3 dir)
    {
        if (attacker == null) return;
        lastKnown = attacker.transform.position;
        if (target == null || !canSee) { target = attacker; state = State.Hunt; reactionUntil = Time.time + 0.25f; }
        if (hp < 35 && Random.value < 0.6f) { state = State.Retreat; retreatUntil = Time.time + 3.5f; FindCover(); }
        else if (Random.value < 0.35f) crouchUntil = Time.time + Random.Range(0.8f, 1.8f);
    }

    Vector3 Eye => transform.position + Vector3.up * (vis.crouch > 0.5f ? 1.05f : 1.6f);

    void Think()
    {
        // perception
        Actor best = null; float bestD = float.MaxValue;
        foreach (var a in Actor.All)
        {
            if (a.team == team || !a.alive) continue;
            Vector3 to = a.AimPoint - Eye; float d = to.magnitude;
            if (d > 60f) continue;
            float ang = Vector3.Angle(transform.forward, to);
            bool aware = ang < 75f || d < 9f || (Time.time - lastDamageTime < 1.5f) || a == target;
            if (!aware) continue;
            if (!Combat.LineOfSight(Eye, a.AimPoint) && !Combat.LineOfSight(Eye, a.HeadPoint)) continue;
            if (d < bestD) { bestD = d; best = a; }
        }
        bool wasSeeing = canSee;
        if (best != null)
        {
            if (best != target || !wasSeeing) { reactionUntil = Time.time + Mathf.Lerp(0.75f, 0.3f, skill) + Random.Range(0f, 0.25f); seenSince = Time.time; }
            target = best; canSee = true; lastSeen = Time.time; lastKnown = best.transform.position;
            best.spottedUntil = Time.time + 1.5f;
            if (state != State.Retreat || Time.time > retreatUntil) state = State.Engage;
        }
        else
        {
            canSee = false;
            if (target != null && (!target.alive || Time.time - lastSeen > 7f)) { target = null; state = State.Patrol; PickPatrol(); }
            else if (target != null && state == State.Engage) { state = State.Hunt; agent.SetDestination(lastKnown); }
        }

        if (!agent.enabled || !agent.isOnNavMesh) return;
        switch (state)
        {
            case State.Patrol:
                if (!agent.pathPending && agent.remainingDistance < 1.2f) PickPatrol();
                break;
            case State.Hunt:
                if (!agent.pathPending && agent.remainingDistance < 1.2f) { state = State.Patrol; target = null; PickPatrol(); }
                break;
            case State.Engage:
                if (Time.time > strafeUntil)
                {
                    strafeUntil = Time.time + Random.Range(0.9f, 2.0f);
                    Vector3 to = target.transform.position - transform.position; float d = to.magnitude;
                    Vector3 side = Vector3.Cross(Vector3.up, to.normalized) * (Random.value < 0.5f ? -1 : 1) * Random.Range(1.5f, 4f);
                    Vector3 fwd = d > 26f ? to.normalized * 5f : d < 8f ? -to.normalized * 3f : Vector3.zero;
                    if (NavMesh.SamplePosition(transform.position + side + fwd, out var h, 2.5f, NavMesh.AllAreas)) agent.SetDestination(h.position);
                    if (Random.value < 0.22f) crouchUntil = Time.time + Random.Range(1f, 2.2f);
                }
                break;
            case State.Retreat:
                if (Time.time > retreatUntil) state = target != null ? State.Hunt : State.Patrol;
                break;
        }
    }

    void PickPatrol()
    {
        if (!agent.enabled || !agent.isOnNavMesh || MatchManager.I == null) return;
        agent.SetDestination(MatchManager.I.RandomPatrolPoint(team));
    }

    void FindCover()
    {
        if (target == null || !agent.enabled) return;
        Vector3 best = transform.position; float bestScore = -1;
        for (int i = 0; i < 14; i++)
        {
            Vector3 p = transform.position + Random.insideUnitSphere.WithY(0) * 12f;
            if (!NavMesh.SamplePosition(p, out var h, 2f, NavMesh.AllAreas) || h.position.y > 0.6f) continue;
            bool hidden = !Combat.LineOfSight(target.AimPoint, h.position + Vector3.up * 1.2f);
            float score = (hidden ? 10 : 0) - Vector3.Distance(h.position, transform.position) * 0.2f;
            if (score > bestScore) { bestScore = score; best = h.position; }
        }
        agent.SetDestination(best);
    }

    void Update()
    {
        var mm = MatchManager.I;
        if (!alive || mm == null || mm.Ended || !mm.Started) { if (agent != null && agent.enabled && alive) agent.isStopped = true; return; }
        if (agent.isStopped) agent.isStopped = false;
        if (Time.time > nextThink) { nextThink = Time.time + Random.Range(0.12f, 0.22f); Think(); }

        bool crouching = Time.time < crouchUntil;
        vis.crouch = Mathf.MoveTowards(vis.crouch, crouching ? 1 : 0, Time.deltaTime * 5f);
        float baseSpd = state == State.Engage ? 2.6f : state == State.Retreat ? 5.2f : 4.3f;
        agent.speed = baseSpd * (crouching ? 0.45f : 1f);
        body.height = Mathf.Lerp(1.75f, 1.15f, vis.crouch); body.center = new Vector3(0, body.height / 2, 0);

        Vector3 v = agent.velocity; v.y = 0;
        Vector3 face = (target != null && canSee) ? (target.transform.position - transform.position) : (v.sqrMagnitude > 0.2f ? v : transform.forward);
        face.y = 0;
        if (face.sqrMagnitude > 0.01f)
        {
            float want = Quaternion.LookRotation(face).eulerAngles.y;
            yaw = Mathf.MoveTowardsAngle(yaw, want, 540f * Time.deltaTime);
            transform.rotation = Quaternion.Euler(0, yaw, 0);
        }
        vis.speed = v.magnitude; vis.combat = target != null;
        if (target != null && canSee)
        {
            Vector3 to = target.AimPoint - Eye;
            vis.aimPitch = Mathf.Lerp(vis.aimPitch, Mathf.Atan2(to.y, new Vector2(to.x, to.z).magnitude) * Mathf.Rad2Deg, Time.deltaTime * 8f);
        }
        else vis.aimPitch = Mathf.Lerp(vis.aimPitch, 0, Time.deltaTime * 4f);

        // footsteps
        if (v.magnitude > 1.5f) { stepDist += v.magnitude * Time.deltaTime; if (stepDist > 2.4f) { stepDist = 0; var fs = GameAssets.I.footsteps; stepSrc.pitch = Random.Range(0.9f, 1.1f); stepSrc.PlayOneShot(fs[Random.Range(0, fs.Length)], crouching ? 0.25f : 0.7f); } }

        // shooting
        if (target != null && canSee && target.alive && Time.time > reactionUntil && Time.time >= nextFire && Mathf.Abs(Mathf.DeltaAngle(yaw, Quaternion.LookRotation((target.transform.position - transform.position).WithY(0.001f)).eulerAngles.y)) < 20f)
        {
            if (burstLeft > 0) { Shoot(); burstLeft--; nextFire = Time.time + 60f / def.rpm * Random.Range(1.0f, 1.35f); }
            else { nextFire = Time.time + Random.Range(0.25f, 0.75f); burstLeft = Random.Range(3, 8); }
        }
    }

    void Shoot()
    {
        bool head = Random.value < 0.08f + 0.08f * skill;
        Vector3 aim = head ? target.HeadPoint : target.AimPoint;
        Vector3 origin = Eye; Vector3 dir = (aim - origin).normalized; float d = Vector3.Distance(aim, origin);
        float spread = 1.4f + d * 0.035f + (target.Velocity.magnitude > 1f ? 1.4f : 0) + (agent.velocity.magnitude > 1f ? 1.0f : 0);
        spread -= Mathf.Clamp01((Time.time - seenSince) / 2.5f) * 1.1f;
        spread *= Mathf.Lerp(1.35f, 0.8f, skill);
        if (target.IsPlayer) spread *= 1.15f;
        dir = Combat.Spread(dir, Mathf.Max(0.5f, spread));
        var res = Combat.Trace(origin, dir, 200f, this);
        Vector3 mpos = vis.muzzle != null ? vis.muzzle.position : origin;
        FX.I.Tracer(mpos, res.point, 0.03f);
        vis.flash.Fire();
        src.pitch = Random.Range(0.94f, 1.06f);
        float distToListener = Camera.main ? Vector3.Distance(Camera.main.transform.position, transform.position) : 10f;
        src.PlayOneShot(distToListener > 25f ? def.Far : def.Shot, 0.9f);
        spottedUntil = Time.time + 1.2f;
        if (res.hit && !res.friendly)
        {
            if (res.victim != null)
            {
                float dmg = def.damage * 0.72f * (res.head ? def.headMult : 1f);
                res.victim.TakeDamage(dmg, this, res.head, dir, def.name);
                FX.I.Impact(res.point, -dir, true);
            }
            else FX.I.Impact(res.point, res.normal, false);
        }
    }
}

public static class VecExt
{
    public static Vector3 WithY(this Vector3 v, float y) { v.y = y; return v; }
}
