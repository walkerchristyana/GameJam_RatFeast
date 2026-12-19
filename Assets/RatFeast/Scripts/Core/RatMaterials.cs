/*
ALGORITHM: RatMaterials (turns the browser game's material settings into Unity materials)

1. Two shaders ship with the game in Resources/RatFeast/Shaders:
   1.1 RatFeast/Lit lights the surface like the browser game's soft "Lambert" look, with colour, picture, glow and see-through.
   1.2 RatFeast/Unlit ignores lights (used for glowing bulbs, sky, sprites, sparkles and labels).
2. Make(entry, pictures):
   2.1 Pick the shader: "basic", "sprite", "points" and "line" materials are unlit, the rest are lit.
   2.2 Set the colour, the glow colour times its strength, and how see-through it is.
   2.3 If it has a picture, load the picture from Resources/RatFeast/Textures and set its repeat, offset, wrap and filter.
   2.4 Choose how it blends:
       2.4.1 Additive (glows and sparkles) adds its colour on top and does not hide things behind it.
       2.4.2 See-through draws after the solid things and mixes with what is behind.
       2.4.3 Cut-out throws away nearly invisible pixels (used by leaves and labels).
       2.4.4 Solid draws normally.
   2.5 Two-sided materials switch off back-face culling.
3. Pictures are loaded once and kept in a list, so every material that uses the same picture shares it.
4. Hex(number) turns a colour like 0xff8800 into a Unity Color (in the gamma colour space the game was made in).
5. QuadMesh() gives one shared square used for sprites.
*/
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

public static class RatMaterials
{
    static Shader litShader;
    static Shader unlitShader;
    static Material fallback;
    static Mesh quad;
    static Dictionary<string, Texture2D> pictures = new Dictionary<string, Texture2D>();

    public static Color Hex(int hex)
    {
        float r = ((hex >> 16) & 255) / 255f;
        float g = ((hex >> 8) & 255) / 255f;
        float b = (hex & 255) / 255f;
        return new Color(r, g, b, 1f);
    }

    public static Shader Lit()
    {
        if (litShader == null)
        {
            litShader = Resources.Load<Shader>("RatFeast/Shaders/RatLit");
            if (litShader == null) litShader = Shader.Find("RatFeast/Lit");
            if (litShader == null) litShader = Shader.Find("Standard");
        }
        return litShader;
    }

    public static Shader Unlit()
    {
        if (unlitShader == null)
        {
            unlitShader = Resources.Load<Shader>("RatFeast/Shaders/RatUnlit");
            if (unlitShader == null) unlitShader = Shader.Find("RatFeast/Unlit");
            if (unlitShader == null) unlitShader = Shader.Find("Unlit/Color");
        }
        return unlitShader;
    }

    public static Material Fallback()
    {
        if (fallback == null)
        {
            fallback = new Material(Lit());
            fallback.SetColor("_Color", Color.grey);
        }
        return fallback;
    }

    public static Texture2D Picture(string file)
    {
        if (string.IsNullOrEmpty(file))
        {
            return null;
        }
        string key = file.Replace(".png", "");
        if (pictures.ContainsKey(key))
        {
            return pictures[key];
        }
        Texture2D t = Resources.Load<Texture2D>("RatFeast/Textures/" + key);
        pictures[key] = t;
        return t;
    }

