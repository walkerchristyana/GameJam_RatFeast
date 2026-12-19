/*
ALGORITHM: RatGame.Shaker (the magic spice shaker, its five blends, sparkles and noise ripples)

1. Blends come from Art/Blends.json: each has a name, an effect (tears, cough, fire mouth, wobbly knees, sweet trail),
   how it is used (thrown or sprinkled), how long it lasts, its glow colour and the shaker form it turns into.
2. The view model: when Ruby takes the shaker out (R) it rises into the bottom right of her view.
   It is the old glass shaker until she mixes a blend, then the blend's own shaker.
   Shaking tilts it, walking bobs it, and switching blends spins it as it changes form.
3. Shake (click or F): needs the shaker out, a blend and a magic spark. After a short wind-up, Launch throws
   a glowing ball along the view, a little upward. Each frame the ball falls with gravity and leaves sparkles.
4. When the ball hits the floor, furniture, a watcher's face or a target, MakeCloud runs:
   4.1 Any pot or target close by counts as seasoned or hit (for tasks).
   4.2 Sweet Trick makes a sweet trail on the floor: nearby watchers follow it for a while.
   4.3 Other blends make a magic cloud for 2.8 seconds: any watcher whose face is in it gets the effect.
5. SimulateArc runs the same throw ahead of time so the aim ring shows where it will land.
6. The bench transformation (mixing a blend): the glass shaker appears on the bench, shakes, shrinks into a glowing orb,
   then the new shaker pops out with a bounce, spins, and flies to Ruby's paw. Then she owns that blend.
7. Burst makes little glowing sparkles that fly out, slow down, fall and shrink. They are reused from a pool.
8. Ripple draws a ring on the floor that grows and fades, showing how far a sound carries.
*/
using System;
using System.Collections.Generic;
using UnityEngine;

public partial class RatGame
{
    static object blendData;
    Transform vm;
    Transform vmModel;
    Transform aimRing;
    Material aimMat;
    List<RProjectile> projectiles = new List<RProjectile>();
    List<RCloud> clouds = new List<RCloud>();
    List<RLure> lures = new List<RLure>();
    List<RParticle> particles = new List<RParticle>();
    Stack<Transform> particlePool = new Stack<Transform>();
    List<RRipple> ripples = new List<RRipple>();
    static Texture2D sparkTex;
    static Mesh ringMesh, aimMesh;
    Dictionary<int, Material> sparkMats = new Dictionary<int, Material>();
    const float TH_SPEED = 2f;
    const float TH_UP = 0.6f;
    const float VM_SCALE = 0.36f;

    static List<object> BlendList()
    {
        if (blendData == null) blendData = RatJson.Parse(ArtText("Blends"));
        return RatJson.Arr(blendData, "blends");
    }

    static object Blend(string id)
    {
        foreach (object b in BlendList())
        {
            if (RatJson.Str(b, "id", "") == id) return b;
        }
        return null;
    }

    static string BlendName(string id)
    {
        return RatJson.Str(Blend(id), "name", id);
    }

    static string TypeName(string form)
    {
        if (blendData == null) BlendList();
        return RatJson.Str(RatJson.Obj(RatJson.Obj(blendData, "types"), form), "name", form);
    }

    static Color HexText(string s, Color fallback)
    {
        if (s == null || s.Length < 7 || s[0] != '#') return fallback;
        try
        {
            return RatMaterials.Hex(Convert.ToInt32(s.Substring(1, 6), 16));
        }
        catch (FormatException)
        {
            return fallback;
        }
    }

    static Color BlendGlow(string id)
    {
        return HexText(RatJson.Str(Blend(id), "glow", "#d6a8ff"), new Color(0.84f, 0.66f, 1f));
    }

    static Color BlendColor(string id)
    {
        return HexText(RatJson.Str(Blend(id), "layer1", "#c98bb0"), new Color(0.79f, 0.55f, 0.69f));
    }

