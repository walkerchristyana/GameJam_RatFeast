/*
ALGORITHM: RatGame.Watchers (the cat, the cardboard cat, the shopkeeper, the chef and the exterminator)

1. MakeWatcher reads a watcher from the level: its type sets how far it sees, how wide, how sharp its ears are
   and how fast it walks. It loads the right model, a route of stops, a bed and bowl (for the cat), and a
   see-through view cone drawn on the floor.
2. Every frame each watcher:
   2.1 Perceive: works out how well it can see Ruby (distance, inside its cone, a clear line to her head
       and feet, shadows, the hidden blend) and whether it can hear her (her noise against the distance,
       music and fridge hum cover it). Garlic in her paws lets a cat smell her nearby.
   2.2 The "meter" fills when it sees or hears her and slowly empties when it doesn't.
       Stages: 0 calm, 1 curious (0.2), 2 searching (0.6), 3 spotted (1.0).
   2.3 Blend effects count down: blind, cough, fire mouth, wobbly, sleep, deaf, following a sweet trail.
   2.4 It chooses what to do: stumble about if blind, run to water with a fire mouth, sit if wobbly, cough,
       follow a trail, pounce if spotted, walk to where it last noticed her if searching, turn to look if curious,
       chase a yarn ball, or carry on its routine (walk the route, wait, eat, work, nap in bed after two laps).
3. WalkTo turns toward a point and walks, sliding round furniture with a short detour when blocked,
   and gives up if stuck for 1.6 seconds.
4. Pounce: the watcher leaps (cat) or stomps (human) at Ruby for 0.75 seconds, turning her view to face it.
   Then Caught runs:
   4.1 Ruby drops what she is carrying and it goes back to where it was found.
   4.2 With Backfire on (the apartment), each sighting adds a Backfire: 1 traps and shut cabinets,
       2 an exterminator and a lost ingredient, 3 the Failed Chef ending.
   4.3 Otherwise she loses a heart (if the level has hearts) and goes back to the start.
5. The cardboard cat only stands up during Scraps's dare. It sweeps left and right; if it spots Ruby she is
   sent back to the box.
6. AnimateWatcher moves the model: walking legs, the cat's tail, blinking eyes, the bell that jingles,
   Zzz when napping, a human's arms and legs, sitting, rubbing eyes, stomping. The cone changes colour
   with the stage: pale, yellow, orange.
7. AlertAt (a sneeze or trap) and NoiseEvent (a yarn ball) call nearby watchers to come and look.
*/
using System.Collections.Generic;
using UnityEngine;

public partial class RatGame
{
    static readonly string[] FxKeys = { "blind", "fire", "wobble", "cough", "sleep", "deaf" };

    float FxGet(RWatcher W, string k)
    {
        switch (k)
        {
            case "blind": return W.fx.blind;
            case "cough": return W.fx.cough;
            case "fire": return W.fx.fire;
            case "wobble": return W.fx.wobble;
            case "sleep": return W.fx.sleep;
            case "deaf": return W.fx.deaf;
        }
        return 0f;
    }

    void FxSet(RWatcher W, string k, float v)
    {
        switch (k)
        {
            case "blind": W.fx.blind = v; break;
            case "cough": W.fx.cough = v; break;
            case "fire": W.fx.fire = v; break;
            case "wobble": W.fx.wobble = v; break;
            case "sleep": W.fx.sleep = v; break;
            case "deaf": W.fx.deaf = v; break;
        }
    }

    string ActiveFx(RWatcher W)
    {
        foreach (string k in FxKeys)
        {
            if (FxGet(W, k) > 0) return k;
        }
        return W.fx.lure != null ? "lure" : "";
    }

    static string FxLabel(string k)
    {
        switch (k)
        {
            case "blind": return "Blinded";
            case "cough": return "Coughing";
            case "fire": return "Fire mouth!";
            case "wobble": return "Wobbly knees";
            case "sleep": return "Dozing";
            case "deaf": return "Can't hear";
            case "lure": return "Following the smell";
        }
        return "";
    }

    bool Busy(RWatcher W)
    {
        return W.fx.cough > 0 || W.fx.fire > 0 || W.fx.wobble > 0 || W.fx.sleep > 0 || W.fx.lure != null;
    }

    bool WatcherActive(RWatcher W)
    {
        string after = RatJson.Str(W.def, "activeAfter", "");
        string until = RatJson.Str(W.def, "until", "");
        return (after.Length == 0 || doneIds.Contains(after)) && (until.Length == 0 || !doneIds.Contains(until));
    }

    Vector3 WatcherEye(RWatcher W)
    {
        return new Vector3(W.pos.x + Mathf.Sin(W.yaw) * W.eyeFwd, W.pos.y + W.eyeY, W.pos.z + Mathf.Cos(W.yaw) * W.eyeFwd);
    }

