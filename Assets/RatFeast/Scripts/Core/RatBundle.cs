/*
ALGORITHM: RatBundle (builds Unity objects from the Rat Feast model files in Resources/RatFeast/Bundles)

1. Every room, character, shaker and food model was exported from the browser game into two files:
   1.1 Name.json lists the objects (name, parent, position, rotation, size), the meshes, the materials and the pictures.
   1.2 Name_mesh.bytes holds the mesh numbers: corner positions, normals, picture coordinates, colours and triangles.
   1.3 The numbers are already in Unity's left-handed space, so nothing needs flipping here.
2. Load(name):
   2.1 Read both files from Resources. If they are missing, give back null and write a warning.
   2.2 Make one Unity Mesh for every mesh entry, reading the numbers from the bytes file in the same order they were written.
       2.2.1 A mesh that uses several materials (like a box with a different picture on one side) gets a second copy split into parts, made only when needed.
   2.3 Make one Unity Material for every material entry (see RatMaterials).
   2.4 Make one GameObject for every object entry, in order, and put it under its parent.
       2.4.1 Kind 1 (mesh) gets a MeshFilter and MeshRenderer.
       2.4.2 Kind 2 (sprite) gets a flat quad that always turns to face the camera.
       2.4.3 Kind 3 (point light), 6 (sun), 8 (spot) get a Unity Light. Kind 7 (sky light) is kept for the room settings.
       2.4.4 Kind 5 (lines) gets a mesh drawn as lines.
       2.4.5 Hidden objects are switched off.
   2.5 Keep a list of all made objects (Nodes) so other scripts can find an object by its number.
   2.6 Read the "extra" text (level data, character parts) with RatJson.
3. Meshes are shared: if two bundles of the same name are loaded, the meshes and materials are made only once.
4. LoadFromData does the same from text and bytes handed in (the editor builder uses it to make prefabs).
5. worldScale makes point and spot lights reach further, because the game world is shown 10 times bigger.
6. FromNodes rebuilds a RatBundle from a model that is already in the scene or a prefab (its RatNodes list),
   so the game can use objects that were placed in the editor.
*/
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

public class RatBundle
{
    public string name;
    public GameObject root;
    public List<Transform> nodes = new List<Transform>();
    public object extra;
    public object data;
    public Color hemiSky = new Color(1f, 1f, 1f);
    public Color hemiGround = new Color(0.4f, 0.35f, 0.3f);
    public float hemiIntensity = 0f;

    class Cached
    {
        public object data;
        public Mesh[] meshes;
        public Mesh[] grouped;
        public byte[] raw;
        public Material[] materials;
        public object extra;
    }

    static Dictionary<string, Cached> cache = new Dictionary<string, Cached>();
    public static float worldScale = 1f;

    public static RatBundle FromNodes(RatNodes rn)
    {
        if (rn == null)
        {
            return null;
        }
        RatBundle b = new RatBundle();
        b.name = rn.bundleName;
        b.root = rn.gameObject;
        b.nodes = new List<Transform>(rn.nodes);
        b.extra = RatJson.Parse(string.IsNullOrEmpty(rn.extraJson) ? "{}" : rn.extraJson);
        b.hemiSky = rn.hemiSky;
        b.hemiGround = rn.hemiGround;
        b.hemiIntensity = rn.hemiIntensity;
        return b;
    }

    public static RatBundle LoadFromData(string bundleName, string jsonText, byte[] raw)
    {
        if (!cache.ContainsKey(bundleName))
        {
            cache[bundleName] = MakeCached(bundleName, jsonText, raw);
        }
        return Load(bundleName);
    }

    public static void ClearCache()
    {
        cache.Clear();
    }

