/*
ALGORITHM: RatGame.Player (Ruby: collision at mouse size, walking, jumping, crouching, climbing, squeezing and hiding)

1. Ruby is a small upright cylinder: 2.8 cm wide, 7.5 cm tall standing and 4.2 cm crouched.
2. Collision uses the level's blocks (RBox), exactly like the browser game:
   2.1 GroundAt finds the highest solid block top under Ruby that she could step up onto.
   2.2 HasRoom checks there is space to stand up or jump.
   2.3 ResolveXZ pushes Ruby's circle out of any solid block she walks into (four passes).
   2.4 LineBlocked checks if a straight line (a watcher's eye to Ruby) passes through a block that blocks sight.
   2.5 PointInSolid checks if a point is inside a solid block (used for thrown blends).
3. Each frame (UpdatePlayer):
   3.1 Turn the view with the mouse, arrow keys or right stick. Keep looking up and down within limits.
   3.2 Count down being frozen, safe time, and the blend effects on Ruby (silent, hidden, zoom).
   3.3 Carrying the scotch bonnet makes her sneeze every 8 to 14 seconds. "Ah... ah..." warns first.
       Crouching or hiding makes the sneeze quieter. The sneeze makes a ripple and alerts nearby watchers.
   3.4 Hidden: stay still and unseen. Moving or pressing E comes out.
   3.5 Climbing: pressing Space next to something climbable grabs it. Hold W to go up, S to go down,
       Space lets go. At the top she climbs onto it.
   3.6 Walking: speed depends on crouching, sprinting, carrying something, squeezing and the zoom blend.
       Velocity eases toward the wanted speed so she starts and stops smoothly.
   3.7 Jumping only when on the ground, not when carrying something heavy, and only with room to stand.
   3.8 Move in three small steps, pushing out of blocks each time. Big humans' feet push her away too.
   3.9 Fall with gentle gravity, bump her head on blocks above, land on the highest block below.
   3.10 Noise: how loud she is (still 0, crouching 0.12, walking 0.5, sprinting 1.35). Crunchy zones, landing,
        quiet zones, carrying thyme, creaky chairs, mousetraps and the silent blend change it.
   3.11 Footsteps play a sound and draw a ripple on the floor as big as the noise carries.
   3.12 Put the camera at her eye height with a small walking bob, and widen the view when sprinting.
4. Respawn puts her back at a spot, facing a direction, standing up and briefly frozen.
*/
using System.Collections.Generic;
using UnityEngine;

public class RPlayer
{
    public Vector3 pos;
    public Vector3 vel;
    public float yaw, pitch;
    public bool crouch;
    public float h = 0.075f;
    public float eyeH = 0.075f;
    public bool onGround = true;
    public float r = 0.028f;
    public RItem carry;
    public bool hasShaker;
    public bool equipped;
    public string blend = "";
    public List<string> unlocked = new List<string>();
    public int sparks = 3;
    public int maxSparks = 3;
    public float noise;
    public bool moving;
    public bool sprint;
    public float bob;
    public float invuln;
    public float frozen;
    public float jumpBuf;
    public float landKick;
    public float shakeCd;
    public float shakeAnim;
    public float throwT = -1f;
    public float transformT = -1f;
    public float equipK;
    public float crunchCd;
    public float stepPhase;
    public float morphT;
    public bool morphSwap;
    public RClimb climbing;
    public float climbPhase;
    public RHide hidden;
    public float hideT;
    public float fxSilent, fxHidden, fxZoom;
    public float fxSilentMax, fxHiddenMax, fxZoomMax;
    public float creakCd;
    public float sneezeT = -999f;
    public bool ahh;
    public float maskK = 1f;
}

public partial class RatGame
{
    const float PR = 0.028f;
    const float STAND = 0.075f;
    const float CROUCHH = 0.042f;
    const float STEP = 0.016f;
    const float GRAV = 5.5f;
    const float JUMPV = 0.98f;

    RPlayer P = new RPlayer();

    static bool OverlapsXZ(float px, float pz, float r, RBox b)
    {
        float cx = Clamp(px, b.x0, b.x1), cz = Clamp(pz, b.z0, b.z1);
        float dx = px - cx, dz = pz - cz;
        return dx * dx + dz * dz < r * r;
    }

