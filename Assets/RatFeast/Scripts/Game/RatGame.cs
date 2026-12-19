/*
ALGORITHM: RatGame (the heart of Rat Feast: runs the title screen and every level, one Unity scene each)

1. Each scene has one object with RatGame on it. Its levelId says what the scene is:
   "title" for the title screen, or a level name: walls, apartment, shop, restaurant, cooking.
2. When the scene starts (Start):
   2.1 Make the camera, the sound player and the on-screen interface (RatGame.Hud).
   2.2 If this is the title scene, show the title menu with Play and Continue.
   2.3 Otherwise build the level (RatGame.Level): the room, the props, the family, the watchers, the ingredients and the tasks.
   2.4 If the level has opening story cards and this is a fresh start, show them first, then start playing.
3. Every frame (Update), in this order, like the browser game:
   3.1 Read the keyboard, mouse and controller (RatInput).
   3.2 Play the background music at the right volume.
   3.3 While playing: count the level time, move Ruby, update every watcher, throw the blend, update
       magic clouds, sweet trails, fridges and yarn balls, the cold "Backfire" colour, and the props that move.
   3.4 Holding E on a "hold" action (stirring the pot) keeps it going.
   3.5 Check whether the current task is finished.
   3.6 Animate the watchers and the family, the sparkles and ripples, and the shaker in Ruby's paw.
   3.7 Update the interface: prompts, the task marker, the watcher badge, the toast and hint timers.
4. Space change: the level data uses the browser game's numbers. U() turns a game position into a Unity position
   by flipping x and multiplying by S (the world is shown 10 times bigger, under the "World (x10)" object),
   and the rotation helpers do the same for turning. Everything the game makes goes under that World object.
5. Moving between scenes: GoToLevel(name) saves which level is next and loads that scene.
   The list of scenes and their order is in SceneFor and NextLevel.
6. Saved data (PlayerPrefs) remembers progress, the ingredients brought home, the ones lost, and the settings.
*/
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

public partial class RatGame : MonoBehaviour
{
    public string levelId = "title";
    public Transform world;

    public static float S = 1f;
    public static Transform worldRoot;

    public static string pendingOptions = "";

    string state = "title";
    Camera cam;
    float camFov = 72f;
    float dtNow;

    public static float Clamp(float v, float a, float b)
    {
        return v < a ? a : v > b ? b : v;
    }

    public static float Lerp(float a, float b, float t)
    {
        return a + (b - a) * t;
    }

    public static float Damp(float a, float b, float k, float dt)
    {
        return a + (b - a) * (1f - Mathf.Exp(-k * dt));
    }

    public static float WrapA(float a)
    {
        while (a > Mathf.PI) a -= 2f * Mathf.PI;
        while (a < -Mathf.PI) a += 2f * Mathf.PI;
        return a;
    }

    public static float YawTo(float dx, float dz)
    {
        return Mathf.Atan2(-dx, -dz);
    }

    public static float FaceYaw(float dx, float dz)
    {
        return Mathf.Atan2(dx, dz);
    }

    public static float Hyp(float a, float b)
    {
        return Mathf.Sqrt(a * a + b * b);
    }

    public static Vector3 U(Vector3 g)
    {
        return new Vector3(-g.x, g.y, g.z) * S;
    }

    public static Vector3 U(float x, float y, float z)
    {
        return new Vector3(-x, y, z) * S;
    }

    public static Transform InWorld(Transform t)
    {
        if (t != null && worldRoot != null)
        {
            t.SetParent(worldRoot, false);
        }
        return t;
    }

    public static Quaternion GameEuler(float rx, float ry, float rz, string order)
    {
        float c1 = Mathf.Cos(rx / 2f), c2 = Mathf.Cos(ry / 2f), c3 = Mathf.Cos(rz / 2f);
        float s1 = Mathf.Sin(rx / 2f), s2 = Mathf.Sin(ry / 2f), s3 = Mathf.Sin(rz / 2f);
        float x, y, z, w;
        if (order == "YXZ")
        {
            x = s1 * c2 * c3 + c1 * s2 * s3;
            y = c1 * s2 * c3 - s1 * c2 * s3;
            z = c1 * c2 * s3 - s1 * s2 * c3;
            w = c1 * c2 * c3 + s1 * s2 * s3;
        }
        else
        {
            x = s1 * c2 * c3 + c1 * s2 * s3;
            y = c1 * s2 * c3 - s1 * c2 * s3;
            z = c1 * c2 * s3 + s1 * s2 * c3;
            w = c1 * c2 * c3 - s1 * s2 * s3;
        }
        return new Quaternion(x, -y, -z, w);
    }

