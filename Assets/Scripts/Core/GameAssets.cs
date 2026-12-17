using UnityEngine;

public class GameAssets : ScriptableObject
{
    static GameAssets _i;
    public static GameAssets I { get { if (_i == null) _i = Resources.Load<GameAssets>("GameAssets"); return _i; } }

    [Header("Models")]
    public GameObject soldierPrefab, m4Prefab, akPrefab, awmPrefab;
    public AnimationClip idleClip, combatClip;
    [Header("Audio")]
    public AudioClip m4Shot, akShot, awmShot, m4Far, akFar, awmFar, magOut, magIn, bolt, emptyClick, hitBody, hitHead, killConfirm, uiClick, uiPlay, ambient;
    public AudioClip[] footsteps;
    [Header("Fonts")]
    public Font fontBold, fontSemi, fontMedium;
    [Header("UI Sprites")]
    public Sprite round, roundBorder, circle, ring, vignette, softdot, scope, reddot, hitmarker;
    public Sprite icFire, icReload, icCrouch, icJump, icAds, icSwitch, icPause, icSettings, icSkull, icHeadshot, icSprint, icM4, icAK, icAWM;
    [Header("Materials")]
    public Material tracerMat, muzzleMat, sparkMat, smokeMat, glowMat, bloodMat, blueAccent, redAccent;
    public Mesh quad;
}
