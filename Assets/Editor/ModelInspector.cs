using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

public static class ModelInspector
{
    public static void Run()
    {
        Directory.CreateDirectory("/workspace/unity-depo/views");
        foreach (var path in Directory.GetFiles("Assets/Art/Models", "*.glb"))
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (prefab == null) { Debug.Log("INSPECT null " + path); continue; }
            var go = (GameObject)Object.Instantiate(prefab);
            var anim = go.GetComponentInChildren<Animation>();
            string clips = "";
            if (anim != null) { foreach (AnimationState st in anim) { clips += st.name + "(" + st.length + ") "; } var c = anim.clip; if (c == null) foreach (AnimationState st2 in anim) { c = st2.clip; break; } if (c != null) c.SampleAnimation(go, 4.6f); }
            var anr = go.GetComponentInChildren<Animator>();
            var pts = new List<Vector3>();
            foreach (var mf in go.GetComponentsInChildren<MeshFilter>()) { var m = mf.sharedMesh; if (m == null) continue; var v = m.vertices; for (int i = 0; i < v.Length; i += Mathf.Max(1, v.Length / 6000)) pts.Add(mf.transform.TransformPoint(v[i])); }
            foreach (var sr in go.GetComponentsInChildren<SkinnedMeshRenderer>()) { var m = new Mesh(); sr.BakeMesh(m, true); var v = m.vertices; for (int i = 0; i < v.Length; i += Mathf.Max(1, v.Length / 6000)) pts.Add(sr.transform.TransformPoint(v[i])); }
            if (pts.Count == 0) { Debug.Log("INSPECT nopts " + path); Object.DestroyImmediate(go); continue; }
            var b = new Bounds(pts[0], Vector3.zero); foreach (var p in pts) b.Encapsulate(p);
            int mats = go.GetComponentsInChildren<Renderer>().Sum(r => r.sharedMaterials.Length);
            string shaders = string.Join(",", go.GetComponentsInChildren<Renderer>().SelectMany(r => r.sharedMaterials).Where(m=>m!=null).Select(m => m.shader.name).Distinct());
            Debug.Log("INSPECT " + Path.GetFileName(path) + " center=" + b.center.ToString("F3") + " size=" + b.size.ToString("F3") + " renderers=" + go.GetComponentsInChildren<Renderer>().Length + " mats=" + mats + " anim=" + (anim != null) + " animator=" + (anr != null) + " clips=" + clips + " shaders=" + shaders);
            int W = 400; var tex = new Texture2D(W * 3, W, TextureFormat.RGB24, false);
            var px = new Color32[W * 3 * W]; for (int i = 0; i < px.Length; i++) px[i] = new Color32(20, 20, 24, 255);
            float s = (W - 20) / Mathf.Max(b.size.x, b.size.y, b.size.z);
            foreach (var p in pts)
            {
                var q = p - b.center;
                // view0: front (looking along +Z): x right, y up. view1: side (looking along -X... ) z right, y up. view2: top: x right, z up
                Plot(px, W, 0, q.x, q.y, s, new Color32(240, 200, 120, 255));
                Plot(px, W, 1, q.z, q.y, s, new Color32(120, 200, 240, 255));
                Plot(px, W, 2, q.x, q.z, s, new Color32(160, 240, 140, 255));
            }
            tex.SetPixels32(px); tex.Apply();
            File.WriteAllBytes("/workspace/unity-depo/views/" + Path.GetFileNameWithoutExtension(path) + ".png", tex.EncodeToPNG());
            Object.DestroyImmediate(go);
        }
    }
    static void Plot(Color32[] px, int W, int view, float a, float c, float s, Color32 col)
    {
        int x = Mathf.RoundToInt(W / 2 + a * s) + view * W, y = Mathf.RoundToInt(W / 2 + c * s);
        if (x < view * W || x >= (view + 1) * W || y < 0 || y >= W) return;
        px[y * W * 3 + x] = col;
    }
}
