using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using static CasinoBuild;

/// <summary>
/// Builds the horse racing room behind a doorway in the casino's east wall, to the left of the bar (seen from the
/// hall). A screen covers the whole far wall: it shows the betting menu, and during a race the picture of a race
/// camera filming a 3D track built far below the casino, with the order and odds on top. A console with the buttons
/// stands in front of it. One undo step; save the scene afterwards.
/// </summary>
static class RacingRoomBuilder
{
    internal const string RootName = "Racing Room";
    const string CasinoWall = "Casino Room/Wall_East_North";
    const string MaterialsPath = "Assets/Casino/Materials/Racing";
    const string TexturePath = "Assets/Casino/Textures/RaceScreen.renderTexture";

    internal static readonly RoomSpec Room = new RoomSpec
    {
        xMin = 8.2f, xMax = 15.2f, zMin = 2.9f, zMax = 10.4f, doorZ = 5.2f, doorOnEast = false,
    };

    // Screen on the far (east) wall, the full width of the room, between the wall rail and the crown moulding.
    static float ScreenW => Room.zMax - Room.zMin - 0.2f;
    const float ScreenH = 3.0f, ScreenY = 2.25f;
    static readonly Vector3 TrackOrigin = new Vector3(0f, -200f, 0f); // far below the casino, out of sight
    static readonly Color[] JockeyColors =
    {
        new Color(0.2f, 0.75f, 0.55f), new Color(0.9f, 0.2f, 0.2f), new Color(0.95f, 0.8f, 0.1f),
        new Color(0.25f, 0.45f, 0.95f), new Color(0.95f, 0.45f, 0.75f), new Color(0.95f, 0.95f, 0.95f),
    };
    static readonly Color[] CoatColors =
    {
        new Color(0.45f, 0.25f, 0.12f), new Color(0.6f, 0.3f, 0.12f), new Color(0.6f, 0.6f, 0.62f),
        new Color(0.25f, 0.15f, 0.08f), new Color(0.8f, 0.65f, 0.4f), new Color(0.1f, 0.08f, 0.07f),
    };

    [MenuItem("Casino/Zbuduj pokój z wyścigami konnymi")]
    static void Build()
    {
        Undo.IncrementCurrentGroup();
        int group = Undo.GetCurrentGroup();
        var existing = GameObject.Find(RootName);
        if (existing != null) Undo.DestroyObjectImmediate(existing);

        CutDoorway(CasinoWall, Room.doorZ);
        var root = new GameObject(RootName).transform;
        Undo.RegisterCreatedObjectUndo(root.gameObject, "Pokój z wyścigami");
        BuildRoom(root, Room);
        // The room reaches past the casino's north wall (z 8.2): its west wall there is not the casino's east wall,
        // so that stretch needs its own piece (the room's north wall covers the corner).
        var shell = root.Find("Room");
        Box("Wall_West_North", shell, new Vector3(Room.xMin - 0.1f, RoomHeight / 2f, (8.2f + Room.zMax) / 2f),
            new Vector3(0.2f, RoomHeight, Room.zMax - 8.2f), Mat("Casino_Wall"));

        float cx = Room.CenterX, cz = Room.CenterZ;
        var lights = Group("Lighting", root);
        ChandelierLight(lights, new Vector3(cx - 1f, 0f, cz));
        var decor = Group("Decor", root);
        CopyDecor(decor, new[] { new Vector3(cx - 1f, 0f, cz) }, new[]
        {
            new Vector3(Room.xMin + 0.6f, 0f, Room.zMax - 0.6f), new Vector3(Room.xMin + 0.6f, 0f, Room.zMin + 0.6f),
        });

        var race = root.gameObject.AddComponent<HorseRace>();
        var so = new SerializedObject(race);
        BuildScreen(root, race, so);
        BuildTrack(root, so);
        BuildConsole(root, race, so);
        so.FindProperty("popup").objectReferenceValue = InfoPopup();
        so.FindProperty("rulesPanel").objectReferenceValue = RulesPanel();
        var colors = so.FindProperty("jockeyColors");
        colors.arraySize = JockeyColors.Length;
        for (int i = 0; i < JockeyColors.Length; i++) colors.GetArrayElementAtIndex(i).colorValue = JockeyColors[i];
        so.ApplyModifiedPropertiesWithoutUndo();

        DoorSign(Room, "Racing Sign", "WYŚCIGI KONNE");
        // The hall's gold pilaster stands just south of the doorway (z 3.83-4.18): the long sign sits a little north.
        var sign = GameObject.Find("Casino Decor/Racing Sign");
        if (sign != null) sign.transform.position = new Vector3(sign.transform.position.x, sign.transform.position.y, Room.doorZ + 0.65f);
        CarpetBuilder.BuildCarpet();

        Undo.CollapseUndoOperations(group);
        Undo.SetCurrentGroupName("Zbuduj pokój z wyścigami konnymi");
        EditorSceneManager.MarkSceneDirty(root.gameObject.scene);
        Selection.activeGameObject = root.gameObject;
        Debug.Log("[Casino] Zbudowano pokój z wyścigami konnymi (drzwi we wschodniej ścianie sali, na lewo od baru). Zapisz scenę.", root);
    }

