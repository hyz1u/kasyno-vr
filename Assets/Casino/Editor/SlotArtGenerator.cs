using System;
using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.TextCore;

/// <summary>
/// Paints the casino's own artwork in code, so nothing has to be downloaded:
/// slot machine symbols (fruit, bell, star, diamond, seven) as PNG icons, reel materials and a TextMeshPro
/// sprite asset (so the odds table can show the icons inline), plus a white marble texture for the bar top
/// and matte wood panelling for the wall behind the bottles.
/// </summary>
static class SlotArtGenerator
{
    public const string TextureFolder = "Assets/Casino/Textures/Slots";
    public const string MaterialFolder = "Assets/Casino/Materials/Slots";
    public const string SpriteAssetPath = TextureFolder + "/SlotIcons.asset";
    const int Size = 128;

    /// <summary>Symbol ids (also the TMP sprite names) and their Polish names.</summary>
    public static readonly (string id, string name)[] Icons =
    {
        ("cherry", "Wiśnie"), ("lemon", "Cytryna"), ("orange", "Pomarańcza"), ("plum", "Śliwka"),
        ("grapes", "Winogrona"), ("watermelon", "Arbuz"), ("bell", "Dzwonek"), ("star", "Gwiazda"),
        ("diamond", "Diament"), ("seven", "Siódemka"),
    };

    [MenuItem("Casino/Generuj grafiki (ikony automatów, marmur, drewno)")]
    public static void GenerateAll()
    {
        CasinoBuild.EnsureFolder(TextureFolder);
        CasinoBuild.EnsureFolder(MaterialFolder);
        var images = new List<Color[]>();
        foreach (var (id, _) in Icons)
        {
            var px = PaintIcon(id);
            images.Add(px);
            string path = TextureFolder + "/" + id + ".png";
            SavePng(px, Size, Size, path);
            ImportTexture(path, true);
            IconMaterial(id);
        }
        BuildSpriteAsset(images);
        BarMaterials();
        AssetDatabase.SaveAssets();
        Debug.Log("[Casino] Wygenerowano ikony automatów, atlas ikon do tekstu oraz tekstury marmuru i drewna.");
    }

    /// <summary>Unlit transparent material showing the icon, for the reel strips.</summary>
    public static Material IconMaterial(string id)
    {
        string path = MaterialFolder + "/Icon_" + id + ".mat";
        var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(TextureFolder + "/" + id + ".png");
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        bool create = m == null;
        if (create) m = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
        m.SetFloat("_Surface", 1f);
        m.SetFloat("_Blend", 0f);
        m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
        m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
        m.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
        m.SetFloat("_ZWrite", 0f);
        m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        m.SetOverrideTag("RenderType", "Transparent");
        m.renderQueue = (int)RenderQueue.Transparent;
        m.SetColor("_BaseColor", Color.white);
        m.SetTexture("_BaseMap", tex);
        if (create) AssetDatabase.CreateAsset(m, path);
        else EditorUtility.SetDirty(m);
        return m;
    }

    // ------------------------------------------------------------------ TMP sprite asset

