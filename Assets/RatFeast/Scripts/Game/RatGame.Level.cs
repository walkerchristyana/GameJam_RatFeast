/*
ALGORITHM: RatGame.Level (builds a level from its model file and runs its tasks, props and endings)

1. StartLevel(id) runs as a coroutine so the loading screen can show first:
   1.1 Show the loading card with the level's name and tip, and wait one frame.
   1.2 Forget which of this level's ingredients were taken home or lost last time (a fresh try).
   1.3 BuildLevel: find the scene's "Level data" (RatNodes made by the builder): the room and every prop are already in the scene.
       1.3.1 Read the level data from the bundle's extra text: def (the level design) and env (collision boxes,
             floor zones, climbs, hiding spots, water, music, fridges, benches, targets, pots, crumbs, yarn balls).
       1.3.2 Set the background colour, fog and the soft sky light from the room's mood.
       1.3.3 Find each prop's object by id, and the moving parts inside it (clock hands, cabinet doors, traps...).
       1.3.4 Add the family, the watchers (cat, cardboard cat, humans) and the ingredients. Each one placed in the scene
             (marked with RatActor) is used where it stands; anything missing is made from its prefab in Resources.
       1.3.5 Add the E actions: eat magic crumbs, hide in boxes, mix at spice benches, look at the shaker shelf.
       1.3.6 Turn every task in def.steps into an RStep with a "where is it" function and a "is it done" function.
       1.3.7 Furniture that never moves was marked Static by the builder, so Unity draws it in big batches.
   1.4 Reset Ruby: shaker and blends for this level, sparks, nothing carried, standing at the spawn.
   1.5 Save this level as the place to continue from.
   1.6 Hide the loading card. Show the opening story cards if there are any, then start task 1 and lock the mouse.
2. Tasks: StartStep shows the task and its hint. CheckSteps (every frame) asks the current task if it is done;
   if so it runs its side effects (family members move to new spots), dings, and starts the next one.
   After the last task the level is complete.
3. LevelComplete loads the next scene in the story order, or after The Feast shows the happy ending.
   FailedChef (Backfire 3) shows the cold, rainy ending with a button to try the level again.
4. UpdateSystems: fridges switch their hum on and off (the hum hides Ruby's steps),
   and yarn balls roll, bounce off furniture and make the cat chase them.
5. UpdateProps: clocks tell the real time and tick, record players spin, lamps flicker, magic crumbs spin and bob,
   the apartment door swings open at Backfire 2, cabinets shut at Backfire 1, and mousetraps appear and snap.
6. ToneShift: after a Backfire the room's light slowly turns cold and blue.
7. The recipe page remembers three lists in PlayerPrefs: ingredients brought home, ingredients lost,
   and smudged lines Ruby has worked out.
*/
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public partial class RatGame
{
    bool levelReady;
    float levelT;
    object def;
    object env;
    RatBundle levelBundle;
    string levelName = "";
    string levelLabel = "";
    float roomH = 1f;

    List<RBox> boxes = new List<RBox>();
    List<RZone> zones = new List<RZone>();
    List<RClimb> climbs = new List<RClimb>();
    List<RHide> hides = new List<RHide>();
    List<RInter> inter = new List<RInter>();
    List<RHummer> hummers = new List<RHummer>();
    List<RBench> benches = new List<RBench>();
    List<RTarget> targets = new List<RTarget>();
    List<RPot> pots = new List<RPot>();
    List<RCrumb> crumbs = new List<RCrumb>();
    List<RBall> balls = new List<RBall>();
    List<RMasker> maskers = new List<RMasker>();
    List<RMusic> musics = new List<RMusic>();
    List<Vector3> waters = new List<Vector3>();
    List<RWatcher> watchers = new List<RWatcher>();
    List<RNpc> npcs = new List<RNpc>();
    List<RItem> items = new List<RItem>();
    List<RStep> steps = new List<RStep>();
    List<RTip> tips = new List<RTip>();
    List<RPropAnim> propAnims = new List<RPropAnim>();
    List<Action<float>> updaters = new List<Action<float>>();
    List<string> levelBlends = new List<string>();
    Dictionary<string, bool> flags = new Dictionary<string, bool>();
    HashSet<string> doneIds = new HashSet<string>();
    Dictionary<string, object> propDefs = new Dictionary<string, object>();
    Dictionary<string, Transform> propRoots = new Dictionary<string, Transform>();
    Dictionary<Transform, Vector3> partBase = new Dictionary<Transform, Vector3>();
    HashSet<Transform> movingParts = new HashSet<Transform>();

    int stepIndex;
    Vector3 spawn;
    float spawnYaw;
    int hearts = -1;
    int maxHearts = 3;
    int spotted;
    int sparksUsed;
    int backfire;
    float tone;
    bool hasBackfire;
    bool levelFailed;
    Action autoStash;
    Color hemiSkyBase, hemiGroundBase;
    float hemiI = 1f;

    static readonly string[] RecipeIds = { "curry", "scotch", "allspice", "thyme", "scallions", "garlic", "onion", "coconut", "beans", "rice" };

    bool Flag(string name)
    {
        return flags.ContainsKey(name) && flags[name];
    }

    RStep CurStep()
    {
        return levelReady && stepIndex >= 0 && stepIndex < steps.Count ? steps[stepIndex] : null;
    }

    static Vector3 V3(object list)
    {
        List<object> l = list as List<object>;
        if (l == null) return Vector3.zero;
        return new Vector3(RatJson.NumAt(l, 0, 0), RatJson.NumAt(l, 1, 0), RatJson.NumAt(l, 2, 0));
    }

    static List<string[]> Lines(object list)
    {
        List<string[]> result = new List<string[]>();
        List<object> l = list as List<object>;
        if (l == null) return result;
        foreach (object o in l)
        {
            List<object> pair = o as List<object>;
            if (pair == null) continue;
            result.Add(new string[] { RatJson.StrAt(pair, 0, ""), RatJson.StrAt(pair, 1, "") });
        }
        return result;
    }

    static List<string> StrList(object v)
    {
        List<string> result = new List<string>();
        if (v is string)
        {
            result.Add((string)v);
            return result;
        }
        List<object> l = v as List<object>;
        if (l == null) return result;
        foreach (object o in l)
        {
            if (o is string) result.Add((string)o);
        }
        return result;
    }

    void StartLevel(string id, bool skipIntro, bool retry)
    {
        StartCoroutine(LevelRoutine(id, skipIntro, retry));
    }

    IEnumerator LevelRoutine(string id, bool skipIntro, bool retry)
    {
        state = "loading";
        levelNodes = FindLevelNodes(id);
        object peek = levelNodes != null ? RatJson.Obj(RatJson.Parse(levelNodes.extraJson), "def") : null;
        ShowLoading(RatJson.Str(peek, "name", id), RatJson.Str(peek, "tip", ""));
        yield return null;
        yield return null;
        if (peek == null)
        {
            ShowError("This scene has no level data for \"" + id + "\". In Unity, use the menu Rat Feast > Build Everything.");
            yield break;
        }
        HashSet<string> got = LoadSet("ratfeast-recipe-v1"), gone = LoadSet("ratfeast-gone-v1");
        foreach (object it in RatJson.Arr(peek, "items"))
        {
            string iid = RatJson.Str(it, "id", "");
            got.Remove(iid);
            gone.Remove(iid);
        }
        SaveSet("ratfeast-recipe-v1", got);
        SaveSet("ratfeast-gone-v1", gone);
        BuildLevel(id);
        P = new RPlayer();
        P.hasShaker = RatJson.Bool(def, "shaker", false);
        P.unlocked = P.hasShaker ? new List<string>(levelBlends) : new List<string>();
        P.blend = P.unlocked.Count > 0 ? P.unlocked[0] : "";
        P.sparks = P.maxSparks;
        RebuildVM();
        RespawnAt(spawn, spawnYaw);
        P.invuln = 2.5f;
        P.eyeH = STAND;
        PlaceCamera(new Vector3(P.pos.x, P.pos.y + P.eyeH * 0.86f, P.pos.z), P.pitch, P.yaw);
        PlayerPrefs.SetString("ratfeast-progress-v1", id);
        PlayerPrefs.Save();
        levelReady = true;
        yield return new WaitForSecondsRealtime(0.5f);
        HideLoading();
        List<object> intro = RatJson.Arr(def, "intro");
        if (intro.Count == 0)
        {
            intro = ExtraIntro(id);
        }
        if (intro.Count > 0 && !skipIntro)
        {
            ShowStory(intro, GoPlay);
        }
        else
        {
            GoPlay();
        }
    }

    List<object> ExtraIntro(string id)
    {
        List<object> cards = new List<object>();
        string art = "", text = "";
        if (id == "shop")
        {
            art = "city";
            text = "Saturday afternoon. Four ingredients made it home from Miss Odessa's kitchen. The rest are down the block, in the corner shop. Scraps knows a way in through the back wall.";
        }
        else if (id == "restaurant")
        {
            art = "sax";
            text = "Saturday evening. Music drifts out of the restaurant kitchen next door. Jamari and Megan found a hole by the bins. Rice and kidney beans, and the recipe is complete.";
        }
        else if (id == "cooking")
        {
            art = "family";
            text = "Sunday. Everybody is home, and for the first time in a long time, everybody is hungry for the same thing.";
        }
        if (art.Length > 0)
        {
            Dictionary<string, object> c = new Dictionary<string, object>();
            c["art"] = art;
            c["text"] = text;
            cards.Add(c);
        }
        return cards;
    }

    void GoPlay()
    {
        ShowHud(true);
        state = "play";
        SetBackfire(false);
        levelT = 0f;
        StartStep(0);
        RatInput.Lock();
    }

    void BuildLevel(string id)
    {
        levelBundle = RatBundle.FromNodes(levelNodes);
        object extra = levelBundle.extra;
        def = RatJson.Obj(extra, "def");
        env = RatJson.Obj(extra, "env");
        levelName = RatJson.Str(def, "name", id);
        levelLabel = RatJson.Str(def, "label", levelName);
        roomH = RatJson.Num(RatJson.Obj(def, "room"), "h", 1f);
        hasBackfire = RatJson.Has(def, "backfire");
        SetupMood(extra);
        foreach (object p in RatJson.Arr(def, "props"))
        {
            string pid = RatJson.Str(p, "id", "");
            if (pid.Length > 0) propDefs[pid] = p;
        }
        foreach (object p in RatJson.Arr(extra, "props"))
        {
            string pid = RatJson.Str(p, "id", "");
            List<object> ns = RatJson.Arr(p, "nodes");
            if (ns.Count > 0) propRoots[pid] = levelBundle.Node((int)RatJson.NumAt(ns, 0, -1));
        }
        ReadEnv();
        object sp = RatJson.Obj(def, "spawn");
        spawn = new Vector3(RatJson.Num(sp, "x", 0), 0f, RatJson.Num(sp, "z", 0));
        float sy = RatJson.Num(sp, "yaw", 0);
        spawnYaw = YawTo(Mathf.Sin(sy), Mathf.Cos(sy));
        hearts = RatJson.Has(def, "hearts") ? (int)RatJson.Num(def, "hearts", 3) : -1;
        maxHearts = hearts > 0 ? hearts : 3;
        foreach (object n in RatJson.Arr(def, "npcs")) AddNpc(n);
        foreach (object w in RatJson.Arr(def, "watchers")) MakeWatcher(w);
        foreach (object it in RatJson.Arr(def, "items")) AddItemDef(it);
        AddSystemActions();
        foreach (object t in RatJson.Arr(def, "tips"))
        {
            RTip tip = new RTip();
            tip.pos = new Vector3(RatJson.Num(t, "x", 0), 0, RatJson.Num(t, "z", 0));
            tip.r = RatJson.Num(t, "r", 0.35f);
            tip.text = RatJson.Str(t, "text", "");
            tips.Add(tip);
        }
        List<object> sd = RatJson.Arr(def, "steps");
        for (int i = 0; i < sd.Count; i++) steps.Add(CompileStep(sd[i], i));
        string from = "";
        foreach (RStep s in steps)
        {
            if (s.type == "talk") from = s.npcObj != null ? s.npcObj.name : "";
            else if (s.from.Length == 0) s.from = from;
        }
        foreach (RItem it in items)
        {
            int k = steps.FindIndex(s => RatJson.Str(s.d, "item", "") == it.id);
            it.availableFrom = k < 0 ? 0 : k;
        }
        foreach (string b in StrList(RatJson.Get(def, "blends")))
        {
            if (Blend(b) != null) levelBlends.Add(b);
        }
        SetupPropAnims();
    }

    void SetupMood(object extra)
    {
        object fog = RatJson.Obj(extra, "fog");
        if (fog != null)
        {
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = RatMaterials.Hex((int)RatJson.Num(fog, "c", 0));
            RenderSettings.fogStartDistance = RatJson.Num(fog, "n", 2) * S;
            RenderSettings.fogEndDistance = RatJson.Num(fog, "f", 10) * S;
        }
        else
        {
            RenderSettings.fog = false;
        }
        if (RatJson.Has(extra, "bg"))
        {
            cam.backgroundColor = RatMaterials.Hex((int)RatJson.Num(extra, "bg", 0));
        }
        hemiSkyBase = levelBundle.hemiSky;
        hemiGroundBase = levelBundle.hemiGround;
        hemiI = levelBundle.hemiIntensity > 0 ? levelBundle.hemiIntensity : 1f;
        RenderSettings.skybox = null;
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
        ApplyAmbient(Color.white, 0f);
        QualitySettings.shadowDistance = (roomH < 1f ? 4f : 9f) * S;
        QualitySettings.pixelLightCount = 6;
        foreach (Light l in worldRoot.GetComponentsInChildren<Light>(true))
        {
            if (l.type == LightType.Directional) l.intensity *= settingBright;
        }
    }

    void ApplyAmbient(Color cold, float k)
    {
        float m = 0.62f * settingBright * hemiI * (1f - 0.3f * k);
        Color sky = Color.Lerp(hemiSkyBase, cold, k * 0.75f) * m;
        Color ground = hemiGroundBase * m;
        RenderSettings.ambientSkyColor = sky;
        RenderSettings.ambientEquatorColor = Color.Lerp(sky, ground, 0.5f);
        RenderSettings.ambientGroundColor = ground;
    }

    void ReadEnv()
    {
        foreach (object o in RatJson.Arr(env, "boxes"))
        {
            RBox b = new RBox();
            b.x0 = RatJson.Num(o, "x0", 0); b.y0 = RatJson.Num(o, "y0", 0); b.z0 = RatJson.Num(o, "z0", 0);
            b.x1 = RatJson.Num(o, "x1", 0); b.y1 = RatJson.Num(o, "y1", 0); b.z1 = RatJson.Num(o, "z1", 0);
            b.solid = RatJson.Bool(o, "solid", true);
            b.sight = RatJson.Bool(o, "sight", true);
            b.cat = RatJson.Bool(o, "cat", true);
            b.wall = RatJson.Bool(o, "wall", false);
            b.propId = RatJson.Str(o, "propId", "");
            b.tag = RatJson.Str(o, "tag", "");
            b.mesh = levelBundle.NodeFromRef(RatJson.Get(o, "mesh"));
            boxes.Add(b);
        }
        foreach (object o in RatJson.Arr(env, "zones"))
        {
            RZone z = new RZone();
            z.type = RatJson.Str(o, "type", "");
            z.x0 = RatJson.Num(o, "x0", 0); z.z0 = RatJson.Num(o, "z0", 0);
            z.x1 = RatJson.Num(o, "x1", 0); z.z1 = RatJson.Num(o, "z1", 0);
            z.k = RatJson.Num(o, "k", 1);
            z.y0 = RatJson.Num(o, "y0", 0);
            z.y1 = RatJson.Num(o, "y1", 10);
            z.armed = RatJson.Bool(o, "armed", false);
            z.propId = RatJson.Str(o, "propId", "");
            zones.Add(z);
        }
        foreach (object o in RatJson.Arr(env, "climbs"))
        {
            RClimb c = new RClimb();
            c.x0 = RatJson.Num(o, "x0", 0); c.z0 = RatJson.Num(o, "z0", 0);
            c.x1 = RatJson.Num(o, "x1", 0); c.z1 = RatJson.Num(o, "z1", 0);
            c.y0 = RatJson.Num(o, "y0", 0); c.top = RatJson.Num(o, "top", 0.1f);
            c.propId = RatJson.Str(o, "propId", "");
            climbs.Add(c);
        }
        foreach (object o in RatJson.Arr(env, "hides"))
        {
            RHide h = new RHide();
            h.pos = V3(RatJson.Get(o, "pos"));
            h.exit = V3(RatJson.Get(o, "exit"));
            h.label = RatJson.Str(o, "label", "Hide");
            h.propId = RatJson.Str(o, "propId", "");
            h.cabinet = RatJson.Has(o, "on");
            hides.Add(h);
        }
        foreach (object o in RatJson.Arr(env, "waters")) waters.Add(V3(o));
        foreach (object o in RatJson.Arr(env, "hummers"))
        {
            RHummer h = new RHummer();
            h.pos = V3(RatJson.Get(o, "pos"));
            h.t = RatJson.Num(o, "t", 8);
            h.mesh = levelBundle.NodeFromRef(RatJson.Get(o, "mesh"));
            if (h.mesh != null)
            {
                h.baseX = h.mesh.localPosition.x;
                movingParts.Add(h.mesh);
            }
            hummers.Add(h);
        }
        foreach (object o in RatJson.Arr(env, "benches"))
        {
            RBench b = new RBench();
            b.top = V3(RatJson.Get(o, "top"));
            b.front = V3(RatJson.Get(o, "front"));
            b.propId = RatJson.Str(o, "propId", "");
            benches.Add(b);
        }
        foreach (object o in RatJson.Arr(env, "targets"))
        {
            RTarget t = new RTarget();
            t.pos = V3(RatJson.Get(o, "pos"));
            t.mesh = levelBundle.NodeFromRef(RatJson.Get(o, "mesh"));
            t.propId = RatJson.Str(o, "propId", "");
            if (t.mesh != null) movingParts.Add(t.mesh);
            targets.Add(t);
        }
        foreach (object o in RatJson.Arr(env, "pots"))
        {
            RPot p = new RPot();
            p.pos = V3(RatJson.Get(o, "pos"));
            p.soup = levelBundle.NodeFromRef(RatJson.Get(o, "soup"));
            p.propId = RatJson.Str(o, "propId", "");
            if (p.soup != null) movingParts.Add(p.soup);
            pots.Add(p);
        }
        foreach (object o in RatJson.Arr(env, "crumbs"))
        {
            RCrumb c = new RCrumb();
            c.pos = V3(RatJson.Get(o, "pos"));
            c.g = levelBundle.NodeFromRef(RatJson.Get(o, "g"));
            if (c.g != null) movingParts.Add(c.g);
            crumbs.Add(c);
        }
        foreach (object o in RatJson.Arr(env, "balls"))
        {
            RBall b = new RBall();
            b.pos = V3(RatJson.Get(o, "pos"));
            b.r = RatJson.Num(o, "r", 0.03f);
            b.g = levelBundle.NodeFromRef(RatJson.Get(o, "g"));
            if (b.g != null) movingParts.Add(b.g);
            balls.Add(b);
        }
        foreach (object o in RatJson.Arr(env, "maskers"))
        {
            RMasker m = new RMasker();
            m.pos = V3(RatJson.Get(o, "pos"));
            m.r = RatJson.Num(o, "r", 1);
            maskers.Add(m);
        }
        foreach (object o in RatJson.Arr(env, "music"))
        {
            RMusic m = new RMusic();
            m.pos = V3(RatJson.Get(o, "pos"));
            m.vol = RatJson.Num(o, "vol", 1);
            m.r = RatJson.Num(o, "r", 2);
            musics.Add(m);
        }
        foreach (object o in RatJson.Arr(env, "inter"))
        {
            if (RatJson.Str(o, "kind", "") != "shelf") continue;
            RInter i = new RInter();
            i.pos = V3(RatJson.Get(o, "pos"));
            i.r = RatJson.Num(o, "r", 0.25f);
            i.kind = "shelf";
            i.propId = RatJson.Str(o, "propId", "");
            inter.Add(i);
        }
    }

    Vector3? PropWorld(string id, float dy)
    {
        if (!propDefs.ContainsKey(id)) return null;
        object p = propDefs[id];
        return new Vector3(RatJson.Num(p, "x", 0), RatJson.Num(p, "y", 0) + dy, RatJson.Num(p, "z", 0));
    }

    string PropType(string id)
    {
        return propDefs.ContainsKey(id) ? RatJson.Str(propDefs[id], "type", "") : "";
    }

    Vector3? HoleFront(string id)
    {
        if (!propDefs.ContainsKey(id)) return null;
        object p = propDefs[id];
        int r = (((int)RatJson.Num(p, "rot", 0) % 4) + 4) % 4;
        int[] ax = { 0, 1, 0, -1 };
        int[] az = { 1, 0, -1, 0 };
        return new Vector3(RatJson.Num(p, "x", 0) + ax[r] * 0.05f, 0f, RatJson.Num(p, "z", 0) + az[r] * 0.05f);
    }

    RatNodes levelNodes;
    HashSet<RatActor> usedActors = new HashSet<RatActor>();

    RatNodes FindLevelNodes(string id)
    {
        foreach (RatNodes rn in FindObjectsByType<RatNodes>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (rn.bundleName == "Level_" + id) return rn;
        }
        return null;
    }

    RatBundle SceneActor(string kind, string id)
    {
        foreach (RatActor a in FindObjectsByType<RatActor>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (a.kind != kind || a.id != id || usedActors.Contains(a)) continue;
            RatNodes rn = a.GetComponent<RatNodes>();
            if (rn == null) continue;
            usedActors.Add(a);
            a.gameObject.SetActive(true);
            return RatBundle.FromNodes(rn);
        }
        return null;
    }

    static Vector3 GameFromWorld(Vector3 p)
    {
        return new Vector3(-p.x / S, p.y / S, p.z / S);
    }

    static float YawOf(Transform t)
    {
        return -t.eulerAngles.y * Mathf.Deg2Rad;
    }

    RatBundle LoadModel(string bundleName, string fallback)
    {
        GameObject prefab = Resources.Load<GameObject>(RatPaths.Resource(bundleName));
        if (prefab == null && fallback.Length > 0) prefab = Resources.Load<GameObject>(RatPaths.Resource(fallback));
        if (prefab != null)
        {
            GameObject go = Instantiate(prefab, worldRoot, false);
            go.name = prefab.name;
            RatBundle made = RatBundle.FromNodes(go.GetComponent<RatNodes>());
            if (made != null) return made;
        }
        RatBundle b = new RatBundle();
        b.root = new GameObject(bundleName + " (missing: run Rat Feast > Build Everything)");
        InWorld(b.root.transform);
        b.nodes.Add(b.root.transform);
        b.extra = RatJson.Parse("{}");
        return b;
    }

    RModel ModelFrom(RatBundle b)
    {
        RModel m = new RModel();
        m.g = b.root.transform;
        object refs = RatJson.Obj(b.extra, "refs");
        m.body = b.NodeFromRef(RatJson.Get(refs, "body"));
        m.head = b.NodeFromRef(RatJson.Get(refs, "head"));
        m.tail = b.NodeFromRef(RatJson.Get(refs, "tail"));
        m.zzz = b.NodeFromRef(RatJson.Get(refs, "zzz"));
        m.bell = b.NodeFromRef(RatJson.Get(refs, "bell"));
        m.board = b.NodeFromRef(RatJson.Get(refs, "board"));
        foreach (object r in RatJson.Arr(refs, "legs")) { Transform t = b.NodeFromRef(r); if (t != null) m.legs.Add(t); }
        foreach (object r in RatJson.Arr(refs, "arms")) { Transform t = b.NodeFromRef(r); if (t != null) m.arms.Add(t); }
        foreach (object r in RatJson.Arr(refs, "eyes")) { Transform t = b.NodeFromRef(r); if (t != null) m.eyes.Add(t); }
        m.ph = RatJson.Num(refs, "ph", UnityEngine.Random.value * 6f);
        m.name = RatJson.Str(refs, "name", "");
        foreach (Renderer r in m.g.GetComponentsInChildren<Renderer>(true))
        {
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
        return m;
    }

    void AddNpc(object d)
    {
        string preset = RatJson.Str(d, "preset", "grandpa");
        string nid = RatJson.Str(d, "id", preset);
        RatBundle placed = SceneActor("npc", nid);
        RatBundle b = placed ?? LoadModel("Rodent_" + preset, "Rodent_grandpa");
        RNpc n = new RNpc();
        n.id = nid;
        n.r = ModelFrom(b);
        object chars = RatJson.Obj(RatJson.Parse(ArtText("Characters")), "characters");
        n.name = RatJson.Str(d, "name", RatJson.Str(RatJson.Obj(chars, preset), "name", preset));
        float x = RatJson.Num(d, "x", 0), y = RatJson.Num(d, "y", 0), z = RatJson.Num(d, "z", 0);
        List<object> face = RatJson.Arr(d, "face");
        float fx = face.Count >= 2 ? RatJson.NumAt(face, 0, x) : x;
        float fz = face.Count >= 2 ? RatJson.NumAt(face, 1, z + 1) : z + 1;
        n.pos = new Vector3(x, y, z);
        n.yaw = FaceYaw(fx - x, fz - z);
        if (placed != null)
        {
            n.pos = GameFromWorld(n.r.g.position);
            n.yaw = YawOf(n.r.g);
            x = n.pos.x;
            y = n.pos.y;
            z = n.pos.z;
        }
        if (placed == null) n.r.g.name = n.name + " [" + nid + "]";
        SetGamePos(n.r.g, n.pos);
        SetYaw(n.r.g, n.yaw);
        foreach (object m in RatJson.Arr(d, "moves")) n.moves.Add(m);
        n.box = new RBox();
        n.box.x0 = x - 0.03f; n.box.y0 = y; n.box.z0 = z - 0.03f;
        n.box.x1 = x + 0.03f; n.box.y1 = y + 0.06f; n.box.z1 = z + 0.03f;
        n.box.sight = false;
        n.box.cat = false;
        boxes.Add(n.box);
        npcs.Add(n);
        RInter i = new RInter();
        i.pos = n.pos;
        i.r = 0.3f;
        i.kind = "npc";
        i.label = () => n.handIn != null && n.handIn.enabled() ? n.handIn.label() : "Talk to " + n.name;
        i.enabled = () =>
        {
            if (ConvoActive()) return false;
            if (n.handIn != null && n.handIn.enabled()) return true;
            RStep s = CurStep();
            return s != null && s.npcObj == n && s.type == "talk" && !s.talked;
        };
        i.act = () =>
        {
            if (n.handIn != null && n.handIn.enabled()) n.handIn.act();
            else TalkTo(n);
        };
        n.r.body = n.r.body != null ? n.r.body : n.r.g;
        inter.Add(i);
        npcInter[n] = i;
    }

    Dictionary<RNpc, RInter> npcInter = new Dictionary<RNpc, RInter>();

    void MoveNpc(RNpc n, float x, float z, List<object> face)
    {
        n.pos = new Vector3(x, n.pos.y, z);
        SetGamePos(n.r.g, n.pos);
        if (face != null && face.Count >= 2)
        {
            n.yaw = FaceYaw(RatJson.NumAt(face, 0, x) - x, RatJson.NumAt(face, 1, z) - z);
            SetYaw(n.r.g, n.yaw);
        }
        n.box.x0 = x - 0.03f; n.box.z0 = z - 0.03f; n.box.x1 = x + 0.03f; n.box.z1 = z + 0.03f;
        if (npcInter.ContainsKey(n)) npcInter[n].pos = n.pos;
    }

    void TalkTo(RNpc n)
    {
        RStep s = CurStep();
        if (s == null || s.npcObj != n || s.talked) return;
        s.talked = true;
        n.talkT = 2.5f * s.lines.Count;
        Converse(s.lines, () => { s.heard = true; n.talkT = 0; });
    }

    static string ArtText(string name)
    {
        TextAsset t = Resources.Load<TextAsset>("RatFeast/Art/" + name);
        return t != null ? t.text : "{}";
    }

    void AddItemDef(object d)
    {
        string model = RatJson.Str(d, "model", "crumb");
        string iid = RatJson.Str(d, "id", model);
        RatBundle placed = SceneActor("item", iid);
        RatBundle b = placed ?? (model.StartsWith("tt:") ? LoadModel("TT_" + model.Substring(3).Replace("/", "_"), "Item_crumb") : LoadModel("Item_" + model, "Item_crumb"));
        RItem it = new RItem();
        it.id = iid;
        it.name = RatJson.Str(d, "name", model);
        it.slow = RatJson.Num(d, "slow", 0.8f);
        it.viewScale = RatJson.Num(d, "viewScale", 0.45f);
        it.trait = RatJson.Str(d, "trait", "");
        it.optional = RatJson.Bool(d, "optional", false);
        it.mesh = b.root.transform;
        if (placed == null) it.mesh.name = it.name + " [" + iid + "]";
        it.pos = placed != null ? GameFromWorld(it.mesh.position) : new Vector3(RatJson.Num(d, "x", 0), RatJson.Num(d, "y", 0), RatJson.Num(d, "z", 0));
        it.origin = it.pos;
        SetGamePos(it.mesh, it.pos);
        foreach (Renderer r in it.mesh.GetComponentsInChildren<Renderer>(true))
        {
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
        if (it.optional || it.trait.Length > 0)
        {
            Transform glow = MakeGlow(it.optional ? 0xffe7a3 : 0xfff4dc, 0.07f, 0.5f);
            glow.SetParent(it.mesh, false);
            glow.localPosition = new Vector3(0f, 0.03f, 0f);
        }
        items.Add(it);
        RInter i = new RInter();
        i.pos = it.pos;
        i.r = 0.13f;
        i.kind = "item";
        i.label = () => "Grab the " + it.name + (TraitWord(it.trait).Length > 0 ? " (" + TraitWord(it.trait) + ")" : "") + (it.optional ? " · bonus" : "");
        i.enabled = () => !it.carried && !it.stashed && !it.removed && P.carry == null && stepIndex >= it.availableFrom && P.climbing == null;
        i.act = () => Grab(it);
        itemInter[it] = i;
        inter.Add(i);
    }

    Dictionary<RItem, RInter> itemInter = new Dictionary<RItem, RInter>();

    void AddSystemActions()
    {
        foreach (RCrumb c0 in crumbs)
        {
            RCrumb c = c0;
            RInter i = new RInter();
            i.pos = c.pos;
            i.r = 0.12f;
            i.label = () => "Eat the magic crumb (+1 spark)";
            i.enabled = () => !c.used && P.hasShaker;
            i.act = () =>
            {
                c.used = true;
                if (c.g != null) c.g.gameObject.SetActive(false);
                P.sparks = Mathf.Min(P.maxSparks, P.sparks + 1);
                Sfx("magic", 1f);
                Burst(new Vector3(c.pos.x, 0.02f, c.pos.z), RatMaterials.Hex(0xb98cff), 18, 0.2f, 0.7f, 0.012f, 0f);
                Toast("+1 magic spark", 1.5f);
            };
            inter.Add(i);
        }
        foreach (RHide h0 in hides)
        {
            RHide h = h0;
            RInter i = new RInter();
            i.pos = h.pos;
            i.r = 0.32f;
            i.label = () => h.label;
            i.enabled = () => P.hidden == null && P.carry == null && !(h.cabinet && backfire >= 1);
            i.act = () => HideIn(h);
            inter.Add(i);
        }
        foreach (RBench b0 in benches)
        {
            RBench b = b0;
            RInter i = new RInter();
            i.pos = b.front;
            i.r = 0.17f;
            i.label = () =>
            {
                RStep s = CurStep();
                return s != null && s.type == "mix" && s.bench == b.propId ? "Mix " + BlendName(s.blend) + " into the shaker" : "Refill magic sparks";
            };
            i.enabled = () =>
            {
                RStep s = CurStep();
                return !ConvoActive() && P.transformT < 0 && (P.hasShaker || (s != null && s.type == "mix" && s.bench == b.propId));
            };
            i.act = () =>
            {
                RStep s = CurStep();
                if (s != null && s.type == "mix" && s.bench == b.propId && !Flag("mixed_" + s.blend))
                {
                    StartTransform(s.blend, b);
                    string near = NpcNameNear(b.top);
                    SayNow(near.Length > 0 ? near : "Lloyd", "Old glass shaker, meet " + BlendName(s.blend) + ". Watch it change!");
                }
                else
                {
                    P.sparks = P.maxSparks;
                    Sfx("magic", 1f);
                    Toast("Sparks refilled", 1.4f);
                }
            };
            inter.Add(i);
        }
        foreach (RInter i0 in inter.ToArray())
        {
            if (i0.kind != "shelf") continue;
            RInter i = i0;
            i.label = () => "Look at the shaker shelf";
            i.enabled = () => !ConvoActive();
            i.act = () =>
            {
                List<string> parts = new List<string>();
                foreach (object b in BlendList())
                {
                    if (parts.Count >= 5) break;
                    parts.Add(RatJson.Str(b, "name", "") + ": " + TypeName(RatJson.Str(b, "form", "glass")));
                }
                Hint("", "Lloyd's shelf. Each blend transforms your old glass shaker into its own shaker. " + string.Join(" · ", parts.ToArray()), 10f);
                flags["look_" + i.propId] = true;
            };
        }
    }

    string NpcNameNear(Vector3 p)
    {
        string best = "";
        float bd = 0.6f;
        foreach (RNpc n in npcs)
        {
            float d = Hyp(n.pos.x - p.x, n.pos.z - p.z);
            if (d < bd)
            {
                bd = d;
                best = n.name;
            }
        }
        return best;
    }

    Vector3? NearestOf(List<Vector3> pts)
    {
        Vector3? best = null;
        float bd = 1e9f;
        foreach (Vector3 q in pts)
        {
            float d = Hyp(q.x - P.pos.x, q.z - P.pos.z);
            if (d < bd)
            {
                bd = d;
                best = q;
            }
        }
        return best;
    }

    RNpc NpcById(string id)
    {
        return npcs.Find(n => n.id == id);
    }

    RItem ItemById(string id)
    {
        return items.Find(n => n.id == id);
    }

    string StepLabel(RStep s)
    {
        string itemName = s.itemObj != null ? s.itemObj.name : "?";
        switch (s.type)
        {
            case "talk": return "Talk to " + (s.npcObj != null ? s.npcObj.name : "?");
            case "get": return "Find the " + itemName;
            case "give":
                if (s.toNpc != null) return "Give the " + itemName + " to " + s.toNpc.name;
                return "Put the " + itemName + " in the " + (s.toProp != null ? PropType(RatJson.Str(s.toProp, "id", "")) : "spot");
            case "mix": return "Mix " + BlendName(s.blend);
            case "equip": return "Take out the shaker";
            case "hit": return "Shake a blend at the target";
            case "blend": return "Switch to " + BlendName(s.blend);
            case "exit": return "Go through the mouse hole";
            case "look": return "Take a look";
            case "key": return "Press " + s.key;
            case "stir": return "Stir the pot (hold E)";
            case "season": return "Shake a blend into the pot";
            case "hide": return "Hide inside something";
            case "reach": return "Get there";
            case "say": return "Listen";
            case "reveal": return "Read the recipe page";
            case "collect": return "Bring home the ingredients";
        }
        return s.type;
    }

    RStep CompileStep(object d, int index)
    {
        RStep s = new RStep();
        s.d = d;
        s.id = RatJson.Str(d, "id", "s" + (index + 1));
        s.type = RatJson.Str(d, "type", "");
        s.blend = RatJson.Str(d, "blend", "");
        s.bench = RatJson.Str(d, "bench", "");
        s.target = RatJson.Str(d, "target", "");
        s.pot = RatJson.Str(d, "pot", "");
        s.key = RatJson.Str(d, "key", "");
        s.from = RatJson.Str(d, "from", "");
        s.failOnCrunch = RatJson.Bool(d, "failOnCrunch", false);
        if (RatJson.Has(d, "resetTo")) s.resetTo = RatJson.Arr(d, "resetTo");
        List<object> fs = RatJson.Arr(d, "failSay");
        if (fs.Count >= 2) s.failSay = new string[] { RatJson.StrAt(fs, 0, ""), RatJson.StrAt(fs, 1, "") };
        string npc = RatJson.Str(d, "npc", "");
        if (npc.Length > 0) s.npcObj = NpcById(npc);
        string item = RatJson.Str(d, "item", "");
        if (item.Length > 0) s.itemObj = ItemById(item);
        string to = RatJson.Str(d, "to", "");
        if (to.Length > 0)
        {
            s.toNpc = NpcById(to);
            if (s.toNpc == null && propDefs.ContainsKey(to)) s.toProp = propDefs[to];
        }
        s.lines = Lines(RatJson.Get(d, "lines"));
        s.reply = Lines(RatJson.Get(d, "reply"));
        s.shortText = RatJson.Str(d, "short", "");
        if (s.shortText.Length == 0) s.shortText = StepLabel(s);
        object hint = RatJson.Get(d, "hint");
        if (hint is List<object>)
        {
            List<object> hl = (List<object>)hint;
            s.hint = new string[] { RatJson.StrAt(hl, 0, ""), RatJson.StrAt(hl, 1, "") };
        }
        else if (hint is string)
        {
            s.hint = new string[] { "", (string)hint };
        }
        RStep me = s;
        switch (s.type)
        {
            case "talk":
                s.at = () => me.npcObj != null ? (Vector3?)me.npcObj.pos : null;
                s.done = () => me.heard || me.npcObj == null;
                break;
            case "reach":
            {
                Vector3 p = new Vector3(RatJson.Num(d, "x", 0), 0, RatJson.Num(d, "z", 0));
                float r = RatJson.Num(d, "r", 0.15f);
                float minY = RatJson.Num(d, "minY", 0);
                s.at = () => p;
                s.done = () => Hyp(P.pos.x - p.x, P.pos.z - p.z) < r && (minY <= 0 || P.pos.y >= minY - 0.006f) && P.climbing == null;
                break;
            }
            case "get":
                s.at = () => me.itemObj != null ? (Vector3?)me.itemObj.pos : null;
                s.done = () => me.itemObj == null || P.carry == me.itemObj || me.itemObj.stashed;
                break;
            case "give":
                CompileGive(s);
                break;
            case "mix":
                s.at = () =>
                {
                    RBench b = benches.Find(x => x.propId == me.bench);
                    return b != null ? (Vector3?)b.top : null;
                };
                s.done = () => Flag("mixed_" + me.blend) && P.transformT < 0;
                break;
            case "equip":
                s.done = () => P.equipped;
                break;
            case "hit":
            {
                RTarget t = targets.Find(x => x.propId == me.target);
                s.at = () => t != null ? (Vector3?)t.pos : null;
                s.done = () => Flag("hit_" + me.target);
                break;
            }
            case "blend":
                s.done = () => P.blend == me.blend;
                break;
            case "look":
            {
                string prop = RatJson.Str(d, "prop", "");
                s.at = () => PropWorld(prop, 0.05f);
                s.done = () => Flag("look_" + prop);
                break;
            }
            case "key":
                s.done = () => Flag("key_" + me.key);
                break;
            case "hide":
                s.done = () => P.hidden != null;
                break;
            case "stir":
            {
                float secs = RatJson.Num(d, "secs", 3);
                s.at = () =>
                {
                    RPot q = pots.Find(x => x.propId == me.pot);
                    return q != null ? (Vector3?)q.pos : null;
                };
                RInter i = new RInter();
                Vector3? pw = PropWorld(s.pot, 0);
                i.pos = pw.HasValue ? pw.Value : Vector3.zero;
                i.r = 0.22f;
                i.hold = true;
                i.label = () => "Hold E to stir · " + Mathf.RoundToInt(me.progress / secs * 100f) + "%";
                i.enabled = () => CurStep() == me && P.carry == null && !ConvoActive();
                i.act = () => { };
                i.holdTick = (dt) =>
                {
                    me.progress += dt;
                    RPot q = pots.Find(x => x.propId == me.pot);
                    if (q != null && q.soup != null)
                    {
                        q.soup.Rotate(0f, -dt * 6f * Mathf.Rad2Deg, 0f, Space.Self);
                        if (UnityEngine.Random.value < 0.3f) Burst(q.pos, RatMaterials.Hex(0xffd36b), 1, 0.05f, 0.5f, 0.006f, -0.1f);
                    }
                };
                inter.Add(i);
                s.done = () => me.progress >= secs;
                break;
            }
            case "season":
                s.at = () => PropWorld(me.pot, 0.14f);
                s.done = () => Flag("season_" + me.pot);
                break;
            case "say":
                s.onStart = () => Converse(me.lines, () => { me.heard = true; });
                s.done = () => me.heard;
                break;
            case "reveal":
            {
                List<string[]> after = Lines(RatJson.Get(d, "after"));
                s.onStart = () =>
                {
                    RatInput.Unlock();
                    List<object> cards = new List<object>();
                    Dictionary<string, object> c = new Dictionary<string, object>();
                    c["art"] = "page";
                    c["text"] = "Grandpa slides over a battered, grease-stained page. Half the ingredients are smudged out.";
                    cards.Add(c);
                    ShowStory(cards, () =>
                    {
                        AddKnown("");
                        if (after.Count > 0) Converse(after, () => { me.heard = true; });
                        else me.heard = true;
                        RatInput.Lock();
                    });
                };
                s.done = () => me.heard;
                break;
            }
            case "collect":
                CompileCollect(s);
                break;
            case "exit":
            {
                List<Vector3> fronts = new List<Vector3>();
                foreach (string h in StrList(RatJson.Get(d, "hole")))
                {
                    Vector3? f = HoleFront(h);
                    if (f.HasValue) fronts.Add(f.Value);
                }
                string label = RatJson.Str(d, "label", "Go through the mouse hole");
                s.at = () => NearestOf(fronts);
                foreach (Vector3 front in fronts)
                {
                    RInter i = new RInter();
                    i.pos = front;
                    i.r = 0.18f;
                    i.label = () => label;
                    i.enabled = () => CurStep() == me && !ConvoActive();
                    i.act = () =>
                    {
                        if (autoStash != null) autoStash();
                        flags["exit_" + me.id] = true;
                        Sfx("door", 0.5f);
                    };
                    inter.Add(i);
                }
                s.done = () => Flag("exit_" + me.id) && !ConvoActive();
                break;
            }
            default:
                s.done = () => true;
                break;
        }
        return s;
    }

    void CompileGive(RStep s)
    {
        RStep me = s;
        RItem it = s.itemObj;
        Vector3? tgt = s.toProp != null ? PropWorld(RatJson.Str(s.toProp, "id", ""), 0) : null;
        s.at = () => it != null && P.carry != it && !it.stashed ? (Vector3?)it.pos : me.toNpc != null ? (Vector3?)me.toNpc.pos : tgt;
        Action finish = () =>
        {
            if (me.reply.Count > 0) Converse(me.reply, () => { me.heard = true; });
            else me.heard = true;
        };
        Action give = () =>
        {
            RItem x = StashCarry();
            if (x == null) return;
            flags["gave_" + x.id] = true;
            if (levelId != "cooking") AddRecipe(x.id);
            if (me.toNpc != null) me.toNpc.talkT = 3f;
            if (me.toProp != null && RatJson.Str(me.toProp, "type", "") == "cookPot")
            {
                RPot pt = pots.Find(q => q.propId == RatJson.Str(me.toProp, "id", ""));
                if (pt != null)
                {
                    Burst(pt.pos, RatMaterials.Hex(0xffd36b), 16, 0.15f, 0.8f, 0.01f, -0.1f);
                    Sfx("bubble", 1f);
                }
            }
            finish();
        };
        if (s.toNpc != null)
        {
            RNpc n = s.toNpc;
            RHandIn prev = n.handIn;
            RHandIn h = new RHandIn();
            h.enabled = () => (CurStep() == me && P.carry == it && !ConvoActive()) || (prev != null && prev.enabled());
            h.label = () => CurStep() == me ? "Give the " + (it != null ? it.name : "") + " to " + n.name : prev.label();
            h.act = () =>
            {
                if (CurStep() == me) give();
                else prev.act();
            };
            n.handIn = h;
        }
        else if (s.toProp != null)
        {
            bool pot = RatJson.Str(s.toProp, "type", "") == "cookPot";
            RInter i = new RInter();
            i.pos = tgt.HasValue ? tgt.Value : Vector3.zero;
            i.r = 0.22f;
            i.label = () => (pot ? "Add the " : "Put the ") + (it != null ? it.name : "") + (pot ? " to the pot" : " here");
            i.enabled = () => CurStep() == me && P.carry == it && !ConvoActive();
            i.act = give;
            inter.Add(i);
        }
        s.done = () => me.heard;
    }

    void CompileCollect(RStep s)
    {
        RStep me = s;
        object d = s.d;
        List<RItem> need = new List<RItem>();
        List<RItem> opt = new List<RItem>();
        foreach (string id in StrList(RatJson.Get(d, "items"))) { RItem it = ItemById(id); if (it != null) need.Add(it); }
        foreach (string id in StrList(RatJson.Get(d, "optional"))) { RItem it = ItemById(id); if (it != null) opt.Add(it); }
        List<Vector3> holes = new List<Vector3>();
        foreach (string id in StrList(RatJson.Get(d, "stash")))
        {
            Vector3? f = HoleFront(id);
            if (f.HasValue) holes.Add(f.Value);
        }
        object replies = RatJson.Obj(d, "replies");
        Func<RItem, bool> mine = (it) => need.Contains(it) || opt.Contains(it);
        s.shortBase = s.shortText;
        s.liveLabel = () =>
        {
            int a = 0, b = 0;
            foreach (RItem it in need)
            {
                if (it.removed) continue;
                b++;
                if (it.stashed) a++;
            }
            return me.shortBase + " (" + a + "/" + b + ")";
        };
        s.at = () =>
        {
            if (P.carry != null && mine(P.carry)) return NearestOf(holes);
            List<Vector3> left = new List<Vector3>();
            foreach (RItem it in need) if (!it.stashed && !it.removed && !it.carried) left.Add(it.pos);
            foreach (RItem it in opt) if (!it.stashed && !it.removed && !it.carried) left.Add(it.pos);
            return NearestOf(left);
        };
        Action takeHome = () =>
        {
            RItem x = StashCarry();
            if (x == null) return;
            flags["gave_" + x.id] = true;
            AddRecipe(x.id);
            RefreshTabCard();
            List<string[]> rep = Lines(RatJson.Get(replies, x.id));
            if (rep.Count > 0) Converse(rep, () => { });
            if (x.trait == "smelly" || x.id.Contains("garlic")) AddKnown(x.id);
        };
        Func<bool> canTake = () => P.carry != null && mine(P.carry) && !P.carry.stashed && !ConvoActive() && (CurStep() == me || (opt.Contains(P.carry) && steps.IndexOf(me) < stepIndex));
        autoStash = () => { if (canTake()) takeHome(); };
        foreach (Vector3 h in holes)
        {
            RInter i = new RInter();
            i.pos = h;
            i.r = 0.2f;
            i.label = () => "Take the " + (P.carry != null ? P.carry.name : "") + " home";
            i.enabled = canTake;
            i.act = takeHome;
            inter.Add(i);
        }
        s.done = () =>
        {
            foreach (RItem it in need) if (!it.removed && !it.stashed) return false;
            return !ConvoActive();
        };
    }

    void StartStep(int i)
    {
        stepIndex = i;
        if (i < 0 || i >= steps.Count) return;
        RStep s = steps[i];
        SetObjective(s.liveLabel != null ? s.liveLabel() : s.shortText, levelLabel + " " + (i + 1) + "/" + steps.Count);
        if (s.from.Length > 0 && s.type != "talk")
        {
            ShowNewTag("New task from " + s.from);
            Sfx("task", 1f);
        }
        else
        {
            ShowNewTag("");
        }
        if (s.hint != null && s.hint[1].Length > 0) Hint(s.hint[0], s.hint[1], 9f);
        RefreshTabCard();
        if (s.onStart != null) s.onStart();
    }

    void CheckSteps()
    {
        RStep s = CurStep();
        if (s == null || !s.done()) return;
        s.completed = true;
        OnStepDone(s);
        if (s.type != "talk") Sfx("ding", 1f);
        HideHint();
        if (stepIndex + 1 < steps.Count)
        {
            StartStep(stepIndex + 1);
        }
        else
        {
            stepIndex = steps.Count;
            state = "between";
            StartCoroutine(After(1.2f, LevelComplete));
        }
    }

    IEnumerator After(float secs, Action a)
    {
        yield return new WaitForSecondsRealtime(secs);
        a();
    }

    void OnStepDone(RStep s)
    {
        doneIds.Add(s.id);
        if (s.type != "give" && s.type != "talk" && s.reply.Count > 0) Converse(s.reply, () => { });
        foreach (RNpc n in npcs)
        {
            foreach (object m in n.moves)
            {
                if (RatJson.Str(m, "after", "") == s.id)
                {
                    MoveNpc(n, RatJson.Num(m, "x", n.pos.x), RatJson.Num(m, "z", n.pos.z), RatJson.Arr(m, "face"));
                }
            }
        }
    }

    void LevelComplete()
    {
        string next = NextLevel(levelId);
        if (next.Length > 0)
        {
            GoToLevel(next, "");
            return;
        }
        PlayerPrefs.DeleteKey("ratfeast-progress-v1");
        HashSet<string> got = LoadSet("ratfeast-recipe-v1"), gone = LoadSet("ratfeast-gone-v1");
        int home = 0, lost = 0;
        foreach (string k in RecipeIds)
        {
            if (got.Contains(k)) home++;
            if (gone.Contains(k)) lost++;
        }
        string sub = "Curry with Rice & Peas, the way Nana Pearl made it, with a pinch of Ruby's magic. For the first time since Nana passed, the whole family sits down to Sunday dinner together. " +
            "Scraps has seconds. Nibs falls asleep in his bowl. Grandpa doesn't say anything for a long while, and then: \"She'd be proud of you, baby girl.\"";
        string band = "THE END · " + home + " of " + RecipeIds.Length + " ingredients came home" + (lost > 0 ? " (" + lost + " lost)" : "") + (got.Contains("plantain") ? ", plus a fried plantain" : "");
        EndLevel("Sunday night", sub, band, "sunday", false, false);
    }

    void FailedChef()
    {
        List<string> lost = new List<string>();
        foreach (object d in RatJson.Arr(def, "items"))
        {
            string id = RatJson.Str(d, "id", "");
            RItem it = ItemById(id);
            if (id != "plantain" && (it == null || !it.stashed)) lost.Add(id);
        }
        AddGone(lost.ToArray());
        EndLevel("Failed Chef", "Caught. The dish is ruined and the hideout's cover is blown. Chased out into the rain, cold, wet and alone, Ruby watches the windows glow. Somewhere upstairs, a curtain moves. Someone saw her...",
            "BACKFIRE 3 OF 3", "cold", true, true);
    }

    void UpdateSystems(float dt)
    {
        float humVol = 0f;
        foreach (RHummer h in hummers)
        {
            h.t -= dt;
            if (h.t <= 0)
            {
                h.on = !h.on;
                h.t = h.on ? 11f : 20f + UnityEngine.Random.value * 8f;
                if (h.on && !Flag("humTold"))
                {
                    flags["humTold"] = true;
                    Say("Ruby", "That hum covers my footsteps. Anything near it can't hear me for a bit.");
                }
            }
            if (h.mesh != null)
            {
                Vector3 lp = h.mesh.localPosition;
                lp.x = h.baseX + (h.on ? Mathf.Sin(levelT * 90f) * 0.0008f : 0f);
                h.mesh.localPosition = lp;
            }
            if (h.on) humVol = Mathf.Max(humVol, 0.05f * Clamp(1.4f - Hyp(h.pos.x - P.pos.x, h.pos.z - P.pos.z) / 4f, 0.2f, 1f));
        }
        SetHum(humVol);
        foreach (RBall ball in balls)
        {
            float dx = ball.pos.x - P.pos.x, dz = ball.pos.z - P.pos.z, d = Hyp(dx, dz);
            bool byPlayer = false;
            if (d < PR + ball.r && P.pos.y < 0.05f && P.hidden == null)
            {
                float nx = dx / (d > 0 ? d : 1f), nz = dz / (d > 0 ? d : 1f);
                ball.pos.x = P.pos.x + nx * (PR + ball.r);
                ball.pos.z = P.pos.z + nz * (PR + ball.r);
                float sp = Hyp(P.vel.x, P.vel.z);
                ball.v.x += nx * (0.25f + sp * 1.4f);
                ball.v.z += nz * (0.25f + sp * 1.4f);
                byPlayer = true;
            }
            foreach (RWatcher W in watchers)
            {
                float cd = Hyp(ball.pos.x - W.pos.x, ball.pos.z - W.pos.z);
                if (cd < 0.15f && W.batting && Hyp(ball.v.x, ball.v.z) < 0.05f)
                {
                    float a = W.yaw + (UnityEngine.Random.value - 0.5f) * 1.2f;
                    ball.v.x += Mathf.Sin(a) * 0.5f;
                    ball.v.z += Mathf.Cos(a) * 0.5f;
                    SfxAt("ball", ball.pos, 3f, 1f);
                }
            }
            ball.pos.x += ball.v.x * dt;
            ball.pos.z += ball.v.z * dt;
            foreach (RBox b in boxes)
            {
                if (!b.solid || b.y0 > 0.05f || b.y1 < 0.02f) continue;
                float px, pz;
                if (CirclePush(ball.pos.x, ball.pos.z, ball.r, b, out px, out pz))
                {
                    ball.pos.x += px;
                    ball.pos.z += pz;
                    float l = Hyp(px, pz);
                    if (l <= 0) l = 1f;
                    float nx = px / l, nz = pz / l;
                    float vn = ball.v.x * nx + ball.v.z * nz;
                    if (vn < 0)
                    {
                        ball.v.x -= 1.6f * vn * nx;
                        ball.v.z -= 1.6f * vn * nz;
                    }
                }
            }
            ball.v *= Mathf.Exp(-1.1f * dt);
            float spd = Hyp(ball.v.x, ball.v.z);
            if (ball.g != null)
            {
                ball.g.position = U(ball.pos);
                if (spd > 0.001f)
                {
                    ball.spin.x += ball.v.z / ball.r * dt;
                    ball.spin.z -= ball.v.x / ball.r * dt;
                    ball.g.rotation = GameEuler(ball.spin.x, 0f, ball.spin.z, "XYZ");
                }
            }
            ball.cd -= dt;
            if (spd > 0.18f && ball.cd <= 0)
            {
                ball.cd = 0.4f;
                SfxAt("ball", ball.pos, 3f, 1f);
                if (byPlayer || ball.lastPlayer > 0) NoiseEvent(ball.pos, 2.2f, ball);
            }
            if (byPlayer) ball.lastPlayer = 1.5f;
            else ball.lastPlayer -= dt;
        }
    }

    static Transform FindPart(Transform root, string name)
    {
        if (root == null) return null;
        if (root.name == name) return root;
        for (int i = 0; i < root.childCount; i++)
        {
            Transform t = FindPart(root.GetChild(i), name);
            if (t != null) return t;
        }
        return null;
    }

    void SetupPropAnims()
    {
        foreach (KeyValuePair<string, Transform> pr in propRoots)
        {
            string type = PropType(pr.Key);
            Transform root = pr.Value;
            if (root == null) continue;
            RPropAnim a = new RPropAnim();
            a.type = type;
            a.propId = pr.Key;
            a.root = root;
            a.prop = propDefs.ContainsKey(pr.Key) ? propDefs[pr.Key] : null;
            bool use = false;
            if (type == "clock")
            {
                a.part = FindPart(root, "Hour hand");
                a.part2 = FindPart(root, "Minute hand");
                a.part3 = FindPart(root, "Second hand");
                a.value = -1;
                use = a.part != null;
            }
            else if (type == "recordPlayer")
            {
                a.part = FindPart(root, "Record");
                use = a.part != null;
            }
            else if (type == "aptDoor")
            {
                a.part = FindPart(root, "Door leaf");
                use = a.part != null;
            }
            else if (type == "buttonClock")
            {
                a.part = FindPart(root, "Slow hand");
                use = a.part != null;
            }
            else if (type == "cabinetLow")
            {
                a.part = FindPart(root, "Cabinet door");
                a.box = boxes.Find(b => b.propId == pr.Key && !b.solid && !b.sight);
                use = a.part != null;
            }
            else if (type == "mouseTrap")
            {
                a.part = FindPart(root, "Mousetrap");
                a.part2 = FindPart(root, "Trap bar");
                a.zone = zones.Find(z => z.propId == pr.Key && z.type == "trap");
                a.value = a.prop != null ? RatJson.Num(a.prop, "level", 1) : 1;
                if (a.part != null) a.part.gameObject.SetActive(false);
                use = a.zone != null;
            }
            else if (type == "lamp")
            {
                a.light = root.GetComponentInChildren<Light>(true);
                Transform f = FindPart(root, "Lamp light (flickers)");
                if (a.light != null && f != null)
                {
                    a.baseIntensity = a.light.intensity;
                    use = true;
                }
            }
            if (use)
            {
                propAnims.Add(a);
                movingParts.Add(root);
            }
        }
    }

    void SetPartAxis(Transform t, int axis, float value)
    {
        if (t == null) return;
        if (!partBase.ContainsKey(t)) partBase[t] = GameEulerOf(t.localRotation);
        Vector3 e = partBase[t];
        if (axis == 0) e.x = value;
        if (axis == 1) e.y = value;
        if (axis == 2) e.z = value;
        partBase[t] = e;
        t.localRotation = GameEuler(e.x, e.y, e.z, "XYZ");
    }

    float PartAxis(Transform t, int axis)
    {
        if (t == null) return 0f;
        if (!partBase.ContainsKey(t)) partBase[t] = GameEulerOf(t.localRotation);
        Vector3 e = partBase[t];
        return axis == 0 ? e.x : axis == 1 ? e.y : e.z;
    }

    void UpdateProps(float dt)
    {
        float now = Time.realtimeSinceStartup;
        foreach (RPropAnim a in propAnims)
        {
            if (a.type == "clock")
            {
                DateTime d = DateTime.Now;
                float s = d.Second;
                SetPartAxis(a.part3, 2, -s / 60f * Mathf.PI * 2f);
                SetPartAxis(a.part2, 2, -(d.Minute + s / 60f) / 60f * Mathf.PI * 2f);
                SetPartAxis(a.part, 2, -((d.Hour % 12) + d.Minute / 60f) / 12f * Mathf.PI * 2f);
                if (s != a.value)
                {
                    a.value = s;
                    Vector3? at = PropWorld(a.propId, 0);
                    if (at.HasValue) SfxAt("tick", at.Value, 3.2f, 0.8f);
                }
            }
            else if (a.type == "recordPlayer")
            {
                SetPartAxis(a.part, 1, PartAxis(a.part, 1) - dt * 3.5f);
            }
            else if (a.type == "buttonClock")
            {
                SetPartAxis(a.part, 2, PartAxis(a.part, 2) - dt * 0.05f);
            }
            else if (a.type == "aptDoor")
            {
                SetPartAxis(a.part, 1, Damp(PartAxis(a.part, 1), backfire >= 2 ? 1.2f : 0f, 4f, dt));
            }
            else if (a.type == "cabinetLow")
            {
                bool shut = backfire >= 1;
                SetPartAxis(a.part, 1, Damp(PartAxis(a.part, 1), shut ? 0f : -1.9f, 4f, dt));
                if (shut && !a.flag)
                {
                    a.flag = true;
                    if (a.box != null)
                    {
                        a.box.solid = true;
                        a.box.sight = true;
                    }
                    Vector3? at = PropWorld(a.propId, 0.2f);
                    if (at.HasValue) SfxAt("door", at.Value, 3f, 1f);
                }
            }
            else if (a.type == "mouseTrap")
            {
                if (backfire >= a.value && !a.flag)
                {
                    a.flag = true;
                    if (a.part != null) a.part.gameObject.SetActive(true);
                    a.zone.armed = true;
                }
                SetPartAxis(a.part2, 0, Damp(PartAxis(a.part2, 0), a.zone.sprung ? -Mathf.PI * 0.95f : 0f, 12f, dt));
            }
            else if (a.type == "lamp")
            {
                a.light.intensity = a.baseIntensity * (0.94f + Mathf.Sin(now * 9f) * 0.05f + Mathf.Sin(now * 23f) * 0.04f);
            }
        }
        foreach (RCrumb c in crumbs)
        {
            if (c.g == null || c.used) continue;
            SetPartAxis(c.g, 1, PartAxis(c.g, 1) + dt * 1.5f);
            Vector3 lp = c.g.localPosition;
            lp.y = 0.004f + Mathf.Sin(now * 1000f / 330f) * 0.003f;
            c.g.localPosition = lp;
        }
        foreach (RTarget t in targets)
        {
            if (t.mesh != null && Flag("hit_" + t.propId)) SetPartAxis(t.mesh, 2, 0.3f);
        }
    }

    void ToneShift(float dt)
    {
        float k = Mathf.Min(3, backfire) / 3f;
        if (Mathf.Abs(tone - k) < 0.002f) return;
        tone = Damp(tone, k, 1.2f, dt);
        ApplyAmbient(RatMaterials.Hex(0x7f9cd6), tone);
        SetColdOverlay(tone * 0.8f);
    }

    static HashSet<string> LoadSet(string key)
    {
        HashSet<string> s = new HashSet<string>();
        string v = PlayerPrefs.GetString(key, "");
        foreach (string p in v.Split(','))
        {
            if (p.Length > 0) s.Add(p);
        }
        return s;
    }

    static void SaveSet(string key, HashSet<string> s)
    {
        PlayerPrefs.SetString(key, string.Join(",", new List<string>(s).ToArray()));
        PlayerPrefs.Save();
    }

    static void ClearRecipeSets()
    {
        PlayerPrefs.DeleteKey("ratfeast-recipe-v1");
        PlayerPrefs.DeleteKey("ratfeast-gone-v1");
        PlayerPrefs.DeleteKey("ratfeast-known-v1");
        PlayerPrefs.Save();
    }

    void AddRecipe(string id)
    {
        if (Array.IndexOf(RecipeIds, id) < 0 && id != "plantain") return;
        HashSet<string> s = LoadSet("ratfeast-recipe-v1");
        s.Add(id);
        SaveSet("ratfeast-recipe-v1", s);
    }

    void AddGone(string[] ids)
    {
        HashSet<string> s = LoadSet("ratfeast-gone-v1");
        foreach (string i in ids) s.Add(i);
        SaveSet("ratfeast-gone-v1", s);
    }

    void AddKnown(string id)
    {
        HashSet<string> s = LoadSet("ratfeast-known-v1");
        s.Add("page");
        if (id.Length > 0) s.Add(id);
        SaveSet("ratfeast-known-v1", s);
    }
}
