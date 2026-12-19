/*
ALGORITHM: RatGame.Hud (every screen and on-screen message, using the Cozy UI objects in the scene)

1. The interface is built in the editor (Rat Feast > Build Everything) from the Cozy UI Pack pictures and saved as
   the prefab PF_RatFeastUI. Every scene has a copy. You can click any part of it in the Hierarchy and change it.
2. BindUi finds that UI (its RatUI list) when the scene starts and keeps the parts the game changes:
   2.1 Screens: Title (with Main Menu, Chapters and Credits cards), Loading, Story, HUD, Tasks, Pause, Settings, End, Error.
   2.2 HUD parts: the task note, the clock, Backfire or hearts, the E prompt, hints, toasts, the dialogue box with a face,
       the task marker, the watcher badge, the shaker hotbar, the middle dot and the full-screen tints.
   2.3 It connects every button (New game, Continue, the chapters, the pause buttons, Back...) and the settings
       sliders and tick boxes to what they do.
3. Dialogue: lines wait in a queue. Each line types out letter by letter, then stays for a few seconds.
   Conversation lines (Converse) can be skipped with E; passing remarks (Say) can't.
4. UpdateHUD runs every frame while playing:
   4.1 Shows a tip the first time Ruby walks near it.
   4.2 Finds what E would use (or "Climb" with Space) and shows the prompt.
   4.3 Puts the task marker over where the task is, or at the screen edge if it is off screen.
   4.4 Picks the most alert watcher and shows its badge with a filling bar and a word (Curious, Searching...).
   4.5 Updates the clock, the shaker hotbar and the danger tint.
5. Settings (look speed, invert, volume, brightness, view cones, noise ripples) are saved in PlayerPrefs.
*/
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public partial class RatGame
{
    float settingSens = 1f;
    bool settingInvert;
    float settingVolume = 1f;
    float settingBright = 1f;
    bool settingCones = true;
    bool settingRipples = true;

    static readonly Color Cream = new Color(1f, 0.957f, 0.863f);
    static readonly Color Gold = new Color(0.95f, 0.79f, 0.3f);
    static readonly Color Orange = new Color(0.94f, 0.54f, 0.14f);

    RatUI ui;
    RectTransform canvasRect;
    GameObject hudRoot, titlePanel, loadingPanel, storyPanel, pausePanel, endPanel, tabCard, errorPanel, settingsPanel;
    GameObject titleMenu, titleChapters, titleCredits;
    Text objText, objProg, objNew, clockDay, clockTime, statusLabel, promptKey, promptText, hintKey, hintText, toastText;
    Text dlgName, dlgLine, dlgInitial, markerText, eyeLabel, chipName, chipFx;
    Text loadName, loadTip, storyText, storyDots, tabTasks, tabRecipe, pauseTitle, pauseBody;
    Text endBand, endTitle, endSub, endStats, errorText, titleContinue, endAgainText;
    GameObject promptBox, hintBox, toastBox, dlgBox, markerBox, eyeBox, chipBox, clockBox, bfBox, objBox, hintKeyBox, crosshair, newTagBox, dlgNext, dlgNextKey;
    Image dlgFace, storyArt, endArt, titleArt, eyeFillImg, hideVig, alertVig, coldTint, flashImg, endCard, loadFill;
    Image[] statusIcons = new Image[3];
    Image[] sparkIcons = new Image[3];
    Image[] slotFrames = new Image[5];
    Image[] slotColors = new Image[5];
    RectTransform eyeFill, markerArrow;
    Button continueBtn;
    Slider sensSlider, volumeSlider, brightSlider;
    Toggle invertToggle, conesToggle, ripplesToggle;
    Sprite slotSprite, slotPickedSprite, heartSprite, heartLostSprite, cardWood, cardRed;
    string settingsFrom = "title";
    float loadShown;

    float toastT, hintT, newTagT, flashT, dlgT;
    List<DlgLine> dlgQ = new List<DlgLine>();
    DlgLine dlgCur;
    string dlgWho = "";
    List<object> storyCards;
    int storyI;
    Action storyDone;
    string storyPrev = "play";
    float titleT;
    bool endRetry;

    class DlgLine
    {
        public string who = "";
        public string line = "";
        public bool convo;
        public Action onDone;
        public float shown;
        public int tick = -1;
    }

    void LoadSettings()
    {
        settingSens = PlayerPrefs.GetFloat("ratfeast-sens", 1f);
        settingInvert = PlayerPrefs.GetInt("ratfeast-invert", 0) == 1;
        settingVolume = PlayerPrefs.GetFloat("ratfeast-volume", 1f);
        settingBright = PlayerPrefs.GetFloat("ratfeast-bright", 1f);
        settingCones = PlayerPrefs.GetInt("ratfeast-cones", 1) == 1;
        settingRipples = PlayerPrefs.GetInt("ratfeast-ripples", 1) == 1;
    }

    void SaveSettings()
    {
        PlayerPrefs.SetFloat("ratfeast-sens", settingSens);
        PlayerPrefs.SetInt("ratfeast-invert", settingInvert ? 1 : 0);
        PlayerPrefs.SetFloat("ratfeast-volume", settingVolume);
        PlayerPrefs.SetFloat("ratfeast-bright", settingBright);
        PlayerPrefs.SetInt("ratfeast-cones", settingCones ? 1 : 0);
        PlayerPrefs.SetInt("ratfeast-ripples", settingRipples ? 1 : 0);
        PlayerPrefs.Save();
    }

    static Sprite Picture(string name)
    {
        return Resources.Load<Sprite>("RatFeast/Art/" + name);
    }

    static Sprite UiPicture(string name)
    {
        return Resources.Load<Sprite>("RatFeast/UI/UI_" + name);
    }

    Text T(string path)
    {
        return ui.Get<Text>(path);
    }

    Image I(string path)
    {
        return ui.Get<Image>(path);
    }

    void OnClick(string path, Action a)
    {
        Button b = ui.Get<Button>(path);
        if (b == null) return;
        b.onClick.AddListener(() =>
        {
            Sfx("pick", 0.6f);
            a();
        });
    }

    void BindUi()
    {
        ui = FindAnyObjectByType<RatUI>(FindObjectsInactive.Include);
        if (ui == null)
        {
            GameObject prefab = Resources.Load<GameObject>(RatPaths.PrefabResources + "/UI/PF_RatFeastUI");
            if (prefab != null) ui = Instantiate(prefab).GetComponent<RatUI>();
        }
        if (ui == null)
        {
            Debug.LogError("Rat Feast: no UI found. In Unity, use the menu Rat Feast > Build Everything.");
            enabled = false;
            return;
        }
        if (FindAnyObjectByType<EventSystem>() == null)
        {
            GameObject es = new GameObject("EventSystem");
            es.AddComponent<EventSystem>();
            es.AddComponent<StandaloneInputModule>();
        }
        canvasRect = ui.GetComponent<RectTransform>();
        hudRoot = ui.Go("HUD");
        titlePanel = ui.Go("Title");
        titleMenu = ui.Go("Title/Menu");
        titleChapters = ui.Go("Title/Chapters");
        titleCredits = ui.Go("Title/Credits");
        loadingPanel = ui.Go("Loading");
        storyPanel = ui.Go("Story");
        pausePanel = ui.Go("Pause");
        settingsPanel = ui.Go("Settings");
        endPanel = ui.Go("End");
        tabCard = ui.Go("Tasks");
        errorPanel = ui.Go("Error");

        objBox = ui.Go("HUD/Task");
        objText = T("HUD/Task/Text");
        objProg = T("HUD/Task/Progress");
        newTagBox = ui.Go("HUD/Task/NewTag");
        objNew = T("HUD/Task/NewTag/Text");
        clockBox = ui.Go("HUD/Clock");
        clockDay = T("HUD/Clock/Day");
        clockTime = T("HUD/Clock/Time");
        bfBox = ui.Go("HUD/Status");
        statusLabel = T("HUD/Status/Label");
        for (int i = 0; i < 3; i++) statusIcons[i] = I("HUD/Status/Icon" + (i + 1));
        toastBox = ui.Go("HUD/Toast");
        toastText = T("HUD/Toast/Text");
        promptBox = ui.Go("HUD/Prompt");
        promptKey = T("HUD/Prompt/Key/Key");
        promptText = T("HUD/Prompt/Text");
        hintBox = ui.Go("HUD/Hint");
        hintKeyBox = ui.Go("HUD/Hint/Key");
        hintKey = T("HUD/Hint/Key/Key");
        hintText = T("HUD/Hint/Text");
        dlgBox = ui.Go("HUD/Dialogue");
        dlgFace = I("HUD/Dialogue/Frame/Face");
        dlgInitial = T("HUD/Dialogue/Frame/Initial");
        dlgName = T("HUD/Dialogue/NamePlate/Name");
        dlgLine = T("HUD/Dialogue/Line");
        dlgNext = ui.Go("HUD/Dialogue/Next");
        dlgNextKey = ui.Go("HUD/Dialogue/NextKey");
        markerBox = ui.Go("HUD/Marker");
        markerText = T("HUD/Marker/Text");
        markerArrow = ui.Get<RectTransform>("HUD/Marker/Arrow");
        eyeBox = ui.Go("HUD/Badge");
        eyeLabel = T("HUD/Badge/Word");
        eyeFill = ui.Get<RectTransform>("HUD/Badge/Bar/Fill");
        eyeFillImg = I("HUD/Badge/Bar/Fill");
        chipBox = ui.Go("HUD/Shaker");
        chipName = T("HUD/Shaker/NamePlate/Name");
        chipFx = T("HUD/Shaker/Effects");
        for (int i = 0; i < 3; i++) sparkIcons[i] = I("HUD/Shaker/NamePlate/Spark" + (i + 1));
        for (int i = 0; i < 5; i++)
        {
            slotFrames[i] = I("HUD/Shaker/Slot" + (i + 1));
            slotColors[i] = I("HUD/Shaker/Slot" + (i + 1) + "/Color");
        }
        crosshair = ui.Go("HUD/Dot");
        hideVig = I("Tints/Hiding");
        alertVig = I("Tints/Danger");
        coldTint = I("Tints/Cold");
        flashImg = I("Flash");

        tabTasks = T("Tasks/Card/TasksText");
        tabRecipe = T("Tasks/Card/Page/Text");
        storyArt = I("Story/Frame/Art");
        storyText = T("Story/Words/Text");
        storyDots = T("Story/Dots");
        pauseTitle = T("Pause/Pane/Header");
        pauseBody = T("Pause/Pane/Body");
        endCard = I("End/Card");
        endArt = I("End/Card/ArtFrame/Art");
        endBand = T("End/Card/Band");
        endTitle = T("End/Card/Title");
        endSub = T("End/Card/Story");
        endStats = T("End/Card/Stats");
        endAgainText = T("End/Card/Again/Label");
        errorText = T("Error/Card/Text");
        loadName = T("Loading/Name");
        loadTip = T("Loading/Tip/Text");
        loadFill = I("Loading/Bar/Fill");
        titleArt = I("Title/Picture");
        continueBtn = ui.Get<Button>("Title/Menu/Continue");
        titleContinue = T("Title/Menu/Continue/Label");

        slotSprite = UiPicture("ItemSlot1");
        slotPickedSprite = UiPicture("ItemSlotSelected1");
        heartSprite = UiPicture("Heart");
        heartLostSprite = UiPicture("HeartLost");
        cardWood = UiPicture("CardRegular1_wood");
        cardRed = UiPicture("CardRegular1_red");

        OnClick("Title/Menu/Continue", () =>
        {
            string p = PlayerPrefs.GetString("ratfeast-progress-v1", "");
            GoToLevel(Array.IndexOf(LevelOrder, p) >= 0 ? p : LevelOrder[0], "");
        });
        OnClick("Title/Menu/Newgame", () =>
        {
            ClearRecipeSets();
            PlayerPrefs.DeleteKey("ratfeast-progress-v1");
            GoToLevel(LevelOrder[0], "");
        });
        OnClick("Title/Menu/Chapters", () => ShowTitleCard("chapters"));
        OnClick("Title/Menu/Settings", () => OpenSettings("title"));
        OnClick("Title/Menu/Credits", () => ShowTitleCard("credits"));
        OnClick("Title/Menu/Quit", QuitGame);
        for (int i = 0; i < LevelOrder.Length; i++)
        {
            string id = LevelOrder[i];
            OnClick("Title/Chapters/Chapter" + (i + 1), () => GoToLevel(id, ""));
        }
        OnClick("Title/Chapters/Back", () => ShowTitleCard("menu"));
        OnClick("Title/Credits/Back", () => ShowTitleCard("menu"));
        string[] nav = { "Resume", "Controls", "Tasks", "Recipe", "Shakers", "Settings", "Credits", "Restart level", "Title screen" };
        foreach (string label in nav)
        {
            string l = label;
            OnClick("Pause/Nav/" + l.Replace(" ", ""), () => PauseButton(l));
        }
        OnClick("Settings/Card/Back", CloseSettings);
        OnClick("End/Card/Again", OnEndAgain);
        OnClick("End/Card/ToTitle", () => GoToLevel("title", ""));
        OnClick("Error/Card/Back", () => GoToLevel("title", ""));
        OnClick("Story/Back", StoryNext);

        sensSlider = ui.Get<Slider>("Settings/Card/Sens");
        volumeSlider = ui.Get<Slider>("Settings/Card/Volume");
        brightSlider = ui.Get<Slider>("Settings/Card/Bright");
        invertToggle = ui.Get<Toggle>("Settings/Card/Invert");
        conesToggle = ui.Get<Toggle>("Settings/Card/Cones");
        ripplesToggle = ui.Get<Toggle>("Settings/Card/Ripples");
        SetupSlider(sensSlider, 0.2f, 3f, settingSens, (v) => settingSens = v);
        SetupSlider(volumeSlider, 0f, 1.5f, settingVolume, (v) => settingVolume = v);
        SetupSlider(brightSlider, 0.4f, 2.5f, settingBright, (v) =>
        {
            settingBright = v;
            if (levelReady) ApplyAmbient(RatMaterials.Hex(0x7f9cd6), tone);
        });
        SetupToggle(invertToggle, settingInvert, (v) => settingInvert = v);
        SetupToggle(conesToggle, settingCones, (v) => settingCones = v);
        SetupToggle(ripplesToggle, settingRipples, (v) => settingRipples = v);

        foreach (GameObject g in new GameObject[] { titlePanel, loadingPanel, storyPanel, pausePanel, settingsPanel, endPanel, tabCard, errorPanel, hudRoot })
        {
            if (g != null) g.SetActive(false);
        }
        if (ui.Go("Tints") != null) ui.Go("Tints").SetActive(true);
        hideVig.gameObject.SetActive(false);
        Color a = alertVig.color;
        a.a = 0f;
        alertVig.color = a;
        SetColdOverlay(0f);
        flashImg.color = new Color(0, 0, 0, 0);
    }

    void SetupSlider(Slider s, float min, float max, float value, Action<float> set)
    {
        if (s == null) return;
        s.minValue = min;
        s.maxValue = max;
        s.value = value;
        s.onValueChanged.AddListener((v) =>
        {
            set(v);
            SaveSettings();
        });
    }

    void SetupToggle(Toggle t, bool value, Action<bool> set)
    {
        if (t == null) return;
        t.isOn = value;
        t.onValueChanged.AddListener((v) =>
        {
            set(v);
            SaveSettings();
            Sfx("pick", 0.5f);
        });
    }

    void ShowTitleCard(string which)
    {
        titleMenu.SetActive(which == "menu");
        titleChapters.SetActive(which == "chapters");
        titleCredits.SetActive(which == "credits");
    }

    void OpenSettings(string from)
    {
        settingsFrom = from;
        settingsPanel.SetActive(true);
    }

    void CloseSettings()
    {
        settingsPanel.SetActive(false);
        if (settingsFrom == "pause") PauseButton("Controls");
    }

    void QuitGame()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    void HideAllPanels()
    {
        titlePanel.SetActive(false);
        loadingPanel.SetActive(false);
        storyPanel.SetActive(false);
        pausePanel.SetActive(false);
        endPanel.SetActive(false);
        tabCard.SetActive(false);
        hudRoot.SetActive(false);
        settingsPanel.SetActive(false);
        errorPanel.SetActive(false);
    }

    void ShowHud(bool on)
    {
        hudRoot.SetActive(on);
    }

    void ShowError(string text)
    {
        HideAllPanels();
        errorText.text = text;
        errorPanel.SetActive(true);
        RatInput.Unlock();
    }

    void ShowLoading(string name, string tip)
    {
        HideAllPanels();
        loadName.text = name;
        loadTip.text = tip.Length > 0 ? tip : "Crouch to stay quiet. Hide when a watcher looks your way.";
        loadShown = 0f;
        loadingPanel.SetActive(true);
        RatInput.Unlock();
    }

    void HideLoading()
    {
        loadingPanel.SetActive(false);
    }

    void ShowTitle()
    {
        state = "title";
        HideAllPanels();
        titlePanel.SetActive(true);
        ShowTitleCard("menu");
        string p = PlayerPrefs.GetString("ratfeast-progress-v1", "");
        int at = Array.IndexOf(LevelOrder, p);
        continueBtn.gameObject.SetActive(at >= 0);
        if (at >= 0) titleContinue.text = "Continue: chapter " + (at + 1);
        RatInput.Unlock();
        cam.backgroundColor = new Color(0.08f, 0.05f, 0.03f);
    }

    void UpdateTitle(float dt)
    {
        titleT += dt;
        float k = 1.04f + Mathf.Sin(titleT * 0.15f) * 0.03f;
        titleArt.rectTransform.localScale = new Vector3(k, k, 1f);
    }

    void Toast(string msg, float secs)
    {
        if (toastText == null) return;
        toastText.text = msg;
        toastBox.SetActive(true);
        toastT = secs;
    }

    void Hint(string key, string text, float secs)
    {
        hintKeyBox.SetActive(!string.IsNullOrEmpty(key));
        hintKey.text = key ?? "";
        hintText.text = text;
        hintBox.SetActive(true);
        hintT = secs;
    }

    void HideHint()
    {
        hintT = 0;
        hintBox.SetActive(false);
    }

    void SetObjective(string text, string prog)
    {
        objText.text = text;
        objProg.text = prog;
    }

    void ShowNewTag(string text)
    {
        objNew.text = text;
        newTagBox.SetActive(text.Length > 0);
        newTagT = text.Length > 0 ? 4f : 0f;
    }

    void Say(string who, string line)
    {
        DlgLine d = new DlgLine();
        d.who = who;
        d.line = line;
        dlgQ.Add(d);
    }

    void SayNow(string who, string line)
    {
        dlgQ.RemoveAll(d => !d.convo);
        DlgLine n = new DlgLine();
        n.who = who;
        n.line = line;
        if (dlgCur == null || !dlgCur.convo)
        {
            dlgQ.Insert(0, n);
            dlgT = 0;
            if (dlgCur != null)
            {
                dlgCur = null;
            }
        }
        else
        {
            dlgQ.Add(n);
        }
    }

    void Converse(List<string[]> lines, Action onDone)
    {
        dlgQ.RemoveAll(d => !d.convo);
        for (int i = 0; i < lines.Count; i++)
        {
            DlgLine d = new DlgLine();
            d.who = lines[i][0];
            d.line = lines[i][1];
            d.convo = true;
            d.onDone = i == lines.Count - 1 ? onDone : null;
            dlgQ.Add(d);
        }
        if (lines.Count == 0 && onDone != null) onDone();
        if (dlgCur == null || !dlgCur.convo) dlgT = 0;
    }

    bool ConvoActive()
    {
        return (dlgCur != null && dlgCur.convo && dlgT > 0) || dlgQ.Exists(d => d.convo);
    }

    bool NextLine()
    {
        if (dlgCur != null && dlgCur.convo && dlgT > 0)
        {
            if (dlgCur.shown < dlgCur.line.Length)
            {
                dlgCur.shown = dlgCur.line.Length;
                dlgLine.text = dlgCur.line;
                dlgT = Mathf.Max(dlgT, 1.2f);
                return true;
            }
            dlgT = 0.001f;
            return true;
        }
        return false;
    }

    static string SpeakerKey(string who)
    {
        string w = (who ?? "").ToLower();
        string[] keys = { "grandpa", "ruby", "scraps", "crumb", "nibs", "lloyd", "jamari", "megan" };
        foreach (string k in keys)
        {
            if (w.StartsWith(k) || w.Contains(k)) return k;
        }
        return "";
    }

    void DrawFace(string who)
    {
        string k = SpeakerKey(who);
        Sprite t = k.Length > 0 ? Picture("Face_" + k) : null;
        dlgFace.sprite = t;
        dlgFace.enabled = t != null;
        dlgInitial.text = t == null && who.Length > 0 ? who.Substring(0, 1) : "";
    }

    void FinishLine(DlgLine d)
    {
        if (d != null && d.onDone != null)
        {
            Action f = d.onDone;
            d.onDone = null;
            f();
        }
    }

    void UpdateHudTimers(float dt)
    {
        if (toastT > 0)
        {
            toastT -= dt;
            if (toastT <= 0) toastBox.SetActive(false);
        }
        if (hintT > 0)
        {
            hintT -= dt;
            if (hintT <= 0) hintBox.SetActive(false);
        }
        if (newTagT > 0)
        {
            newTagT -= dt;
            if (newTagT <= 0) newTagBox.SetActive(false);
        }
        if (flashT > 0)
        {
            flashT -= dt;
            flashImg.color = new Color(0, 0, 0, Mathf.Clamp01(flashT / 0.38f) * 0.85f);
        }
        if (loadingPanel.activeSelf)
        {
            loadShown = Mathf.Min(1f, loadShown + dt * 1.4f);
            loadFill.rectTransform.sizeDelta = new Vector2(852f * loadShown, loadFill.rectTransform.sizeDelta.y);
        }
        if (state == "paused" || state == "story" || state == "loading") return;
        if (dlgCur != null && dlgCur.shown < dlgCur.line.Length)
        {
            dlgCur.shown = Mathf.Min(dlgCur.line.Length, dlgCur.shown + dt * 48f);
            int n = Mathf.FloorToInt(dlgCur.shown);
            dlgLine.text = dlgCur.line.Substring(0, n);
            if (n % 7 == 0 && n != dlgCur.tick)
            {
                dlgCur.tick = n;
                Sfx("talk", 0.25f);
            }
        }
        else if (dlgT > 0)
        {
            dlgT -= dt;
            if (dlgT <= 0)
            {
                dlgBox.SetActive(false);
                DlgLine done = dlgCur;
                dlgCur = null;
                dlgWho = "";
                FinishLine(done);
            }
        }
        if (dlgT <= 0 && dlgQ.Count > 0)
        {
            DlgLine d = dlgQ[0];
            dlgQ.RemoveAt(0);
            dlgCur = d;
            d.shown = 0;
            dlgWho = d.who;
            dlgName.text = d.who;
            dlgLine.text = "";
            DrawFace(d.who);
            dlgNext.SetActive(d.convo);
            dlgNextKey.SetActive(d.convo);
            dlgBox.SetActive(true);
            dlgT = Clamp(1.6f + d.line.Length * 0.045f, 2.6f, 6.5f);
            Sfx("talk", 1f);
        }
    }

    void SetBackfire(bool pop)
    {
        if (bfBox == null) return;
        if (!hasBackfire && hearts < 0)
        {
            bfBox.SetActive(false);
            return;
        }
        bfBox.SetActive(true);
        statusLabel.text = hasBackfire ? "BACKFIRE" : "HEARTS";
        int left = hasBackfire ? 3 - backfire : hearts;
        for (int i = 0; i < 3; i++)
        {
            if (statusIcons[i] == null) continue;
            statusIcons[i].gameObject.SetActive(hasBackfire || i < maxHearts);
            statusIcons[i].sprite = i < left ? heartSprite : heartLostSprite;
        }
        if (pop) Flash();
    }

    void Flash()
    {
        flashT = 0.38f;
    }

    void ShowHideVignette(bool on)
    {
        hideVig.gameObject.SetActive(on);
    }

    void SetColdOverlay(float k)
    {
        Color c = coldTint.color;
        c.a = k * 0.22f;
        coldTint.color = c;
    }

    void UpdateClock()
    {
        List<object> c = RatJson.Arr(def, "clock");
        if (c.Count < 2)
        {
            clockBox.SetActive(false);
            return;
        }
        clockBox.SetActive(true);
        string day = RatJson.StrAt(c, 0, "");
        string start = RatJson.StrAt(c, 1, "9:00 am").ToLower();
        int h0 = 9, m0 = 0;
        string[] parts = start.Replace("am", "").Replace("pm", "").Trim().Split(':');
        if (parts.Length >= 2)
        {
            int.TryParse(parts[0].Trim(), out h0);
            int.TryParse(parts[1].Trim(), out m0);
        }
        int mins = (h0 % 12 + (start.Contains("pm") ? 12 : 0)) * 60 + m0 + Mathf.FloorToInt(levelT / 2f);
        mins = Mathf.Min(mins, 23 * 60 + 59);
        int h = mins / 60, mm = mins % 60;
        clockDay.text = day;
        clockTime.text = ((h + 11) % 12 + 1) + ":" + mm.ToString("00") + (h < 12 ? " am" : " pm");
    }

    Vector2 ToCanvas(Vector3 screen)
    {
        float s = canvasRect.localScale.x > 0 ? canvasRect.localScale.x : 1f;
        return new Vector2(screen.x / s, screen.y / s);
    }

    bool PlaceEdge(RectTransform r, Vector3 gamePos, float margin)
    {
        Vector3 sp = cam.WorldToScreenPoint(U(gamePos));
        bool behind = sp.z < 0;
        if (behind)
        {
            sp.x = Screen.width - sp.x;
            sp.y = Screen.height - sp.y;
        }
        Vector2 c = ToCanvas(sp);
        Vector2 size = canvasRect.sizeDelta;
        bool off = behind || c.x < margin || c.x > size.x - margin || c.y < margin || c.y > size.y - margin;
        if (behind) c.y = margin;
        c.x = Clamp(c.x, margin, size.x - margin);
        c.y = Clamp(c.y, margin, size.y - margin);
        r.anchorMin = Vector2.zero;
        r.anchorMax = Vector2.zero;
        r.anchoredPosition = c;
        return off;
    }

    void UpdateTips()
    {
        if (state != "play") return;
        foreach (RTip t in tips)
        {
            if (t.done || Hyp(t.pos.x - P.pos.x, t.pos.z - P.pos.z) >= t.r) continue;
            t.done = true;
            string text = t.text;
            if (hintT <= 0) Hint("", text, 7f);
            else StartCoroutine(After(4f, () => Hint("", text, 7f)));
        }
    }

    void UpdateHUD()
    {
        if (!hudRoot.activeSelf) return;
        UpdateTips();
        focus = state == "play" && P.frozen <= 0 && P.climbing == null ? FindFocus() : null;
        string pkey = "E";
        string label = "";
        if (P.hidden != null)
        {
            label = "Come out";
        }
        else if (focus != null)
        {
            label = focus.label != null ? focus.label() : "Use";
        }
        else if (state == "play" && P.climbing == null && P.carry == null)
        {
            foreach (RClimb c in climbs)
            {
                if (P.pos.y > c.top - 0.01f || P.pos.y < c.y0 - 0.02f) continue;
                float cx = Clamp(P.pos.x, c.x0, c.x1), cz = Clamp(P.pos.z, c.z0, c.z1);
                if (Hyp(cx - P.pos.x, cz - P.pos.z) < PR + 0.03f)
                {
                    label = "Climb";
                    pkey = "Space";
                    break;
                }
            }
        }
        promptBox.SetActive(label.Length > 0 && state == "play");
        promptKey.text = pkey;
        promptText.text = label;
        RStep s = CurStep();
        Vector3? at = s != null && s.at != null ? s.at() : null;
        if (at.HasValue && state == "play")
        {
            Vector3 a = at.Value;
            float d = Hyp(a.x - P.pos.x, a.z - P.pos.z);
            if (d > 0.18f)
            {
                markerBox.SetActive(true);
                bool off = PlaceEdge(markerBox.GetComponent<RectTransform>(), new Vector3(a.x, a.y + 0.06f, a.z), 40);
                markerArrow.gameObject.SetActive(!off);
                markerText.text = d < 1f ? Mathf.RoundToInt(d * 100f) + " cm" : d.ToString("0.0") + " m";
            }
            else
            {
                markerBox.SetActive(false);
            }
        }
        else
        {
            markerBox.SetActive(false);
        }
        if (s != null && s.liveLabel != null) objText.text = s.liveLabel();
        UpdateClock();
        RWatcher top = null;
        float topScore = -9f;
        foreach (RWatcher W in watchers)
        {
            float sc = WatcherScore(W);
            if (top == null || sc > topScore)
            {
                top = W;
                topScore = sc;
            }
        }
        string fxk = top != null ? ActiveFx(top) : "";
        bool catNear = top != null && top.kind == "cat" && Hyp(top.pos.x - P.pos.x, top.pos.z - P.pos.z) < 3.2f;
        bool showEye = top != null && state == "play" && WatcherActive(top) && (top.meter > 0.03f || catNear || (fxk.Length > 0 && topScore >= 0.5f) || top.pounceT >= 0);
        if (showEye)
        {
            eyeBox.SetActive(true);
            Vector3 e = WatcherEye(top);
            e.y += 0.12f;
            PlaceEdge(eyeBox.GetComponent<RectTransform>(), e, 46);
            bool blind = fxk.Length > 0 && top.pounceT < 0;
            float left = fxk == "lure" ? top.fx.lure.t : FxGet(top, fxk);
            float mx = fxk == "lure" ? 8f : top.fxMax.ContainsKey(fxk) ? top.fxMax[fxk] : 6f;
            float p = blind ? Clamp(left / mx, 0f, 1f) : top.meter;
            eyeFill.sizeDelta = new Vector2(216f * p, eyeFill.sizeDelta.y);
            int st = top.pounceT >= 0 || top.stage >= 3 ? 3 : top.stage;
            eyeFillImg.color = blind ? new Color(0.72f, 0.55f, 1f) : st >= 3 ? new Color(0.9f, 0.25f, 0.2f) : st == 2 ? Orange : Gold;
            bool isCat = top.kind == "cat";
            bool asleep = top.asleep || top.fx.sleep > 0;
            bool heardYou = top.heard && top.seen <= 0 && !blind;
            string who = isCat ? "Cat" : top.kind == "cutout" ? "Paper cat" : top.label;
            string word = blind ? FxLabel(fxk) + " " + Mathf.CeilToInt(left) + "s" : st >= 3 ? (isCat ? "Hiss! Spotted!" : "Spotted!") : st == 2 ? "Searching" : heardYou ? "Heard you" : top.smelt ? "Smells something" : st == 1 ? "Curious" : asleep ? "Napping" : isCat ? "Unaware" : "Hm?";
            eyeLabel.text = who + ": " + word;
        }
        else
        {
            eyeBox.SetActive(false);
        }
        float danger = top == null || state != "play" || fxk.Length > 0 ? 0f : top.pounceT >= 0 || top.stage >= 3 ? 0.75f : top.stage == 2 ? 0.4f : 0f;
        Color vc = alertVig.color;
        vc = danger >= 0.75f ? new Color(1f, 0.25f, 0.2f, vc.a) : new Color(1f, 0.55f, 0.25f, vc.a);
        vc.a = Damp(vc.a, danger, 6f, dtNow);
        alertVig.color = vc;
        SetChip();
        crosshair.SetActive(state == "play" && P.hidden == null);
    }

    float WatcherScore(RWatcher W)
    {
        if (!WatcherActive(W)) return -1f;
        float near = Hyp(W.pos.x - P.pos.x, W.pos.z - P.pos.z);
        return W.meter + (ActiveFx(W).Length > 0 && near < 4f ? 0.5f : 0f) + (W.pounceT >= 0 ? 2f : 0f) + (W.kind == "cat" && near < 3.2f ? 0.02f : 0f);
    }

    void SetChip()
    {
        bool on = P.hasShaker && P.equipped && P.transformT < 0;
        chipBox.SetActive(on);
        if (!on) return;
        chipName.text = P.blend.Length > 0 ? BlendName(P.blend) : "Old glass shaker";
        for (int i = 0; i < 3; i++)
        {
            if (sparkIcons[i] == null) continue;
            sparkIcons[i].gameObject.SetActive(i < P.maxSparks);
            sparkIcons[i].color = i < P.sparks ? Color.white : new Color(1f, 1f, 1f, 0.25f);
        }
        for (int k = 0; k < 5; k++)
        {
            if (slotFrames[k] == null) continue;
            bool has = k < P.unlocked.Count;
            slotFrames[k].gameObject.SetActive(has || k == 0);
            if (!has)
            {
                slotColors[k].color = new Color(1f, 1f, 1f, 0f);
                continue;
            }
            slotFrames[k].sprite = P.unlocked[k] == P.blend ? slotPickedSprite : slotSprite;
            slotColors[k].color = BlendGlow(P.unlocked[k]);
        }
        List<string> fx = new List<string>();
        if (P.fxSilent > 0) fx.Add("Silent " + Mathf.CeilToInt(P.fxSilent) + "s");
        if (P.fxHidden > 0) fx.Add("Hidden " + Mathf.CeilToInt(P.fxHidden) + "s");
        if (P.fxZoom > 0) fx.Add("Zoom " + Mathf.CeilToInt(P.fxZoom) + "s");
        chipFx.text = string.Join(" · ", fx.ToArray());
    }

    string TasksText()
    {
        System.Text.StringBuilder sb = new System.Text.StringBuilder();
        sb.Append("<b>").Append(levelName).Append("</b>\n\n");
        for (int i = 0; i < steps.Count; i++)
        {
            RStep s = steps[i];
            if (i < stepIndex) sb.Append("<color=#a08c72>[x] ").Append(s.shortText).Append("</color>\n");
            else if (i == stepIndex) sb.Append("<color=#c0621a><b>> ").Append(s.liveLabel != null ? s.liveLabel() : s.shortText).Append("</b></color>\n");
        }
        int left = steps.Count - stepIndex - 1;
        if (left > 0) sb.Append("\n<i>...and ").Append(left).Append(" more</i>");
        return sb.ToString();
    }

    string RecipeText()
    {
        HashSet<string> got = LoadSet("ratfeast-recipe-v1"), gone = LoadSet("ratfeast-gone-v1"), known = LoadSet("ratfeast-known-v1");
        if (!known.Contains("page") && levelId == "walls" && stepIndex < 4) return "<i>Grandpa has something to show you first...</i>";
        List<object> lines = RatJson.Parse(ArtText("Recipe_lines")) as List<object>;
        System.Text.StringBuilder sb = new System.Text.StringBuilder();
        sb.Append("<i>Sunday. Feeds the whole family.</i>\n\n");
        if (lines != null)
        {
            foreach (object o in lines)
            {
                List<object> l = o as List<object>;
                if (l == null) continue;
                string id = RatJson.StrAt(l, 0, ""), name = RatJson.StrAt(l, 1, "");
                bool smudged = l.Count > 2 && l[2] is bool && (bool)l[2];
                bool show = !smudged || known.Contains(id) || got.Contains(id);
                string text = show ? name : "~ ~ ~ ~ ~ (smudged)";
                if (got.Contains(id)) sb.Append("<color=#3f8a2a>[home] </color>").Append(text).Append("\n");
                else if (gone.Contains(id)) sb.Append("<color=#b0302a>[lost] </color><color=#a08c72>").Append(text).Append("</color>\n");
                else sb.Append("[    ] ").Append(text).Append("\n");
            }
        }
        if (got.Contains("plantain")) sb.Append("\n<color=#3f8a2a>+ a plantain, for frying</color>");
        sb.Append("\n<i>Low and slow. Taste as you go.</i>");
        return sb.ToString();
    }

    void RefreshTabCard()
    {
        if (tabTasks == null || !levelReady) return;
        tabTasks.text = TasksText();
        tabRecipe.text = RecipeText();
    }

    void ToggleRecipe()
    {
        if (tabCard.activeSelf)
        {
            tabCard.SetActive(false);
        }
        else
        {
            RefreshTabCard();
            tabCard.SetActive(true);
        }
    }

    void OpenPause()
    {
        if (state != "play") return;
        state = "paused";
        Time.timeScale = 0f;
        RatInput.Unlock();
        tabCard.SetActive(false);
        pausePanel.SetActive(true);
        PauseButton("Controls");
    }

    void Resume()
    {
        if (state != "paused") return;
        pausePanel.SetActive(false);
        state = "play";
        Time.timeScale = 1f;
        RatInput.Lock();
    }

    void OnApplicationFocus(bool has)
    {
        if (!has && state == "play") OpenPause();
    }

    void PauseButton(string which)
    {
        pauseBody.gameObject.SetActive(true);
        pauseTitle.text = which;
        switch (which)
        {
            case "Resume":
                Resume();
                return;
            case "Restart level":
                GoToLevel(levelId, "skipIntro");
                return;
            case "Title screen":
                GoToLevel("title", "");
                return;
            case "Controls":
                pauseBody.text = "WASD or arrow keys: walk          Mouse: look around\nSpace: jump, grab something climbable\nW / S while climbing: up / down     Space: let go\nC: crouch (quieter, fits through gaps)\nShift: sprint (loud!)\nE: talk, grab, use, hide, skip a line\nQ: drop what you carry\nR: take out / put away the shaker\nClick or F: shake the blend\n1-9 or mouse wheel: switch blends\nTab: tasks and the recipe page\nEsc or P: pause\n\nController: left stick walk, right stick look, A jump, B crouch, X use,\nY shaker, RB shake, LB drop, Back tasks, Start pause, click left stick sprint.";
                return;
            case "Tasks":
                pauseBody.text = levelReady ? TasksText() : "";
                return;
            case "Recipe":
                pauseBody.text = levelReady ? RecipeText() : "";
                return;
            case "Shakers":
            {
                System.Text.StringBuilder sb = new System.Text.StringBuilder();
                if (P.unlocked.Count == 0) sb.Append("No blends yet. Lloyd will help you mix your first one.");
                for (int i = 0; i < P.unlocked.Count; i++)
                {
                    object b = Blend(P.unlocked[i]);
                    sb.Append("<b><color=#c0621a>").Append(i + 1).Append("  ").Append(RatJson.Str(b, "name", "")).Append("</color></b>  (").Append(TypeName(BlendForm(P.unlocked[i]))).Append(")\n");
                    sb.Append(RatJson.Str(b, "power", "")).Append("\n\n");
                }
                pauseBody.text = sb.ToString();
                return;
            }
            case "Credits":
                pauseBody.text = "RAT FEAST\nA PSCP Game Jam 2026 game.\n\nThe Unity version is rebuilt from the browser game: every room, prop, character, task and line of dialogue.\nAll sounds and music are made from code (RatSynth).\nFood models: the Tiny Treats packs.\n\nFor Nana Pearl, and every family that cooks together on Sunday.";
                return;
            case "Settings":
                OpenSettings("pause");
                return;
        }
    }

    void ShowStory(List<object> cards, Action onDone)
    {
        storyPrev = state;
        storyCards = cards;
        storyI = 0;
        storyDone = onDone;
        state = "story";
        RatInput.Unlock();
        hudRoot.SetActive(false);
        storyPanel.SetActive(true);
        DrawStory();
    }

    void DrawStory()
    {
        object c = storyCards[storyI];
        string art = RatJson.Str(c, "art", "family");
        Sprite t = Picture("Story_" + art);
        if (t == null) t = Picture("Story_family");
        storyArt.sprite = t;
        storyText.text = RatJson.Str(c, "text", "");
        string dots = "";
        if (storyCards.Count > 1)
        {
            for (int i = 0; i < storyCards.Count; i++) dots += i == storyI ? " (o) " : " . ";
        }
        storyDots.text = dots;
        Sfx("page", 1f);
    }

    void StoryNext()
    {
        if (storyCards == null || state != "story") return;
        storyI++;
        if (storyI >= storyCards.Count)
        {
            Action f = storyDone;
            storyCards = null;
            storyPanel.SetActive(false);
            state = storyPrev == "loading" ? "play" : storyPrev;
            if (levelReady) hudRoot.SetActive(true);
            if (state == "play") RatInput.Lock();
            if (f != null) f();
        }
        else
        {
            DrawStory();
        }
    }

    void EndLevel(string title, string sub, string band, string art, bool cold, bool retry)
    {
        state = "end";
        SetHum(0);
        RatInput.Unlock();
        HideAllPanels();
        int secs = Mathf.RoundToInt(levelT);
        endBand.text = band;
        endTitle.text = title;
        endSub.text = sub;
        endStats.text = "Time " + secs / 60 + ":" + (secs % 60).ToString("00") + "     " + (hasBackfire ? "Backfire " + backfire + "/3" : "Spotted " + spotted + "x") + "     Sparks used " + sparksUsed;
        endRetry = retry;
        endAgainText.text = retry ? "Try the apartment again" : "Play again from the start";
        Sprite t = art == "cold" ? Picture("End_cold") : art == "page" ? Picture("End_page") : Picture("Story_" + art);
        endArt.sprite = t;
        endArt.gameObject.SetActive(t != null);
        endCard.sprite = cold ? cardRed : cardWood;
        endPanel.SetActive(true);
    }

    void OnEndAgain()
    {
        if (endRetry)
        {
            GoToLevel(levelId, "skipIntro retry");
            return;
        }
        ClearRecipeSets();
        GoToLevel(LevelOrder[0], "");
    }
}