    static float BlendSecs(string id)
    {
        return Clamp(RatJson.Num(Blend(id), "duration", 7), 2f, 20f);
    }

    static string BlendForm(string id)
    {
        return RatJson.Str(Blend(id), "form", "glass");
    }

    RatBundle ShakerBundle(string blendId)
    {
        RatBundle b = blendId.Length > 0 ? LoadModel("Shaker_" + blendId, "ShakerType_" + BlendForm(blendId)) : LoadModel("ShakerType_glass", "");
        foreach (Renderer r in b.root.GetComponentsInChildren<Renderer>(true))
        {
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
        return b;
    }

    void RebuildVM()
    {
        if (vm == null)
        {
            vm = new GameObject("Shaker in paw").transform;
            CamChild(vm, 0.034f, -0.07f, -0.075f, 0f, 0f, 0f);
            vm.gameObject.SetActive(false);
        }
        if (vmModel != null)
        {
            Destroy(vmModel.gameObject);
            vmModel = null;
        }
        if (!P.hasShaker) return;
        vmModel = ShakerBundle(P.blend).root.transform;
        vmModel.SetParent(vm, false);
        vmModel.localPosition = Vector3.zero;
        vmModel.localScale = Vector3.one * VM_SCALE;
        vmModel.localRotation = GameEuler(0f, -0.5f, 0f, "XYZ");
    }

    void Equip()
    {
        if (!P.hasShaker)
        {
            Toast("No shaker yet", 1.4f);
            return;
        }
        if (P.transformT >= 0) return;
        P.equipped = !P.equipped;
        Sfx("pick", 1f);
    }

    void Shake()
    {
        if (state != "play" || P.frozen > 0 || !P.hasShaker) return;
        if (!P.equipped)
        {
            Toast("Press R to take out the shaker", 1.6f);
            return;
        }
        if (P.blend.Length == 0)
        {
            Toast("The shaker is empty. Mix a blend at a spice bench", 2f);
            return;
        }
        if (P.shakeCd > 0 || P.transformT >= 0) return;
        if (P.sparks <= 0)
        {
            Toast("Out of magic sparks. Eat a magic crumb", 2f);
            return;
        }
        P.sparks--;
        sparksUsed++;
        P.shakeCd = 0.8f;
        P.shakeAnim = 0.45f;
        Sfx("shake", 1f);
        string eff = RatJson.Str(Blend(P.blend), "effect", "tears");
        if (RatJson.Str(Blend(P.blend), "delivery", "throw") == "self" && SelfDust(eff)) return;
        P.throwT = 0.16f;
    }

    bool SelfDust(string effect)
    {
        float secs = BlendSecs(P.blend);
        if (effect == "silent") P.fxSilent = secs;
        else if (effect == "hidden") P.fxHidden = secs;
        else if (effect == "zoom") P.fxZoom = secs;
        else return false;
        Burst(new Vector3(P.pos.x, P.pos.y + 0.03f, P.pos.z), BlendGlow(P.blend), 24, 0.12f, 0.9f, 0.008f, -0.05f);
        Sfx("magic", 1f);
        Toast(BlendName(P.blend) + (effect == "silent" ? ": silent steps" : effect == "hidden" ? ": hard to see" : ": zoom!") + " (" + Mathf.RoundToInt(secs) + " s)", 2.2f);
        return true;
    }

    void ThrowStart(out Vector3 o, out Vector3 v)
    {
        Vector3 d = CameraForwardGame();
        o = CameraPosGame() + d * 0.03f;
        o.y -= 0.008f;
        v = d * TH_SPEED;
        v.y += TH_UP;
    }

    void Launch()
    {
        RProjectile pr = new RProjectile();
        ThrowStart(out pr.p, out pr.v);
        pr.blend = P.blend;
        pr.s = InWorld(MakeGlow(BlendGlow(P.blend), 0.03f, 1f));
        pr.s.position = U(pr.p);
        projectiles.Add(pr);
    }

    Vector3 SimulateArc()
    {
        Vector3 p, v;
        ThrowStart(out p, out v);
        for (int i = 0; i < 90; i++)
        {
            v.y -= GRAV * 0.02f;
            p += v * 0.02f;
            if (ProjectileHit(p)) break;
        }
        return p;
    }

    bool ProjectileHit(Vector3 p)
    {
        if (p.y <= GroundAt(p.x, p.z, p.y + 0.002f)) return true;
        if (PointInSolid(p)) return true;
        foreach (RWatcher W in watchers)
        {
            if (Vector3.Distance(p, WatcherEye(W)) < 0.09f) return true;
        }
        foreach (RTarget t in targets)
        {
            if (Vector3.Distance(p, t.pos) < 0.12f) return true;
        }
        return false;
    }

    void UpdateProjectiles(float dt)
    {
        for (int i = projectiles.Count - 1; i >= 0; i--)
        {
            RProjectile pr = projectiles[i];
            pr.t += dt;
            pr.v.y -= GRAV * dt;
            pr.p += pr.v * dt;
            pr.s.position = U(pr.p);
            if (UnityEngine.Random.value < 0.7f) Burst(pr.p, BlendGlow(pr.blend), 1, 0.05f, 0.4f, 0.012f, 0f);
            if (ProjectileHit(pr.p) || pr.t > 2f)
            {
                Destroy(pr.s.gameObject);
                projectiles.RemoveAt(i);
                MakeCloud(pr.p, pr.blend);
            }
        }
        for (int i = clouds.Count - 1; i >= 0; i--)
        {
            RCloud c = clouds[i];
            c.t -= dt;
            if (UnityEngine.Random.value < 0.6f)
            {
                Vector3 q = new Vector3(c.pos.x + (UnityEngine.Random.value - 0.5f) * c.r * 1.6f, c.pos.y + UnityEngine.Random.value * 0.2f, c.pos.z + (UnityEngine.Random.value - 0.5f) * c.r * 1.6f);
                Burst(q, BlendColor(c.blend), 1, 0.04f, 1f, 0.05f, -0.05f);
            }
            foreach (RWatcher W in watchers)
            {
                if (c.hit.Contains(W)) continue;
                Vector3 e = WatcherEye(W);
                float hx = W.human ? W.pos.x : e.x, hz = W.human ? W.pos.z : e.z;
                bool ok = W.human ? Hyp(hx - c.pos.x, hz - c.pos.z) < c.r + 0.15f : Hyp(hx - c.pos.x, hz - c.pos.z) < c.r && e.y < c.pos.y + 0.5f && e.y > c.pos.y - 0.2f;
                if (ok)
                {
                    c.hit.Add(W);
                    ApplyEffect(W, RatJson.Str(Blend(c.blend), "effect", "tears"), BlendSecs(c.blend), BlendName(c.blend));
                }
            }
            if (c.t <= 0) clouds.RemoveAt(i);
        }
    }

    void MakeCloud(Vector3 pos, string blend)
    {
        object b = Blend(blend);
        Color glow = BlendGlow(blend);
        Sfx("magic", 1f);
        foreach (RPot pt in pots)
        {
            if (Hyp(pos.x - pt.pos.x, pos.z - pt.pos.z) < 0.3f)
            {
                flags["season_" + pt.propId] = true;
                Burst(pt.pos, glow, 20, 0.15f, 1f, 0.01f, -0.1f);
            }
        }
        foreach (RTarget t in targets)
        {
            if (Hyp(pos.x - t.pos.x, pos.z - t.pos.z) < 0.3f && pos.y < t.pos.y + 0.3f) flags["hit_" + t.propId] = true;
        }
        if (RatJson.Str(b, "delivery", "throw") == "sprinkle" || RatJson.Str(b, "effect", "") == "lure")
        {
            RLure lure = new RLure();
            lure.pos = new Vector3(pos.x, 0.005f, pos.z);
            lure.t = BlendSecs(blend);
            lure.r = Mathf.Max(1.5f, RatJson.Num(b, "range", 3));
            lure.color = glow;
            lures.Add(lure);
            for (int k = 0; k < 18; k++)
            {
                Burst(new Vector3(pos.x + (UnityEngine.Random.value - 0.5f) * 0.2f, 0.02f, pos.z + (UnityEngine.Random.value - 0.5f) * 0.2f), glow, 1, 0.05f, 1.2f, 0.015f, -0.05f);
            }
            foreach (RWatcher W in watchers)
            {
                if (W.kind == "cutout" || W.stage >= 2 || Hyp(W.pos.x - pos.x, W.pos.z - pos.z) >= lure.r) continue;
                if (W.fx.lure == null) Toast(BlendName(blend) + "! " + (W.kind == "cat" ? "The cat" : "The " + W.label.ToLower()) + " follows the sweet smell", 2.6f);
                RLure follow = new RLure();
                follow.pos = lure.pos;
                follow.t = lure.t;
                W.fx.lure = follow;
                W.distract = null;
                W.asleep = false;
                W.napping = false;
            }
            return;
        }
        Burst(pos, glow, 34, 0.35f, 1.1f, 0.04f, -0.1f);
        Burst(pos, Color.white, 10, 0.3f, 0.6f, 0.02f, 0f);
        RCloud c = new RCloud();
        c.pos = pos;
        c.r = 0.28f * RatJson.Num(b, "cloudSize", 1);
        c.t = 2.8f;
        c.blend = blend;
        clouds.Add(c);
    }

    void UpdateLures(float dt)
    {
        for (int i = lures.Count - 1; i >= 0; i--)
        {
            RLure l = lures[i];
            l.t -= dt;
            if (UnityEngine.Random.value < 0.3f)
            {
                Burst(new Vector3(l.pos.x + (UnityEngine.Random.value - 0.5f) * 0.15f, 0.01f, l.pos.z + (UnityEngine.Random.value - 0.5f) * 0.15f), l.color, 1, 0.03f, 1f, 0.012f, -0.06f);
            }
            if (l.t <= 0) lures.RemoveAt(i);
        }
    }

    void SelectBlend(string id)
    {
        if (!P.hasShaker || !P.unlocked.Contains(id) || P.blend == id || P.transformT >= 0) return;
        P.blend = id;
        P.morphT = 0.4f;
        P.morphSwap = true;
        Sfx("transform", 0.4f);
        Toast(BlendName(id) + " · " + TypeName(BlendForm(id)), 1.6f);
    }

    void CycleBlend(int dir)
    {
        if (P.unlocked.Count == 0) return;
        int i = Mathf.Max(0, P.unlocked.IndexOf(P.blend));
        SelectBlend(P.unlocked[(i + dir + P.unlocked.Count) % P.unlocked.Count]);
    }

    static float Elastic(float x)
    {
        if (x <= 0) return 0;
        if (x >= 1) return 1;
        return Mathf.Pow(2f, -9f * x) * Mathf.Sin((x * 9f - 0.75f) * (2f * Mathf.PI) / 3f) + 1f;
    }

    void StartTransform(string blendId, RBench bench)
    {
        P.transformT = 0;
        P.equipped = false;
        Vector3 at = bench.top;
        Color gold = RatMaterials.Hex(0xffd36b);
        object b = Blend(blendId);
        Color[] cols = { HexText(RatJson.Str(b, "layer1", ""), gold), HexText(RatJson.Str(b, "layer2", ""), gold), HexText(RatJson.Str(b, "layer3", ""), gold), BlendGlow(blendId), gold };
        Transform g = InWorld(new GameObject("Shaker transformation").transform);
        g.position = U(at);
        Transform baseM = ShakerBundle("").root.transform;
        baseM.SetParent(g, false);
        Transform target = ShakerBundle(blendId).root.transform;
        target.SetParent(g, false);
        target.gameObject.SetActive(false);
        Transform circle = MakeFlatGlow(gold, 0.15f);
        circle.SetParent(g, false);
        circle.localPosition = new Vector3(0f, 0.0015f, 0f);
        Material circleMat = circle.GetComponent<MeshRenderer>().sharedMaterial;
        Transform orb = MakeGlow(gold, 0.04f, 1f);
        orb.SetParent(g, false);
        orb.localPosition = new Vector3(0f, 0.035f, 0f);
        orb.localScale = Vector3.one * 0.0001f;
        Light light = new GameObject("Glow").AddComponent<Light>();
        light.type = LightType.Point;
        light.color = gold;
        light.range = 0.5f * S;
        light.intensity = 0f;
        light.transform.SetParent(g, false);
        light.transform.localPosition = new Vector3(0f, 0.05f, -0.03f);
        float[] D = { 0.6f, 1.4f, 0.5f, 0.5f, 0.6f, 1.2f, 0.5f };
        float[] ends = new float[D.Length];
        float sum = 0;
        for (int i = 0; i < D.Length; i++)
        {
            sum += D[i];
            ends[i] = sum;
        }
        float t = 0f, spinY = 0f;
        bool popped = false, soundOn = false;
        Vector3 C = new Vector3(at.x, at.y + 0.035f, at.z);
        Action<float> fn = null;
        fn = (dt) =>
        {
            t += dt;
            float lt = levelT;
            float glow = 0f;
            circle.Rotate(0f, dt * 40f, 0f, Space.Self);
            if (!soundOn && t > D[0])
            {
                soundOn = true;
                Sfx("transform", 1f);
            }
            if (t < ends[0])
            {
            }
            else if (t < ends[1])
            {
                float u = (t - ends[0]) / D[1], sh = u * u;
                baseM.localRotation = GameEuler(0f, 0f, Mathf.Sin(lt * 40f) * 0.18f * sh, "XYZ");
                baseM.localPosition = new Vector3(0f, Mathf.Abs(Mathf.Sin(lt * 40f)) * 0.003f * sh, 0f);
                glow = u;
                light.intensity = 0.6f * u;
                circle.localScale = Vector3.one * (0.6f + 0.4f * u);
                if (UnityEngine.Random.value < 0.8f)
                {
                    float a = UnityEngine.Random.value * 6.28f;
                    Burst(new Vector3(at.x + Mathf.Cos(a) * 0.05f, at.y + UnityEngine.Random.value * 0.07f, at.z + Mathf.Sin(a) * 0.05f), cols[UnityEngine.Random.Range(0, cols.Length)], 1, 0.06f, 0.5f, 0.006f, 0f);
                }
            }
            else if (t < ends[2])
            {
                float u = (t - ends[1]) / D[2];
                baseM.localScale = Vector3.one * Mathf.Max(0.0001f, 1f - u);
                baseM.localRotation = GameEuler(0f, u * 6f, 0f, "XYZ");
                orb.localScale = Vector3.one * (0.1f + 0.3f * u);
                light.intensity = 0.6f + 0.8f * u;
                glow = 1f;
            }
            else if (t < ends[3])
            {
                float u = (t - ends[2]) / D[3];
                baseM.gameObject.SetActive(false);
                orb.localScale = Vector3.one * (0.4f + Mathf.Sin(u * Mathf.PI * 3f) * 0.08f);
                light.intensity = 1.4f;
                glow = 1f;
                if (UnityEngine.Random.value < 0.9f) Burst(new Vector3(at.x, at.y + 0.01f, at.z), cols[UnityEngine.Random.Range(0, cols.Length)], 1, 0.25f, 0.6f, 0.004f, -0.3f);
            }
            else if (t < ends[4])
            {
                float u = (t - ends[3]) / D[4];
                target.gameObject.SetActive(true);
                target.localScale = Vector3.one * Mathf.Max(0.0001f, Elastic(u));
                target.localRotation = GameEuler(0f, (1f - u) * -3f, 0f, "XYZ");
                orb.localScale = Vector3.one * Mathf.Max(0.0001f, 0.4f * (1f - u * 2f));
                light.intensity = 1.4f * (1f - u);
                glow = u < 0.15f ? 1.6f : Mathf.Max(0f, 1f - (u - 0.15f) / 0.85f);
                if (!popped)
                {
                    popped = true;
                    foreach (Color c in cols) Burst(C, c, 14, 0.2f, 1f, 0.006f, -0.05f);
                }
            }
            else if (t < ends[5])
            {
                target.localScale = Vector3.one;
                spinY += dt * 1.2f;
                target.localRotation = GameEuler(0f, spinY, 0f, "XYZ");
            }
            else if (t < ends[6])
            {
                float u = (t - ends[5]) / D[6];
                g.position = Vector3.Lerp(U(at), cam.transform.position, u * u);
                target.localScale = Vector3.one * (1f - u * 0.7f);
            }
            else
            {
                Destroy(g.gameObject);
                updaters.Remove(fn);
                P.hasShaker = true;
                if (!P.unlocked.Contains(blendId)) P.unlocked.Add(blendId);
                P.blend = blendId;
                P.sparks = P.maxSparks;
                P.transformT = -1;
                RebuildVM();
                P.equipped = false;
                Sfx("pick", 1f);
                flags["mixed_" + blendId] = true;
                Toast(BlendName(blendId) + ": your shaker is now a " + TypeName(BlendForm(blendId)).ToLower(), 3f);
                return;
            }
            Color cc = gold;
            cc.a = Mathf.Min(1f, glow) * 0.95f;
            circleMat.SetColor("_Color", cc);
        };
        updaters.Add(fn);
    }

    void UpdateViewModel(float dt)
    {
        if (vm == null) return;
        float want = P.equipped && P.carry == null && P.transformT < 0 ? 1f : 0f;
        P.equipK = Damp(P.equipK, want, 10, dt);
        bool show = P.equipK > 0.02f && vmModel != null && state != "title";
        if (vm.gameObject.activeSelf != show) vm.gameObject.SetActive(show);
        float x = 0.034f, y = Lerp(-0.11f, -0.068f, P.equipK), z = -0.075f, rx = 0f, rz = 0f;
        if (P.shakeAnim > 0)
        {
            P.shakeAnim -= dt;
            float k = Mathf.Max(0f, P.shakeAnim / 0.45f);
            rz = Mathf.Sin(k * Mathf.PI * 4f) * 0.5f * k;
            rx = -0.4f * k;
            y += Mathf.Sin(k * Mathf.PI * 4f) * 0.006f * k;
        }
        if (P.moving)
        {
            y += Mathf.Sin(P.bob) * 0.0015f;
            x += Mathf.Cos(P.bob * 0.5f) * 0.001f;
        }
        float ms = 1f, ry = 0f;
        if (P.morphT > 0)
        {
            P.morphT -= dt;
            float k = 1f - P.morphT / 0.4f;
            ms = Mathf.Abs(Mathf.Cos(k * Mathf.PI));
            ry = k * Mathf.PI * 4f;
            if (k > 0.5f && P.morphSwap)
            {
                P.morphSwap = false;
                RebuildVM();
                Burst(new Vector3(-vm.position.x, vm.position.y, vm.position.z), BlendGlow(P.blend), 12, 0.04f, 0.5f, 0.003f, 0f);
            }
        }
        vm.localScale = Vector3.one * Mathf.Max(0.05f, ms) * S;
        CamChild(vm, x, y, z, rx + 0.1f, ry, rz);
        if (aimRing == null)
        {
            aimRing = InWorld(new GameObject("Aim ring").transform);
            aimRing.gameObject.AddComponent<MeshFilter>().sharedMesh = RingMesh(0.75f);
            MeshRenderer mr = aimRing.gameObject.AddComponent<MeshRenderer>();
            aimMat = RatMaterials.Simple(new Color(0.79f, 0.66f, 1f, 0.85f), true, true, false);
            aimMat.renderQueue = 3005;
            mr.sharedMaterial = aimMat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            aimRing.localScale = Vector3.one * 0.04f;
        }
        bool aim = state == "play" && P.equipped && P.blend.Length > 0 && P.carry == null && P.transformT < 0 && P.hidden == null;
        aimRing.gameObject.SetActive(aim);
        if (aim)
        {
            Vector3 land = SimulateArc();
            aimRing.position = U(land.x, land.y + 0.004f, land.z);
            Color c = BlendGlow(P.blend);
            c.a = 0.85f;
            aimMat.SetColor("_Color", c);
        }
    }

    static Texture2D SparkTex()
    {
        if (sparkTex != null) return sparkTex;
        int n = 64;
        sparkTex = new Texture2D(n, n, TextureFormat.RGBA32, false);
        sparkTex.wrapMode = TextureWrapMode.Clamp;
        for (int y = 0; y < n; y++)
        {
            for (int x = 0; x < n; x++)
            {
                float dx = (x + 0.5f) / n * 2f - 1f, dy = (y + 0.5f) / n * 2f - 1f;
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                float a = Mathf.Clamp01(1f - d);
                a = a * a * (0.6f + 0.4f * Mathf.Clamp01(1f - d * 3f));
                sparkTex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
        }
        sparkTex.Apply();
        return sparkTex;
    }

    Material SparkMat(Color c)
    {
        Color32 k = c;
        int key = (k.r << 16) | (k.g << 8) | k.b;
        if (!sparkMats.ContainsKey(key))
        {
            Material m = RatMaterials.Simple(new Color(c.r, c.g, c.b, 1f), true, true, true);
            m.SetTexture("_MainTex", SparkTex());
            sparkMats[key] = m;
        }
        return sparkMats[key];
    }

    Transform MakeGlow(int hex, float size, float alpha)
    {
        Color c = RatMaterials.Hex(hex);
        c.a = alpha;
        return MakeGlow(c, size, alpha);
    }

    Transform MakeGlow(Color c, float size, float alpha)
    {
        GameObject go = new GameObject("Glow");
        go.AddComponent<RatBillboard>();
        GameObject q = new GameObject("Quad");
        q.transform.SetParent(go.transform, false);
        q.AddComponent<MeshFilter>().sharedMesh = RatMaterials.QuadMesh();
        MeshRenderer mr = q.AddComponent<MeshRenderer>();
        mr.sharedMaterial = SparkMat(c);
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        mr.receiveShadows = false;
        go.transform.localScale = Vector3.one * size;
        return go.transform;
    }

    Transform MakeFlatGlow(Color c, float size)
    {
        GameObject go = new GameObject("Magic circle");
        go.AddComponent<MeshFilter>().sharedMesh = RingMesh(0.55f);
        MeshRenderer mr = go.AddComponent<MeshRenderer>();
        Material m = RatMaterials.Simple(new Color(c.r, c.g, c.b, 0f), true, true, true);
        mr.sharedMaterial = m;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        go.transform.localScale = Vector3.one * size / 2f;
        return go.transform;
    }

    static Mesh RingMesh(float inner)
    {
        int seg = 40;
        Vector3[] v = new Vector3[(seg + 1) * 2];
        int[] tri = new int[seg * 6];
        for (int i = 0; i <= seg; i++)
        {
            float a = i / (float)seg * Mathf.PI * 2f;
            v[i * 2] = new Vector3(Mathf.Cos(a) * inner, 0f, Mathf.Sin(a) * inner);
            v[i * 2 + 1] = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
        }
        for (int i = 0; i < seg; i++)
        {
            int a = i * 2;
            tri[i * 6] = a;
            tri[i * 6 + 1] = a + 1;
            tri[i * 6 + 2] = a + 3;
            tri[i * 6 + 3] = a;
            tri[i * 6 + 4] = a + 3;
            tri[i * 6 + 5] = a + 2;
        }
        Mesh m = new Mesh();
        m.vertices = v;
        m.triangles = tri;
        m.RecalculateNormals();
        m.RecalculateBounds();
        return m;
    }

    void Burst(Vector3 pos, Color color, int n, float speed, float life, float size, float grav)
    {
        for (int i = 0; i < n; i++)
        {
            if (particles.Count > 500) return;
            Transform s;
            if (particlePool.Count > 0)
            {
                s = particlePool.Pop();
                s.gameObject.SetActive(true);
            }
            else
            {
                s = InWorld(MakeGlow(Color.white, size, 1f));
                s.name = "Sparkle";
            }
            s.GetComponentInChildren<MeshRenderer>().sharedMaterial = SparkMat(color);
            s.position = U(pos);
            s.localScale = Vector3.one * size;
            RParticle p = new RParticle();
            p.s = s;
            Vector3 v = new Vector3(UnityEngine.Random.value - 0.5f, UnityEngine.Random.value * 0.8f + 0.1f, UnityEngine.Random.value - 0.5f).normalized;
            p.v = v * speed * (0.4f + UnityEngine.Random.value * 0.8f);
            p.max = life;
            p.life = life * (0.6f + UnityEngine.Random.value * 0.6f);
            p.size = size;
            p.grav = grav;
            particles.Add(p);
        }
    }

    void UpdateParticles(float dt)
    {
        for (int i = particles.Count - 1; i >= 0; i--)
        {
            RParticle p = particles[i];
            p.life -= dt;
            if (p.life <= 0)
            {
                p.s.gameObject.SetActive(false);
                particlePool.Push(p.s);
                particles.RemoveAt(i);
                continue;
            }
            p.v.y -= p.grav * dt;
            p.v *= 1f - 1.5f * dt;
            p.s.position += new Vector3(-p.v.x, p.v.y, p.v.z) * dt * S;
            p.s.localScale = Vector3.one * (p.size * Clamp(p.life / p.max, 0f, 1f));
        }
    }

    void Ripple(Vector3 pos, float r, int hex)
    {
        if (!levelReady || !settingRipples || r < 0.14f) return;
        if (ringMesh == null) ringMesh = RingMesh(0.93f);
        GameObject go = new GameObject("Noise ripple");
        InWorld(go.transform);
        go.AddComponent<MeshFilter>().sharedMesh = ringMesh;
        MeshRenderer mr = go.AddComponent<MeshRenderer>();
        Color c = RatMaterials.Hex(hex);
        c.a = 0.5f;
        RRipple rp = new RRipple();
        rp.mat = RatMaterials.Simple(c, true, true, false);
        rp.mat.renderQueue = 3003;
        mr.sharedMaterial = rp.mat;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        go.transform.position = U(pos.x, pos.y + 0.004f, pos.z);
        go.transform.localScale = Vector3.one * 0.02f;
        rp.m = go.transform;
        rp.r = r;
        ripples.Add(rp);
        if (ripples.Count > 40)
        {
            Destroy(ripples[0].m.gameObject);
            Destroy(ripples[0].mat);
            ripples.RemoveAt(0);
        }
    }

    void UpdateRipples(float dt)
    {
        for (int i = ripples.Count - 1; i >= 0; i--)
        {
            RRipple m = ripples[i];
            m.t += dt;
            float k = m.t / 0.75f;
            if (k >= 1f)
            {
                Destroy(m.m.gameObject);
                Destroy(m.mat);
                ripples.RemoveAt(i);
                continue;
            }
            m.m.localScale = Vector3.one * (0.02f + m.r * (1f - (1f - k) * (1f - k)));
            Color c = m.mat.GetColor("_Color");
            c.a = 0.42f * (1f - k);
            m.mat.SetColor("_Color", c);
        }
    }
}
