/*
ALGORITHM: RatFeastBuild (turns the exported game into real Unity assets, prefabs and scenes)

1. When the project opens, Setup runs once the editor is ready:
   1.1 Make sure the classic Input Manager works (switch Active Input Handling to "Both" if it was "New" only).
   1.2 Add the RightStickX and RightStickY axes for controllers.
   1.3 If the project has not been built yet (no build stamp file), run Build Everything.
2. Build Everything (also in the Rat Feast menu):
   2.1 Set the colour space to Linear and name the product.
   2.2 Make the soft vignette picture used by the hiding and danger tints.
   2.3 Models: for every exported file in Source/Bundles that is not a level, build the model, save its meshes
       into one mesh file (Art/Meshes/<group>/SM_<name>.asset), save each material as its own .mat file
       (Art/Materials/<group>/<name>/MAT_<colour>.mat), put a RatNodes parts list on it and save it as a prefab
       in Resources/RatFeast/Prefabs/<group> (see RatPaths for the folder and file names).
   2.4 UI: read Source/UI/RatUILayout.json and build every screen out of Unity UI objects with the Cozy UI Pack
       pictures and the Fredoka and Nunito fonts. Save it as the prefab PF_RatFeastUI with a RatUI list.
   2.5 Scenes: for each chapter make a scene with:
       2.5.1 World (scaled 10 times) holding Room, Props, Lights, Family, Watchers, Ingredients and Gameplay groups.
       2.5.2 The room shell saved as a Room prefab and every prop saved as its own prefab in Prefabs/Props/<chapter>.
       2.5.3 The family, watchers and ingredients placed at their starting spots as prefab copies, each marked with
             a RatActor (kind and id) so the game uses them. The exterminator that arrives at Backfire 2 waits switched off.
       2.5.4 A Spawn marker, and Level data (RatNodes with the level design) under Gameplay.
       2.5.5 The light, fog and sky colours of the room, a Main Camera, the Game object with RatGame, the UI and an EventSystem.
       2.5.6 Furniture that never moves is marked Static so Unity draws it in big batches.
   2.6 The title scene gets the camera, the Game object, the UI and an EventSystem.
   2.7 The scenes go into the build list in story order, a build stamp is written and the title scene opens.
3. RatFeastImport sets how pictures import: Cozy UI pictures become sliced sprites (with their border sizes),
   story pictures and faces become sprites at their exact size, and room pictures stay normal textures.
*/
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

[InitializeOnLoad]
public static class RatFeastBuild
{
    public const string Root = "Assets/RatFeast";
    public const string SourceBundles = Root + "/Source/Bundles";
    public const string LayoutFile = Root + "/Source/UI/RatUILayout.json";
    public const string PrefabRoot = Root + "/Resources/RatFeast/Prefabs";
    public const string MeshRoot = Root + "/Art/Meshes";
    public const string MatRoot = Root + "/Art/Materials";
    public const string SceneRoot = Root + "/Scenes";
    public const string UiSprites = Root + "/Resources/RatFeast/UI";
    public const string ArtFolder = Root + "/Resources/RatFeast/Art";
    public const string Stamp = Root + "/Source/BuildStamp.txt";
    public const string Version = "v2";
    public const float S = 10f;

    static readonly string[] SceneNames = { "00_Title", "01_ActOne_InsideTheWalls", "02_TheCornerApartment", "03_TheCornerShop", "04_TheRestaurant", "05_TheFeast" };
    static readonly string[] SceneLevels = { "title", "walls", "apartment", "shop", "restaurant", "cooking" };
    static readonly string[] MovingTypes = { "clock", "recordPlayer", "aptDoor", "buttonClock", "cabinetLow", "mouseTrap", "lamp", "magicCrumb", "yarnBall", "freezer", "paperTarget", "cookPot", "candle", "rangeStove", "tvStand", "musicSource", "sky", "window" };

    static Font headFont;
    static Font bodyFont;

    static RatFeastBuild()
    {
        EditorApplication.delayCall += Setup;
    }