    static Material Unlit(string name, Color c)
    {
        EnsureFolder(MaterialsPath);
        string path = MaterialsPath + "/" + name + ".mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Unlit")); AssetDatabase.CreateAsset(m, path); }
        m.SetColor("_BaseColor", c);
        EditorUtility.SetDirty(m);
        return m;
    }

    // A flat rectangle on the screen (screen space: X right, Y up, -Z towards the room).
    static GameObject Rect(string name, Transform parent, float x, float y, float w, float h, float depth, Material m)
    {
        var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
        q.name = name;
        Object.DestroyImmediate(q.GetComponent<Collider>());
        q.transform.SetParent(parent, false);
        q.transform.localPosition = new Vector3(x, y, -depth);
        q.transform.localScale = new Vector3(w, h, 1f);
        q.GetComponent<Renderer>().sharedMaterial = m;
        return q;
    }

    static TextMeshPro Label(string name, Transform parent, float x, float y, float w, float h, float depth, float size, Color c,
                             TextAlignmentOptions align, string text)
    {
        var t = Text(name, parent, new Vector3(x, y, -depth), Quaternion.identity, new Vector2(w, h), size, c, align, text);
        t.enableAutoSizing = true; t.fontSizeMin = 0.1f;
        t.textWrappingMode = TextWrappingModes.Normal;
        return t;
    }

    // ---------------------------------------------------------------- screen

    static void BuildScreen(Transform root, HorseRace race, SerializedObject so)
    {
        var screenRoot = Group("Screen", root);
        screenRoot.position = new Vector3(Room.xMax - 0.14f, ScreenY, Room.CenterZ); // in front of the wall rail (7 cm)
        screenRoot.rotation = Quaternion.Euler(0f, 90f, 0f); // local -Z towards the room, local +X to the viewer's right
        float w = ScreenW, h = ScreenH;
        var gold = Mat("Slot_Trim");
        Box("Frame Top", screenRoot, new Vector3(0f, h / 2f + 0.04f, 0.02f), new Vector3(w + 0.16f, 0.08f, 0.1f), gold, false, true);
        Box("Frame Bottom", screenRoot, new Vector3(0f, -h / 2f - 0.04f, 0.02f), new Vector3(w + 0.16f, 0.08f, 0.1f), gold, false, true);
        Box("Back", screenRoot, new Vector3(0f, 0f, 0.04f), new Vector3(w, h, 0.04f), Mat("Slot_Dark"), false, true);

        var rt = AssetDatabase.LoadAssetAtPath<RenderTexture>(TexturePath);
        if (rt == null)
        {
            EnsureFolder("Assets/Casino/Textures");
            rt = new RenderTexture(1536, 640, 24) { name = "RaceScreen" };
            AssetDatabase.CreateAsset(rt, TexturePath);
        }
        var raceMat = Unlit("Racing_Screen", Color.white);
        raceMat.SetTexture("_BaseMap", rt);
        var bettingMat = Unlit("Racing_BettingBackground", new Color(0.08f, 0.22f, 0.14f));
        var screenQuad = Rect("Picture", screenRoot, 0f, 0f, w, h, 0.002f, bettingMat);

        var white = Color.white;
        var darkText = new Color(0.15f, 0.12f, 0.1f);
        var rowMat = Unlit("Racing_Row", new Color(0.86f, 0.85f, 0.8f));
        var beige = Unlit("Racing_Beige", new Color(0.9f, 0.86f, 0.75f));
        var maroon = Unlit("Racing_Maroon", new Color(0.42f, 0.08f, 0.1f));
        var dark = Unlit("Racing_Dark", new Color(0.08f, 0.08f, 0.1f));
        var orange = Unlit("Racing_Orange", new Color(1f, 0.42f, 0.1f));
        var grey = Unlit("Racing_Grey", new Color(0.3f, 0.3f, 0.32f));

        // ---- betting menu: horses on the left (point at a row to bet), the bet and instructions on the right
        var betting = Group("Betting UI", screenRoot);
        float leftX0 = -w / 2f + 0.15f, leftX1 = 0.05f, leftCx = (leftX0 + leftX1) / 2f, leftW = leftX1 - leftX0;
        Rect("Title Plaque", betting, leftCx, 1.12f, leftW, 0.42f, 0.006f, maroon);
        var title = Label("Title", betting, leftCx, 1.12f, leftW - 0.2f, 0.34f, 0.01f, 2f, white, TextAlignmentOptions.Center, "WYŚCIGI KONNE - ZAKŁADY");
        title.fontStyle = FontStyles.Bold;
        var rowNames = new TMP_Text[HorseRace.HorseCount];
        var rowOdds = new TMP_Text[HorseRace.HorseCount];
        var rowBets = new TMP_Text[HorseRace.HorseCount];
        for (int i = 0; i < HorseRace.HorseCount; i++)
        {
            float y = 0.6f - i * 0.37f;
            var row = Rect("Row " + (i + 1), betting, leftCx, y, leftW, 0.32f, 0.006f, rowMat);
            var col = row.AddComponent<BoxCollider>();
            col.size = new Vector3(1f, 1f, 0.02f);
            row.AddComponent<XRSimpleInteractable>();
            var bs = row.AddComponent<BetSpot>();
            var bso = new SerializedObject(bs);
            bso.FindProperty("table").objectReferenceValue = race;
            bso.FindProperty("spot").intValue = i;
            bso.FindProperty("field").objectReferenceValue = row.GetComponent<Renderer>();
            bso.ApplyModifiedPropertiesWithoutUndo();

            Rect("Swatch " + (i + 1), betting, leftX0 + 0.2f, y, 0.26f, 0.26f, 0.008f, Unlit("Racing_Jockey" + (i + 1), JockeyColors[i]));
            rowNames[i] = Label("Name " + (i + 1), betting, leftX0 + 1.35f, y, 1.9f, 0.26f, 0.01f, 1.4f, darkText, TextAlignmentOptions.Left, (i + 1) + "   Koń");
            rowNames[i].fontStyle = FontStyles.Bold;
            rowBets[i] = Label("Bet " + (i + 1), betting, leftX1 - 0.95f, y, 0.7f, 0.24f, 0.01f, 1f, new Color(0.5f, 0.1f, 0.1f), TextAlignmentOptions.Center, "");
            rowOdds[i] = Label("Odds " + (i + 1), betting, leftX1 - 0.3f, y, 0.5f, 0.26f, 0.01f, 1.4f, darkText, TextAlignmentOptions.Right, "2:1");
            rowOdds[i].fontStyle = FontStyles.Bold;
        }
        float rightX0 = 0.25f, rightX1 = w / 2f - 0.15f, rightCx = (rightX0 + rightX1) / 2f, rightW = rightX1 - rightX0;
        Rect("Right Panel", betting, rightCx, -0.05f, rightW, 2.8f, 0.004f, beige);
        Label("Bet Header", betting, rightCx, 1.12f, rightW - 0.2f, 0.3f, 0.008f, 1.6f, darkText, TextAlignmentOptions.Center, "<b>TWÓJ ZAKŁAD</b>");
        Rect("Total Box", betting, rightCx, 0.62f, rightW - 0.6f, 0.55f, 0.006f, dark);
        var total = Label("Total", betting, rightCx, 0.62f, rightW - 0.8f, 0.45f, 0.01f, 2.2f, white, TextAlignmentOptions.Center, "0 żet.");
        total.fontStyle = FontStyles.Bold;
        // Fixed size: with auto-size the text grew or shrank as the stake (5 ... 100) changed the line breaks.
        var info = Label("Info", betting, rightCx, -0.55f, rightW - 0.3f, 1.65f, 0.008f, 1.3f, darkText, TextAlignmentOptions.TopLeft, "");
        info.enableAutoSizing = false;
        info.fontSize = 1.3f;

        // ---- race overlay: current order with odds, the leader and the progress
        var raceUi = Group("Race UI", screenRoot);
        Rect("Tab", raceUi, 0f, 1.32f, 3.2f, 0.3f, 0.008f, orange);
        var leader = Label("Leader", raceUi, 0f, 1.32f, 3.0f, 0.24f, 0.012f, 1.2f, white, TextAlignmentOptions.Center, "PROWADZI");
        leader.fontStyle = FontStyles.Bold;
        Rect("Order Panel", raceUi, 0f, 0.78f, 5.4f, 0.8f, 0.006f, dark);
        var swatches = new Renderer[HorseRace.HorseCount];
        var numbers = new TMP_Text[HorseRace.HorseCount];
        var slotOdds = new TMP_Text[HorseRace.HorseCount];
        var discMat = Unlit("Racing_Disc", Color.white);
        for (int i = 0; i < HorseRace.HorseCount; i++)
        {
            float x = -2.2f + i * 0.88f;
            Label("Place " + (i + 1), raceUi, x - 0.3f, 1.05f, 0.25f, 0.16f, 0.012f, 0.6f, new Color(1f, 0.82f, 0.35f), TextAlignmentOptions.Left, (i + 1) + ".");
            var disc = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            disc.name = "Slot " + (i + 1);
            Object.DestroyImmediate(disc.GetComponent<Collider>());
            disc.transform.SetParent(raceUi, false);
            disc.transform.localPosition = new Vector3(x, 0.86f, -0.012f);
            disc.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            disc.transform.localScale = new Vector3(0.36f, 0.004f, 0.36f);
            disc.GetComponent<Renderer>().sharedMaterial = discMat;
            swatches[i] = disc.GetComponent<Renderer>();
            numbers[i] = Label("Number " + (i + 1), raceUi, x, 0.86f, 0.3f, 0.26f, 0.02f, 1.6f, new Color(0.08f, 0.08f, 0.1f), TextAlignmentOptions.Center, (i + 1).ToString());
            numbers[i].fontStyle = FontStyles.Bold;
            slotOdds[i] = Label("Odds " + (i + 1), raceUi, x, 0.53f, 0.7f, 0.16f, 0.012f, 0.8f, white, TextAlignmentOptions.Center, "2:1");
        }
        Rect("Progress Back", raceUi, 0f, 0.3f, 4.6f, 0.07f, 0.006f, grey);
        var fill = Group("Progress Fill", raceUi);
        fill.localPosition = new Vector3(-2.3f, 0.3f, -0.009f);
        Rect("Fill", fill, 2.3f, 0f, 4.6f, 0.07f, 0f, orange);

        // ---- result
        var resultUi = Group("Result UI", screenRoot);
        Rect("Result Panel", resultUi, 0f, -0.61f, 6.8f, 1.7f, 0.014f, GlassMaterial(true)); // the same glass as the other summaries
        var result = Label("Result", resultUi, 0f, -0.61f, 6.5f, 1.6f, 0.018f, 3.2f, white, TextAlignmentOptions.Center, "");

        so.FindProperty("screen").objectReferenceValue = screenQuad.GetComponent<Renderer>();
        so.FindProperty("bettingMaterial").objectReferenceValue = bettingMat;
        so.FindProperty("raceMaterial").objectReferenceValue = raceMat;
        so.FindProperty("bettingUi").objectReferenceValue = betting.gameObject;
        so.FindProperty("raceUi").objectReferenceValue = raceUi.gameObject;
        so.FindProperty("resultUi").objectReferenceValue = resultUi.gameObject;
        SetArray(so.FindProperty("rowNames"), rowNames);
        SetArray(so.FindProperty("rowOdds"), rowOdds);
        SetArray(so.FindProperty("rowBets"), rowBets);
        so.FindProperty("totalLabel").objectReferenceValue = total;
        so.FindProperty("infoLabel").objectReferenceValue = info;
        so.FindProperty("leaderLabel").objectReferenceValue = leader;
        var sw = so.FindProperty("slotSwatches");
        sw.arraySize = swatches.Length;
        for (int i = 0; i < swatches.Length; i++) sw.GetArrayElementAtIndex(i).objectReferenceValue = swatches[i];
        SetArray(so.FindProperty("slotNumbers"), numbers);
        SetArray(so.FindProperty("slotOdds"), slotOdds);
        so.FindProperty("progressFill").objectReferenceValue = fill;
        so.FindProperty("resultLabel").objectReferenceValue = result;
        raceUi.gameObject.SetActive(false);
        resultUi.gameObject.SetActive(false);
    }

    static void SetArray(SerializedProperty prop, TMP_Text[] items)
    {
        prop.arraySize = items.Length;
        for (int i = 0; i < items.Length; i++) prop.GetArrayElementAtIndex(i).objectReferenceValue = items[i];
    }

    // ---------------------------------------------------------------- track

    static void BuildTrack(Transform root, SerializedObject so)
    {
        var track = Group("Race Track", root);
        track.position = TrackOrigin;
        const float length = 200f, x0 = -30f, x1 = 250f;
        float mid = (x0 + x1) / 2f, len = x1 - x0;

        var grass = Unlit("Racing_Grass", new Color(0.35f, 0.62f, 0.25f));
        var grassDark = Unlit("Racing_GrassDark", new Color(0.3f, 0.55f, 0.22f));
        var dirt = Unlit("Racing_Turf", new Color(0.42f, 0.68f, 0.3f));
        var rail = Unlit("Racing_Rail", new Color(0.97f, 0.97f, 0.97f));
        var hedge = Unlit("Racing_Hedge", new Color(0.18f, 0.38f, 0.16f));
        var hill = Unlit("Racing_Hill", new Color(0.45f, 0.6f, 0.4f));
        var water = Unlit("Racing_Water", new Color(0.45f, 0.62f, 0.75f));
        var trunk = Unlit("Racing_Trunk", new Color(0.35f, 0.22f, 0.12f));
        var red = Unlit("Racing_FinishRed", new Color(0.85f, 0.1f, 0.1f));

        var env = Group("Environment", track);
        Box("Ground", env, new Vector3(mid, -0.1f, 15f), new Vector3(len, 0.2f, 80f), grass, false, true, false);
        Box("Track", env, new Vector3(mid, 0.005f, 2f), new Vector3(len, 0.01f, 6.4f), dirt, false, true, false);
        for (float x = x0; x < x1; x += 10f)
            Box("Mown Stripe", env, new Vector3(x + 2.5f, 0.008f, 2f), new Vector3(5f, 0.01f, 6.4f), grassDark, false, true, false);
        foreach (float z in new[] { -1.6f, 5.6f })
        {
            Box("Rail", env, new Vector3(mid, 0.95f, z), new Vector3(len, 0.08f, 0.08f), rail, false, true, false);
            for (float x = x0; x < x1; x += 5f) Box("Post", env, new Vector3(x, 0.47f, z), new Vector3(0.07f, 0.95f, 0.07f), rail, false, true, false);
        }
        Box("Hedge", env, new Vector3(mid, 0.7f, 9f), new Vector3(len, 1.4f, 1f), hedge, false, true, false);
        Box("Water", env, new Vector3(mid, 0.02f, 14f), new Vector3(len, 0.02f, 5f), water, false, true, false);
        Box("Far Hedge", env, new Vector3(mid, 0.9f, 18f), new Vector3(len, 1.8f, 1f), hedge, false, true, false);
        Box("Hills", env, new Vector3(mid, 4f, 60f), new Vector3(len + 200f, 8f, 2f), hill, false, true, false);
        for (float x = x0 + 5f; x < x1; x += 18f)
        {
            Cylinder("Trunk", env, new Vector3(x, 1f, 20.5f), Quaternion.identity, new Vector3(0.35f, 1f, 0.35f), trunk);
            Sphere("Crown", env, new Vector3(x, 3.2f, 20.5f), new Vector3(2.2f, 3.4f, 2.2f), hedge);
        }
        // Finish: a red post on both rails and a banner.
        foreach (float z in new[] { -1.6f, 5.6f })
            Box("Finish Post", env, new Vector3(length, 1.6f, z), new Vector3(0.15f, 3.2f, 0.15f), red, false, true, false);
        Box("Finish Line", env, new Vector3(length, 0.012f, 2f), new Vector3(0.3f, 0.01f, 7.2f), rail, false, true, false);
        Box("Finish Banner", env, new Vector3(length, 3.1f, 2f), new Vector3(0.1f, 0.6f, 7.4f), red, false, true, false);
        var meta = Text("Finish Text", env, new Vector3(length - 0.06f, 3.1f, 2f), Quaternion.Euler(0f, 90f, 0f), new Vector2(7f, 0.55f), 4f,
                        Color.white, TextAlignmentOptions.Center, "META");
        meta.fontStyle = FontStyles.Bold;
        var metaSide = Text("Finish Sign", env, new Vector3(length, 2.2f, -1.7f), Quaternion.identity, new Vector2(2f, 0.5f), 3f,
                            Color.white, TextAlignmentOptions.Center, "META");
        metaSide.fontStyle = FontStyles.Bold;

        // Horses in six lanes, number 1 nearest to the camera.
        var horses = new RaceHorse[HorseRace.HorseCount];
        for (int i = 0; i < HorseRace.HorseCount; i++)
            horses[i] = BuildHorse(track, i, new Vector3(0f, 0f, i * 0.8f));

        // Race camera, filming from the near side and following the field; two lights travel with it.
        var rig = Group("Camera Rig", track);
        rig.localPosition = new Vector3(6f, 0f, 0f);
        var camGo = new GameObject("Race Camera");
        camGo.transform.SetParent(rig, false);
        // Low and looking slightly up: the horses run through the lower half of the picture, under the order panel.
        camGo.transform.localPosition = new Vector3(0f, 1.5f, -10.5f);
        camGo.transform.localRotation = Quaternion.Euler(-5f, 0f, 0f);
        var cam = camGo.AddComponent<Camera>();
        cam.targetTexture = AssetDatabase.LoadAssetAtPath<RenderTexture>(TexturePath);
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.62f, 0.8f, 0.95f);
        cam.fieldOfView = 40f; // wide enough for the whole field most of the time
        cam.nearClipPlane = 0.3f;
        cam.farClipPlane = 150f;
        cam.enabled = false;
        foreach (var p in new[] { new Vector3(-4f, 8f, -7f), new Vector3(6f, 8f, -3f), new Vector3(1f, 8f, 7f) })
        {
            var l = new GameObject("Race Light").AddComponent<Light>();
            l.transform.SetParent(rig, false);
            l.transform.localPosition = p;
            l.type = LightType.Point; l.range = 30f; l.intensity = 120f; l.shadows = LightShadows.None;
        }

        var hp = so.FindProperty("horses");
        hp.arraySize = horses.Length;
        for (int i = 0; i < horses.Length; i++) hp.GetArrayElementAtIndex(i).objectReferenceValue = horses[i];
        so.FindProperty("raceRoot").objectReferenceValue = track;
        so.FindProperty("trackLength").floatValue = length;
        so.FindProperty("raceCamera").objectReferenceValue = cam;
        so.FindProperty("cameraRig").objectReferenceValue = rig;
    }

    /// <summary>A horse with a jockey, from primitives, running along +X; its number cloth faces the camera (-Z).</summary>
    static RaceHorse BuildHorse(Transform parent, int index, Vector3 pos)
    {
        var coat = ColorMaterial(MaterialsPath, "Racing_Coat" + index, CoatColors[index], 0.35f);
        var dark = ColorMaterial(MaterialsPath, "Racing_Hair", new Color(0.08f, 0.06f, 0.05f), 0.3f);
        var silk = ColorMaterial(MaterialsPath, "Racing_Silk" + index, JockeyColors[index], 0.6f);
        var whiteM = ColorMaterial(MaterialsPath, "Racing_White", new Color(0.95f, 0.95f, 0.93f), 0.3f);
        var skin = ColorMaterial(MaterialsPath, "Racing_Skin", new Color(0.9f, 0.72f, 0.6f), 0.3f);

        var horse = Group("Horse " + (index + 1), parent);
        horse.localPosition = pos;
        GameObject P(string n, Transform par, PrimitiveType t, Vector3 p, Vector3 rot, Vector3 s, Material m)
        {
            var g = GameObject.CreatePrimitive(t);
            g.name = n;
            Object.DestroyImmediate(g.GetComponent<Collider>());
            g.transform.SetParent(par, false);
            g.transform.localPosition = p;
            g.transform.localRotation = Quaternion.Euler(rot);
            g.transform.localScale = s;
            g.GetComponent<Renderer>().sharedMaterial = m;
            return g;
        }

        var body = Group("Body", horse);
        body.localPosition = new Vector3(0f, 1.25f, 0f);
        P("Torso", body, PrimitiveType.Capsule, Vector3.zero, new Vector3(0f, 0f, 90f), new Vector3(0.6f, 0.85f, 0.52f), coat);
        var neck = Group("Neck", body);
        neck.localPosition = new Vector3(0.65f, 0.12f, 0f);
        P("Neck Part", neck, PrimitiveType.Capsule, new Vector3(0.2f, 0.28f, 0f), new Vector3(0f, 0f, -35f), new Vector3(0.28f, 0.38f, 0.24f), coat);
        P("Mane", neck, PrimitiveType.Cube, new Vector3(0.12f, 0.36f, 0f), new Vector3(0f, 0f, -35f), new Vector3(0.06f, 0.6f, 0.08f), dark);
        P("Head", neck, PrimitiveType.Capsule, new Vector3(0.52f, 0.58f, 0f), new Vector3(0f, 0f, 115f), new Vector3(0.2f, 0.3f, 0.18f), coat);
        foreach (float s in new[] { -1f, 1f })
            P("Ear", neck, PrimitiveType.Cube, new Vector3(0.38f, 0.78f, s * 0.05f), new Vector3(0f, 0f, -15f), new Vector3(0.04f, 0.1f, 0.03f), coat);
        var tail = Group("Tail", body);
        tail.localPosition = new Vector3(-0.82f, 0.15f, 0f);
        P("Tail Hair", tail, PrimitiveType.Capsule, new Vector3(-0.18f, -0.22f, 0f), new Vector3(0f, 0f, 40f), new Vector3(0.12f, 0.3f, 0.12f), dark);

        var legs = new Transform[4];
        var legPos = new[] { new Vector3(0.55f, 1.1f, -0.14f), new Vector3(0.55f, 1.1f, 0.14f), new Vector3(-0.55f, 1.1f, -0.14f), new Vector3(-0.55f, 1.1f, 0.14f) };
        for (int i = 0; i < 4; i++)
        {
            legs[i] = Group("Leg " + i, horse);
            legs[i].localPosition = legPos[i];
            P("Upper", legs[i], PrimitiveType.Capsule, new Vector3(0f, -0.3f, 0f), Vector3.zero, new Vector3(0.16f, 0.3f, 0.16f), coat);
            P("Lower", legs[i], PrimitiveType.Capsule, new Vector3(0f, -0.78f, 0f), Vector3.zero, new Vector3(0.09f, 0.26f, 0.09f), coat);
            P("Hoof", legs[i], PrimitiveType.Cube, new Vector3(0.02f, -1.05f, 0f), Vector3.zero, new Vector3(0.12f, 0.08f, 0.11f), dark);
        }

        // Jockey, crouched forward over the withers.
        P("Saddle Cloth", body, PrimitiveType.Cube, new Vector3(-0.05f, 0.12f, 0f), Vector3.zero, new Vector3(0.5f, 0.38f, 0.56f), whiteM);
        var num = Text("Number", body, new Vector3(-0.05f, 0.1f, -0.285f), Quaternion.identity, new Vector2(0.4f, 0.32f), 2.6f,
                       Color.black, TextAlignmentOptions.Center, (index + 1).ToString());
        num.fontStyle = FontStyles.Bold;
        P("Jockey Body", body, PrimitiveType.Capsule, new Vector3(0.12f, 0.55f, 0f), new Vector3(0f, 0f, -55f), new Vector3(0.3f, 0.28f, 0.26f), silk);
        P("Helmet", body, PrimitiveType.Sphere, new Vector3(0.38f, 0.78f, 0f), Vector3.zero, Vector3.one * 0.22f, silk);
        P("Face", body, PrimitiveType.Sphere, new Vector3(0.44f, 0.72f, 0f), Vector3.zero, Vector3.one * 0.15f, skin);
        foreach (float s in new[] { -1f, 1f })
        {
            P("Jockey Leg", body, PrimitiveType.Capsule, new Vector3(0.05f, 0.32f, s * 0.27f), new Vector3(0f, 0f, 40f), new Vector3(0.11f, 0.2f, 0.11f), whiteM);
            P("Jockey Arm", body, PrimitiveType.Capsule, new Vector3(0.38f, 0.55f, s * 0.15f), new Vector3(0f, 0f, 70f), new Vector3(0.08f, 0.17f, 0.08f), silk);
        }

        var rh = horse.gameObject.AddComponent<RaceHorse>();
        var so = new SerializedObject(rh);
        var lp = so.FindProperty("legs");
        lp.arraySize = 4;
        for (int i = 0; i < 4; i++) lp.GetArrayElementAtIndex(i).objectReferenceValue = legs[i];
        so.FindProperty("body").objectReferenceValue = body;
        so.FindProperty("neck").objectReferenceValue = neck;
        so.FindProperty("tail").objectReferenceValue = tail;
        so.ApplyModifiedPropertiesWithoutUndo();
        return rh;
    }

    // ---------------------------------------------------------------- console

    static void BuildConsole(Transform root, HorseRace race, SerializedObject so)
    {
        var console = Group("Console", root);
        console.position = new Vector3(Room.xMax - 3.8f, 0f, Room.CenterZ);
        console.rotation = Quaternion.Euler(0f, 90f, 0f); // local -Z towards the player, the screen ahead
        Box("Pedestal", console, new Vector3(0f, 0.42f, 0f), new Vector3(1.0f, 0.84f, 0.4f), Mat("Slot_Body"), true, true);
        var top = Group("Top", console);
        top.localPosition = new Vector3(0f, 0.87f, -0.02f);
        top.localRotation = Quaternion.Euler(-15f, 0f, 0f);
        Box("Panel", top, Vector3.zero, new Vector3(1.2f, 0.04f, 0.5f), Mat("Slot_Dark"), false, true);
        Box("Panel Trim", top, new Vector3(0f, -0.005f, 0f), new Vector3(1.22f, 0.04f, 0.52f), Mat("Slot_Trim"), false, true);
        var flat = Quaternion.Euler(90f, 0f, 0f);
        TMP_Text AddButton(string id, string text, float x, Material cap, UnityEngine.Events.UnityAction action)
        {
            Button(top, id, new Vector3(x, 0.022f, 0.08f), 1.6f, cap, action);
            var l = Text(id + " Label", top, new Vector3(x, 0.0215f, -0.1f), flat, new Vector2(0.27f, 0.09f), 0.5f,
                         new Color(1f, 0.85f, 0.4f), TextAlignmentOptions.Center, text);
            l.enableAutoSizing = true; l.fontSizeMin = 0.06f;
            return l;
        }
        AddButton("Rules Button", "ZASADY", -0.42f, Mat("Slot_Chrome"), race.OnRulesPressed);
        var stake = AddButton("Stake Button", "STAWKA\n10", -0.14f, Mat("Exchange_ButtonGold"), race.OnStakePressed);
        AddButton("Clear Button", "WYCZYŚĆ", 0.14f, Mat("Slot_Button"), race.OnClearPressed);
        AddButton("Start Button", "START\nWYŚCIGU", 0.42f, Mat("Exchange_ButtonGreen"), race.OnStartPressed);

        var spot = Group("Player Spot", console);
        spot.localPosition = new Vector3(0f, 0f, -0.7f);
        so.FindProperty("stakeButtonLabel").objectReferenceValue = stake;
        so.FindProperty("playerSpot").objectReferenceValue = spot;
    }
}