    RWatcher MakeWatcher(object d)
    {
        string type = RatJson.Str(d, "type", "cat");
        RWatcher W = new RWatcher();
        W.kind = type;
        W.def = d;
        W.id = RatJson.Str(d, "id", type);
        switch (type)
        {
            case "cutout": W.label = "Big Human (cardboard)"; W.range = 1.2f; W.fov = 1.25f; W.near = 0.25f; W.eyeY = 0.36f; W.eyeFwd = 0.01f; W.sens = 0.9f; break;
            case "shopkeeper": W.label = "Shopkeeper"; W.range = 3.2f; W.fov = 1.4f; W.near = 0.5f; W.eyeY = 1.6f; W.eyeFwd = 0.08f; W.walk = 0.45f; W.sens = 0.85f; W.human = true; break;
            case "chef": W.label = "Head chef"; W.range = 3.4f; W.fov = 1.5f; W.near = 0.5f; W.eyeY = 1.62f; W.eyeFwd = 0.08f; W.walk = 0.55f; W.sens = 1f; W.human = true; break;
            case "exterminator": W.label = "Exterminator"; W.range = 3.6f; W.fov = 1.6f; W.near = 0.6f; W.eyeY = 1.6f; W.eyeFwd = 0.08f; W.walk = 0.5f; W.sens = 1.2f; W.human = true; break;
            default: W.kind = "cat"; W.label = "The cat"; W.range = 2.4f; W.fov = 1.75f; W.near = 0.45f; W.eyeY = 0.27f; W.eyeFwd = 0.25f; W.walk = 0.33f; W.sens = 1f; break;
        }
        if (RatJson.Has(d, "range")) W.range = RatJson.Num(d, "range", W.range);
        if (RatJson.Has(d, "fov")) W.fov = RatJson.Num(d, "fov", W.fov);
        if (RatJson.Has(d, "sens")) W.sens = RatJson.Num(d, "sens", W.sens);
        W.yaw = RatJson.Num(d, "yaw", 0);
        W.routeI = (int)RatJson.Num(d, "startAt", 0);
        W.pos = new Vector3(RatJson.Num(d, "x", 0), 0, RatJson.Num(d, "z", 0));
        W.home = W.pos;
        W.lastKnown = W.pos;
        foreach (object r in RatJson.Arr(d, "route"))
        {
            List<object> l = r as List<object>;
            if (l == null) continue;
            RRoutePoint p = new RRoutePoint();
            p.p = new Vector3(RatJson.NumAt(l, 0, 0), 0, RatJson.NumAt(l, 1, 0));
            p.wait = l.Count > 2 && l[2] != null ? RatJson.NumAt(l, 2, 1.5f) : 1.5f;
            p.act = RatJson.StrAt(l, 3, "");
            W.route.Add(p);
        }
        List<object> bed = RatJson.Arr(d, "bed");
        if (bed.Count >= 2)
        {
            W.hasBed = true;
            W.bed = new Vector3(RatJson.NumAt(bed, 0, 0), 0, RatJson.NumAt(bed, 1, 0));
        }
        List<object> bowl = RatJson.Arr(d, "bowl");
        if (bowl.Count >= 2)
        {
            W.hasBowl = true;
            W.bowl = new Vector3(RatJson.NumAt(bowl, 0, 0), 0, RatJson.NumAt(bowl, 1, 0));
        }
        RatBundle placed = SceneActor("watcher", W.id);
        if (placed != null)
        {
            W.pos = GameFromWorld(placed.root.transform.position);
            W.pos.y = 0f;
            W.yaw = YawOf(placed.root.transform);
            W.home = W.pos;
            W.lastKnown = W.pos;
        }
        if (W.kind == "cat")
        {
            W.model = ModelFrom(placed ?? LoadModel("Watcher_cat", ""));
        }
        else if (W.kind == "cutout")
        {
            W.model = ModelFrom(placed ?? LoadModel("Watcher_cutout", ""));
            W.baseYaw = W.yaw;
            W.sweep = RatJson.Num(d, "sweep", 1f);
            W.sweepSpeed = RatJson.Num(d, "sweepSpeed", 0.55f);
            if (RatJson.Has(d, "resetTo")) W.resetTo = RatJson.Arr(d, "resetTo");
            RBox b = new RBox();
            b.x0 = W.pos.x - 0.06f; b.y0 = 0; b.z0 = W.pos.z - 0.06f;
            b.x1 = W.pos.x + 0.06f; b.y1 = 0.08f; b.z1 = W.pos.z + 0.06f;
            b.sight = false;
            boxes.Add(b);
        }
        else
        {
            W.model = ModelFrom(placed ?? LoadModel("Human_" + W.kind, "Human_shopkeeper"));
        }
        if (placed == null) W.model.g.name = W.label + " [" + W.id + "]";
        SetGamePos(W.model.g, W.pos);
        SetYaw(W.model.g, W.yaw);
        GameObject cone = new GameObject("View cone [" + W.id + "]");
        InWorld(cone.transform);
        MeshFilter mf = cone.AddComponent<MeshFilter>();
        mf.sharedMesh = ConeMesh(W.range, W.fov);
        MeshRenderer mr = cone.AddComponent<MeshRenderer>();
        W.coneMat = RatMaterials.Simple(new Color(1f, 0.945f, 0.72f, 0.1f), true, true, false);
        W.coneMat.renderQueue = 3002;
        mr.sharedMaterial = W.coneMat;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        mr.receiveShadows = false;
        W.cone = cone.transform;
        watchers.Add(W);
        return W;
    }

    static Mesh ConeMesh(float range, float fov)
    {
        int seg = 28;
        Vector3[] v = new Vector3[seg + 2];
        int[] tri = new int[seg * 3];
        v[0] = Vector3.zero;
        for (int i = 0; i <= seg; i++)
        {
            float a = -fov / 2f + fov * i / seg;
            v[i + 1] = new Vector3(-Mathf.Sin(a) * range, 0f, Mathf.Cos(a) * range);
        }
        for (int i = 0; i < seg; i++)
        {
            tri[i * 3] = 0;
            tri[i * 3 + 1] = i + 1;
            tri[i * 3 + 2] = i + 2;
        }
        Mesh m = new Mesh();
        m.vertices = v;
        m.triangles = tri;
        m.RecalculateNormals();
        m.RecalculateBounds();
        return m;
    }