    public static Vector3 GameEulerOf(Quaternion unityRot)
    {
        float x = unityRot.x, y = -unityRot.y, z = -unityRot.z, w = unityRot.w;
        float m11 = 1 - 2 * (y * y + z * z), m12 = 2 * (x * y - z * w), m13 = 2 * (x * z + y * w);
        float m22 = 1 - 2 * (x * x + z * z), m23 = 2 * (y * z - x * w);
        float m32 = 2 * (y * z + x * w), m33 = 1 - 2 * (x * x + y * y);
        float ex, ey, ez;
        ey = Mathf.Asin(Clamp(m13, -1f, 1f));
        if (Mathf.Abs(m13) < 0.9999999f)
        {
            ex = Mathf.Atan2(-m23, m33);
            ez = Mathf.Atan2(-m12, m11);
        }
        else
        {
            ex = Mathf.Atan2(m32, m22);
            ez = 0f;
        }
        return new Vector3(ex, ey, ez);
    }

    public static void SetYaw(Transform t, float yaw)
    {
        if (t != null)
        {
            t.localRotation = Quaternion.Euler(0f, -yaw * Mathf.Rad2Deg, 0f);
        }
    }

    public static void Remember(RModel m, Transform t)
    {
        if (t != null && !m.baseRot.ContainsKey(t))
        {
            m.baseRot[t] = GameEulerOf(t.localRotation);
        }
    }

    public static void SetPartRot(RModel m, Transform t, float rx, float ry, float rz)
    {
        if (t == null)
        {
            return;
        }
        Remember(m, t);
        Vector3 b = m.baseRot[t];
        float x = float.IsNaN(rx) ? b.x : rx;
        float y = float.IsNaN(ry) ? b.y : ry;
        float z = float.IsNaN(rz) ? b.z : rz;
        t.localRotation = GameEuler(x, y, z, "XYZ");
    }

    public static float PartRot(RModel m, Transform t, int axis)
    {
        if (t == null)
        {
            return 0f;
        }
        Vector3 e = GameEulerOf(t.localRotation);
        return axis == 0 ? e.x : axis == 1 ? e.y : e.z;
    }

    public static void SetGamePos(Transform t, Vector3 g)
    {
        if (t != null)
        {
            t.position = U(g);
        }
    }

    public static void SetLocalGame(Transform t, float x, float y, float z)
    {
        if (t != null)
        {
            t.localPosition = new Vector3(-x, y, z);
        }
    }

    public static Vector3 LocalGame(Transform t)
    {
        Vector3 p = t.localPosition;
        return new Vector3(-p.x, p.y, p.z);
    }

    public static string SceneFor(string id)
    {
        if (id == "walls") return "01_ActOne_InsideTheWalls";
        if (id == "apartment") return "02_TheCornerApartment";
        if (id == "shop") return "03_TheCornerShop";
        if (id == "restaurant") return "04_TheRestaurant";
        if (id == "cooking") return "05_TheFeast";
        return "00_Title";
    }

    public static string NextLevel(string id)
    {
        if (id == "walls") return "apartment";
        if (id == "apartment") return "shop";
        if (id == "shop") return "restaurant";
        if (id == "restaurant") return "cooking";
        return "";
    }

    public static readonly string[] LevelOrder = new string[] { "walls", "apartment", "shop", "restaurant", "cooking" };

    public static void GoToLevel(string id, string options)
    {
        pendingOptions = options;
        Time.timeScale = 1f;
        SceneManager.LoadScene(SceneFor(id));
    }

    void Awake()
    {
        Application.targetFrameRate = 120;
        if (world == null)
        {
            GameObject w = GameObject.Find("World (x10)");
            if (w == null)
            {
                w = new GameObject("World (x10)");
                w.transform.localScale = Vector3.one * 10f;
            }
            world = w.transform;
        }
        worldRoot = world;
        S = Mathf.Max(0.01f, world.localScale.x);
        LoadSettings();
        SetupCamera();
        SetupAudio();
        BindUi();
    }

    void Start()
    {
        if (levelId == "title" || levelId.Length == 0)
        {
            ShowTitle();
            return;
        }
        string opts = pendingOptions;
        pendingOptions = "";
        StartLevel(levelId, opts.Contains("skipIntro"), opts.Contains("retry"));
    }

