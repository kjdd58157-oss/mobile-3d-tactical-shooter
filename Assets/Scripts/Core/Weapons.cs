using UnityEngine;

public enum WeaponId { M4A1 = 0, AK47 = 1, AWM = 2 }

public class WeaponDef
{
    public WeaponId id; public string name; public string desc;
    public float damage, headMult, rpm; public bool auto;
    public int mag, reserve; public float reload, bolt;
    public float recoilPitch, recoilYaw, hipSpread, adsSpread, adsFov, adsFov2;
    public float length, muzzleY; public Vector3 modelEuler; public bool scope;
    public float statDmg, statRate, statRange, statControl;

    public AudioClip Shot { get { var A = GameAssets.I; return id == WeaponId.M4A1 ? A.m4Shot : id == WeaponId.AK47 ? A.akShot : A.awmShot; } }
    public AudioClip Far { get { var A = GameAssets.I; return id == WeaponId.M4A1 ? A.m4Far : id == WeaponId.AK47 ? A.akFar : A.awmFar; } }
    public GameObject Prefab { get { var A = GameAssets.I; return id == WeaponId.M4A1 ? A.m4Prefab : id == WeaponId.AK47 ? A.akPrefab : A.awmPrefab; } }
    public Sprite Icon { get { var A = GameAssets.I; return id == WeaponId.M4A1 ? A.icM4 : id == WeaponId.AK47 ? A.icAK : A.icAWM; } }

    public static readonly WeaponDef[] All =
    {
        new WeaponDef { id = WeaponId.M4A1, name = "M4A1", desc = "Dengeli taarruz tüfeği · Kırmızı nokta", damage = 27, headMult = 2.0f, rpm = 780, auto = true, mag = 30, reserve = 150, reload = 2.1f,
            recoilPitch = 0.85f, recoilYaw = 0.35f, hipSpread = 2.4f, adsSpread = 0.22f, adsFov = 44, adsFov2 = 44, length = 0.80f, muzzleY = 0.30f, modelEuler = Vector3.zero,
            statDmg = 0.55f, statRate = 0.85f, statRange = 0.65f, statControl = 0.8f },
        new WeaponDef { id = WeaponId.AK47, name = "AK-47", desc = "Yüksek hasar · Sert geri tepme", damage = 35, headMult = 2.0f, rpm = 600, auto = true, mag = 30, reserve = 150, reload = 2.4f,
            recoilPitch = 1.45f, recoilYaw = 0.6f, hipSpread = 2.9f, adsSpread = 0.35f, adsFov = 48, adsFov2 = 48, length = 0.86f, muzzleY = 0.24f, modelEuler = new Vector3(0, 90, 0),
            statDmg = 0.72f, statRate = 0.65f, statRange = 0.6f, statControl = 0.45f },
        new WeaponDef { id = WeaponId.AWM, name = "AWM", desc = "Keskin nişancı · 4x/8x dürbün", damage = 120, headMult = 2.5f, rpm = 45, auto = false, mag = 5, reserve = 30, reload = 3.2f, bolt = 1.25f,
            recoilPitch = 5.5f, recoilYaw = 0.6f, hipSpread = 7f, adsSpread = 0f, adsFov = 15, adsFov2 = 7.5f, length = 1.15f, muzzleY = 0.42f, modelEuler = Vector3.zero, scope = true,
            statDmg = 1f, statRate = 0.12f, statRange = 1f, statControl = 0.35f },
    };
}