    float Visibility(RWatcher W)
    {
        if (W.fx.blind > 0 || W.fx.sleep > 0 || W.asleep) return 0f;
        if (P.hidden != null)
        {
            return W.stage >= 2 && Hyp(W.pos.x - P.hidden.pos.x, W.pos.z - P.hidden.pos.z) < 0.4f ? 1f : 0f;
        }
        Vector3 eye = WatcherEye(W);
        float dx = P.pos.x - eye.x, dz = P.pos.z - eye.z, d = Hyp(dx, dz);
        float range = W.range * (W.fx.wobble > 0 ? 0.5f : 1f) * (W.fx.cough > 0 ? 0.5f : 1f);
        if (d > range) return 0f;
        if (W.human && d < 0.3f) return 0f;
        float c = (dx * Mathf.Sin(W.yaw) + dz * Mathf.Cos(W.yaw)) / (d > 0 ? d : 1f);
        bool inCone = c >= Mathf.Cos(W.fov / 2f);
        if (!inCone && d >= W.near) return 0f;
        float vis = 0f;
        float[] heights = { P.h * 0.85f, P.h * 0.35f };
        foreach (float hy in heights)
        {
            if (!LineBlocked(eye, new Vector3(P.pos.x, P.pos.y + hy, P.pos.z))) vis += 0.5f;
        }
        foreach (RZone z in zones)
        {
            if (z.type == "shadow" && P.pos.x > z.x0 && P.pos.x < z.x1 && P.pos.z > z.z0 && P.pos.z < z.z1) vis *= z.k;
        }
        if (P.fxHidden > 0) vis *= 0.35f;
        if (W.fx.fire > 0 || W.fx.lure != null) vis *= 0.3f;
        if (W.human) vis *= 0.8f;
        return inCone ? vis : vis * 0.5f;
    }

    float HearMask(RWatcher W)
    {
        float m = 1f;
        foreach (RMasker k in maskers)
        {
            if (Hyp(k.pos.x - P.pos.x, k.pos.z - P.pos.z) < k.r) m = Mathf.Min(m, 0.3f);
        }
        foreach (RHummer h in hummers)
        {
            if (h.on && Hyp(h.pos.x - W.pos.x, h.pos.z - W.pos.z) < 3.5f) m = 0.35f;
        }
        if (W.fx.cough > 0 || W.fx.deaf > 0) m = 0f;
        return m;
    }

    void Perceive(RWatcher W, float dt)
    {
        float vis = Visibility(W);
        W.seen = vis;
        float d = Hyp(P.pos.x - W.pos.x, P.pos.z - W.pos.z);
        float nr = P.noise * (W.asleep || W.fx.sleep > 0 ? 0.45f : 1f) * HearMask(W);
        W.heard = W.fx.blind <= 0 && nr > 0 && d < nr && P.invuln <= 0 && P.hidden == null;
        if (P.invuln > 0)
        {
            W.meter = Mathf.Max(0, W.meter - dt * 0.5f);
        }
        else if (vis > 0)
        {
            float prox = 1f - Clamp(d / W.range, 0f, 1f);
            float rate = (0.25f + 1.6f * prox * prox) * vis;
            if (P.crouch) rate *= 0.55f;
            if (!P.moving) rate *= 0.6f;
            W.meter = Mathf.Min(1f, W.meter + rate * dt * W.sens);
            W.lastKnown = P.pos;
            W.grace = 1.3f;
        }
        else if (W.heard)
        {
            if (W.meter < 0.75f) W.meter = Mathf.Min(0.75f, Mathf.Max(W.meter, 0.22f) + 0.5f * dt);
            W.lastKnown = P.pos;
            W.grace = 1.6f;
        }
        else
        {
            W.grace -= dt;
            if (W.grace <= 0) W.meter = Mathf.Max(0, W.meter - dt * (W.meter > 0.6f ? 0.08f : 0.15f));
        }
        W.smelt = false;
        if (P.carry != null && P.carry.trait == "smelly" && W.kind == "cat" && !W.asleep && W.fx.blind <= 0 && W.fx.cough <= 0 && P.invuln <= 0 && d < 1f)
        {
            W.smelt = true;
            W.meter = Mathf.Min(0.72f, Mathf.Max(W.meter, 0.1f) + 0.3f * (1f - d) * dt * (P.hidden != null ? 0.5f : 1f));
            W.lastKnown = P.hidden != null ? P.hidden.pos : P.pos;
            W.grace = 1.2f;
            if (!Flag("smellTold"))
            {
                flags["smellTold"] = true;
                Toast("The cat smells the garlic! Keep your distance", 2.6f);
            }
        }
        if (W.fx.blind > 0 || Busy(W)) W.meter = Mathf.Max(0, W.meter - dt * 0.3f);
        int prev = W.stage;
        if (W.meter >= 1f) W.stage = 3;
        else if (W.stage < 2 && W.meter >= 0.6f) W.stage = 2;
        else if (W.stage < 1 && W.meter >= 0.2f) W.stage = 1;
        else if (W.stage == 3 && W.meter < 0.95f) W.stage = 2;
        else if (W.stage == 2 && W.meter < 0.45f) W.stage = 1;
        else if (W.stage == 1 && W.meter < 0.12f) W.stage = 0;
        if (W.stage > prev)
        {
            if (W.stage == 1) Sfx("sus", 1f);
            if (W.stage == 2)
            {
                Sfx("search", 1f);
                Sfx(W.kind == "cat" ? "meow" : "hey", 1f);
                W.distract = null;
            }
            if (W.asleep || W.napping)
            {
                W.asleep = false;
                W.napping = false;
                W.goingToBed = false;
            }
        }
    }

