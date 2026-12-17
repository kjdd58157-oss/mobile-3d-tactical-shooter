using System.Collections.Generic;
using UnityEngine;

public enum Team { Blue, Red }

public abstract class Actor : MonoBehaviour
{
    public static readonly List<Actor> All = new List<Actor>();
    public Team team;
    public string displayName = "Asker";
    public float hp = 100, maxHp = 100;
    public bool alive = true;
    public float protectUntil;
    public int kills, deaths, headshots;
    public float lastDamageTime = -99;
    public float spottedUntil;
    public bool IsPlayer;
    public string lastWeaponName = "M4A1";

    public bool Protected => Time.time < protectUntil;
    public virtual Vector3 AimPoint => transform.position + Vector3.up * 1.25f;
    public virtual Vector3 HeadPoint => transform.position + Vector3.up * 1.65f;
    public virtual Vector3 Velocity => Vector3.zero;

    protected virtual void OnEnable() { if (!All.Contains(this)) All.Add(this); }
    protected virtual void OnDisable() { All.Remove(this); }

    public virtual bool TakeDamage(float dmg, Actor attacker, bool head, Vector3 dir, string weapon)
    {
        if (!alive || Protected) return false;
        if (attacker != null && attacker.team == team && attacker != this) return false;
        hp -= dmg; lastDamageTime = Time.time;
        OnDamaged(attacker, dmg, dir);
        if (hp <= 0)
        {
            hp = 0; alive = false; deaths++;
            if (attacker != null && head) attacker.headshots++;
            OnDied(attacker, dir);
            if (MatchManager.I != null) MatchManager.I.ReportKill(attacker, this, head, weapon);
        }
        return true;
    }

    protected virtual void OnDamaged(Actor attacker, float dmg, Vector3 dir) { }
    protected abstract void OnDied(Actor killer, Vector3 dir);
    public abstract void Respawn(Vector3 pos, Quaternion rot);
}

public class HitZone : MonoBehaviour
{
    public Actor owner;
    public bool head;
}