    static void Setup()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            return;
        }
        FixInputHandling();
        AddStickAxes();
        bool built = File.Exists(Stamp) && File.ReadAllText(Stamp).Trim() == Version;
        if (!built && !SessionState.GetBool("RatFeastBuildTried", false))
        {
            SessionState.SetBool("RatFeastBuildTried", true);
            BuildEverything();
        }
    }

    static void FixInputHandling()
    {
        Object[] all = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset");
        if (all == null || all.Length == 0)
        {
            return;
        }
        SerializedObject so = new SerializedObject(all[0]);
        SerializedProperty p = so.FindProperty("activeInputHandler");
        if (p != null && p.intValue == 1)
        {
            p.intValue = 2;
            so.ApplyModifiedProperties();
            AssetDatabase.SaveAssets();
            EditorUtility.DisplayDialog("Rat Feast", "Rat Feast reads the keyboard with the classic Input Manager. Active Input Handling has been set to \"Both\". Please close and reopen Unity once.", "OK");
        }
    }

    static void AddStickAxes()
    {
        Object[] all = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/InputManager.asset");
        if (all == null || all.Length == 0)
        {
            return;
        }
        SerializedObject so = new SerializedObject(all[0]);
        SerializedProperty axes = so.FindProperty("m_Axes");
        if (axes == null)
        {
            return;
        }
        bool changed = AddAxis(axes, "RightStickX", 3);
        changed |= AddAxis(axes, "RightStickY", 4);
        if (changed)
        {
            so.ApplyModifiedProperties();
            AssetDatabase.SaveAssets();
        }
    }

    static bool AddAxis(SerializedProperty axes, string name, int axisIndex)
    {
        for (int i = 0; i < axes.arraySize; i++)
        {
            if (axes.GetArrayElementAtIndex(i).FindPropertyRelative("m_Name").stringValue == name)
            {
                return false;
            }
        }
        axes.arraySize++;
        SerializedProperty a = axes.GetArrayElementAtIndex(axes.arraySize - 1);
        a.FindPropertyRelative("m_Name").stringValue = name;
        a.FindPropertyRelative("descriptiveName").stringValue = "";
        a.FindPropertyRelative("descriptiveNegativeName").stringValue = "";
        a.FindPropertyRelative("negativeButton").stringValue = "";
        a.FindPropertyRelative("positiveButton").stringValue = "";
        a.FindPropertyRelative("altNegativeButton").stringValue = "";
        a.FindPropertyRelative("altPositiveButton").stringValue = "";
        a.FindPropertyRelative("gravity").floatValue = 0f;
        a.FindPropertyRelative("dead").floatValue = 0.19f;
        a.FindPropertyRelative("sensitivity").floatValue = 1f;
        a.FindPropertyRelative("snap").boolValue = false;
        a.FindPropertyRelative("invert").boolValue = false;
        a.FindPropertyRelative("type").intValue = 2;
        a.FindPropertyRelative("axis").intValue = axisIndex;
        a.FindPropertyRelative("joyNum").intValue = 0;
        return true;
    }

    [MenuItem("Rat Feast/Build Everything", false, 1)]
    public static void BuildEverything()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
        {
            return;
        }
        PlayerSettings.colorSpace = ColorSpace.Linear;
        PlayerSettings.productName = "Rat Feast";
        PlayerSettings.companyName = "PSCP Game Jam";
        MakeFolders();
        MakeVignette();
        AssetDatabase.Refresh();
        AssetDatabase.ImportAsset(UiSprites, ImportAssetOptions.ImportRecursive | ImportAssetOptions.ForceUpdate);
        AssetDatabase.ImportAsset(ArtFolder, ImportAssetOptions.ImportRecursive | ImportAssetOptions.ForceUpdate);
        LoadFonts();
        RatBundle.ClearCache();
        RatBundle.worldScale = S;
        try
        {
            BuildModels();
            BuildUI();
            BuildScenes();
            File.WriteAllText(Stamp, Version);
            AssetDatabase.ImportAsset(Stamp);
        }
        finally
        {
            RatBundle.worldScale = 1f;
            RatBundle.ClearCache();
            EditorUtility.ClearProgressBar();
            AssetDatabase.SaveAssets();
        }
        EditorSceneManager.OpenScene(SceneRoot + "/" + SceneNames[0] + ".unity");
        Debug.Log("Rat Feast: build finished. Press Play in 00_Title.");
    }

    [MenuItem("Rat Feast/Rebuild UI", false, 2)]
    public static void RebuildUI()
    {
        LoadFonts();
        MakeVignette();
        AssetDatabase.Refresh();
        AssetDatabase.ImportAsset(UiSprites, ImportAssetOptions.ImportRecursive | ImportAssetOptions.ForceUpdate);
        BuildUI();
        AssetDatabase.SaveAssets();
        Debug.Log("Rat Feast: UI rebuilt. Scenes already use the PF_RatFeastUI prefab, so they update by themselves.");
    }

    [MenuItem("Rat Feast/Rebuild Scenes", false, 3)]
    public static void RebuildScenes()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
        {
            return;
        }
        LoadFonts();
        RatBundle.ClearCache();
        RatBundle.worldScale = S;
        try
        {
            BuildScenes();
        }
        finally
        {
            RatBundle.worldScale = 1f;
            RatBundle.ClearCache();
            EditorUtility.ClearProgressBar();
            AssetDatabase.SaveAssets();
        }
        EditorSceneManager.OpenScene(SceneRoot + "/" + SceneNames[0] + ".unity");
    }

    [MenuItem("Rat Feast/Open Title Scene", false, 20)]
    static void OpenTitle()
    {
        if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
        {
            EditorSceneManager.OpenScene(SceneRoot + "/" + SceneNames[0] + ".unity");
        }
    }

    [MenuItem("Rat Feast/Reset Saved Progress", false, 40)]
    static void ResetProgress()
    {
        PlayerPrefs.DeleteKey("ratfeast-progress-v1");
        PlayerPrefs.DeleteKey("ratfeast-recipe-v1");
        PlayerPrefs.DeleteKey("ratfeast-gone-v1");
        PlayerPrefs.DeleteKey("ratfeast-known-v1");
        PlayerPrefs.Save();
        Debug.Log("Rat Feast: saved progress and the recipe page were reset.");
    }

    static void MakeFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path))
        {
            return;
        }
        string parent = Path.GetDirectoryName(path).Replace('\\', '/');
        MakeFolder(parent);
        AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
    }

    static void MakeFolders()
    {
        MakeFolder(PrefabRoot);
        MakeFolder(MeshRoot);
        MakeFolder(MatRoot);
        MakeFolder(SceneRoot);
        MakeFolder(UiSprites);
    }

    static void LoadFonts()
    {
        headFont = AssetDatabase.LoadAssetAtPath<Font>(Root + "/Art/Fonts/Fredoka-SemiBold.ttf");
        bodyFont = AssetDatabase.LoadAssetAtPath<Font>(Root + "/Art/Fonts/Nunito-Bold.ttf");
        Font fallback = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (headFont == null) headFont = fallback;
        if (bodyFont == null) bodyFont = fallback;
    }

    static void MakeVignette()
    {
        string path = UiSprites + "/FX_Vignette.png";
        if (File.Exists(path))
        {
            return;
        }
        int w = 256, h = 144;
        Texture2D t = new Texture2D(w, h, TextureFormat.RGBA32, false);
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                float dx = (x + 0.5f) / w * 2f - 1f, dy = (y + 0.5f) / h * 2f - 1f;
                float d = Mathf.Sqrt(dx * dx * 0.8f + dy * dy * 0.8f);
                float a = Mathf.Clamp01((d - 0.45f) / 0.65f);
                t.SetPixel(x, y, new Color(1f, 1f, 1f, a * a));
            }
        }
        t.Apply();
        File.WriteAllBytes(path, t.EncodeToPNG());
        Object.DestroyImmediate(t);
    }

    public static string Safe(string name)
    {
        string s = RatPaths.Title(name);
        return s.Length > 0 ? s : "Part";
    }

    static string Unique(string name, HashSet<string> used)
    {
        string n = name;
        int k = 2;
        while (used.Contains(n))
        {
            n = name + "_" + k;
            k++;
        }
        used.Add(n);
        return n;
    }

    static string Looks(string nodeName)
    {
        int a = nodeName.IndexOf('(');
        int b = nodeName.IndexOf(')');
        if (a >= 0 && b > a)
        {
            return nodeName.Substring(a + 1, b - a - 1);
        }
        return nodeName;
    }

    static RatBundle LoadSource(string bundle)
    {
        string json = SourceBundles + "/" + bundle + ".json";
        string bytes = SourceBundles + "/" + bundle + "_mesh.bytes";
        if (!File.Exists(json) || !File.Exists(bytes))
        {
            Debug.LogWarning("Rat Feast: missing export files for " + bundle);
            return null;
        }
        return RatBundle.LoadFromData(bundle, File.ReadAllText(json), File.ReadAllBytes(bytes));
    }

    static void SaveQuad()
    {
        Mesh q = RatMaterials.QuadMesh();
        if (!AssetDatabase.Contains(q))
        {
            string path = MeshRoot + "/SM_Shared_Quad.asset";
            AssetDatabase.DeleteAsset(path);
            q.name = "SM_Shared_Quad";
            AssetDatabase.CreateAsset(q, path);
        }
    }

    static void SaveMeshesAndMaterials(GameObject root, string group, string key)
    {
        SaveQuad();
        string meshFolder = MeshRoot + "/" + group;
        string matFolder = MatRoot + "/" + group + "/" + key;
        MakeFolder(meshFolder);
        MakeFolder(matFolder);
        List<Mesh> meshes = new List<Mesh>();
        HashSet<string> meshNames = new HashSet<string>();
        foreach (MeshFilter mf in root.GetComponentsInChildren<MeshFilter>(true))
        {
            Mesh m = mf.sharedMesh;
            if (m == null || AssetDatabase.Contains(m) || meshes.Contains(m))
            {
                continue;
            }
            m.name = Unique("SM_" + Safe(key) + "_" + Safe(mf.gameObject.name), meshNames);
            meshes.Add(m);
        }
        string meshPath = meshFolder + "/SM_" + Safe(key) + ".asset";
        AssetDatabase.DeleteAsset(meshPath);
        if (meshes.Count > 0)
        {
            AssetDatabase.CreateAsset(meshes[0], meshPath);
            for (int i = 1; i < meshes.Count; i++)
            {
                AssetDatabase.AddObjectToAsset(meshes[i], meshPath);
            }
        }
        HashSet<string> matNames = new HashSet<string>();
        HashSet<Material> done = new HashSet<Material>();
        foreach (Renderer r in root.GetComponentsInChildren<Renderer>(true))
        {
            foreach (Material m in r.sharedMaterials)
            {
                if (m == null || done.Contains(m) || AssetDatabase.Contains(m))
                {
                    continue;
                }
                done.Add(m);
                string n = Unique("MAT_" + Safe(Looks(r.gameObject.name == "Picture" && r.transform.parent != null ? r.transform.parent.name : r.gameObject.name)), matNames);
                m.name = n;
                string p = matFolder + "/" + n + ".mat";
                AssetDatabase.DeleteAsset(p);
                AssetDatabase.CreateAsset(m, p);
            }
        }
    }

    static void AddNodes(GameObject on, RatBundle b)
    {
        RatNodes rn = on.GetComponent<RatNodes>();
        if (rn == null) rn = on.AddComponent<RatNodes>();
        rn.bundleName = b.name;
        rn.nodes = new List<Transform>(b.nodes);
        rn.extraJson = RatJson.Str(b.data, "extra", "{}");
        rn.hemiSky = b.hemiSky;
        rn.hemiGround = b.hemiGround;
        rn.hemiIntensity = b.hemiIntensity > 0 ? b.hemiIntensity : 1f;
    }

    static void BuildModels()
    {
        string[] files = Directory.GetFiles(SourceBundles, "*.json");
        System.Array.Sort(files);
        int done = 0;
        foreach (string f in files)
        {
            string bundle = Path.GetFileNameWithoutExtension(f);
            done++;
            if (bundle.StartsWith("Level_"))
            {
                continue;
            }
            EditorUtility.DisplayProgressBar("Rat Feast: building models", bundle, done / (float)files.Length);
            RatBundle b = LoadSource(bundle);
            if (b == null)
            {
                continue;
            }
            string folder = RatPaths.Folder(bundle);
            SaveMeshesAndMaterials(b.root, folder, bundle);
            AddNodes(b.root, b);
            MakeFolder(PrefabRoot + "/" + folder);
            string path = PrefabRoot + "/" + folder + "/" + RatPaths.PrefabName(bundle) + ".prefab";
            PrefabUtility.SaveAsPrefabAsset(b.root, path);
            Object.DestroyImmediate(b.root);
        }
    }

    static Sprite UiSprite(string name)
    {
        if (string.IsNullOrEmpty(name))
        {
            return null;
        }
        if (name.StartsWith("art:"))
        {
            return AssetDatabase.LoadAssetAtPath<Sprite>(ArtFolder + "/" + name.Substring(4) + ".png");
        }
        if (name.StartsWith("fx:"))
        {
            return AssetDatabase.LoadAssetAtPath<Sprite>(UiSprites + "/FX_" + name.Substring(3) + ".png");
        }
        return AssetDatabase.LoadAssetAtPath<Sprite>(UiSprites + "/UI_" + name + ".png");
    }

    static Color HexColor(string s)
    {
        Color c;
        if (ColorUtility.TryParseHtmlString(s, out c))
        {
            return c;
        }
        return Color.white;
    }

    static Vector2 V2(object list, Vector2 fallback)
    {
        List<object> l = list as List<object>;
        if (l == null || l.Count < 2) return fallback;
        return new Vector2(RatJson.NumAt(l, 0, 0), RatJson.NumAt(l, 1, 0));
    }

    static void PlaceItem(RectTransform rt, object d)
    {
        object a = RatJson.Get(d, "a");
        if (a is string && (string)a == "fill")
        {
            List<object> m = RatJson.Arr(d, "m");
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.offsetMin = new Vector2(RatJson.NumAt(m, 0, 0), RatJson.NumAt(m, 1, 0));
            rt.offsetMax = new Vector2(-RatJson.NumAt(m, 2, 0), -RatJson.NumAt(m, 3, 0));
            return;
        }
        Vector2 anchor = V2(a, new Vector2(0.5f, 0.5f));
        rt.anchorMin = anchor;
        rt.anchorMax = anchor;
        rt.pivot = V2(RatJson.Get(d, "pv"), new Vector2(0.5f, 0.5f));
        rt.anchoredPosition = V2(RatJson.Get(d, "pos"), Vector2.zero);
        rt.sizeDelta = V2(RatJson.Get(d, "sz"), Vector2.zero);
    }

    static Image AddImage(GameObject go, string sprite, Color c, float bs)
    {
        Image img = go.AddComponent<Image>();
        img.sprite = UiSprite(sprite);
        img.color = c;
        img.raycastTarget = false;
        if (img.sprite != null && img.sprite.border.sqrMagnitude > 0f)
        {
            img.type = Image.Type.Sliced;
            img.pixelsPerUnitMultiplier = bs > 0 ? bs : 1f;
        }
        return img;
    }

    static TextAnchor Align(string al)
    {
        switch (al)
        {
            case "UL": return TextAnchor.UpperLeft;
            case "UC": return TextAnchor.UpperCenter;
            case "UR": return TextAnchor.UpperRight;
            case "ML": return TextAnchor.MiddleLeft;
            case "MR": return TextAnchor.MiddleRight;
            case "LL": return TextAnchor.LowerLeft;
            case "LC": return TextAnchor.LowerCenter;
            case "LR": return TextAnchor.LowerRight;
        }
        return TextAnchor.MiddleCenter;
    }

    static Text AddText(GameObject go, string txt, bool head, int size, Color c, TextAnchor al, bool shadow)
    {
        Text t = go.AddComponent<Text>();
        t.text = txt;
        t.font = head ? headFont : bodyFont;
        t.fontSize = size;
        t.color = c;
        t.alignment = al;
        t.horizontalOverflow = HorizontalWrapMode.Wrap;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        t.raycastTarget = false;
        t.supportRichText = true;
        t.lineSpacing = 1f;
        if (shadow)
        {
            Shadow s = go.AddComponent<Shadow>();
            s.effectColor = new Color(0f, 0f, 0f, 0.45f);
            s.effectDistance = new Vector2(0f, -3f);
        }
        return t;
    }

    static RectTransform Child(Transform parent, string name)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return go.GetComponent<RectTransform>();
    }

    static void Stretch(RectTransform rt, float l, float b, float r, float t)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = new Vector2(l, b);
        rt.offsetMax = new Vector2(-r, -t);
    }

    static void MakeSlider(GameObject go)
    {
        Slider s = go.AddComponent<Slider>();
        RectTransform bg = Child(go.transform, "Track");
        Stretch(bg, 0, 8, 0, 8);
        Image bgi = AddImage(bg.gameObject, "InventoryHotbar", Color.white, 3f);
        RectTransform area = Child(go.transform, "Fill Area");
        Stretch(area, 16, 20, 16, 20);
        RectTransform fill = Child(area, "Fill");
        Stretch(fill, 0, 0, 0, 0);
        Image fi = fill.gameObject.AddComponent<Image>();
        fi.color = HexColor("#f08a24");
        fi.raycastTarget = false;
        RectTransform handleArea = Child(go.transform, "Handle Area");
        Stretch(handleArea, 20, 0, 20, 0);
        RectTransform handle = Child(handleArea, "Handle");
        handle.sizeDelta = new Vector2(48, 0);
        handle.anchorMin = new Vector2(0, 0);
        handle.anchorMax = new Vector2(0, 1);
        Image hi = AddImage(handle.gameObject, "RoundButton1_wood", Color.white, 1f);
        hi.raycastTarget = true;
        bgi.raycastTarget = true;
        s.fillRect = fill;
        s.handleRect = handle;
        s.targetGraphic = hi;
        s.direction = Slider.Direction.LeftToRight;
    }

    static void MakeToggle(GameObject go, string label)
    {
        Toggle t = go.AddComponent<Toggle>();
        RectTransform box = Child(go.transform, "Box");
        box.anchorMin = new Vector2(0, 0.5f);
        box.anchorMax = new Vector2(0, 0.5f);
        box.pivot = new Vector2(0, 0.5f);
        box.sizeDelta = new Vector2(56, 60);
        Image bi = AddImage(box.gameObject, "Checkbox2_unchecked", Color.white, 1f);
        bi.raycastTarget = true;
        RectTransform mark = Child(box, "Tick");
        Stretch(mark, 0, 0, 0, 0);
        Image mi = AddImage(mark.gameObject, "Checkbox2_checked", Color.white, 1f);
        RectTransform lab = Child(go.transform, "Label");
        Stretch(lab, 76, 0, 0, 0);
        AddText(lab.gameObject, label, true, 30, HexColor("#4a2817"), TextAnchor.MiddleLeft, false);
        t.targetGraphic = bi;
        t.graphic = mi;
        t.isOn = true;
    }

    public static GameObject BuildUIObject()
    {
        TextAsset layout = AssetDatabase.LoadAssetAtPath<TextAsset>(LayoutFile);
        GameObject canvasGo = new GameObject("Rat Feast UI", typeof(RectTransform));
        Canvas canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 10;
        CanvasScaler scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;
        canvasGo.AddComponent<GraphicRaycaster>();
        RatUI ui = canvasGo.AddComponent<RatUI>();
        if (layout == null)
        {
            Debug.LogError("Rat Feast: missing " + LayoutFile);
            return canvasGo;
        }
        Dictionary<string, Transform> made = new Dictionary<string, Transform>();
        made[""] = canvasGo.transform;
        foreach (object d in RatJson.Arr(RatJson.Parse(layout.text), "items"))
        {
            string path = RatJson.Str(d, "n", "");
            int cut = path.LastIndexOf('/');
            string parentPath = cut >= 0 ? path.Substring(0, cut) : "";
            string name = cut >= 0 ? path.Substring(cut + 1) : path;
            Transform parent = made.ContainsKey(parentPath) ? made[parentPath] : canvasGo.transform;
            RectTransform rt = Child(parent, name);
            PlaceItem(rt, d);
            string type = RatJson.Str(d, "t", "panel");
            Color c = HexColor(RatJson.Str(d, "c", "#ffffff"));
            float bs = RatJson.Num(d, "bs", 1f);
            string sprite = RatJson.Str(d, "s", "");
            if (type == "panel" || type == "image")
            {
                Image img = AddImage(rt.gameObject, sprite, c, bs);
                img.preserveAspect = RatJson.Bool(d, "preserve", false);
                if (RatJson.Bool(d, "cover", false) && img.sprite != null)
                {
                    AspectRatioFitter fit = rt.gameObject.AddComponent<AspectRatioFitter>();
                    fit.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
                    fit.aspectRatio = img.sprite.rect.width / Mathf.Max(1f, img.sprite.rect.height);
                }
                float rot = RatJson.Num(d, "rot", 0);
                if (rot != 0) rt.localEulerAngles = new Vector3(0, 0, rot);
            }
            else if (type == "button")
            {
                Image img = AddImage(rt.gameObject, sprite, c, bs);
                img.raycastTarget = true;
                Button b = rt.gameObject.AddComponent<Button>();
                b.targetGraphic = img;
                ColorBlock colors = b.colors;
                colors.highlightedColor = new Color(1f, 0.93f, 0.75f);
                colors.selectedColor = new Color(1f, 0.88f, 0.55f);
                colors.pressedColor = new Color(0.85f, 0.75f, 0.6f);
                b.colors = colors;
                if (RatJson.Bool(d, "plainbutton", false)) b.transition = Selectable.Transition.None;
            }
            else if (type == "text")
            {
                AddText(rt.gameObject, RatJson.Str(d, "txt", ""), RatJson.Str(d, "f", "body") == "head", (int)RatJson.Num(d, "fs", 24), HexColor(RatJson.Str(d, "col", "#4a2817")), Align(RatJson.Str(d, "al", "MC")), RatJson.Bool(d, "sh", false));
            }
            else if (type == "slider")
            {
                MakeSlider(rt.gameObject);
            }
            else if (type == "toggle")
            {
                MakeToggle(rt.gameObject, RatJson.Str(d, "label", ""));
            }
            rt.gameObject.SetActive(RatJson.Bool(d, "on", true));
            made[path] = rt;
            ui.paths.Add(path);
            ui.objects.Add(rt.gameObject);
        }
        return canvasGo;
    }

    static void BuildUI()
    {
        EditorUtility.DisplayProgressBar("Rat Feast", "Building the Cozy UI", 0.5f);
        GameObject canvasGo = BuildUIObject();
        MakeFolder(PrefabRoot + "/UI");
        PrefabUtility.SaveAsPrefabAsset(canvasGo, PrefabRoot + "/UI/PF_RatFeastUI.prefab");
        Object.DestroyImmediate(canvasGo);
    }

    static GameObject Group(Transform parent, string name)
    {
        GameObject g = new GameObject(name);
        g.transform.SetParent(parent, false);
        return g;
    }

    static void SetStatic(GameObject go)
    {
        foreach (Transform t in go.GetComponentsInChildren<Transform>(true))
        {
            if (t.GetComponent<RatBillboard>() != null || t.GetComponent<Light>() != null)
            {
                continue;
            }
            GameObjectUtility.SetStaticEditorFlags(t.gameObject, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccludeeStatic);
        }
    }

    static string PrefabPath(string bundle)
    {
        return PrefabRoot + "/" + RatPaths.Folder(bundle) + "/" + RatPaths.PrefabName(bundle) + ".prefab";
    }

    static GameObject PlaceActor(string bundle, string fallback, Transform group, string kind, string id, string label, float x, float y, float z, float yaw)
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath(bundle));
        if (prefab == null && fallback.Length > 0) prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath(fallback));
        if (prefab == null)
        {
            Debug.LogWarning("Rat Feast: no prefab for " + bundle);
            return null;
        }
        GameObject go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, group);
        go.name = label;
        go.transform.localPosition = new Vector3(-x, y, z);
        go.transform.localRotation = Quaternion.Euler(0f, -yaw * Mathf.Rad2Deg, 0f);
        RatActor a = go.AddComponent<RatActor>();
        a.kind = kind;
        a.id = id;
        return go;
    }

    static string CharacterName(string preset)
    {
        TextAsset t = AssetDatabase.LoadAssetAtPath<TextAsset>(ArtFolder + "/Characters.json");
        object all = t != null ? RatJson.Parse(t.text) : null;
        return RatJson.Str(RatJson.Obj(RatJson.Obj(all, "characters"), preset), "name", RatPaths.Title(preset));
    }

    static void MakeBasics(string levelId, Transform world, Color bg)
    {
        GameObject camGo = new GameObject("Main Camera");
        camGo.tag = "MainCamera";
        Camera cam = camGo.AddComponent<Camera>();
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = bg;
        cam.nearClipPlane = 0.004f * S;
        cam.farClipPlane = 40f * S;
        cam.fieldOfView = 72f;
        camGo.AddComponent<AudioListener>();
        GameObject game = new GameObject("Game [RatGame]");
        RatGame g = game.AddComponent<RatGame>();
        g.levelId = levelId;
        g.world = world;
        GameObject uiPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabRoot + "/UI/PF_RatFeastUI.prefab");
        if (uiPrefab != null)
        {
            PrefabUtility.InstantiatePrefab(uiPrefab);
        }
        GameObject es = new GameObject("EventSystem");
        es.AddComponent<EventSystem>();
        es.AddComponent<StandaloneInputModule>();
    }

    static void BuildScenes()
    {
        MakeFolder(SceneRoot);
        for (int i = 0; i < SceneNames.Length; i++)
        {
            EditorUtility.DisplayProgressBar("Rat Feast: building scenes", SceneNames[i], i / (float)SceneNames.Length);
            Scene s = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            GameObject world = new GameObject("World (x10)");
            world.transform.localScale = Vector3.one * S;
            if (SceneLevels[i] == "title")
            {
                MakeBasics("title", world.transform, new Color(0.08f, 0.05f, 0.03f));
            }
            else
            {
                BuildLevelScene(SceneLevels[i], world.transform);
            }
            EditorSceneManager.SaveScene(s, SceneRoot + "/" + SceneNames[i] + ".unity");
        }
        List<EditorBuildSettingsScene> list = new List<EditorBuildSettingsScene>();
        for (int i = 0; i < SceneNames.Length; i++)
        {
            list.Add(new EditorBuildSettingsScene(SceneRoot + "/" + SceneNames[i] + ".unity", true));
        }
        EditorBuildSettings.scenes = list.ToArray();
    }

    static void BuildLevelScene(string id, Transform world)
    {
        string bundle = "Level_" + id;
        RatBundle b = LoadSource(bundle);
        if (b == null)
        {
            MakeBasics(id, world, Color.black);
            return;
        }
        object extra = b.extra;
        object def = RatJson.Obj(extra, "def");
        object env = RatJson.Obj(extra, "env");
        string levelName = RatJson.Str(def, "name", id);
        SaveMeshesAndMaterials(b.root, "Levels", bundle);
        Transform room = Group(world, "Room").transform;
        Transform props = Group(world, "Props").transform;
        Transform lights = Group(world, "Lights").transform;
        Transform family = Group(world, "Family").transform;
        Transform watchers = Group(world, "Watchers").transform;
        Transform ingredients = Group(world, "Ingredients").transform;
        Transform gameplay = Group(world, "Gameplay").transform;
        HashSet<Transform> propRoots = new HashSet<Transform>();
        Dictionary<Transform, string> propType = new Dictionary<Transform, string>();
        Dictionary<Transform, string> propId = new Dictionary<Transform, string>();
        foreach (object p in RatJson.Arr(extra, "props"))
        {
            foreach (object n in RatJson.Arr(p, "nodes"))
            {
                Transform t = b.Node((int)RatJson.ToNum(n, -1));
                if (t == null) continue;
                propRoots.Add(t);
                propType[t] = RatJson.Str(p, "type", "");
                propId[t] = RatJson.Str(p, "id", "");
            }
        }
        HashSet<Transform> moving = new HashSet<Transform>();
        foreach (string listName in new string[] { "hummers", "targets", "pots", "crumbs", "balls" })
        {
            foreach (object o in RatJson.Arr(env, listName))
            {
                foreach (string field in new string[] { "mesh", "soup", "g" })
                {
                    Transform t = b.NodeFromRef(RatJson.Get(o, field));
                    if (t != null) moving.Add(t);
                }
            }
        }
        List<Transform> top = new List<Transform>();
        foreach (Transform t in b.root.transform) top.Add(t);
        foreach (Transform t in top)
        {
            if (propRoots.Contains(t))
            {
                t.SetParent(props, false);
            }
            else if (t.GetComponent<Light>() != null || t.name.Contains("Sky light"))
            {
                t.SetParent(lights, false);
            }
            else
            {
                t.SetParent(room, false);
            }
        }
        b.root.name = "Level data [RatNodes]";
        b.root.transform.SetParent(gameplay, false);
        AddNodes(b.root, b);
        SetStatic(room.gameObject);
        string propFolder = PrefabRoot + "/Props/" + Safe(levelName);
        MakeFolder(propFolder);
        HashSet<string> used = new HashSet<string>();
        foreach (Transform t in new List<Transform>(propRoots))
        {
            bool isMoving = System.Array.IndexOf(MovingTypes, propType[t]) >= 0;
            foreach (Transform c in t.GetComponentsInChildren<Transform>(true))
            {
                if (moving.Contains(c)) isMoving = true;
            }
            if (!isMoving) SetStatic(t.gameObject);
            string file = Unique("PF_" + Safe(t.name.Split('[')[0]) + "_" + Safe(propId[t]), used);
            PrefabUtility.SaveAsPrefabAssetAndConnect(t.gameObject, propFolder + "/" + file + ".prefab", InteractionMode.AutomatedAction);
        }
        PrefabUtility.SaveAsPrefabAssetAndConnect(room.gameObject, propFolder + "/PF_Room_" + Safe(levelName) + ".prefab", InteractionMode.AutomatedAction);
        foreach (object n in RatJson.Arr(def, "npcs"))
        {
            string preset = RatJson.Str(n, "preset", "grandpa");
            string nid = RatJson.Str(n, "id", preset);
            float x = RatJson.Num(n, "x", 0), z = RatJson.Num(n, "z", 0);
            List<object> face = RatJson.Arr(n, "face");
            float yaw = face.Count >= 2 ? Mathf.Atan2(RatJson.NumAt(face, 0, x) - x, RatJson.NumAt(face, 1, z + 1) - z) : 0f;
            PlaceActor("Rodent_" + preset, "Rodent_grandpa", family, "npc", nid, CharacterName(preset) + " [" + nid + "]", x, RatJson.Num(n, "y", 0), z, yaw);
        }
        foreach (object w in RatJson.Arr(def, "watchers"))
        {
            PlaceWatcher(w, watchers, true);
        }
        object ext = RatJson.Obj(RatJson.Obj(def, "backfire"), "exterminator");
        if (ext != null)
        {
            GameObject x = PlaceWatcher(ext, watchers, false);
            if (x != null)
            {
                x.name += " (arrives at Backfire 2)";
                x.SetActive(false);
            }
        }
        foreach (object it in RatJson.Arr(def, "items"))
        {
            string model = RatJson.Str(it, "model", "crumb");
            string iid = RatJson.Str(it, "id", model);
            string itemBundle = model.StartsWith("tt:") ? "TT_" + model.Substring(3).Replace("/", "_") : "Item_" + model;
            PlaceActor(itemBundle, "Item_crumb", ingredients, "item", iid, RatPaths.Title(RatJson.Str(it, "name", iid)) + " [" + iid + "]", RatJson.Num(it, "x", 0), RatJson.Num(it, "y", 0), RatJson.Num(it, "z", 0), 0f);
        }
        object sp = RatJson.Obj(def, "spawn");
        GameObject spawn = Group(gameplay, "Ruby's spawn point");
        spawn.transform.localPosition = new Vector3(-RatJson.Num(sp, "x", 0), 0f, RatJson.Num(sp, "z", 0));
        spawn.transform.localRotation = Quaternion.Euler(0f, -RatJson.Num(sp, "yaw", 0) * Mathf.Rad2Deg, 0f);
        object fog = RatJson.Obj(extra, "fog");
        if (fog != null)
        {
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = RatMaterials.Hex((int)RatJson.Num(fog, "c", 0));
            RenderSettings.fogStartDistance = RatJson.Num(fog, "n", 2) * S;
            RenderSettings.fogEndDistance = RatJson.Num(fog, "f", 10) * S;
        }
        RenderSettings.skybox = null;
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
        float hi = b.hemiIntensity > 0 ? b.hemiIntensity : 1f;
        RenderSettings.ambientSkyColor = b.hemiSky * 0.62f * hi;
        RenderSettings.ambientGroundColor = b.hemiGround * 0.62f * hi;
        RenderSettings.ambientEquatorColor = Color.Lerp(RenderSettings.ambientSkyColor, RenderSettings.ambientGroundColor, 0.5f);
        Color bg = RatJson.Has(extra, "bg") ? RatMaterials.Hex((int)RatJson.Num(extra, "bg", 0)) : new Color(0.12f, 0.08f, 0.05f);
        MakeBasics(id, world, bg);
    }

    static GameObject PlaceWatcher(object w, Transform group, bool on)
    {
        string type = RatJson.Str(w, "type", "cat");
        string wid = RatJson.Str(w, "id", type);
        string bundle = type == "cat" ? "Watcher_cat" : type == "cutout" ? "Watcher_cutout" : "Human_" + type;
        string label = type == "cat" ? "The cat" : type == "cutout" ? "Cardboard cat" : RatPaths.Title(type);
        return PlaceActor(bundle, "Human_shopkeeper", group, "watcher", wid, label + " [" + wid + "]", RatJson.Num(w, "x", 0), 0f, RatJson.Num(w, "z", 0), RatJson.Num(w, "yaw", 0));
    }
}