    static bool CirclePush(float px, float pz, float r, RBox b, out float pushX, out float pushZ)
    {
        pushX = 0f;
        pushZ = 0f;
        float cx = Clamp(px, b.x0, b.x1), cz = Clamp(pz, b.z0, b.z1);
        float dx = px - cx, dz = pz - cz, d2 = dx * dx + dz * dz;
        if (d2 >= r * r)
        {
            return false;
        }
        if (d2 > 1e-12f)
        {
            float d = Mathf.Sqrt(d2), k = (r - d) / d;
            pushX = dx * k;
            pushZ = dz * k;
            return true;
        }
        float l = px - b.x0 + r, rr = b.x1 - px + r, f = pz - b.z0 + r, bk = b.z1 - pz + r;
        float m = Mathf.Min(Mathf.Min(l, rr), Mathf.Min(f, bk));
        if (m == l) pushX = -l;
        else if (m == rr) pushX = rr;
        else if (m == f) pushZ = -f;
        else pushZ = bk;
        return true;
    }

    float GroundAt(float px, float pz, float py)
    {
        float g = 0f;
        for (int i = 0; i < boxes.Count; i++)
        {
            RBox b = boxes[i];
            if (!b.solid || b.y1 > py + STEP || b.y1 <= g) continue;
            if (OverlapsXZ(px, pz, PR * 0.75f, b)) g = b.y1;
        }
        return g;
    }

    bool HasRoom(float px, float pz, float y, float h)
    {
        for (int i = 0; i < boxes.Count; i++)
        {
            RBox b = boxes[i];
            if (!b.solid) continue;
            if (b.y0 < y + h && b.y1 > y + STEP && OverlapsXZ(px, pz, PR * 0.9f, b)) return false;
        }
        return true;
    }

    void ResolveXZ(ref Vector3 p, float h, float r)
    {
        for (int it = 0; it < 4; it++)
        {
            bool moved = false;
            for (int i = 0; i < boxes.Count; i++)
            {
                RBox b = boxes[i];
                if (!b.solid || b.y0 >= p.y + h || b.y1 <= p.y + STEP) continue;
                float px, pz;
                if (CirclePush(p.x, p.z, r, b, out px, out pz))
                {
                    p.x += px;
                    p.z += pz;
                    moved = true;
                }
            }
            if (!moved) break;
        }
    }

    static bool SegAABB(Vector3 a, Vector3 d, RBox b)
    {
        float t0 = 0f, t1 = 1f;
        float[] A = { a.x, a.y, a.z };
        float[] D = { d.x, d.y, d.z };
        float[] MN = { b.x0, b.y0, b.z0 };
        float[] MX = { b.x1, b.y1, b.z1 };
        for (int i = 0; i < 3; i++)
        {
            if (Mathf.Abs(D[i]) < 1e-9f)
            {
                if (A[i] < MN[i] || A[i] > MX[i]) return false;
                continue;
            }
            float ta = (MN[i] - A[i]) / D[i], tb = (MX[i] - A[i]) / D[i];
            if (ta > tb)
            {
                float s = ta;
                ta = tb;
                tb = s;
            }
            if (ta > t0) t0 = ta;
            if (tb < t1) t1 = tb;
            if (t0 > t1) return false;
        }
        return t1 > 0.002f && t0 < 0.998f;
    }

    bool LineBlocked(Vector3 a, Vector3 b)
    {
        Vector3 d = b - a;
        for (int i = 0; i < boxes.Count; i++)
        {
            if (boxes[i].sight && SegAABB(a, d, boxes[i])) return true;
        }
        return false;
    }

    bool PointInSolid(Vector3 p)
    {
        for (int i = 0; i < boxes.Count; i++)
        {
            RBox b = boxes[i];
            if (b.solid && p.x > b.x0 && p.x < b.x1 && p.y > b.y0 && p.y < b.y1 && p.z > b.z0 && p.z < b.z1) return true;
        }
        return false;
    }

    void RespawnAt(Vector3 p, float yaw)
    {
        if (P.hidden != null) Unhide(true);
        P.climbing = null;
        P.pos = p;
        P.vel = Vector3.zero;
        P.yaw = yaw;
        P.pitch = -0.05f;
        P.frozen = 0.4f;
        P.crouch = false;
        P.h = STAND;
    }