    bool WalkTo(RWatcher W, float tx, float tz, float speed, float dt)
    {
        float dx = tx - W.pos.x, dz = tz - W.pos.z, d = Hyp(dx, dz);
        if (d < 0.07f)
        {
            W.speed = Damp(W.speed, 0, 8, dt);
            return true;
        }
        if (W.detour && W.detourT > 0) W.detourT -= dt;
        else W.detour = false;
        float want = W.detour ? W.detourYaw : FaceYaw(dx, dz);
        float turn = WrapA(want - W.yaw);
        W.yaw = WrapA(W.yaw + Clamp(turn, -3.2f * dt, 3.2f * dt));
        W.speed = Damp(W.speed, speed * Clamp(Mathf.Cos(turn), 0.15f, 1f), 6, dt);
        float step = Mathf.Min(W.speed * dt, d);
        float px = W.pos.x + Mathf.Sin(W.yaw) * step, pz = W.pos.z + Mathf.Cos(W.yaw) * step;
        float r = W.human ? 0.2f : 0.11f, maxY = W.human ? 1f : 0.28f;
        float pushed = 0f, sx = 0f, sz = 0f;
        for (int it = 0; it < 3; it++)
        {
            foreach (RBox b in boxes)
            {
                if (!b.solid || !b.cat || b.y0 > maxY || b.y1 < 0.03f) continue;
                float ox, oz;
                if (CirclePush(px, pz, r, b, out ox, out oz))
                {
                    px += ox;
                    pz += oz;
                    pushed += Hyp(ox, oz);
                    sx += ox;
                    sz += oz;
                }
            }
        }
        if (!W.detour && step > 0.0005f && pushed > step * 0.6f)
        {
            float n = Mathf.Atan2(sx, sz), a1 = n + Mathf.PI / 2f, a2 = n - Mathf.PI / 2f, tgt = FaceYaw(dx, dz);
            W.detour = true;
            W.detourYaw = Mathf.Abs(WrapA(a1 - tgt)) < Mathf.Abs(WrapA(a2 - tgt)) ? a1 : a2;
            W.detourT = 0.8f;
        }
        W.pos.x = px;
        W.pos.z = pz;
        if (d > W.lastD - 0.002f) W.stuckT += dt;
        else W.stuckT = 0;
        W.lastD = d;
        if (W.stuckT > 1.6f)
        {
            W.stuckT = 0;
            W.lastD = 9;
            return true;
        }
        return false;
    }

    void LookAt(RWatcher W, float tx, float tz, float rate, float dt)
    {
        W.yaw = WrapA(W.yaw + Clamp(WrapA(FaceYaw(tx - W.pos.x, tz - W.pos.z) - W.yaw), -rate * dt, rate * dt));
        W.speed = Damp(W.speed, 0, 6, dt);
    }

    void ApplyEffect(RWatcher W, string effect, float secs, string blendName)
    {
        if (W.pounceT >= 0)
        {
            W.pounceT = -1;
            W.pos.y = 0;
            P.frozen = 0;
        }
        if (effect == "confused")
        {
            W.meter = 0;
            W.stage = 0;
            W.lastKnown = W.home;
            Toast(blendName + ": it forgot what it saw", 2.2f);
            return;
        }
        string k = "";
        switch (effect)
        {
            case "tears": case "sneeze": case "blind": case "custom": k = "blind"; break;
            case "cough": k = "cough"; break;
            case "firemouth": case "fire": k = "fire"; break;
            case "wobble": k = "wobble"; break;
            case "sleepy": case "sleep": k = "sleep"; break;
            case "deaf": k = "deaf"; break;
        }
        if (k.Length == 0) return;
        bool fresh = !(FxGet(W, k) > 0);
        FxSet(W, k, secs);
        W.fxMax[k] = secs;
        W.stage = Mathf.Min(W.stage, 1);
        W.meter = Mathf.Min(W.meter, 0.5f);
        W.asleep = false;
        W.napping = false;
        W.goingToBed = false;
        W.distract = null;
        if (k == "fire")
        {
            float bd = 1e9f;
            W.hasWater = false;
            foreach (Vector3 w in waters)
            {
                float dd = Hyp(w.x - W.pos.x, w.z - W.pos.z);
                if (dd < bd)
                {
                    bd = dd;
                    W.water = w;
                    W.hasWater = true;
                }
            }
        }
        if (fresh)
        {
            string who = W.kind == "cat" ? "The cat" : W.kind == "cutout" ? "The Big Human" : "The " + W.label.ToLower();
            string said = k == "blind" ? "can't see" : k == "cough" ? "is coughing and can't hear" : k == "fire" ? "has a fire mouth and runs for water" : k == "wobble" ? "has wobbly knees and sits down" : k == "sleep" ? "dozes off" : "can't hear";
            Toast(blendName + "! " + who + " " + said + " (" + Mathf.RoundToInt(secs) + " s)", 2.8f);
            Sfx(k == "fire" ? "yelp" : k == "cough" ? "cough" : k == "wobble" ? "wobble" : "sneeze", 1f);
        }
    }

    void TickFx(RWatcher W, float dt)
    {
        foreach (string k in FxKeys)
        {
            float v = FxGet(W, k);
            if (v > 0) FxSet(W, k, Mathf.Max(0, v - dt));
        }
        if (W.fx.lure != null)
        {
            W.fx.lure.t -= dt;
            if (W.fx.lure.t <= 0) W.fx.lure = null;
        }
    }