    static void BuildSpriteAsset(List<Color[]> images)
    {
        // Square power-of-two atlas: Unity rescales other sizes on import, which would shift every sprite rectangle.
        const int cols = 4, rows = 4;
        int w = cols * Size, h = rows * Size;
        var atlas = new Color[w * h];
        for (int i = 0; i < images.Count; i++)
        {
            int ox = (i % cols) * Size, oy = (rows - 1 - i / cols) * Size;
            for (int y = 0; y < Size; y++)
                Array.Copy(images[i], y * Size, atlas, (oy + y) * w + ox, Size);
        }
        string atlasPath = TextureFolder + "/SlotIcons_Atlas.png";
        SavePng(atlas, w, h, atlasPath);
        ImportTexture(atlasPath, false);
        var atlasTex = AssetDatabase.LoadAssetAtPath<Texture2D>(atlasPath);

        // Updated in place when it exists, so text components that already use it keep their reference.
        var asset = AssetDatabase.LoadAssetAtPath<TMP_SpriteAsset>(SpriteAssetPath);
        bool create = asset == null;
        if (create)
        {
            asset = ScriptableObject.CreateInstance<TMP_SpriteAsset>();
            asset.name = "SlotIcons";
        }
        asset.spriteGlyphTable.Clear();
        asset.spriteCharacterTable.Clear();
        asset.spriteSheet = atlasTex;
        // Current table format; an empty version would make TMP "upgrade" (clear) the tables below.
        typeof(TMP_SpriteAsset).GetField("m_Version", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
            ?.SetValue(asset, "1.1.0");
        for (int i = 0; i < Icons.Length; i++)
        {
            int ox = (i % cols) * Size, oy = (rows - 1 - i / cols) * Size;
            var glyph = new TMP_SpriteGlyph((uint)i, new GlyphMetrics(Size, Size, 0, Size * 0.82f, Size * 1.04f),
                                            new GlyphRect(ox, oy, Size, Size), 1f, 0);
            asset.spriteGlyphTable.Add(glyph);
            var character = new TMP_SpriteCharacter(0xE000u + (uint)i, glyph) { name = Icons[i].id };
            asset.spriteCharacterTable.Add(character);
        }
        // Without face metrics TMP shrinks the sprites to a fraction of the line. With these an icon is
        // ~1.15 em tall and sits on the baseline, like a capital letter.
        var face = asset.faceInfo;
        face.pointSize = 112;
        face.scale = 1f;
        face.lineHeight = Size;
        face.ascentLine = Size * 0.82f;
        face.descentLine = -Size * 0.18f;
        face.baseline = 0f;
        asset.faceInfo = face;
        if (create) AssetDatabase.CreateAsset(asset, SpriteAssetPath);
        var mat = asset.material;
        if (mat == null)
        {
            mat = new Material(Shader.Find("TextMeshPro/Sprite")) { name = "SlotIcons Material" };
            AssetDatabase.AddObjectToAsset(mat, asset);
            asset.material = mat;
        }
        mat.SetTexture("_MainTex", atlasTex);
        asset.UpdateLookupTables();
        EditorUtility.SetDirty(asset);
    }

    // ------------------------------------------------------------------ bar textures

    static void BarMaterials()
    {
        CasinoBuild.EnsureFolder("Assets/Casino/Textures");
        // The counter top is 0.8 m deep and 5.1 m long; the texture keeps that aspect so veins are not stretched.
        string marble = "Assets/Casino/Textures/Bar_Marble.png";
        SavePng(PaintMarble(256, 1632), 256, 1632, marble);
        ImportTexture(marble, false);
        var marbleMat = LitMaterial("Bar_Marble", marble, 0.78f);

        // The wall behind the bottles: 3.8 m wide and 1.3 m high, matte wood so the chandeliers do not reflect in it.
        string wood = "Assets/Casino/Textures/Bar_WoodPanel.png";
        SavePng(PaintWoodPanels(1024, 352), 1024, 352, wood);
        ImportTexture(wood, false);
        LitMaterial("Bar_WoodPanel", wood, 0.12f);
        _ = marbleMat;
    }

    static Material LitMaterial(string name, string texPath, float smoothness)
    {
        string path = CasinoBuild.MaterialsFolder + "/" + name + ".mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        bool create = m == null;
        if (create) m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(texPath));
        m.SetColor("_BaseColor", Color.white);
        m.SetFloat("_Smoothness", smoothness);
        m.SetFloat("_Metallic", 0f);
        if (create) AssetDatabase.CreateAsset(m, path);
        else EditorUtility.SetDirty(m);
        return m;
    }