    void ToggleCrouch()
    {
        if (P.crouch)
        {
            if (!HasRoom(P.pos.x, P.pos.z, P.pos.y, STAND))
            {
                Toast("No room to stand up here", 1.2f);
                return;
            }
            P.crouch = false;
            P.h = STAND;
        }
        else
        {
            P.crouch = true;
            P.h = CROUCHH;
        }
    }

    bool InZone(RZone z)
    {
        return P.pos.x > z.x0 && P.pos.x < z.x1 && P.pos.z > z.z0 && P.pos.z < z.z1 && P.pos.y < 0.012f;
    }

    void HideIn(RHide h)
    {
        P.hidden = h;
        P.pos = h.pos;
        P.vel = Vector3.zero;
        P.crouch = true;
        P.h = CROUCHH;
        Sfx("hide", 1f);
        ShowHideVignette(true);
        if (!Flag("hideTold"))
        {
            flags["hideTold"] = true;
            Hint("E", "Hidden. Nothing can see you in here unless it searches right next to you. E or move to come out.", 6f);
        }
    }

    void Unhide(bool silent)
    {
        RHide h = P.hidden;
        if (h == null) return;
        P.hidden = null;
        ShowHideVignette(false);
        if (!silent)
        {
            P.pos = new Vector3(h.exit.x, 0f, h.exit.z);
            Sfx("hide", 0.6f);
        }
    }

