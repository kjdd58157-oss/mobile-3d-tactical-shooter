using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;

public static class ShotTaker
{
    public static void Run()
    {
        Directory.CreateDirectory("/workspace/unity-depo/shots");
        EditorSceneManager.OpenScene("Assets/Scenes/WarehouseTDM.unity");
        var ga = AssetDatabase.LoadAssetAtPath<GameAssets>("Assets/Resources/GameAssets.asset");
        foreach (var (p, r) in new[] { (new Vector3(-12f, 0, -1.5f), 260f), (new Vector3(-6f, 0, 1.5f), 230f), (new Vector3(6f, 0, -2f), 80f) })
        {
            var s = (GameObject)Object.Instantiate(ga.soldierPrefab); s.transform.position = p; s.transform.rotation = Quaternion.Euler(0, r, 0);
            var an = s.GetComponentInChildren<Animator>(); ga.combatClip.SampleAnimation(an ? an.gameObject : s, 1.0f);
        }
        var camGo = new GameObject("ShotCam"); var cam = camGo.AddComponent<Camera>();
        var d = camGo.AddComponent<UniversalAdditionalCameraData>(); d.renderPostProcessing = true; d.renderShadows = true;
        cam.fieldOfView = 58; cam.nearClipPlane = 0.05f; cam.farClipPlane = 220;
        Shot(cam, "spawn", new Vector3(-27f, 1.62f, 0.5f), new Vector3(0, 1.4f, 0));
        Shot(cam, "mid", new Vector3(-17f, 1.62f, 1.5f), new Vector3(-6f, 1.2f, 0.5f));
        Shot(cam, "lane", new Vector3(-20f, 1.62f, 10f), new Vector3(10f, 1.5f, 8f));
        Shot(cam, "overview", new Vector3(-31f, 10.4f, 0f), new Vector3(0f, 0f, 0f));
        // soldier close-up
        Shot(cam, "soldier", new Vector3(-9.6f, 1.5f, -2.2f), new Vector3(-12f, 1.0f, -1.5f));
        // viewmodels at hip, rendered from a player-like camera
        for (int i = 0; i < 3; i++)
        {
            var holder = new GameObject("VM").transform; holder.SetParent(cam.transform, false);
            var d2 = WeaponDef.All[i];
            cam.transform.position = new Vector3(-27f, 1.62f, 0.5f); cam.transform.rotation = Quaternion.Euler(4, 90, 0);
            holder.localPosition = d2.id == WeaponId.AWM ? new Vector3(0.15f, -0.135f, 0.46f) : new Vector3(0.14f, -0.125f, 0.40f);
            PlayerWeapon.PlaceModel(d2, holder);
            cam.nearClipPlane = 0.01f; cam.fieldOfView = 52;
            Shot(cam, "vm_" + i, cam.transform.position, cam.transform.position + cam.transform.forward);
            holder.localPosition = new Vector3(0f, -0.034f, 0.26f);
            Shot(cam, "ads_" + i, cam.transform.position, cam.transform.position + cam.transform.forward);
            Object.DestroyImmediate(holder.gameObject);
        }
        cam.fieldOfView = 58; cam.nearClipPlane = 0.05f;
        Shot(cam, "up", new Vector3(-6f, 1.6f, -6f), new Vector3(-4f, 11f, -10f));
    }

    public static void Guns()
    {
        Directory.CreateDirectory("/workspace/unity-depo/shots");
        EditorSceneManager.OpenScene("Assets/Scenes/WarehouseTDM.unity");
        var camGo = new GameObject("ShotCam"); var cam = camGo.AddComponent<Camera>();
        var d = camGo.AddComponent<UniversalAdditionalCameraData>(); d.renderPostProcessing = true;
        cam.fieldOfView = 30; cam.nearClipPlane = 0.01f;
        for (int i = 0; i < 3; i++)
        {
            var holder = new GameObject("H").transform; holder.position = new Vector3(-10f, 1.5f, -9f); holder.rotation = Quaternion.identity;
            var pm = PlayerWeapon.PlaceModel(WeaponDef.All[i], holder);
            var bb = Combat.LocalBounds(pm, holder);
            Debug.Log("GUNDBG " + i + " prefabRot=" + WeaponDef.All[i].Prefab.transform.localRotation.eulerAngles + " prefabScale=" + WeaponDef.All[i].Prefab.transform.localScale + " bounds=" + bb.center.ToString("F3") + " size=" + bb.size.ToString("F3") + " children=" + WeaponDef.All[i].Prefab.transform.childCount + " rends=" + pm.GetComponentsInChildren<Renderer>().Length + " mfs=" + pm.GetComponentsInChildren<MeshFilter>().Length);
            // marker at holder +Z (muzzle direction) : small red cube
            var mk = GameObject.CreatePrimitive(PrimitiveType.Cube); mk.transform.position = holder.position + new Vector3(0, 0, 0.9f); mk.transform.localScale = Vector3.one * 0.04f;
            Shot(cam, "gun_side_" + i, holder.position + new Vector3(2.6f, 0, 0.3f), holder.position + new Vector3(0, 0, 0.3f));
            Object.DestroyImmediate(holder.gameObject); Object.DestroyImmediate(mk);
        }
    }

    static void Shot(Camera cam, string name, Vector3 pos, Vector3 look)
    {
        cam.transform.position = pos; cam.transform.LookAt(look);
        var rt = new RenderTexture(1600, 720, 24, RenderTextureFormat.ARGB32); rt.antiAliasing = 1;
        cam.targetTexture = rt; cam.Render();
        RenderTexture.active = rt; var tex = new Texture2D(1600, 720, TextureFormat.RGB24, false); tex.ReadPixels(new Rect(0, 0, 1600, 720), 0, 0); tex.Apply();
        File.WriteAllBytes("/workspace/unity-depo/shots/" + name + ".png", tex.EncodeToPNG());
        RenderTexture.active = null; cam.targetTexture = null; Object.DestroyImmediate(rt);
        Debug.Log("SHOT " + name);
    }
}