    void UpdateWatcher(RWatcher W, float dt)
    {
        if (!WatcherActive(W))
        {
            W.meter = 0;
            W.stage = 0;
            W.seen = 0;
            W.heard = false;
            return;
        }
        if (W.pounceT >= 0)
        {
            UpdatePounce(W, dt);
            return;
        }
        Perceive(W, dt);
        TickFx(W, dt);
        W.batting = false;
        W.anim = "";
        W.effT -= dt;
        if (W.fx.blind > 0)
        {
            if (W.effT <= 0)
            {
                W.effT = 1.4f + Random.value;
                SfxAt(W.human ? "cough" : "sneeze", W.pos, 4f, 1f);
                W.yaw += (Random.value - 0.5f) * 1.6f;
            }
            WalkTo(W, W.pos.x + Mathf.Sin(W.yaw) * 0.3f, W.pos.z + Mathf.Cos(W.yaw) * 0.3f, W.walk * 0.3f, dt);
            W.anim = "rub";
        }
        else if (W.fx.fire > 0)
        {
            W.anim = "fire";
            if (!(W.hasWater && !WalkTo(W, W.water.x, W.water.z, W.walk * 2f, dt)))
            {
                W.anim = "drink";
                W.speed = Damp(W.speed, 0, 6, dt);
                if (W.effT <= 0)
                {
                    W.effT = 0.8f;
                    SfxAt("drink", W.pos, 4f, 1f);
                }
            }
        }
        else if (W.fx.wobble > 0)
        {
            W.anim = "sit";
            W.speed = Damp(W.speed, 0, 6, dt);
        }
        else if (W.fx.cough > 0)
        {
            W.anim = "cough";
            W.speed = Damp(W.speed, 0, 6, dt);
            if (W.effT <= 0)
            {
                W.effT = 0.7f;
                SfxAt("cough", W.pos, 5f, 1f);
            }
        }
        else if (W.fx.sleep > 0)
        {
            W.anim = "sleep";
            W.speed = Damp(W.speed, 0, 6, dt);
        }
        else if (W.fx.lure != null)
        {
            Vector3 lp = W.fx.lure.pos;
            if (WalkTo(W, lp.x, lp.z, W.walk * 1.4f, dt))
            {
                W.anim = "sniff";
                LookAt(W, lp.x, lp.z, 3, dt);
                if (W.effT <= 0)
                {
                    W.effT = 0.9f;
                    SfxAt("sniff", W.pos, 3f, 1f);
                }
            }
        }
        else if (W.stage >= 3 && P.invuln <= 0)
        {
            StartPounce(W);
        }
        else if (W.stage == 2)
        {
            if (WalkTo(W, W.lastKnown.x, W.lastKnown.z, W.walk * 1.8f, dt))
            {
                LookAt(W, W.lastKnown.x + Mathf.Sin(levelT * 1.3f) * 0.5f, W.lastKnown.z + Mathf.Cos(levelT * 1.3f) * 0.5f, 2, dt);
            }
        }
        else if (W.stage == 1)
        {
            LookAt(W, W.lastKnown.x, W.lastKnown.z, 2.2f, dt);
        }
        else if (W.distract != null)
        {
            RDistract dd = W.distract;
            float tx = dd.ball != null ? dd.ball.pos.x : dd.x, tz = dd.ball != null ? dd.ball.pos.z : dd.z;
            float dist = Hyp(tx - W.pos.x, tz - W.pos.z);
            if (dist < 0.2f || WalkTo(W, tx, tz, 0.55f, dt))
            {
                dd.t -= dt;
                LookAt(W, tx, tz, 3, dt);
                W.batting = true;
            }
            else
            {
                dd.t -= dt * 0.25f;
            }
            if (dd.t <= 0) W.distract = null;
        }
        else
        {
            Routine(W, dt);
        }
    }

    void Routine(RWatcher W, float dt)
    {
        if (W.napping)
        {
            W.asleep = true;
            W.napT -= dt;
            W.speed = Damp(W.speed, 0, 6, dt);
            W.purrT -= dt;
            if (W.purrT <= 0)
            {
                W.purrT = 1.1f;
                SfxAt("purr", W.pos, 2.2f, 1f);
            }
            if (W.napT <= 0)
            {
                W.napping = false;
                W.asleep = false;
                W.laps = 0;
                Toast("The cat is awake", 2f);
            }
            return;
        }
        if (W.goingToBed)
        {
            if (WalkTo(W, W.bed.x, W.bed.z, 0.3f, dt))
            {
                W.goingToBed = false;
                W.napping = true;
                W.napT = 14;
                Toast("The cat is napping. Hearing is dulled, not gone", 3f);
            }
            return;
        }
        if (W.route.Count == 0)
        {
            W.speed = Damp(W.speed, 0, 6, dt);
            return;
        }
        if (W.waitT > 0)
        {
            W.waitT -= dt;
            W.speed = Damp(W.speed, 0, 6, dt);
            string act = W.curAct;
            if (act == "eat")
            {
                W.anim = "eat";
                if (W.hasBowl) LookAt(W, W.bowl.x, W.bowl.z, 3, dt);
                W.eatSnd -= dt;
                if (W.eatSnd <= 0)
                {
                    W.eatSnd = 0.6f;
                    SfxAt("eat", W.pos, 2.5f, 1f);
                }
            }
            else if (act.StartsWith("face:"))
            {
                string[] parts = act.Split(':');
                float fx = parts.Length > 1 ? RatJson.ToNum(parts[1], W.pos.x) : W.pos.x;
                float fz = parts.Length > 2 ? RatJson.ToNum(parts[2], W.pos.z) : W.pos.z;
                LookAt(W, fx, fz, 2.5f, dt);
                W.anim = "work";
            }
            else
            {
                W.yaw = WrapA(W.yaw + Mathf.Sin(levelT * 0.9f) * 0.6f * dt);
            }
            return;
        }
        RRoutePoint r = W.route[W.routeI % W.route.Count];
        if (WalkTo(W, r.p.x, r.p.z, W.walk, dt))
        {
            W.waitT = r.wait + Random.value * 0.6f;
            W.curAct = r.act;
            W.routeI = (W.routeI + 1) % W.route.Count;
            if (W.routeI == 0)
            {
                W.laps++;
                if (W.hasBed && W.laps >= 2) W.goingToBed = true;
            }
        }
    }