    public static RatBundle Load(string bundleName)
    {
        Cached c = GetCached(bundleName);
        if (c == null)
        {
            return null;
        }
        RatBundle b = new RatBundle();
        b.name = bundleName;
        b.data = c.data;
        b.extra = c.extra;
        List<object> nodeList = RatJson.Arr(c.data, "nodes");
        for (int i = 0; i < nodeList.Count; i++)
        {
            object n = nodeList[i];
            GameObject go = new GameObject(RatJson.Str(n, "n", ""));
            if (go.name.Length == 0)
            {
                go.name = "Object " + i;
            }
            int parent = (int)RatJson.Num(n, "p", -1);
            if (parent >= 0 && parent < b.nodes.Count)
            {
                go.transform.SetParent(b.nodes[parent], false);
            }
            List<object> t = RatJson.Arr(n, "t");
            go.transform.localPosition = new Vector3(RatJson.NumAt(t, 0, 0), RatJson.NumAt(t, 1, 0), RatJson.NumAt(t, 2, 0));
            go.transform.localRotation = new Quaternion(RatJson.NumAt(t, 3, 0), RatJson.NumAt(t, 4, 0), RatJson.NumAt(t, 5, 0), RatJson.NumAt(t, 6, 1));
            go.transform.localScale = new Vector3(RatJson.NumAt(t, 7, 1), RatJson.NumAt(t, 8, 1), RatJson.NumAt(t, 9, 1));
            int kind = (int)RatJson.Num(n, "k", 0);
            int geo = (int)RatJson.Num(n, "g", -1);
            List<object> mats = RatJson.Arr(n, "m");
            if ((kind == 1 || kind == 5 || kind == 4) && geo >= 0 && geo < c.meshes.Length && c.meshes[geo] != null)
            {
                MeshFilter mf = go.AddComponent<MeshFilter>();
                MeshRenderer mr = go.AddComponent<MeshRenderer>();
                Material[] set;
                List<object> geos = RatJson.Arr(c.data, "geos");
                List<object> grp = RatJson.Arr(geos[geo], "grp");
                if (mats.Count > 1 && grp.Count >= 6)
                {
                    if (c.grouped[geo] == null)
                    {
                        c.grouped[geo] = ReadMesh(geos[geo], c.raw, bundleName + "_g" + geo, true);
                    }
                    mf.sharedMesh = c.grouped[geo];
                    set = new Material[grp.Count / 3];
                    for (int s = 0; s < set.Length; s++)
                    {
                        int matSlot = (int)RatJson.NumAt(grp, s * 3 + 2, 0);
                        int mi = (int)RatJson.NumAt(mats, matSlot < mats.Count ? matSlot : 0, -1);
                        set[s] = mi >= 0 && mi < c.materials.Length ? c.materials[mi] : RatMaterials.Fallback();
                    }
                }
                else
                {
                    mf.sharedMesh = c.meshes[geo];
                    int mi = (int)RatJson.NumAt(mats, 0, -1);
                    set = new Material[] { mi >= 0 && mi < c.materials.Length ? c.materials[mi] : RatMaterials.Fallback() };
                }
                mr.sharedMaterials = set;
                mr.shadowCastingMode = RatJson.Bool(n, "cs", false) ? ShadowCastingMode.On : ShadowCastingMode.Off;
                mr.receiveShadows = true;
                int order = (int)RatJson.Num(n, "ro", 0);
                if (order != 0)
                {
                    mr.sortingOrder = order;
                }
            }
            else if (kind == 2)
            {
                int mi = (int)RatJson.NumAt(mats, 0, -1);
                Material m = mi >= 0 && mi < c.materials.Length ? c.materials[mi] : RatMaterials.Fallback();
                MakeSprite(go, m);
            }
            else if (kind == 3 || kind == 6 || kind == 8)
            {
                MakeLight(go, n, kind);
            }
            else if (kind == 7)
            {
                b.hemiSky = RatMaterials.Hex((int)RatJson.Num(n, "lc", 0xffffff));
                b.hemiGround = RatMaterials.Hex((int)RatJson.Num(n, "lg", 0x666666));
                b.hemiIntensity = RatJson.Num(n, "li", 1);
            }
            if (!RatJson.Bool(n, "v", true))
            {
                go.SetActive(false);
            }
            b.nodes.Add(go.transform);
        }
        b.root = b.nodes.Count > 0 ? b.nodes[0].gameObject : new GameObject(bundleName);
        if (b.root.name.Length == 0 || b.root.name.StartsWith("Object "))
        {
            b.root.name = bundleName;
        }
        return b;
    }