    void UpdatePlayer(float dt)
    {
        P.yaw -= RatInput.mouseX * 0.0022f * settingSens;
        P.pitch -= RatInput.mouseY * 0.0022f * settingSens * (settingInvert ? -1f : 1f);
        if (RatInput.Held("turnLeft")) P.yaw += 2.2f * dt;
        if (RatInput.Held("turnRight")) P.yaw -= 2.2f * dt;
        P.pitch = Clamp(P.pitch, -1.45f, 1.45f);

        bool frozen = P.frozen > 0;
        if (frozen) P.frozen -= dt;
        float f = frozen ? 0f : RatInput.moveZ;
        float s = frozen ? 0f : RatInput.moveX;
        if (P.fxSilent > 0) P.fxSilent = Mathf.Max(0, P.fxSilent - dt);
        if (P.fxHidden > 0) P.fxHidden = Mathf.Max(0, P.fxHidden - dt);
        if (P.fxZoom > 0) P.fxZoom = Mathf.Max(0, P.fxZoom - dt);
        if (P.invuln > 0) P.invuln -= dt;
        if (P.creakCd > 0) P.creakCd -= dt;

        if (P.carry != null && P.carry.trait == "sneezy")
        {
            P.sneezeT = (P.sneezeT < -900f ? 8f : P.sneezeT) - dt;
            if (P.sneezeT < 1.4f && !P.ahh)
            {
                P.ahh = true;
                Sfx("ahh", 1f);
                Toast("Ah... ah...", 1.3f);
            }
            if (P.sneezeT <= 0)
            {
                P.sneezeT = 8f + Random.value * 6f;
                P.ahh = false;
                float r = P.hidden != null ? 0.45f : P.crouch ? 1.0f : 2.0f;
                Sfx("sneezeR", P.hidden != null ? 0.5f : 1f);
                Ripple(P.pos, r, 0xff8a5a);
                AlertAt(P.pos, r);
                Toast(P.hidden != null ? "achoo! (muffled)" : "ACHOO!", 1.4f);
            }
        }
        else
        {
            P.sneezeT = -999f;
            P.ahh = false;
        }

        if (P.hidden != null)
        {
            P.noise = 0;
            P.moving = false;
            P.vel = Vector3.zero;
            if (!frozen && (f != 0 || s != 0) && P.hideT > 0.4f) Unhide(false);
            P.hideT += dt;
            PlaceCamera(new Vector3(P.pos.x, P.pos.y + 0.03f, P.pos.z), P.pitch, P.yaw);
            return;
        }
        P.hideT = 0;

        float fwdX = -Mathf.Sin(P.yaw), fwdZ = -Mathf.Cos(P.yaw);
        if (P.climbing == null && P.jumpBuf > 0 && P.carry == null)
        {
            for (int i = 0; i < climbs.Count; i++)
            {
                RClimb c = climbs[i];
                if (P.pos.y < c.y0 - 0.02f || P.pos.y > c.top - 0.01f) continue;
                float cx = Clamp(P.pos.x, c.x0, c.x1), cz = Clamp(P.pos.z, c.z0, c.z1);
                float dx = cx - P.pos.x, dz = cz - P.pos.z, d = Hyp(dx, dz);
                if (d > PR + 0.015f) continue;
                float mx = (c.x0 + c.x1) / 2f - P.pos.x, mz = (c.z0 + c.z1) / 2f - P.pos.z, ml = Hyp(mx, mz);
                if (ml < 1e-6f) ml = 1f;
                float facing = d < 0.005f ? 1f : (mx * fwdX + mz * fwdZ) / ml;
                if (facing > -0.2f)
                {
                    P.climbing = c;
                    P.jumpBuf = 0;
                    P.crouch = false;
                    P.h = STAND;
                    Sfx("climb", 1f);
                    if (!Flag("climbTold"))
                    {
                        flags["climbTold"] = true;
                        Hint("W", "Climbing! Hold W to go up, S to go down, Space lets go.", 5f);
                    }
                    break;
                }
            }
        }
        if (P.climbing != null)
        {
            RClimb c = P.climbing;
            P.vel = Vector3.zero;
            if (P.jumpBuf > 0)
            {
                P.jumpBuf = 0;
                P.climbing = null;
                P.vel = new Vector3(-fwdX * 0.3f, 0.3f, -fwdZ * 0.3f);
            }
            else
            {
                P.pos.y += f * 0.22f * dt;
                P.climbPhase += Mathf.Abs(f) * dt * 4f;
                if (P.climbPhase > 1f)
                {
                    P.climbPhase = 0;
                    Sfx("climb", 1f);
                }
                if (P.pos.y <= c.y0 && f < 0)
                {
                    P.pos.y = c.y0;
                    P.climbing = null;
                }
                else if (P.pos.y >= c.top - 0.003f)
                {
                    P.pos.y = c.top + 0.002f;
                    P.pos.x += fwdX * 0.09f;
                    P.pos.z += fwdZ * 0.09f;
                    P.climbing = null;
                    P.onGround = true;
                    Sfx("land", 0.5f);
                }
            }
            P.noise = 0.1f;
            P.moving = f != 0;
            P.eyeH = Damp(P.eyeH, P.h, 12f, dt);
            PlaceCamera(new Vector3(P.pos.x, P.pos.y + P.eyeH * 0.86f, P.pos.z), P.pitch, P.yaw);
            return;
        }

        bool squeeze = false;
        for (int i = 0; i < zones.Count; i++)
        {
            RZone z = zones[i];
            if (z.type == "squeeze" && P.pos.x > z.x0 && P.pos.x < z.x1 && P.pos.z > z.z0 && P.pos.z < z.z1) squeeze = true;
        }
        P.r = squeeze && P.crouch ? 0.017f : PR;
        if (squeeze && !P.crouch && !Flag("squeezeTold"))
        {
            flags["squeezeTold"] = true;
            Hint("C", "A tight squeeze. Crouch (C) to make yourself thin and slip through.", 5f);
        }
        P.sprint = RatInput.Held("sprint") && !P.crouch && f > 0;
        float sp = P.crouch ? 0.2f : P.sprint ? 0.85f : 0.42f;
        if (P.carry != null) sp *= P.carry.slow;
        bool heavy = P.carry != null && P.carry.trait == "heavy";
        if (squeeze && P.crouch) sp *= 0.6f;
        if (P.fxZoom > 0) sp *= 1.45f;
        float sy = Mathf.Sin(P.yaw), cy = Mathf.Cos(P.yaw);
        float wx = -sy * f + cy * s, wz = -cy * f - sy * s;
        float wl = Hyp(wx, wz);
        if (wl > 0)
        {
            wx /= wl;
            wz /= wl;
        }
        float acc = P.onGround ? 14f : 5f;
        P.vel.x = Damp(P.vel.x, wx * sp, acc, dt);
        P.vel.z = Damp(P.vel.z, wz * sp, acc, dt);

        if (P.jumpBuf > 0) P.jumpBuf -= dt;
        if (P.jumpBuf > 0 && P.onGround && !frozen)
        {
            if (heavy)
            {
                Toast("Too heavy to jump with the " + P.carry.name, 1.2f);
                P.jumpBuf = 0;
            }
            else if (P.crouch && !HasRoom(P.pos.x, P.pos.z, P.pos.y, STAND))
            {
                Toast("No room to jump here", 1f);
                P.jumpBuf = 0;
            }
            else
            {
                if (P.crouch)
                {
                    P.crouch = false;
                    P.h = STAND;
                }
                P.vel.y = JUMPV * (P.carry != null ? 0.92f : 1f);
                P.onGround = false;
                P.jumpBuf = 0;
                Sfx("jump", 1f);
            }
        }

        int n = 3;
        for (int i = 0; i < n; i++)
        {
            P.pos.x += P.vel.x * dt / n;
            P.pos.z += P.vel.z * dt / n;
            ResolveXZ(ref P.pos, P.h, P.r);
            for (int k = 0; k < watchers.Count; k++)
            {
                RWatcher W = watchers[k];
                if (!W.human || P.pos.y >= 0.15f) continue;
                float dx = P.pos.x - W.pos.x, dz = P.pos.z - W.pos.z, d = Hyp(dx, dz), m = 0.16f + P.r;
                if (d < m && d > 1e-4f)
                {
                    P.pos.x = W.pos.x + dx / d * m;
                    P.pos.z = W.pos.z + dz / d * m;
                }
            }
        }

        bool wasGround = P.onGround;
        P.vel.y -= GRAV * dt;
        float prevY = P.pos.y;
        P.pos.y += P.vel.y * dt;
        if (P.vel.y > 0)
        {
            for (int i = 0; i < boxes.Count; i++)
            {
                RBox b = boxes[i];
                if (!b.solid || !OverlapsXZ(P.pos.x, P.pos.z, PR * 0.8f, b)) continue;
                if (b.y0 >= prevY + P.h - 0.002f && b.y0 < P.pos.y + P.h)
                {
                    P.pos.y = b.y0 - P.h;
                    P.vel.y = 0;
                }
            }
        }
        float g = GroundAt(P.pos.x, P.pos.z, Mathf.Max(P.pos.y, prevY));
        if (P.pos.y <= g + 0.0005f && P.vel.y <= 0)
        {
            if (!wasGround && P.vel.y < -0.6f)
            {
                P.landKick = 0.012f;
                P.noise = Mathf.Max(P.noise, 0.5f);
                Sfx("land", P.crouch ? 0.4f : 0.8f);
            }
            P.pos.y = g;
            P.vel.y = 0;
            P.onGround = true;
        }
        else if (P.vel.y <= 0 && wasGround && P.pos.y - g < STEP)
        {
            P.pos.y = g;
            P.vel.y = 0;
            P.onGround = true;
        }
        else
        {
            P.onGround = false;
        }
        if (P.pos.y < -0.5f) RespawnAt(spawn, spawnYaw);

        float spd = Hyp(P.vel.x, P.vel.z);
        P.moving = spd > 0.05f;
        float noise = !P.moving ? 0f : P.crouch ? 0.12f : P.sprint ? 1.35f : 0.5f;
        P.crunchCd -= dt;
        for (int i = 0; i < zones.Count; i++)
        {
            RZone z = zones[i];
            if (z.type != "crunch" || !InZone(z) || !P.moving) continue;
            noise = P.crouch ? 0.3f : 1.8f;
            if (!P.crouch && P.crunchCd <= 0)
            {
                P.crunchCd = 0.28f;
                Sfx("crunch", 1f);
                RStep cs = CurStep();
                if (cs != null && cs.failOnCrunch)
                {
                    if (cs.failSay != null) SayNow(cs.failSay[0], cs.failSay[1]);
                    Vector3 at = spawn;
                    float atYaw = P.yaw;
                    if (cs.resetTo != null && cs.resetTo.Count >= 2)
                    {
                        at = new Vector3(RatJson.NumAt(cs.resetTo, 0, 0), 0f, RatJson.NumAt(cs.resetTo, 1, 0));
                        if (cs.resetTo.Count > 2 && cs.resetTo[2] != null)
                        {
                            float ry = RatJson.NumAt(cs.resetTo, 2, 0);
                            atYaw = YawTo(Mathf.Sin(ry), Mathf.Cos(ry));
                        }
                    }
                    RespawnAt(at, atYaw);
                    P.crouch = true;
                    P.h = CROUCHH;
                }
                else
                {
                    Toast("Crunch!", 0.8f);
                }
            }
        }
        if (P.landKick > 0)
        {
            P.landKick = Mathf.Max(0, P.landKick - dt * 0.1f);
            noise = Mathf.Max(noise, 0.45f);
        }
        for (int i = 0; i < zones.Count; i++)
        {
            if (zones[i].type == "quiet" && InZone(zones[i])) noise *= zones[i].k;
        }
        if (P.carry != null && P.carry.trait == "quiet") noise *= 0.55f;
        for (int i = 0; i < zones.Count; i++)
        {
            RZone z = zones[i];
            if (!(P.pos.x > z.x0 && P.pos.x < z.x1 && P.pos.z > z.z0 && P.pos.z < z.z1)) continue;
            if (z.type == "creak" && P.pos.y > z.y0 && P.pos.y < z.y1 && (P.moving || P.landKick > 0))
            {
                noise = Mathf.Max(noise, P.crouch ? 0.3f : 1.6f);
                if (!P.crouch && !(P.creakCd > 0))
                {
                    P.creakCd = 0.7f;
                    Sfx("creak", 1f);
                    Ripple(P.pos, 1.6f, 0xffd36b);
                    if (!Flag("creakTold"))
                    {
                        flags["creakTold"] = true;
                        Toast("Creeeak! Crouch up here to keep it quiet", 2.4f);
                    }
                }
            }
            if (z.type == "trap" && z.armed && !z.sprung && P.pos.y < 0.03f && P.hidden == null)
            {
                z.sprung = true;
                Sfx("snap", 1f);
                P.frozen = 0.9f;
                P.vel = new Vector3(0, 0.5f, 0);
                noise = 2.4f;
                Ripple(P.pos, 2.4f, 0xff5a3a);
                AlertAt(P.pos, 2.4f);
                Burst(new Vector3(P.pos.x, 0.03f, P.pos.z), RatMaterials.Hex(0xe0e0e0), 14, 0.4f, 0.5f, 0.01f, -0.3f);
                Toast("SNAP! A mousetrap! You jumped clear, but everyone heard that", 2.8f);
            }
        }
        if (P.fxSilent > 0) noise *= 0.2f;
        P.noise = noise;
        P.maskK = 1f;
        for (int i = 0; i < maskers.Count; i++)
        {
            if (Hyp(maskers[i].pos.x - P.pos.x, maskers[i].pos.z - P.pos.z) < maskers[i].r) P.maskK = 0.3f;
        }
        if (P.onGround && P.moving)
        {
            P.stepPhase += Hyp(P.vel.x, P.vel.z) * dt * (P.crouch ? 26f : P.sprint ? 13f : 17f);
            if (P.stepPhase >= 1f)
            {
                P.stepPhase -= 1f;
                Sfx("step", Clamp(noise / 1.35f, 0.12f, 1.2f));
                if (noise * P.maskK >= 0.3f)
                {
                    Ripple(P.pos, noise * P.maskK, noise > 1.2f ? 0xff8a5a : noise > 0.7f ? 0xffd36b : 0xfff4dc);
                }
            }
        }

        P.eyeH = Damp(P.eyeH, P.h, 12f, dt);
        P.bob += spd * dt * 55f;
        float bob = P.onGround && P.moving ? Mathf.Sin(P.bob) * 0.0016f * (P.sprint ? 1.6f : 1f) : 0f;
        PlaceCamera(new Vector3(P.pos.x, P.pos.y + P.eyeH * 0.86f + bob - P.landKick * 0.4f, P.pos.z), P.pitch, P.yaw);
        float fov = P.sprint && P.moving ? 80f : 72f;
        camFov = Damp(camFov, fov, 6f, dt);
        cam.fieldOfView = camFov;
    }
}