    void StartPounce(RWatcher W)
    {
        W.pounceT = 0;
        W.pounceFrom = W.pos;
        P.frozen = 1.2f;
        spotted++;
        Sfx("spotted", 1f);
        Toast(W.human ? (W.kind == "exterminator" ? "Spotted! The exterminator sprays!" : "Spotted! \"Shoo! Out!\"") : "Spotted!", 1.6f);
        if (P.hidden != null) Unhide(true);
    }

    void UpdatePounce(RWatcher W, float dt)
    {
        W.pounceT += dt;
        float k = Clamp(W.pounceT / 0.42f, 0f, 1f);
        Vector3 dir = new Vector3(P.pos.x - W.pounceFrom.x, 0, P.pos.z - W.pounceFrom.z);
        float len = dir.magnitude;
        if (len > 0) dir /= len;
        float reach = W.human ? 0.35f : 0.16f;
        Vector3 tgt = new Vector3(P.pos.x - dir.x * reach, 0, P.pos.z - dir.z * reach);
        if (len > reach) W.pos = Vector3.Lerp(W.pounceFrom, tgt, k);
        if (!W.human) W.pos.y = Mathf.Sin(k * Mathf.PI) * 0.12f;
        W.yaw = FaceYaw(dir.x, dir.z);
        W.anim = W.human ? "stomp" : "";
        if (W.kind == "exterminator" && Random.value < 0.6f)
        {
            Burst(new Vector3(P.pos.x + (Random.value - 0.5f) * 0.1f, 0.05f + Random.value * 0.1f, P.pos.z + (Random.value - 0.5f) * 0.1f), RatMaterials.Hex(0xc8e0c0), 2, 0.2f, 0.6f, 0.02f, -0.1f);
        }
        Vector3 e = WatcherEye(W);
        P.yaw = Damp(P.yaw, P.yaw + WrapA(YawTo(e.x - P.pos.x, e.z - P.pos.z) - P.yaw), 10, dt);
        P.pitch = Damp(P.pitch, W.human ? 1f : 0.5f, 6, dt);
        if (W.pounceT > 0.75f)
        {
            W.pounceT = -1;
            W.pos.y = 0;
            Caught(W);
        }
    }

    void UpdateCutout(RWatcher W, float dt)
    {
        bool act = WatcherActive(W);
        W.tiltX = Damp(W.tiltX, act ? 0f : -1.45f, 4, dt);
        if (!act)
        {
            W.meter = 0;
            W.stage = 0;
            W.seen = 0;
            W.heard = false;
            return;
        }
        Perceive(W, dt);
        TickFx(W, dt);
        if (!(W.fx.blind > 0 || W.fx.wobble > 0 || W.fx.sleep > 0)) W.sweepT += dt;
        W.yaw = W.baseYaw + Mathf.Sin(W.sweepT * W.sweepSpeed) * W.sweep;
        if (W.stage >= 3)
        {
            spotted++;
            Sfx("spotted", 1f);
            SayNow(RatJson.Str(W.def, "sayer", "Scraps"), RatJson.Str(W.def, "caughtLine", "Got you! Back you go. Hide in the box when my cat looks your way."));
            Flash();
            W.meter = 0;
            W.stage = 0;
            if (W.resetTo != null && W.resetTo.Count >= 2)
            {
                float ry = RatJson.NumAt(W.resetTo, 2, float.NaN);
                RespawnAt(new Vector3(RatJson.NumAt(W.resetTo, 0, 0), 0, RatJson.NumAt(W.resetTo, 1, 0)), float.IsNaN(ry) ? spawnYaw : YawTo(Mathf.Sin(ry), Mathf.Cos(ry)));
            }
            else
            {
                RespawnAt(spawn, spawnYaw);
            }
            P.invuln = 1.2f;
        }
    }