public class RatFeastImport : AssetPostprocessor
{
    static Vector4 Border(string file)
    {
        switch (file)
        {
            case "UI_CardRegular1_wood": return new Vector4(44, 44, 44, 92);
            case "UI_CardRegular1_red": return new Vector4(44, 44, 44, 92);
            case "UI_InventoryHotbar": return new Vector4(40, 22, 40, 22);
            case "UI_ItemSlot1": return new Vector4(40, 40, 40, 40);
            case "UI_ItemSlotSelected1": return new Vector4(40, 40, 40, 40);
            case "UI_NoteContainerSimple": return new Vector4(80, 30, 30, 30);
            case "UI_RoundButton2_white": return new Vector4(76, 64, 76, 58);
            case "UI_SquareButton1_wood": return new Vector4(46, 56, 46, 46);
            case "UI_SquareButton2_wood": return new Vector4(70, 56, 70, 46);
            case "UI_WoodenContainer1": return new Vector4(60, 60, 60, 60);
        }
        return Vector4.zero;
    }

    void OnPreprocessTexture()
    {
        TextureImporter t = (TextureImporter)assetImporter;
        if (assetPath.Contains("/Resources/RatFeast/UI/"))
        {
            t.textureType = TextureImporterType.Sprite;
            t.spriteImportMode = SpriteImportMode.Single;
            t.spriteBorder = Border(Path.GetFileNameWithoutExtension(assetPath));
            t.mipmapEnabled = false;
            t.alphaIsTransparency = true;
            t.wrapMode = TextureWrapMode.Clamp;
            t.textureCompression = TextureImporterCompression.Uncompressed;
        }
        else if (assetPath.Contains("/Resources/RatFeast/Art/"))
        {
            t.textureType = TextureImporterType.Sprite;
            t.spriteImportMode = SpriteImportMode.Single;
            t.npotScale = TextureImporterNPOTScale.None;
            t.mipmapEnabled = false;
            t.alphaIsTransparency = true;
            t.wrapMode = TextureWrapMode.Clamp;
            t.textureCompression = TextureImporterCompression.Uncompressed;
        }
    }
}