    public Transform Node(int index)
    {
        if (index < 0 || index >= nodes.Count)
        {
            return null;
        }
        return nodes[index];
    }

    public Transform NodeFromRef(object reference)
    {
        if (reference == null || !RatJson.Has(reference, "node"))
        {
            return null;
        }
        return Node((int)RatJson.Num(reference, "node", -1));
    }

    static void MakeSprite(GameObject go, Material m)
    {
        GameObject quad = new GameObject("Picture");
        quad.transform.SetParent(go.transform, false);
        MeshFilter mf = quad.AddComponent<MeshFilter>();
        mf.sharedMesh = RatMaterials.QuadMesh();
        MeshRenderer mr = quad.AddComponent<MeshRenderer>();
        mr.sharedMaterial = m;
        mr.shadowCastingMode = ShadowCastingMode.Off;
        mr.receiveShadows = false;
        go.AddComponent<RatBillboard>();
    }

    static void MakeLight(GameObject go, object n, int kind)
    {
        Light light = go.AddComponent<Light>();
        light.color = RatMaterials.Hex((int)RatJson.Num(n, "lc", 0xffffff));
        float intensity = RatJson.Num(n, "li", 1);
        if (kind == 6)
        {
            light.type = LightType.Directional;
            light.intensity = intensity * 0.9f;
            light.shadows = LightShadows.Soft;
            List<object> tg = RatJson.Arr(n, "tg");
            Vector3 target = new Vector3(RatJson.NumAt(tg, 0, 0), RatJson.NumAt(tg, 1, 0), RatJson.NumAt(tg, 2, 0));
            Vector3 dir = target - go.transform.position;
            if (dir.sqrMagnitude < 0.0001f)
            {
                dir = -go.transform.position;
            }
            if (dir.sqrMagnitude > 0.0001f)
            {
                go.transform.rotation = Quaternion.LookRotation(dir.normalized);
            }
            return;
        }
        float range = RatJson.Num(n, "ld", 0);
        if (range <= 0)
        {
            range = Mathf.Clamp(Mathf.Sqrt(intensity) * 3f, 1.5f, 12f);
        }
        light.type = kind == 8 ? LightType.Spot : LightType.Point;
        light.range = range * worldScale;
        light.intensity = Mathf.Clamp(29f * intensity / (range * range), 0.05f, 6f);
        light.shadows = LightShadows.None;
        light.renderMode = LightRenderMode.Auto;
        if (kind == 8)
        {
            light.spotAngle = RatJson.Num(n, "an", 0.6f) * Mathf.Rad2Deg * 2f;
        }
    }

    static Cached GetCached(string bundleName)
    {
        if (cache.ContainsKey(bundleName))
        {
            return cache[bundleName];
        }
        TextAsset json = Resources.Load<TextAsset>("RatFeast/Bundles/" + bundleName);
        TextAsset bytes = Resources.Load<TextAsset>("RatFeast/Bundles/" + bundleName + "_mesh");
        if (json == null || bytes == null)
        {
            return null;
        }
        Cached c = MakeCached(bundleName, json.text, bytes.bytes);
        cache[bundleName] = c;
        return c;
    }

    static Cached MakeCached(string bundleName, string jsonText, byte[] rawBytes)
    {
        Cached c = new Cached();
        c.data = RatJson.Parse(jsonText);
        string extraText = RatJson.Str(c.data, "extra", "{}");
        c.extra = RatJson.Parse(extraText);
        byte[] raw = rawBytes;
        List<object> geos = RatJson.Arr(c.data, "geos");
        c.raw = raw;
        c.meshes = new Mesh[geos.Count];
        c.grouped = new Mesh[geos.Count];
        for (int i = 0; i < geos.Count; i++)
        {
            c.meshes[i] = ReadMesh(geos[i], raw, bundleName + "_" + i, false);
        }
        List<object> texs = RatJson.Arr(c.data, "texs");
        List<object> mats = RatJson.Arr(c.data, "mats");
        c.materials = new Material[mats.Count];
        for (int i = 0; i < mats.Count; i++)
        {
            c.materials[i] = RatMaterials.Make(mats[i], texs);
        }
        return c;
    }