    void AnimateWatcher(RWatcher W, float dt)
    {
        RModel M = W.model;
        SetGamePos(M.g, W.pos);
        if (W.kind == "cutout")
        {
            M.g.localRotation = GameEuler(W.tiltX, W.yaw, 0f, "XYZ");
            SetPartRot(M, M.board, float.NaN, float.NaN, W.fx.blind > 0 ? Mathf.Sin(levelT * 20f) * 0.04f : 0f);
        }
        else
        {
            SetYaw(M.g, W.yaw);
        }
        float sp = W.speed;
        M.phase += dt * (4f + sp * (W.human ? 10f : 30f));
        float t = Time.realtimeSinceStartup;
        if (W.kind == "cat")
        {
            float amp = Clamp(sp * 1.6f, 0f, 0.7f);
            bool sleeping = W.napping || W.fx.sleep > 0, sit = W.fx.wobble > 0;
            for (int i = 0; i < M.legs.Count; i++)
            {
                SetPartRot(M, M.legs[i], Mathf.Sin(M.phase + (i == 0 || i == 3 ? 0f : Mathf.PI)) * amp, float.NaN, float.NaN);
                M.legs[i].gameObject.SetActive(!sleeping);
            }
            if (W.batting && M.legs.Count > 0) SetPartRot(M, M.legs[0], -0.9f + Mathf.Sin(t * 11f) * 0.5f, float.NaN, float.NaN);
            if (M.body != null)
            {
                Vector3 bp = M.body.localPosition;
                if (!W.hasBodyY)
                {
                    W.hasBodyY = true;
                    W.bodyY = bp.y;
                }
                bp.y = W.bodyY + (sleeping ? -0.12f : sit ? -0.06f : Mathf.Abs(Mathf.Sin(M.phase)) * 0.006f * (sp > 0.05f ? 1f : 0f));
                M.body.localPosition = bp;
                SetPartRot(M, M.body, sit ? -0.25f + Mathf.Sin(t * 3f) * 0.06f : 0f, float.NaN, float.NaN);
                Vector3 bs = M.body.localScale;
                bs.y = sleeping ? 0.75f : 1f;
                M.body.localScale = bs;
            }
            SetPartRot(M, M.tail, float.NaN, Mathf.Sin(M.phase * 0.35f) * (W.stage >= 2 ? 0.9f : 0.35f), float.NaN);
            W.phase += dt;
            bool blink = Mathf.Sin(W.phase * 1.7f) > 0.995f;
            float eyeY = sleeping ? 0.08f : W.fx.blind > 0 ? 0.25f : blink ? 0.15f : W.stage >= 2 ? 1.25f : 1f;
            foreach (Transform e in M.eyes)
            {
                Vector3 s = e.localScale;
                s.y = Damp(s.y, eyeY, 14, dt);
                e.localScale = s;
            }
            float hx = W.fx.blind > 0 || W.fx.cough > 0 ? Mathf.Sin(t * 14f) * 0.12f : sleeping ? 0.3f : W.anim == "eat" || W.anim == "sniff" || W.anim == "drink" ? 0.55f + Mathf.Sin(t * 8f) * 0.08f : W.batting ? 0.35f : 0f;
            SetPartRot(M, M.head, hx, float.NaN, W.stage == 1 ? Mathf.Sin(t * 2f) * 0.25f : 0f);
            if (M.zzz != null)
            {
                M.zzz.gameObject.SetActive(sleeping);
                if (sleeping)
                {
                    Vector3 zp = M.zzz.localPosition;
                    zp.y = 0.32f + Mathf.Sin(t * 1.6f) * 0.02f;
                    M.zzz.localPosition = zp;
                }
            }
            if (M.bell != null)
            {
                SetPartRot(M, M.bell, Mathf.Sin(M.phase * 2f) * Clamp(sp * 3f, 0f, 0.6f), float.NaN, float.NaN);
                int ph = Mathf.FloorToInt(M.phase / Mathf.PI);
                if (sp > 0.06f && ph != W.bellPh)
                {
                    W.bellPh = ph;
                    if (ph % 2 == 0) SfxAt("bell", W.pos, 4.5f, Clamp(sp * 2.2f, 0.35f, 1.1f));
                }
            }
        }
        else if (W.human && M.legs.Count >= 2 && M.arms.Count >= 2)
        {
            float amp = Clamp(sp * 1.2f, 0f, 0.6f);
            float l0 = Mathf.Sin(M.phase) * amp, l1 = -Mathf.Sin(M.phase) * amp;
            float a0 = -Mathf.Sin(M.phase) * amp * 0.8f, a1 = Mathf.Sin(M.phase) * amp * 0.8f;
            string a = W.anim;
            bool sit = a == "sit";
            if (M.body != null)
            {
                Vector3 bp = M.body.localPosition;
                if (!W.hasBodyY)
                {
                    W.hasBodyY = true;
                    W.bodyY = bp.y;
                }
                W.sitY = Damp(W.sitY, sit ? -0.42f : 0f, 5, dt);
                bp.y = W.bodyY + W.sitY;
                M.body.localPosition = bp;
                SetPartRot(M, M.body, float.NaN, float.NaN, sit ? Mathf.Sin(t * 2.2f) * 0.08f : 0f);
            }
            if (sit)
            {
                l0 = -1.3f;
                l1 = -1.3f;
            }
            if (a == "rub" || a == "cough" || a == "drink" || a == "fire")
            {
                a0 = -2.4f + Mathf.Sin(t * (a == "fire" ? 18f : 9f)) * 0.2f;
                if (a == "rub") a1 = -2.4f + Mathf.Cos(t * 9f) * 0.2f;
            }
            if (a == "work")
            {
                a0 = -1f + Mathf.Sin(t * 4f) * 0.3f;
                a1 = -1f + Mathf.Cos(t * 4f) * 0.3f;
            }
            if (a == "stomp")
            {
                l1 = -0.8f + Mathf.Abs(Mathf.Sin(t * 9f)) * 0.8f;
                a1 = -1.6f;
            }
            SetPartRot(M, M.legs[0], l0, float.NaN, float.NaN);
            SetPartRot(M, M.legs[1], l1, float.NaN, float.NaN);
            SetPartRot(M, M.arms[0], a0, float.NaN, float.NaN);
            SetPartRot(M, M.arms[1], a1, float.NaN, float.NaN);
            float hx = W.stage >= 1 || a == "sniff" ? 0.5f : a == "cough" ? Mathf.Sin(t * 10f) * 0.2f : 0.2f;
            SetPartRot(M, M.head, hx, W.stage == 1 ? Mathf.Sin(t * 1.5f) * 0.4f : 0f, float.NaN);
        }
        bool show = settingCones && !W.asleep && !(W.fx.blind > 0) && !(W.fx.sleep > 0) && WatcherActive(W);
        Vector3 eye = WatcherEye(W);
        W.cone.position = U(W.kind == "cutout" ? eye.x : W.pos.x, 0.003f, W.kind == "cutout" ? eye.z : W.pos.z);
        SetYaw(W.cone, W.yaw);
        W.cone.gameObject.SetActive(show);
        Color c = RatMaterials.Hex(W.stage >= 2 ? 0xff9a5a : W.stage == 1 ? 0xffe08a : 0xfff1b8);
        c.a = (W.stage >= 1 ? 0.16f : 0.09f) * (Busy(W) ? 0.4f : 1f);
        W.coneMat.SetColor("_Color", c);
    }

