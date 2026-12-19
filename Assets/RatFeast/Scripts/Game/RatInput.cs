/*
ALGORITHM: RatInput (one place that reads the keyboard, mouse and a game controller)

1. Every action has a name: forward, back, left, right, jump, crouch, sprint, use, equip, drop, shake, tasks, pause,
   enter, click, nextBlend and blend1 to blend9.
2. Poll() runs at the start of every frame:
   2.1 For each action, check its keys (and controller buttons). Remember if it is held now.
   2.2 An action is "pressed" on the first frame it is held, and "released" on the first frame it stops.
   2.3 Read the mouse movement (only while the mouse is locked to the game) and the right stick, and the mouse wheel.
   2.4 Read the walking direction from W A S D, the arrow keys or the left stick.
3. Lock() hides the mouse pointer and locks it to the middle of the screen so moving the mouse turns Ruby.
   Unlock() gives the pointer back (for menus).
4. EndFrame() clears the one-frame "pressed" values.
5. Controller buttons (Xbox layout): A jump, B crouch, X use, Y shaker, LB drop, RB shake, Back tasks, Start pause,
   left stick walks, right stick looks, clicking the left stick sprints.
*/
using System.Collections.Generic;
using UnityEngine;

public static class RatInput
{
    public static float mouseX;
    public static float mouseY;
    public static float moveX;
    public static float moveZ;
    public static float wheel;
    public static bool locked;

    static Dictionary<string, bool> held = new Dictionary<string, bool>();
    static Dictionary<string, bool> pressed = new Dictionary<string, bool>();
    static Dictionary<string, KeyCode[]> map;
    static bool hasRightStick = true;
    static int lastFrame = -1;

    static void Setup()
    {
        map = new Dictionary<string, KeyCode[]>();
        map["forward"] = new KeyCode[] { KeyCode.W, KeyCode.UpArrow };
        map["back"] = new KeyCode[] { KeyCode.S, KeyCode.DownArrow };
        map["left"] = new KeyCode[] { KeyCode.A };
        map["right"] = new KeyCode[] { KeyCode.D };
        map["turnLeft"] = new KeyCode[] { KeyCode.LeftArrow };
        map["turnRight"] = new KeyCode[] { KeyCode.RightArrow };
        map["jump"] = new KeyCode[] { KeyCode.Space, KeyCode.JoystickButton0 };
        map["crouch"] = new KeyCode[] { KeyCode.C, KeyCode.LeftControl, KeyCode.JoystickButton1 };
        map["sprint"] = new KeyCode[] { KeyCode.LeftShift, KeyCode.RightShift, KeyCode.JoystickButton8 };
        map["use"] = new KeyCode[] { KeyCode.E, KeyCode.JoystickButton2 };
        map["equip"] = new KeyCode[] { KeyCode.R, KeyCode.JoystickButton3 };
        map["drop"] = new KeyCode[] { KeyCode.Q, KeyCode.JoystickButton4 };
        map["shake"] = new KeyCode[] { KeyCode.F, KeyCode.JoystickButton5 };
        map["tasks"] = new KeyCode[] { KeyCode.Tab, KeyCode.JoystickButton6 };
        map["pause"] = new KeyCode[] { KeyCode.Escape, KeyCode.P, KeyCode.JoystickButton7 };
        map["enter"] = new KeyCode[] { KeyCode.Return, KeyCode.KeypadEnter };
        map["click"] = new KeyCode[] { KeyCode.Mouse0 };
        map["nextBlend"] = new KeyCode[] { KeyCode.JoystickButton9 };
        for (int i = 1; i <= 9; i++)
        {
            map["blend" + i] = new KeyCode[] { (KeyCode)((int)KeyCode.Alpha0 + i) };
        }
    }

    public static void Poll()
    {
        if (map == null)
        {
            Setup();
        }
        if (lastFrame == Time.frameCount)
        {
            return;
        }
        lastFrame = Time.frameCount;
        foreach (KeyValuePair<string, KeyCode[]> pair in map)
        {
            bool now = false;
            foreach (KeyCode k in pair.Value)
            {
                if (Input.GetKey(k))
                {
                    now = true;
                }
            }
            bool was = held.ContainsKey(pair.Key) && held[pair.Key];
            held[pair.Key] = now;
            pressed[pair.Key] = now && !was;
        }
        locked = Cursor.lockState == CursorLockMode.Locked;
        mouseX = 0f;
        mouseY = 0f;
        if (locked)
        {
            mouseX = Input.GetAxisRaw("Mouse X") * 10f;
            mouseY = -Input.GetAxisRaw("Mouse Y") * 10f;
        }
        if (hasRightStick)
        {
            try
            {
                float rx = Input.GetAxis("RightStickX");
                float ry = Input.GetAxis("RightStickY");
                if (Mathf.Abs(rx) > 0.15f) mouseX += rx * 14f;
                if (Mathf.Abs(ry) > 0.15f) mouseY += ry * 14f;
            }
            catch (System.ArgumentException)
            {
                hasRightStick = false;
            }
        }
        wheel = Input.mouseScrollDelta.y;
        float h = Input.GetAxisRaw("Horizontal");
        float v = Input.GetAxisRaw("Vertical");
        moveX = Mathf.Abs(h) > 0.2f ? Mathf.Sign(h) : 0f;
        moveZ = Mathf.Abs(v) > 0.2f ? Mathf.Sign(v) : 0f;
        if (Held("left")) moveX = -1f;
        if (Held("right")) moveX = 1f;
        if (Held("forward")) moveZ = 1f;
        if (Held("back")) moveZ = -1f;
    }

    public static bool Held(string action)
    {
        return held.ContainsKey(action) && held[action];
    }

    public static bool Pressed(string action)
    {
        return pressed.ContainsKey(action) && pressed[action];
    }

    public static void Lock()
    {
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
        locked = true;
    }

    public static void Unlock()
    {
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        locked = false;
    }

    public static void EndFrame()
    {
        wheel = 0f;
    }
}