    static Mesh ReadMesh(object g, byte[] raw, string meshName, bool useGroups)
    {
        int offset = (int)RatJson.Num(g, "o", 0);
        int vc = (int)RatJson.Num(g, "vc", 0);
        int ic = (int)RatJson.Num(g, "ic", 0);
        bool hasNormal = RatJson.Bool(g, "n", false);
        bool hasUv = RatJson.Bool(g, "uv", false);
        bool hasColor = RatJson.Bool(g, "col", false);
        string topology = RatJson.Str(g, "top", "mesh");
        if (vc <= 0)
        {
            return null;
        }
        Vector3[] pos = new Vector3[vc];
        for (int i = 0; i < vc; i++)
        {
            pos[i] = new Vector3(F(raw, offset), F(raw, offset + 4), F(raw, offset + 8));
            offset += 12;
        }
        Vector3[] nrm = null;
        if (hasNormal)
        {
            nrm = new Vector3[vc];
            for (int i = 0; i < vc; i++)
            {
                nrm[i] = new Vector3(F(raw, offset), F(raw, offset + 4), F(raw, offset + 8));
                offset += 12;
            }
        }
        Vector2[] uv = null;
        if (hasUv)
        {
            uv = new Vector2[vc];
            for (int i = 0; i < vc; i++)
            {
                uv[i] = new Vector2(F(raw, offset), F(raw, offset + 4));
                offset += 8;
            }
        }
        Color[] col = null;
        if (hasColor)
        {
            col = new Color[vc];
            for (int i = 0; i < vc; i++)
            {
                col[i] = new Color(F(raw, offset), F(raw, offset + 4), F(raw, offset + 8), 1f);
                offset += 12;
            }
        }
        int[] idx = new int[ic];
        for (int i = 0; i < ic; i++)
        {
            idx[i] = (int)System.BitConverter.ToUInt32(raw, offset);
            offset += 4;
        }
        Mesh mesh = new Mesh();
        mesh.name = meshName;
        if (vc > 65000)
        {
            mesh.indexFormat = IndexFormat.UInt32;
        }
        mesh.vertices = pos;
        if (nrm != null) mesh.normals = nrm;
        if (uv != null) mesh.uv = uv;
        if (col != null) mesh.colors = col;
        MeshTopology mt = MeshTopology.Triangles;
        if (topology == "lines") mt = MeshTopology.Lines;
        if (topology == "linestrip") mt = MeshTopology.LineStrip;
        if (topology == "points") mt = MeshTopology.Points;
        List<object> grp = RatJson.Arr(g, "grp");
        if (useGroups && mt == MeshTopology.Triangles && grp.Count >= 6)
        {
            int count = grp.Count / 3;
            mesh.subMeshCount = count;
            for (int s = 0; s < count; s++)
            {
                int start = (int)RatJson.NumAt(grp, s * 3, 0);
                int len = (int)RatJson.NumAt(grp, s * 3 + 1, 0);
                start = Mathf.Clamp(start, 0, ic);
                len = Mathf.Clamp(len, 0, ic - start);
                len -= len % 3;
                int[] part = new int[len];
                System.Array.Copy(idx, start, part, 0, len);
                mesh.SetIndices(part, MeshTopology.Triangles, s);
            }
        }
        else
        {
            mesh.SetIndices(idx, mt, 0);
        }
        if (nrm == null && mt == MeshTopology.Triangles)
        {
            mesh.RecalculateNormals();
        }
        mesh.RecalculateBounds();
        return mesh;
    }

    static float F(byte[] raw, int at)
    {
        return System.BitConverter.ToSingle(raw, at);
    }
}