    void Caught(RWatcher W)
    {
        Flash();
        if (hearts >= 0 && !hasBackfire)
        {
            hearts--;
            SetBackfire(false);
        }
        if (P.carry != null) ReturnItem(P.carry);
        W.meter = 0;
        W.stage = 0;
        W.lastKnown = W.home;
        if (W.route.Count > 0)
        {
            int best = 0;
            float bd = -1;
            for (int i = 0; i < W.route.Count; i++)
            {
                float d = Hyp(W.route[i].p.x - spawn.x, W.route[i].p.z - spawn.z);
                if (d > bd)
                {
                    bd = d;
                    best = i;
                }
            }
            W.pos = W.route[best].p;
            W.routeI = best;
            W.waitT = 2;
        }
        else
        {
            W.pos = W.home;
        }
        if (hasBackfire)
        {
            Sighting(W);
            return;
        }
        if (hearts >= 0 && hearts <= 0)
        {
            Toast("Out of hearts. The level starts again", 3f);
            P.frozen = 3;
            StartCoroutine(After(0.9f, () => GoToLevel(levelId, "skipIntro")));
            return;
        }
        string[] lines = { "Eek! Back to the start, quick.", "That was close. Back I go.", "Too slow! Try a sneakier route." };
        SayNow("Ruby", lines[Mathf.Clamp(spotted - 1, 0, 2)]);
        RespawnAt(spawn, spawnYaw);
        P.invuln = 3;
    }

    void Sighting(RWatcher W)
    {
        if (backfire >= 3) return;
        backfire = Mathf.Min(3, backfire + 1);
        object bf = RatJson.Obj(def, "backfire");
        SetBackfire(true);
        Sfx("backfire", 1f);
        if (backfire >= 3)
        {
            P.frozen = 99;
            state = "between";
            StartCoroutine(After(1.1f, FailedChef));
            return;
        }
        object best = null;
        float bd = 1e9f;
        foreach (object e in RatJson.Arr(def, "entrances"))
        {
            float d = Hyp(RatJson.Num(e, "x", 0) - P.pos.x, RatJson.Num(e, "z", 0) - P.pos.z);
            if (d < bd)
            {
                bd = d;
                best = e;
            }
        }
        if (best != null)
        {
            float ey = RatJson.Num(best, "yaw", 0);
            RespawnAt(new Vector3(RatJson.Num(best, "x", 0), 0, RatJson.Num(best, "z", 0)), YawTo(Mathf.Sin(ey), Mathf.Cos(ey)));
        }
        else
        {
            RespawnAt(spawn, spawnYaw);
        }
        P.invuln = 4;
        if (backfire == 1)
        {
            Hint("", "BACKFIRE 1 of 3. She saw you. Mousetraps are out and the cabinets are shut now. Watch your step.", 9f);
            List<string[]> say = Lines(RatJson.Get(bf, "say1"));
            if (say.Count > 0) Converse(say, () => { });
        }
        else
        {
            Hint("", "BACKFIRE 2 of 3. An exterminator is here, and one ingredient is gone. One more sighting and it's over.", 10f);
            object ext = RatJson.Obj(bf, "exterminator");
            if (ext != null && !watchers.Exists(w => w.id == RatJson.Str(ext, "id", "")))
            {
                RWatcher X = MakeWatcher(ext);
                X.meter = 0;
                X.grace = 0;
            }
            RItem gone = null;
            foreach (string id in StrList(RatJson.Get(bf, "remove")))
            {
                RItem it = ItemById(id);
                if (it != null && !it.stashed && !it.carried && !it.removed)
                {
                    gone = it;
                    break;
                }
            }
            if (gone != null)
            {
                gone.removed = true;
                gone.mesh.gameObject.SetActive(false);
                AddGone(new string[] { gone.id });
                RItem g = gone;
                StartCoroutine(After(2.5f, () => Toast("The " + g.name + " is gone. The exterminator bagged it", 3.5f)));
            }
            List<string[]> say = Lines(RatJson.Get(bf, "say2"));
            if (say.Count > 0) Converse(say, () => { });
        }
    }

    void AlertAt(Vector3 pos, float r)
    {
        foreach (RWatcher W in watchers)
        {
            if (!WatcherActive(W) || W.fx.blind > 0 || W.fx.cough > 0 || W.fx.deaf > 0 || W.pounceT >= 0) continue;
            if (Hyp(W.pos.x - pos.x, W.pos.z - pos.z) > r) continue;
            W.meter = Mathf.Max(W.meter, 0.62f);
            W.lastKnown = pos;
            W.grace = 2;
            W.heard = true;
            W.asleep = false;
            W.napping = false;
            W.goingToBed = false;
        }
    }

    void NoiseEvent(Vector3 pos, float r, RBall ball)
    {
        foreach (RWatcher W in watchers)
        {
            if (W.kind != "cat" || W.fx.blind > 0 || W.pounceT >= 0 || W.stage >= 2 || Busy(W)) continue;
            if (Hyp(W.pos.x - pos.x, W.pos.z - pos.z) > r * (W.asleep ? 0.6f : 1f)) continue;
            if (W.distract == null)
            {
                if (!Flag("ballTold"))
                {
                    flags["ballTold"] = true;
                    Toast("The cat is going after the ball!", 2f);
                }
                Sfx("meow", 0.6f);
            }
            W.distract = new RDistract();
            W.distract.x = pos.x;
            W.distract.z = pos.z;
            W.distract.t = 5;
            W.distract.ball = ball;
            W.asleep = false;
            W.napping = false;
            W.goingToBed = false;
            W.waitT = 0;
        }
    }
}