    void SetupCamera()
    {
        cam = Camera.main;
        if (cam == null)
        {
            GameObject go = new GameObject("Main Camera");
            go.tag = "MainCamera";
            cam = go.AddComponent<Camera>();
            go.AddComponent<AudioListener>();
        }
        cam.nearClipPlane = 0.004f * S;
        cam.farClipPlane = 40f * S;
        cam.fieldOfView = 72f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.12f, 0.08f, 0.05f);
    }

    void PlaceCamera(Vector3 gamePos, float pitch, float yaw)
    {
        cam.transform.position = U(gamePos);
        cam.transform.rotation = GameEuler(pitch, yaw, 0f, "YXZ") * Quaternion.Euler(0f, 180f, 0f);
    }

    Vector3 CameraForwardGame()
    {
        Vector3 f = cam.transform.forward;
        return new Vector3(-f.x, f.y, f.z);
    }

    Vector3 CameraPosGame()
    {
        Vector3 p = cam.transform.position / S;
        return new Vector3(-p.x, p.y, p.z);
    }

    void Update()
    {
        float dt = Mathf.Min(0.05f, Time.unscaledDeltaTime);
        dtNow = dt;
        RatInput.Poll();
        HandleKeys();
        MusicTick(MusicLevel());
        if (state == "title")
        {
            UpdateTitle(dt);
            UpdateHudTimers(dt);
            RatInput.EndFrame();
            return;
        }
        if (levelReady && (state == "play" || state == "between"))
        {
            levelT += dt;
            UpdatePlayer(dt);
            for (int i = 0; i < watchers.Count; i++)
            {
                RWatcher W = watchers[i];
                if (W.kind == "cutout") UpdateCutout(W, dt);
                else UpdateWatcher(W, dt);
            }
            if (P.throwT >= 0)
            {
                P.throwT -= dt;
                if (P.throwT < 0) Launch();
            }
            if (P.shakeCd > 0) P.shakeCd -= dt;
            UpdateProjectiles(dt);
            UpdateLures(dt);
            UpdateSystems(dt);
            ToneShift(dt);
            UpdateProps(dt);
            for (int i = updaters.Count - 1; i >= 0; i--)
            {
                updaters[i](dt);
            }
            if (state == "play" && RatInput.Held("use") && focus != null && focus.hold && (focus.enabled == null || focus.enabled()))
            {
                focus.holdTick(dt);
            }
            if (state == "play") CheckSteps();
        }
        if (levelReady && state != "paused")
        {
            for (int i = 0; i < watchers.Count; i++) AnimateWatcher(watchers[i], dt);
            AnimateNPCs(dt);
            UpdateParticles(dt);
            UpdateRipples(dt);
            UpdateViewModel(dt);
            if (state != "title") UpdateHUD();
        }
        UpdateHudTimers(dt);
        RatInput.EndFrame();
    }

    void HandleKeys()
    {
        if (state == "story")
        {
            if (RatInput.Pressed("use") || RatInput.Pressed("jump") || RatInput.Pressed("enter"))
            {
                StoryNext();
            }
            return;
        }
        if (state == "play")
        {
            if (RatInput.Pressed("pause"))
            {
                OpenPause();
                return;
            }
            if (RatInput.Pressed("tasks"))
            {
                ToggleRecipe();
                flags["key_Tab"] = true;
                return;
            }
            for (int k = 1; k <= 9; k++)
            {
                if (RatInput.Pressed("blend" + k) && P.unlocked.Count >= k)
                {
                    SelectBlend(P.unlocked[k - 1]);
                    return;
                }
            }
            if (RatInput.Pressed("use") && NextLine()) return;
            if (RatInput.Pressed("click") && !RatInput.locked)
            {
                RatInput.Lock();
                return;
            }
            if (P.frozen > 0) return;
            if (RatInput.Pressed("crouch")) ToggleCrouch();
            if (RatInput.Pressed("jump")) P.jumpBuf = 0.15f;
            if (RatInput.Pressed("use"))
            {
                if (P.hidden != null) Unhide(false);
                else Interact();
            }
            if (RatInput.Pressed("equip")) Equip();
            if (RatInput.Pressed("drop")) Drop();
            if (RatInput.Pressed("shake") || (RatInput.Pressed("click") && RatInput.locked)) Shake();
            if (RatInput.wheel != 0 && P.hasShaker && P.unlocked.Count > 1) CycleBlend(RatInput.wheel > 0 ? -1 : 1);
            if (RatInput.Pressed("nextBlend") && P.unlocked.Count > 1) CycleBlend(1);
        }
        else if (state == "paused")
        {
            if (RatInput.Pressed("pause") || RatInput.Pressed("tasks")) Resume();
        }
        else if (state == "end")
        {
            if (RatInput.Pressed("enter")) OnEndAgain();
        }
    }
}