    static Color[] PaintMarble(int w, int h)
    {
        var px = new Color[w * h];
        var baseCol = new Color(0.96f, 0.955f, 0.94f);
        var vein = new Color(0.38f, 0.39f, 0.43f);
        var warm = new Color(0.74f, 0.66f, 0.52f);
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float u = x / (float)w * 1.6f, v = y / (float)h * 10f;
                float n = Fbm(u * 1.2f, v * 1.2f, 5);
                // A few long diagonal veins bent by the noise, plus sparse thin secondary ones on a white ground.
                float main = Mathf.Abs(Mathf.Sin((u * 0.9f + v * 0.22f + n * 2.4f) * Mathf.PI));
                float thin = Mathf.Abs(Mathf.Sin((u * 2.1f - v * 0.35f + Fbm(u * 2.5f + 7f, v * 2.5f, 4) * 3f) * Mathf.PI));
                float veinAmt = Mathf.Max(1f - Smooth(0f, 0.07f, main),
                                          0.5f * (1f - Smooth(0f, 0.025f, thin)));
                // Soft grey clouding between the veins.
                float cloud = Mathf.Clamp01(Fbm(u * 3f + 3f, v * 3f, 4) - 0.5f) * 0.5f;
                var c = Color.Lerp(baseCol, vein, cloud * 0.35f);
                c = Color.Lerp(c, warm, Mathf.Clamp01(Fbm(u * 2f + 9f, v * 2f, 3) - 0.55f) * 0.3f);
                c = Color.Lerp(c, vein, veinAmt * 0.8f);
                c *= 0.985f + 0.03f * Fbm(u * 20f, v * 20f, 2);
                c.a = 1f;
                px[y * w + x] = c;
            }
        return px;
    }

    static Color[] PaintWoodPanels(int w, int h)
    {
        var px = new Color[w * h];
        const int planks = 12;
        float plankW = w / (float)planks;
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                int p = (int)(x / plankW);
                float inPlank = x - p * plankW;
                float tone = 0.85f + 0.3f * Hash(p);
                var c = new Color(0.27f, 0.15f, 0.085f) * tone;
                float grain = Mathf.PerlinNoise(inPlank * 0.08f + p * 13.1f, y * 0.012f + p * 5.3f);
                float lines = Mathf.Abs(Mathf.Sin((inPlank * 0.35f + grain * 9f) * Mathf.PI));
                c *= 0.86f + 0.14f * Smooth(0f, 0.6f, lines);
                c *= 0.92f + 0.12f * Mathf.PerlinNoise(x * 0.02f, y * 0.05f);
                if (inPlank < 2.5f || inPlank > plankW - 1.5f) c *= 0.45f; // groove between planks
                c.a = 1f;
                px[y * w + x] = c;
            }
        return px;
    }

    /// <summary>GLSL smoothstep: 0 below <paramref name="edge0"/>, 1 above <paramref name="edge1"/>, smooth between.
    /// (Mathf.SmoothStep is an interpolation between two values, not this.)</summary>
    static float Smooth(float edge0, float edge1, float x)
    {
        float t = Mathf.Clamp01((x - edge0) / (edge1 - edge0));
        return t * t * (3f - 2f * t);
    }

    static float Hash(int i) => Mathf.Repeat(Mathf.Sin(i * 12.9898f) * 43758.5453f, 1f);

    static float Fbm(float x, float y, int octaves)
    {
        float sum = 0f, amp = 0.5f, f = 1f;
        for (int i = 0; i < octaves; i++)
        {
            sum += amp * Mathf.PerlinNoise(x * f + 31.7f * i, y * f + 17.3f * i);
            amp *= 0.5f;
            f *= 2f;
        }
        return sum;
    }

    // ------------------------------------------------------------------ icon painter

    /// <summary>One filled shape of an icon. Pixel space, 0..128, y up.</summary>
    struct Layer
    {
        public Func<Vector2, float> sdf;
        public Color color;
        public bool outline;  // part of the dark sticker outline
        public bool shade;    // lit from the top left
    }

    static Color Rgb(float r, float g, float b, float a = 1f) => new Color(r, g, b, a);
    static readonly Color Ink = Rgb(0.12f, 0.07f, 0.06f);
    static readonly Color Leaf = Rgb(0.3f, 0.68f, 0.2f);
    static readonly Color Stem = Rgb(0.42f, 0.27f, 0.12f);
    static readonly Color Gloss = Rgb(1f, 1f, 1f, 0.55f);

    static Color[] PaintIcon(string id)
    {
        var layers = new List<Layer>();
        void Fill(Func<Vector2, float> s, Color c, bool outline = true, bool shade = true) =>
            layers.Add(new Layer { sdf = s, color = c, outline = outline, shade = shade });
        void Shine(float x, float y, float rx, float ry, float deg) => Fill(Ellipse(x, y, rx, ry, deg), Gloss, false, false);

        switch (id)
        {
            case "cherry":
                Fill(Capsule(46, 52, 72, 106, 3.2f), Rgb(0.33f, 0.52f, 0.16f));
                Fill(Capsule(88, 46, 72, 106, 3.2f), Rgb(0.33f, 0.52f, 0.16f));
                Fill(Ellipse(88, 106, 17, 8, 20), Leaf);
                Fill(Circle(44, 38, 25), Rgb(0.86f, 0.07f, 0.12f));
                Fill(Circle(88, 34, 25), Rgb(0.8f, 0.05f, 0.1f));
                Shine(36, 46, 7, 4, -35); Shine(80, 42, 7, 4, -35);
                break;
            case "lemon":
                Fill(Circle(108, 77, 8), Rgb(1f, 0.83f, 0.12f));
                Fill(Circle(20, 43, 8), Rgb(1f, 0.83f, 0.12f));
                Fill(Ellipse(64, 60, 46, 34, 20), Rgb(1f, 0.85f, 0.15f));
                Fill(Ellipse(86, 102, 15, 7, 35), Leaf);
                Shine(50, 72, 14, 6, 20);
                break;
            case "orange":
                Fill(Circle(64, 58, 45), Rgb(1f, 0.56f, 0.05f));
                for (int i = 0; i < 9; i++)
                {
                    float a = i * 0.7f, r = 18 + (i * 7) % 20;
                    Fill(Circle(64 + Mathf.Cos(a) * r, 58 + Mathf.Sin(a) * r, 1.6f), Rgb(0.85f, 0.4f, 0f, 0.45f), false, false);
                }
                Fill(Circle(64, 101, 4.5f), Stem);
                Fill(Ellipse(80, 106, 16, 7, 25), Leaf);
                Shine(47, 76, 12, 7, 35);
                break;
            case "plum":
                Fill(Capsule(64, 98, 72, 118, 3.5f), Stem);
                Fill(Ellipse(86, 112, 14, 6, 15), Leaf);
                Fill(Ellipse(64, 58, 41, 47, 12), Rgb(0.47f, 0.16f, 0.58f));
                Fill(Capsule(62, 98, 56, 26, 1.6f), Rgb(0.28f, 0.06f, 0.36f, 0.5f), false, false);
                Shine(46, 74, 8, 14, -15);
                break;
            case "grapes":
                Fill(Capsule(64, 104, 64, 120, 4), Stem);
                Fill(Ellipse(86, 112, 17, 8, 15), Leaf);
                var berries = new[] { (38f, 88f), (64f, 92f), (90f, 88f), (51f, 66f), (77f, 66f), (64f, 42f), (38f, 64f), (90f, 64f) };
                foreach (var (bx, by) in berries) Fill(Circle(bx, by, 15), Rgb(0.52f, 0.2f, 0.66f));
                foreach (var (bx, by) in berries) Shine(bx - 5, by + 5, 4, 3, -30);
                break;
            case "watermelon":
                Fill(Max(Circle(64, 80, 56), p => p.y - 80), Rgb(0.12f, 0.5f, 0.16f));
                Fill(Max(Circle(64, 80, 49), p => p.y - 80), Rgb(0.88f, 0.96f, 0.7f), false);
                Fill(Max(Circle(64, 80, 44), p => p.y - 82), Rgb(0.96f, 0.2f, 0.27f), false);
                foreach (var (sx, sy) in new[] { (44f, 66f), (64f, 58f), (84f, 66f), (54f, 48f), (74f, 48f), (64f, 74f) })
                    Fill(Ellipse(sx, sy, 3, 5, (sx - 64) * 0.8f), Rgb(0.1f, 0.06f, 0.05f), false, false);
                break;
            case "bell":
                var gold = Rgb(1f, 0.77f, 0.13f);
                Fill(Circle(64, 108, 7), gold);
                Fill(Circle(64, 24, 9), Rgb(0.8f, 0.55f, 0.08f));
                Fill(Min(Circle(64, 78, 29), Polygon((35, 78), (93, 78), (104, 38), (24, 38))), gold);
                Fill(RoundBox(64, 35, 45, 7, 6), Rgb(0.95f, 0.68f, 0.1f));
                Shine(52, 80, 6, 13, -15);
                break;
            case "star":
                Fill(Star(64, 62, 56, 23), Rgb(1f, 0.8f, 0.15f));
                Shine(52, 74, 8, 5, 30);
                break;
            case "diamond":
                var gem = new[] { (28f, 84f), (46f, 102f), (82f, 102f), (100f, 84f), (64f, 24f) };
                Fill(Polygon(gem), Rgb(0.36f, 0.78f, 1f));
                Fill(Polygon((28, 84), (46, 102), (82, 102), (100, 84)), Rgb(0.62f, 0.9f, 1f), false);
                var facet = Rgb(1f, 1f, 1f, 0.45f);
                Fill(Capsule(28, 84, 100, 84, 1.2f), facet, false, false);
                Fill(Capsule(46, 102, 56, 84, 1.2f), facet, false, false);
                Fill(Capsule(82, 102, 72, 84, 1.2f), facet, false, false);
                Fill(Capsule(56, 84, 64, 24, 1.2f), facet, false, false);
                Fill(Capsule(72, 84, 64, 24, 1.2f), facet, false, false);
                break;
            case "seven":
                var red = Rgb(0.92f, 0.1f, 0.12f);
                Fill(RoundBox(64, 98, 38, 11, 3), red);
                Fill(Capsule(94, 96, 54, 22, 12), red);
                Fill(RoundBox(32, 90, 7, 13, 2), red);
                Shine(48, 102, 16, 3, 0);
                break;
        }
        return Rasterize(layers);
    }

    static Color[] Rasterize(List<Layer> layers)
    {
        var px = new Color[Size * Size];
        const float outlineW = 4.5f;
        for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
            {
                var p = new Vector2(x + 0.5f, y + 0.5f);
                // Dark sticker outline around every shape that asks for it.
                float od = float.MaxValue;
                foreach (var l in layers) if (l.outline) od = Mathf.Min(od, l.sdf(p) - outlineW);
                var c = new Color(0, 0, 0, 0);
                c = Over(c, Ink, Coverage(od));
                foreach (var l in layers)
                {
                    float a = Coverage(l.sdf(p)) * l.color.a;
                    if (a <= 0f) continue;
                    var col = l.color;
                    if (l.shade)
                    {
                        float light = 1.08f + 0.22f * ((p.y - 64f) - (p.x - 64f)) / 128f;
                        col = new Color(col.r * light, col.g * light, col.b * light);
                    }
                    c = Over(c, col, a);
                }
                px[y * Size + x] = c;
            }
        return px;
    }

    static float Coverage(float d) => Mathf.Clamp01(0.5f - d);

    static Color Over(Color dst, Color src, float a)
    {
        float outA = a + dst.a * (1f - a);
        if (outA <= 1e-5f) return new Color(0, 0, 0, 0);
        var rgb = (new Color(src.r, src.g, src.b) * a + new Color(dst.r, dst.g, dst.b) * dst.a * (1f - a)) / outA;
        return new Color(rgb.r, rgb.g, rgb.b, outA);
    }

    // ---- signed distance shapes (negative inside)

    static Func<Vector2, float> Circle(float cx, float cy, float r) => p => Vector2.Distance(p, new Vector2(cx, cy)) - r;

    static Func<Vector2, float> Ellipse(float cx, float cy, float rx, float ry, float deg)
    {
        float s = Mathf.Sin(-deg * Mathf.Deg2Rad), c = Mathf.Cos(-deg * Mathf.Deg2Rad);
        return p =>
        {
            float dx = p.x - cx, dy = p.y - cy;
            float x = dx * c - dy * s, y = dx * s + dy * c;
            float k = Mathf.Sqrt(x * x / (rx * rx) + y * y / (ry * ry));
            return (k - 1f) * Mathf.Min(rx, ry);
        };
    }

    static Func<Vector2, float> Capsule(float ax, float ay, float bx, float by, float r)
    {
        var a = new Vector2(ax, ay); var ab = new Vector2(bx, by) - a;
        return p =>
        {
            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
            return Vector2.Distance(p, a + ab * t) - r;
        };
    }

    static Func<Vector2, float> RoundBox(float cx, float cy, float hx, float hy, float r) => p =>
    {
        float qx = Mathf.Abs(p.x - cx) - hx + r, qy = Mathf.Abs(p.y - cy) - hy + r;
        return new Vector2(Mathf.Max(qx, 0), Mathf.Max(qy, 0)).magnitude + Mathf.Min(Mathf.Max(qx, qy), 0) - r;
    };

    static Func<Vector2, float> Polygon(params (float x, float y)[] pts)
    {
        var v = Array.ConvertAll(pts, q => new Vector2(q.x, q.y));
        return p =>
        {
            float d = float.MaxValue; bool inside = false;
            for (int i = 0, j = v.Length - 1; i < v.Length; j = i++)
            {
                var e = v[i] - v[j];
                float t = Mathf.Clamp01(Vector2.Dot(p - v[j], e) / e.sqrMagnitude);
                d = Mathf.Min(d, Vector2.Distance(p, v[j] + e * t));
                if ((v[i].y > p.y) != (v[j].y > p.y) && p.x < (v[j].x - v[i].x) * (p.y - v[i].y) / (v[j].y - v[i].y) + v[i].x) inside = !inside;
            }
            return inside ? -d : d;
        };
    }

    static Func<Vector2, float> Star(float cx, float cy, float outer, float inner)
    {
        var pts = new (float, float)[10];
        for (int i = 0; i < 10; i++)
        {
            float a = Mathf.PI / 2f + i * Mathf.PI / 5f, r = i % 2 == 0 ? outer : inner;
            pts[i] = (cx + Mathf.Cos(a) * r, cy + Mathf.Sin(a) * r);
        }
        return Polygon(pts);
    }

    static Func<Vector2, float> Min(Func<Vector2, float> a, Func<Vector2, float> b) => p => Mathf.Min(a(p), b(p));
    static Func<Vector2, float> Max(Func<Vector2, float> a, Func<Vector2, float> b) => p => Mathf.Max(a(p), b(p));

    // ------------------------------------------------------------------ files

    static void SavePng(Color[] px, int w, int h, string assetPath)
    {
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        tex.SetPixels(px);
        tex.Apply();
        File.WriteAllBytes(Path.Combine(Directory.GetCurrentDirectory(), assetPath), tex.EncodeToPNG());
        UnityEngine.Object.DestroyImmediate(tex);
        AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceUpdate);
    }

    static void ImportTexture(string path, bool clamp)
    {
        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        importer.textureType = TextureImporterType.Default;
        importer.alphaIsTransparency = true;
        importer.mipmapEnabled = true;
        importer.wrapMode = clamp ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
        importer.sRGBTexture = true;
        importer.anisoLevel = 4;
        importer.textureCompression = TextureImporterCompression.CompressedHQ;
        importer.SaveAndReimport();
    }
}