    public static Material Make(object entry, List<object> texs)
    {
        string kind = RatJson.Str(entry, "k", "lambert");
        bool unlit = kind == "basic" || kind == "sprite" || kind == "points" || kind == "line";
        Material m = new Material(unlit ? Unlit() : Lit());
        Color color = Hex((int)RatJson.Num(entry, "c", 0xffffff));
        float opacity = RatJson.Num(entry, "op", 1f);
        color.a = opacity;
        m.SetColor("_Color", color);
        Color glow = Hex((int)RatJson.Num(entry, "e", 0)) * RatJson.Num(entry, "ei", 1f);
        glow.a = 1f;
        if (m.HasProperty("_Emission"))
        {
            m.SetColor("_Emission", glow);
        }
        int mapIndex = (int)RatJson.Num(entry, "map", -1);
        if (mapIndex >= 0 && mapIndex < texs.Count)
        {
            ApplyPicture(m, "_MainTex", texs[mapIndex]);
        }
        int emapIndex = (int)RatJson.Num(entry, "emap", -1);
        if (emapIndex >= 0 && emapIndex < texs.Count && m.HasProperty("_EmissionMap"))
        {
            ApplyPicture(m, "_EmissionMap", texs[emapIndex]);
            m.SetFloat("_UseEmissionMap", 1f);
        }
        bool vertexColors = RatJson.Bool(entry, "vc", false);
        m.SetFloat("_UseVertexColor", vertexColors ? 1f : 0f);
        int blend = (int)RatJson.Num(entry, "bl", 1);
        bool transparent = RatJson.Bool(entry, "tr", false) || opacity < 0.999f;
        float cutoff = RatJson.Num(entry, "at", 0f);
        bool depthWrite = RatJson.Bool(entry, "dw", true);
        if (kind == "sprite" && cutoff <= 0f && blend != 2)
        {
            transparent = true;
        }
        if (blend == 2)
        {
            SetBlend(m, BlendMode.SrcAlpha, BlendMode.One, false, 3100);
        }
        else if (transparent)
        {
            SetBlend(m, BlendMode.SrcAlpha, BlendMode.OneMinusSrcAlpha, depthWrite && opacity > 0.98f, 3000);
        }
        else
        {
            SetBlend(m, BlendMode.One, BlendMode.Zero, true, cutoff > 0f ? 2450 : 2000);
        }
        m.SetFloat("_Cutoff", cutoff);
        int side = (int)RatJson.Num(entry, "side", 0);
        m.SetFloat("_Cull", side == 2 ? (float)CullMode.Off : side == 1 ? (float)CullMode.Front : (float)CullMode.Back);
        if (kind == "sprite")
        {
            m.SetFloat("_Cull", (float)CullMode.Off);
        }
        m.SetFloat("_Fog", RatJson.Bool(entry, "fog", true) ? 1f : 0f);
        return m;
    }

    public static void SetBlend(Material m, BlendMode src, BlendMode dst, bool zwrite, int queue)
    {
        m.SetFloat("_SrcBlend", (float)src);
        m.SetFloat("_DstBlend", (float)dst);
        m.SetFloat("_ZWrite", zwrite ? 1f : 0f);
        m.renderQueue = queue;
    }

    static void ApplyPicture(Material m, string slot, object tex)
    {
        Texture2D picture = Picture(RatJson.Str(tex, "f", ""));
        if (picture == null)
        {
            return;
        }
        int ws = (int)RatJson.Num(tex, "ws", 0);
        int wt = (int)RatJson.Num(tex, "wt", 0);
        picture.wrapModeU = ws == 1 ? TextureWrapMode.Repeat : ws == 2 ? TextureWrapMode.Mirror : TextureWrapMode.Clamp;
        picture.wrapModeV = wt == 1 ? TextureWrapMode.Repeat : wt == 2 ? TextureWrapMode.Mirror : TextureWrapMode.Clamp;
        if (RatJson.Bool(tex, "near", false))
        {
            picture.filterMode = FilterMode.Point;
        }
        m.SetTexture(slot, picture);
        m.SetTextureScale(slot, new Vector2(RatJson.Num(tex, "rx", 1), RatJson.Num(tex, "ry", 1)));
        m.SetTextureOffset(slot, new Vector2(RatJson.Num(tex, "ox", 0), RatJson.Num(tex, "oy", 0)));
    }

    public static Material Simple(Color color, bool unlit, bool transparent, bool additive)
    {
        Material m = new Material(unlit ? Unlit() : Lit());
        m.SetColor("_Color", color);
        if (additive)
        {
            SetBlend(m, BlendMode.SrcAlpha, BlendMode.One, false, 3100);
        }
        else if (transparent)
        {
            SetBlend(m, BlendMode.SrcAlpha, BlendMode.OneMinusSrcAlpha, false, 3000);
        }
        else
        {
            SetBlend(m, BlendMode.One, BlendMode.Zero, true, 2000);
        }
        m.SetFloat("_Cull", (float)CullMode.Off);
        return m;
    }

    public static Mesh QuadMesh()
    {
        if (quad == null)
        {
            quad = new Mesh();
            quad.name = "RatQuad";
            quad.vertices = new Vector3[] { new Vector3(-0.5f, -0.5f, 0), new Vector3(0.5f, -0.5f, 0), new Vector3(0.5f, 0.5f, 0), new Vector3(-0.5f, 0.5f, 0) };
            quad.uv = new Vector2[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) };
            quad.triangles = new int[] { 0, 2, 1, 0, 3, 2 };
            quad.RecalculateNormals();
            quad.RecalculateBounds();
        }
        return quad;
    }
}
