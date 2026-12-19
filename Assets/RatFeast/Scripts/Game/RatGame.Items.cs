/*
ALGORITHM: RatGame.Items (carrying ingredients, using things with E, and the family's little animations)

1. Grab(item): Ruby holds the ingredient in front of her view (it becomes a child of the camera, scaled down).
   The first time she picks up something special (quiet, heavy, smelly, sneezy) a hint explains it.
2. Drop (Q): put the ingredient on the floor just in front of her. ReturnItem puts it back where it was found
   (used when she is caught). StashCarry hands it over: it disappears with a sparkle.
3. FindFocus: of everything she could use right now, pick the closest one she is facing,
   within reach and at about her height. That is what the E prompt shows.
4. Interact (E): first skip to the next line of a conversation if one is showing, otherwise use the focus.
5. AnimateNPCs: family members breathe, swish their tails, turn their heads to look at Ruby when she is near,
   nod while talking, and hop now and then when they have a task waiting for her.
*/
using UnityEngine;

public partial class RatGame
{
    RInter focus;

    static string TraitWord(string trait)
    {
        switch (trait)
        {
            case "quiet": return "quiet";
            case "heavy": return "heavy";
            case "smelly": return "smells strong";
            case "sneezy": return "makes you sneeze";
        }
        return "";
    }

    static string TraitHint(string trait)
    {
        switch (trait)
        {
            case "quiet": return "Thyme is quiet. Your steps are softer while you carry it.";
            case "heavy": return "Heavy! You move slowly and can't jump while you carry it. Q drops it.";
            case "smelly": return "Phew, that smells strong. A cat that gets close can smell it, even if it can't see you.";
            case "sneezy": return "It tickles your nose. When you hear \"ah... ah...\", crouch or hide to muffle the sneeze!";
        }
        return "";
    }

    void CamChild(Transform t, float x, float y, float z, float rx, float ry, float rz)
    {
        t.SetParent(cam.transform, false);
        t.localPosition = new Vector3(x, y, -z) * S;
        t.localRotation = Quaternion.Euler(0f, 180f, 0f) * GameEuler(rx, ry, rz, "XYZ");
    }

    void Grab(RItem it)
    {
        P.carry = it;
        it.carried = true;
        if (it.trait.Length > 0 && !Flag("trait_" + it.trait))
        {
            flags["trait_" + it.trait] = true;
            Hint("", TraitHint(it.trait), 7f);
        }
        CamChild(it.mesh, 0f, -0.026f, -0.05f, 0.3f, 0.4f, 0f);
        it.mesh.localScale = Vector3.one * it.viewScale * S;
        SetLayerAll(it.mesh, true);
        Sfx("pick", 1f);
    }

    void SetLayerAll(Transform t, bool held)
    {
        foreach (Renderer r in t.GetComponentsInChildren<Renderer>(true))
        {
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = !held;
        }
    }

    void PutInWorld(RItem it, Vector3 p)
    {
        it.mesh.SetParent(worldRoot, false);
        it.mesh.localScale = Vector3.one;
        it.mesh.rotation = GameEuler(0f, Random.value * 3f, 0f, "XYZ");
        it.pos = p;
        it.mesh.position = U(p);
        it.carried = false;
        SetLayerAll(it.mesh, false);
        if (itemInter.ContainsKey(it)) itemInter[it].pos = p;
    }

    void Drop()
    {
        if (P.carry == null) return;
        RItem it = P.carry;
        P.carry = null;
        float fx = -Mathf.Sin(P.yaw), fz = -Mathf.Cos(P.yaw);
        float x = P.pos.x + fx * 0.05f, z = P.pos.z + fz * 0.05f;
        PutInWorld(it, new Vector3(x, GroundAt(x, z, P.pos.y + 0.01f), z));
        Sfx("drop", 1f);
        Toast("Dropped the " + it.name, 1.4f);
    }

    void ReturnItem(RItem it)
    {
        P.carry = null;
        PutInWorld(it, it.origin);
    }

    RItem StashCarry()
    {
        RItem it = P.carry;
        if (it == null) return null;
        P.carry = null;
        it.mesh.SetParent(worldRoot, false);
        it.mesh.gameObject.SetActive(false);
        it.carried = false;
        it.stashed = true;
        Sfx("stash", 1f);
        Burst(new Vector3(P.pos.x, P.pos.y + 0.04f, P.pos.z), RatMaterials.Hex(0xffe7a3), 14, 0.25f, 0.6f, 0.012f, -0.3f);
        return it;
    }

    RInter FindFocus()
    {
        float fx = -Mathf.Sin(P.yaw), fz = -Mathf.Cos(P.yaw);
        RInter best = null;
        float bs = 1e9f;
        foreach (RInter it in inter)
        {
            if (it.enabled != null && !it.enabled()) continue;
            if (it.act == null) continue;
            float dx = it.pos.x - P.pos.x, dz = it.pos.z - P.pos.z, dy = it.pos.y - P.pos.y;
            float d = Hyp(dx, dz);
            if (d > it.r || dy > 0.12f || dy < -0.08f) continue;
            float dot = d < 0.05f ? 1f : (dx * fx + dz * fz) / d;
            if (dot < (d < 0.1f ? -0.3f : 0.15f)) continue;
            float s = d * (1.6f - dot);
            if (s < bs)
            {
                bs = s;
                best = it;
            }
        }
        return best;
    }

    void Interact()
    {
        if (NextLine()) return;
        if (focus != null && focus.climbHint) return;
        if (focus != null)
        {
            focus.act();
            return;
        }
        if (P.carry != null)
        {
            Toast(RatJson.Arr(def, "entrances").Count > 0 ? "Take it to a hole in the wall. Q drops it" : "Q drops it", 1.8f);
        }
    }

    void AnimateNPCs(float dt)
    {
        RStep cs = CurStep();
        foreach (RNpc n in npcs)
        {
            RModel r = n.r;
            r.ph += dt;
            if (r.body != null && r.body != r.g)
            {
                Vector3 bp = r.body.localPosition;
                if (!r.hasBodyY)
                {
                    r.hasBodyY = true;
                    r.bodyY = bp.y;
                }
                bp.y = r.bodyY + Mathf.Sin(r.ph * 2.2f) * 0.0012f;
                r.body.localPosition = bp;
            }
            SetPartRot(r, r.tail, float.NaN, Mathf.Sin(r.ph * 1.7f) * 0.35f, float.NaN);
            float dx = P.pos.x - n.pos.x, dz = P.pos.z - n.pos.z, d = Hyp(dx, dz);
            float want = 0f;
            if (d < 0.7f && state != "title") want = Clamp(WrapA(FaceYaw(dx, dz) - n.yaw), -1.1f, 1.1f);
            r.headY = Damp(r.headY, want, 5, dt);
            n.talkT -= dt;
            bool speaking = n.talkT > 0 && dlgWho == n.name;
            r.headX = speaking ? Mathf.Sin(r.ph * 14f) * 0.08f : Damp(r.headX, 0f, 5, dt);
            SetPartRot(r, r.head, r.headX, r.headY, float.NaN);
            bool waiting = cs != null && cs.type == "talk" && cs.npcObj == n && !cs.talked;
            if (waiting && Mathf.Sin(r.ph * 1.3f) > 0.985f && n.hop <= 0) n.hop = 0.5f;
            if (n.hop > 0)
            {
                n.hop -= dt;
                float y = n.pos.y + Mathf.Abs(Mathf.Sin(n.hop * 12f)) * 0.012f;
                if (n.hop <= 0)
                {
                    n.hop = 0;
                    y = n.pos.y;
                }
                SetGamePos(r.g, new Vector3(n.pos.x, y, n.pos.z));
            }
        }
    }
}
