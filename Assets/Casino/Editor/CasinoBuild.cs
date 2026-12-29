using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.Rendering;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation;

/// <summary>Shared building blocks for the room builders (walls, trims, doorways, text, panels).</summary>
static class CasinoBuild
{
    public const string MaterialsFolder = "Assets/Casino/Materials";
    public const string FontPath = "Assets/Casino/Fonts/Casino Sans SDF.asset";
    public const float DoorWidth = 1.4f, DoorHeight = 2.3f, RoomHeight = 4f;
    const float FrameThickness = 0.06f; // how far the gold door frame reaches into the opening

    // ---------------------------------------------------------------- rooms

    /// <summary>Interior of a side room. The doorway is in the casino wall on the room's east or west side.</summary>
    public struct RoomSpec
    {
        public float xMin, xMax, zMin, zMax, doorZ;
        public bool doorOnEast;

        public float DoorFaceX => doorOnEast ? xMax : xMin;                     // room side of the casino wall
        public float CasinoFaceX => doorOnEast ? xMax + 0.2f : xMin - 0.2f;     // casino side of the casino wall
        public float GapMin => doorZ - DoorWidth / 2f;
        public float GapMax => doorZ + DoorWidth / 2f;
        public float CenterX => (xMin + xMax) / 2f;
        public float CenterZ => (zMin + zMax) / 2f;
    }

    /// <summary>
    /// Splits a wall running along Z (e.g. "Casino Room/Wall_West") around a doorway, gaps the trim strips along it and
    /// removes the wall sconce in the way. Does nothing when the doorway was already cut.
    /// </summary>
    public static void CutDoorway(string wallPath, float doorZ, string trimPath = "Casino Decor/Wall Trim", string sconcePath = "Casino Decor/Wall Sconces")
    {
        var wallGo = GameObject.Find(wallPath);
        if (wallGo == null) return; // already split into _North/_South/_Lintel
        var wall = wallGo.transform;
        string baseName = wall.name;
        float gapMin = doorZ - DoorWidth / 2f, gapMax = doorZ + DoorWidth / 2f;
        float half = wall.localScale.z / 2f;
        float zMin = wall.position.z - half, zMax = wall.position.z + half;

        SetSpanZ(Duplicate(wall, baseName + "_South"), zMin, gapMin);
        var lintel = Duplicate(wall, baseName + "_Lintel");
        SetSpanZ(lintel, gapMin, gapMax);
        lintel.position = new Vector3(lintel.position.x, (DoorHeight + RoomHeight) / 2f, lintel.position.z);
        lintel.localScale = new Vector3(lintel.localScale.x, RoomHeight - DoorHeight, lintel.localScale.z);

        Undo.RecordObject(wall.gameObject, "Drzwi");
        Undo.RecordObject(wall, "Drzwi");
        wall.name = baseName + "_North";
        SetSpanZ(wall, gapMax, zMax);

        float wallX = wall.position.x;
        var trims = GameObject.Find(trimPath);
        if (trims != null)
        {
            var toSplit = new List<Transform>();
            foreach (Transform t in trims.transform)
                if (Mathf.Abs(t.position.x - wallX) < 0.6f && t.position.y < DoorHeight &&
                    t.position.z - t.localScale.z / 2f < gapMin && t.position.z + t.localScale.z / 2f > gapMax) toSplit.Add(t); // runs across the doorway
            foreach (var t in toSplit)
            {
                float h = t.localScale.z / 2f;
                float a = t.position.z - h, b = t.position.z + h;
                SetSpanZ(Duplicate(t, t.name), a, gapMin);
                Undo.RecordObject(t, "Drzwi");
                SetSpanZ(t, gapMax, b);
            }
        }

        var sconces = string.IsNullOrEmpty(sconcePath) ? null : GameObject.Find(sconcePath);
        if (sconces != null)
        {
            var remove = new List<GameObject>();
            foreach (Transform t in sconces.transform)
                if (Mathf.Abs(t.position.x - wallX) < 0.6f && Mathf.Abs(t.position.z - doorZ) < DoorWidth / 2f + 0.2f) remove.Add(t.gameObject);
            foreach (var go in remove) Undo.DestroyObjectImmediate(go);
        }
    }

    /// <summary>
    /// Like <see cref="CutDoorway"/>, for a wall running along X (a north or south wall, e.g. "Wheel Room/Room/Wall_North"):
    /// splits it into _West, _Lintel and _East around a doorway at <paramref name="doorX"/> and gaps the trims along it.
    /// Does nothing when the doorway was already cut.
    /// </summary>
    public static void CutDoorwayAlongX(string wallPath, float doorX, string trimPath)
    {
        var wallGo = GameObject.Find(wallPath);
        if (wallGo == null) return;
        var wall = wallGo.transform;
        string baseName = wall.name;
        float gapMin = doorX - DoorWidth / 2f, gapMax = doorX + DoorWidth / 2f;
        float half = wall.localScale.x / 2f;
        float xMin = wall.position.x - half, xMax = wall.position.x + half;

        SetSpanX(Duplicate(wall, baseName + "_West"), xMin, gapMin);
        var lintel = Duplicate(wall, baseName + "_Lintel");
        SetSpanX(lintel, gapMin, gapMax);
        lintel.position = new Vector3(lintel.position.x, (DoorHeight + RoomHeight) / 2f, lintel.position.z);
        lintel.localScale = new Vector3(lintel.localScale.x, RoomHeight - DoorHeight, lintel.localScale.z);
        Undo.RecordObject(wall.gameObject, "Drzwi");
        Undo.RecordObject(wall, "Drzwi");
        wall.name = baseName + "_East";
        SetSpanX(wall, gapMax, xMax);

        float wallZ = wall.position.z;
        var trims = GameObject.Find(trimPath);
        if (trims == null) return;
        var toSplit = new List<Transform>();
        foreach (Transform t in trims.transform)
            if (Mathf.Abs(t.position.z - wallZ) < 0.6f && t.position.y < DoorHeight &&
                t.position.x - t.localScale.x / 2f < gapMin && t.position.x + t.localScale.x / 2f > gapMax) toSplit.Add(t);
        foreach (var t in toSplit)
        {
            float h = t.localScale.x / 2f;
            float a = t.position.x - h, b = t.position.x + h;
            SetSpanX(Duplicate(t, t.name), a, gapMin);
            Undo.RecordObject(t, "Drzwi");
            SetSpanX(t, gapMax, b);
        }
    }

    static void SetSpanX(Transform t, float xMin, float xMax)
    {
        t.position = new Vector3((xMin + xMax) / 2f, t.position.y, t.position.z);
        t.localScale = new Vector3(xMax - xMin, t.localScale.y, t.localScale.z);
    }

    /// <summary>
    /// A side room whose doorway is in its south wall (that wall belongs to the room in front of it and is cut with
    /// <see cref="CutDoorwayAlongX"/>): floor, ceiling, west, east and north walls, door frame and wall trims.
    /// </summary>
    public static void BuildRoomSouthDoor(Transform root, float xMin, float xMax, float zMin, float zMax, float doorX)
    {
        var shell = Group("Room", root);
        float x0 = xMin - 0.2f, x1 = xMax + 0.2f, z0 = zMin - 0.2f, z1 = zMax + 0.2f;
        float cx = (x0 + x1) / 2f, cz = (z0 + z1) / 2f;
        var floor = Box("Floor", shell, new Vector3(cx, -0.1f, cz), new Vector3(x1 - x0, 0.2f, z1 - z0), Mat("Casino_Floor"));
        floor.AddComponent<TeleportationArea>().interactionLayers = UnityEngine.XR.Interaction.Toolkit.InteractionLayerMask.GetMask("Teleport"); // only the teleport arc lands here
        Box("Ceiling", shell, new Vector3(cx, RoomHeight + 0.1f, cz), new Vector3(x1 - x0, 0.2f, z1 - z0), Mat("Casino_Ceiling"));
        Box("Wall_West", shell, new Vector3(xMin - 0.1f, RoomHeight / 2f, cz), new Vector3(0.2f, RoomHeight, z1 - z0), Mat("Casino_Wall"));
        Box("Wall_East", shell, new Vector3(xMax + 0.1f, RoomHeight / 2f, cz), new Vector3(0.2f, RoomHeight, z1 - z0), Mat("Casino_Wall"));
        Box("Wall_North", shell, new Vector3(cx, RoomHeight / 2f, zMax + 0.1f), new Vector3(x1 - x0, RoomHeight, 0.2f), Mat("Casino_Wall"));

        var frame = Group("Doorway", root);
        var gold = Mat("Slot_Trim");
        float fz = zMin - 0.1f, gapMin = doorX - DoorWidth / 2f, gapMax = doorX + DoorWidth / 2f;
        float jambT = FrameThickness + 0.01f;
        Box("Jamb_W", frame, new Vector3(gapMin - 0.01f + jambT / 2f, DoorHeight / 2f, fz), new Vector3(jambT, DoorHeight, 0.26f), gold, false);
        Box("Jamb_E", frame, new Vector3(gapMax + 0.01f - jambT / 2f, DoorHeight / 2f, fz), new Vector3(jambT, DoorHeight, 0.26f), gold, false);
        Box("Head", frame, new Vector3(doorX, DoorHeight - (FrameThickness - 0.01f) / 2f, fz), new Vector3(DoorWidth + 0.02f, FrameThickness + 0.01f, 0.26f), gold, false);

        var trims = Group("Wall Trim", root);
        foreach (var p in Profiles)
        {
            TrimRun(trims, p, new Vector3(xMin, 0, zMin), new Vector3(xMin, 0, zMax), Vector3.right);
            TrimRun(trims, p, new Vector3(xMax, 0, zMin), new Vector3(xMax, 0, zMax), Vector3.left);
            TrimRun(trims, p, new Vector3(xMin, 0, zMax), new Vector3(xMax, 0, zMax), Vector3.back);
            if (p.y < DoorHeight)
            {
                TrimRun(trims, p, new Vector3(xMin, 0, zMin), new Vector3(gapMin - 0.01f, 0, zMin), Vector3.forward);
                TrimRun(trims, p, new Vector3(gapMax + 0.01f, 0, zMin), new Vector3(xMax, 0, zMin), Vector3.forward);
            }
            else TrimRun(trims, p, new Vector3(xMin, 0, zMin), new Vector3(xMax, 0, zMin), Vector3.forward);
        }
    }

    /// <summary>Door sign (a copy of the kitchen sign) over a doorway in a wall running along X, read from the -Z side.</summary>
    public static void SouthSideDoorSign(string objectName, string text, float doorX, float wallFaceZ)
    {
        if (GameObject.Find("Casino Decor/" + objectName) != null) return;
        var kitchenSign = GameObject.Find("Casino Decor/Kitchen Sign");
        if (kitchenSign == null || kitchenSign.GetComponent<TMP_Text>() == null) return;
        var sign = Object.Instantiate(kitchenSign, kitchenSign.transform.parent);
        sign.name = objectName;
        sign.transform.position = new Vector3(doorX, DoorSignY, wallFaceZ - 0.04f);
        sign.transform.rotation = Quaternion.identity; // read by someone looking north (+Z)
        var tmp = sign.GetComponent<TMP_Text>();
        tmp.text = text;
        StyleDoorSign(tmp);
        Undo.RegisterCreatedObjectUndo(sign, "Szyld");
    }

    static Transform Duplicate(Transform source, string name)
    {
        var copy = Object.Instantiate(source.gameObject, source.parent);
        copy.name = name;
        Undo.RegisterCreatedObjectUndo(copy, "Drzwi");
        return copy.transform;
    }

    static void SetSpanZ(Transform t, float zMin, float zMax)
    {
        t.position = new Vector3(t.position.x, t.position.y, (zMin + zMax) / 2f);
        t.localScale = new Vector3(t.localScale.x, t.localScale.y, zMax - zMin);
    }

    /// <summary>Floor (teleportable), ceiling, the three outer walls, door frame and wall trims.</summary>
    public static void BuildRoom(Transform root, RoomSpec r)
    {
        var shell = Group("Room", root);
        float x0 = r.xMin - 0.2f, x1 = r.xMax + 0.2f, z0 = r.zMin - 0.2f, z1 = r.zMax + 0.2f;
        float cx = (x0 + x1) / 2f, cz = (z0 + z1) / 2f;

        var floor = Box("Floor", shell, new Vector3(cx, -0.1f, cz), new Vector3(x1 - x0, 0.2f, z1 - z0), Mat("Casino_Floor"));
        floor.AddComponent<TeleportationArea>().interactionLayers = UnityEngine.XR.Interaction.Toolkit.InteractionLayerMask.GetMask("Teleport"); // only the teleport arc lands here
        Box("Ceiling", shell, new Vector3(cx, RoomHeight + 0.1f, cz), new Vector3(x1 - x0, 0.2f, z1 - z0), Mat("Casino_Ceiling"));
        float farX = r.doorOnEast ? r.xMin - 0.1f : r.xMax + 0.1f;
        Box(r.doorOnEast ? "Wall_West" : "Wall_East", shell, new Vector3(farX, RoomHeight / 2f, cz), new Vector3(0.2f, RoomHeight, z1 - z0), Mat("Casino_Wall"));
        Box("Wall_North", shell, new Vector3(cx, RoomHeight / 2f, r.zMax + 0.1f), new Vector3(x1 - x0, RoomHeight, 0.2f), Mat("Casino_Wall"));
        Box("Wall_South", shell, new Vector3(cx, RoomHeight / 2f, r.zMin - 0.1f), new Vector3(x1 - x0, RoomHeight, 0.2f), Mat("Casino_Wall"));

        var frame = Group("Doorway", root);
        var gold = Mat("Slot_Trim");
        float fx = (r.DoorFaceX + r.CasinoFaceX) / 2f;
        // The frame lines the inside of the opening and reaches a little into the wall, so none of its visible
        // faces lies in the same plane as a wall face (that caused z-fighting under the lintel and on the jambs).
        float jambT = FrameThickness + 0.01f;
        Box("Jamb_S", frame, new Vector3(fx, DoorHeight / 2f, r.GapMin - 0.01f + jambT / 2f), new Vector3(0.26f, DoorHeight, jambT), gold, false);
        Box("Jamb_N", frame, new Vector3(fx, DoorHeight / 2f, r.GapMax + 0.01f - jambT / 2f), new Vector3(0.26f, DoorHeight, jambT), gold, false);
        Box("Head", frame, new Vector3(fx, DoorHeight - (FrameThickness - 0.01f) / 2f, r.doorZ),
            new Vector3(0.26f, FrameThickness + 0.01f, DoorWidth + 0.02f), gold, false);

        var trims = Group("Wall Trim", root);
        foreach (var p in Profiles)
        {
            Trim(trims, p, new Vector3(r.xMin, 0, r.zMin), new Vector3(r.xMin, 0, r.zMax), Vector3.right, r, !r.doorOnEast);
            Trim(trims, p, new Vector3(r.xMax, 0, r.zMin), new Vector3(r.xMax, 0, r.zMax), Vector3.left, r, r.doorOnEast);
            Trim(trims, p, new Vector3(r.xMin, 0, r.zMax), new Vector3(r.xMax, 0, r.zMax), Vector3.back, r, false);
            Trim(trims, p, new Vector3(r.xMin, 0, r.zMin), new Vector3(r.xMax, 0, r.zMin), Vector3.forward, r, false);
        }
    }

    struct TrimProfile
    {
        public string name, material; public float thickness, height, y;
        public TrimProfile(string n, float t, float h, float y, string m) { name = n; thickness = t; height = h; this.y = y; material = m; }
    }

    // Same profiles as the casino's Wall Trim.
    static readonly TrimProfile[] Profiles =
    {
        new TrimProfile("Skirting", 0.06f, 0.12f, 0.06f, "Deco_BlackGloss"),
        new TrimProfile("Wainscot", 0.04f, 1.0f, 0.5f, "Deco_DarkWood"),
        new TrimProfile("Rail", 0.07f, 0.05f, 1.02f, "Slot_Trim"),
        new TrimProfile("Crown", 0.10f, 0.14f, 3.93f, "Slot_Trim"),
    };

    static void Trim(Transform parent, TrimProfile p, Vector3 a, Vector3 b, Vector3 inward, RoomSpec r, bool doorWall)
    {
        if (doorWall && p.y < DoorHeight)
        {
            TrimRun(parent, p, a, new Vector3(a.x, 0, r.GapMin - 0.01f), inward);
            TrimRun(parent, p, new Vector3(a.x, 0, r.GapMax + 0.01f), b, inward);
        }
        else TrimRun(parent, p, a, b, inward);
    }

    static void TrimRun(Transform parent, TrimProfile p, Vector3 a, Vector3 b, Vector3 inward)
    {
        Vector3 mid = (a + b) / 2f + inward * (p.thickness / 2f);
        mid.y = p.y;
        float length = Vector3.Distance(a, b);
        bool alongZ = Mathf.Abs(b.z - a.z) > Mathf.Abs(b.x - a.x);
        var scale = alongZ ? new Vector3(p.thickness, p.height, length) : new Vector3(length, p.height, p.thickness);
        Box(p.name, parent, mid, scale, Mat(p.material), false);
    }

    public static void PointLight(Transform parent, Vector3 pos, float range = 9f, float intensity = 6f)
    {
        var go = new GameObject("Ceiling Light");
        go.transform.SetParent(parent, false);
        go.transform.position = pos;
        var l = go.AddComponent<Light>();
        l.type = LightType.Point; l.range = range; l.intensity = intensity;
        l.color = new Color(1f, 0.85f, 0.65f); l.shadows = LightShadows.None;
    }

    /// <summary>Height of the light inside a chandelier copied from the casino (its ring and bulbs hang at 3.6 m).</summary>
    public const float ChandelierLightY = 3.45f;

    /// <summary>
    /// The room light, placed in the chandelier (whose pivot stands on the floor at <paramref name="chandelierFloorPos"/>),
    /// so the light comes from it and not from a spot on the ceiling elsewhere. One light lights a side room.
    /// </summary>
    public static void ChandelierLight(Transform parent, Vector3 chandelierFloorPos, float range = 11f, float intensity = 8f)
    {
        PointLight(parent, chandelierFloorPos + Vector3.up * ChandelierLightY, range, intensity);
        parent.GetChild(parent.childCount - 1).name = "Chandelier Light";
    }

    public static void SpotLight(Transform parent, string name, Vector3 pos, Vector3 target, float angle, float intensity, bool shadows)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.position = pos;
        go.transform.rotation = Quaternion.LookRotation(target - pos);
        var l = go.AddComponent<Light>();
        l.type = LightType.Spot; l.range = 7f; l.spotAngle = angle; l.intensity = intensity;
        l.color = new Color(1f, 0.85f, 0.65f); l.shadows = shadows ? LightShadows.Soft : LightShadows.None;
    }

    /// <summary>Copies of the casino's chandelier and potted plants.</summary>
    public static void CopyDecor(Transform parent, Vector3[] chandeliers, Vector3[] plants)
    {
        var chandelier = GameObject.Find("Casino Decor/Chandeliers/Chandelier");
        if (chandelier != null)
            foreach (var p in chandeliers)
            {
                var copy = Object.Instantiate(chandelier, parent);
                copy.name = "Chandelier";
                copy.transform.position = p;
            }

        var plant = GameObject.Find("Casino Decor/Plants/Potted Plant");
        if (plant != null)
            for (int i = 0; i < plants.Length; i++)
            {
                var copy = Object.Instantiate(plant, parent);
                copy.name = "Potted Plant";
                copy.transform.position = plants[i];
                // Turn about the vertical, keeping the model's own root rotation (the glTF plant is tilted -90 degrees in X).
                copy.transform.rotation = Quaternion.Euler(0f, 67f * i, 0f) * plant.transform.rotation;
                copy.transform.localScale = plant.transform.localScale;
            }
    }

    /// <summary>Height of the door signs: between the door frame (2.3 m, trim up to 2.42 m) and the crown moulding (3.86 m).</summary>
    public const float DoorSignY = 2.8f;

    /// <summary>Size of the text over a doorway (kitchen, wheel of fortune, poker, blackjack).</summary>
    public static void StyleDoorSign(TMP_Text tmp)
    {
        tmp.fontSize = 3.2f;
        tmp.enableAutoSizing = false;
        tmp.rectTransform.sizeDelta = new Vector2(3.0f, 0.45f);
        tmp.textWrappingMode = TextWrappingModes.NoWrap;
    }

    /// <summary>The casino staff (barman, croupiers) wear the same white shirt, black vest and red bow tie.</summary>
    public static Look StaffLook => new Look(new Color(0.9f, 0.72f, 0.6f), new Color(0.18f, 0.11f, 0.06f),
        new Color(0.95f, 0.95f, 0.93f), new Color(0.08f, 0.08f, 0.1f), new Color(0.05f, 0.05f, 0.05f), bartender: true);

    /// <summary>Sign above the doorway on the casino side, styled like the kitchen sign.</summary>
    public static void DoorSign(RoomSpec r, string objectName, string text)
    {
        if (GameObject.Find("Casino Decor/" + objectName) != null) return;
        var kitchenSign = GameObject.Find("Casino Decor/Kitchen Sign");
        if (kitchenSign == null || kitchenSign.GetComponent<TMP_Text>() == null) return;
        var sign = Object.Instantiate(kitchenSign, kitchenSign.transform.parent);
        sign.name = objectName;
        sign.transform.position = new Vector3(r.CasinoFaceX + (r.doorOnEast ? 0.04f : -0.04f), DoorSignY, r.doorZ);
        sign.transform.rotation = Quaternion.Euler(0f, r.doorOnEast ? -90f : 90f, 0f); // readable from inside the casino
        var tmp = sign.GetComponent<TMP_Text>();
        tmp.text = text;
        StyleDoorSign(tmp);
        tmp.textWrappingMode = TextWrappingModes.NoWrap;
        Undo.RegisterCreatedObjectUndo(sign, "Szyld");
    }

    /// <summary>Copy of the push button prefab (poke + ray interaction), wired to <paramref name="action"/>.</summary>
    public static PressButton Button(Transform parent, string name, Vector3 localPos, float scale, Material capMaterial, UnityAction action)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Casino/Prefabs/SlotSpinButton.prefab");
        if (prefab == null) { Debug.LogWarning("[Casino] Brak prefabu przycisku SlotSpinButton."); return null; }
        var go = Object.Instantiate(prefab, parent);
        go.name = name;
        go.transform.localPosition = localPos;
        go.transform.localRotation = Quaternion.identity;
        go.transform.localScale = Vector3.one * scale;
        Object.DestroyImmediate(go.GetComponent<SlotMachineButton>());
        var cap = go.transform.Find("Cap");
        if (cap != null && capMaterial != null) cap.GetComponent<Renderer>().sharedMaterial = capMaterial;

        var press = go.AddComponent<PressButton>();
        var so = new SerializedObject(press);
        so.FindProperty("buttonCap").objectReferenceValue = cap;
        so.ApplyModifiedPropertiesWithoutUndo();
        if (press.onPressed == null) press.onPressed = new UnityEvent();
        if (action != null) UnityEventTools.AddPersistentListener(press.onPressed, action); // null: caller wires it
        return press;
    }

    // ---------------------------------------------------------------- panels

    /// <summary>Transparent dark material for info panels, so they do not block the view.</summary>
    public static Material GlassMaterial() => GlassMaterial(false);

    /// <summary>
    /// <paramref name="dense"/>: a darker glass for text-heavy panels (rules, hand summary), so labels behind
    /// them in the room do not show through the text.
    /// </summary>
    public static Material GlassMaterial(bool dense)
    {
        string path = MaterialsFolder + (dense ? "/Panel_Glass_Dense.mat" : "/Panel_Glass.mat");
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m != null) return m;
        m = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
        m.SetFloat("_Surface", 1f);
        m.SetFloat("_Blend", 0f);
        m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
        m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
        m.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
        m.SetFloat("_ZWrite", 0f);
        m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        m.SetOverrideTag("RenderType", "Transparent");
        // Same queue as TextMeshPro, so panels and world-space labels are sorted by distance:
        // a name tag behind a panel is drawn first and does not show through the glass.
        m.renderQueue = (int)RenderQueue.Transparent;
        m.SetColor("_BaseColor", new Color(0.02f, 0.02f, 0.04f, dense ? 0.85f : 0.42f));
        AssetDatabase.CreateAsset(m, path);
        return m;
    }

    /// <summary>Gives an existing Background-quad + label panel the transparent look.</summary>
    public static void MakeGlass(Transform panel)
    {
        var bg = panel.Find("Background");
        if (bg != null)
        {
            var r = bg.GetComponent<Renderer>();
            Undo.RecordObject(r, "Przezroczyste tło");
            r.sharedMaterial = GlassMaterial();
        }
        foreach (var label in panel.GetComponentsInChildren<TMP_Text>(true))
        {
            Undo.RecordObject(label.transform, "Przezroczyste tło");
            var p = label.transform.localPosition;
            label.transform.localPosition = new Vector3(p.x, p.y, Mathf.Min(p.z, -0.003f)); // in front of the glass
        }
    }

    /// <summary>Finds or creates a root-level <see cref="FloatingPanel"/> with a glass background.</summary>
    public static FloatingPanel Panel(string name, Vector2 size, float distance, float heightOffset, bool closeWithX,
                                      TextAlignmentOptions align, float maxFont)
    {
        var existing = GameObject.Find(name);
        if (existing != null && existing.GetComponent<FloatingPanel>() != null) return existing.GetComponent<FloatingPanel>();

        var root = new GameObject(name);
        Undo.RegisterCreatedObjectUndo(root, "Panel");
        var bg = GameObject.CreatePrimitive(PrimitiveType.Quad);
        bg.name = "Background";
        Object.DestroyImmediate(bg.GetComponent<Collider>());
        bg.transform.SetParent(root.transform, false);
        bg.transform.localScale = new Vector3(size.x, size.y, 1f);
        bg.GetComponent<Renderer>().sharedMaterial = GlassMaterial(closeWithX); // text-heavy closable panels get the denser glass
        bg.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;

        var label = Text("Label", root.transform, new Vector3(0f, 0f, -0.003f), Quaternion.identity, size - new Vector2(0.04f, 0.03f),
                         maxFont, Color.white, align, "");
        label.enableAutoSizing = true;
        label.fontSizeMin = 0.03f;

        var panel = root.AddComponent<FloatingPanel>();
        var so = new SerializedObject(panel);
        so.FindProperty("label").objectReferenceValue = label;
        so.FindProperty("distance").floatValue = distance;
        so.FindProperty("heightOffset").floatValue = heightOffset;
        so.FindProperty("closable").boolValue = closeWithX;
        so.ApplyModifiedPropertiesWithoutUndo();
        return panel;
    }

    /// <summary>The short pop-up used for wins and messages.</summary>
    public static FloatingPanel InfoPopup() =>
        Panel("Info Popup", new Vector2(0.42f, 0.17f), 0.85f, -0.08f, false, TextAlignmentOptions.Center, 0.6f);

    /// <summary>The larger panel for game rules, closed with any controller button.</summary>
    public static FloatingPanel RulesPanel() =>
        Panel("Rules Panel", new Vector2(0.8f, 0.66f), 0.9f, -0.05f, true, TextAlignmentOptions.TopLeft, 0.5f);

    /// <summary>Panel for the poker end-of-hand summary, closed with any controller button or after a timeout.</summary>
    public static FloatingPanel ResultPanel() =>
        Panel("Result Panel", new Vector2(0.78f, 0.62f), 0.9f, -0.05f, true, TextAlignmentOptions.TopLeft, 0.42f);

    /// <summary>Result of a craps roll: close to the eyes, large text, hides by itself or with any button.</summary>
    public static FloatingPanel CrapsResultPanel() =>
        Panel("Craps Result Panel", new Vector2(0.72f, 0.4f), 0.65f, -0.02f, true, TextAlignmentOptions.Center, 0.45f);

    /// <summary>Wall-mounted glass board with a thin gold frame and a text label.</summary>
    public static TMP_Text WallBoard(string name, Transform parent, Vector3 localCenter, Vector2 size, string title)
    {
        var board = Group(name, parent);
        board.localPosition = localCenter;
        var gold = Mat("Slot_Trim");
        float t = 0.03f, z = -0.08f; // in front of the wall rail (it sticks out 7 cm)
        Box("Frame_Top", board, new Vector3(0f, size.y / 2f, z), new Vector3(size.x + t, t, 0.03f), gold, false, true);
        Box("Frame_Bottom", board, new Vector3(0f, -size.y / 2f, z), new Vector3(size.x + t, t, 0.03f), gold, false, true);
        Box("Frame_Left", board, new Vector3(-size.x / 2f, 0f, z), new Vector3(t, size.y, 0.03f), gold, false, true);
        Box("Frame_Right", board, new Vector3(size.x / 2f, 0f, z), new Vector3(t, size.y, 0.03f), gold, false, true);
        var bg = GameObject.CreatePrimitive(PrimitiveType.Quad);
        bg.name = "Background";
        Object.DestroyImmediate(bg.GetComponent<Collider>());
        bg.transform.SetParent(board, false);
        bg.transform.localPosition = new Vector3(0f, 0f, -0.085f);
        bg.transform.localScale = new Vector3(size.x, size.y, 1f);
        bg.GetComponent<Renderer>().sharedMaterial = GlassMaterial();
        var label = Text("Label", board, new Vector3(0f, 0f, -0.09f), Quaternion.identity, size - new Vector2(0.16f, 0.12f),
                         0.9f, Color.white, TextAlignmentOptions.TopLeft, title);
        label.enableAutoSizing = true;
        label.fontSizeMin = 0.2f;
        return label;
    }

    // ---------------------------------------------------------------- people

    public const string PeopleMaterials = "Assets/Casino/Materials/People";

    /// <summary>Colours of a simple person.</summary>
    public struct Look
    {
        public Color skin, hair, shirt, pants, shoes;
        public bool bartender; // white shirt with a black vest and a red bow tie

        public Look(Color skin, Color hair, Color shirt, Color pants, Color shoes, bool bartender = false)
        {
            this.skin = skin; this.hair = hair; this.shirt = shirt; this.pants = pants; this.shoes = shoes; this.bartender = bartender;
        }
    }

    /// <summary>
    /// A plain low-poly person built from primitives, facing local +Z with the feet at y = 0.
    /// Seated people sit on a 0.48 m high seat centred on the origin, with the hands resting forward on a table.
    /// The head is a separate "Head" transform so <see cref="NpcIdle"/> can turn it.
    /// </summary>
    public static Transform Person(Transform parent, string name, Vector3 localPos, Quaternion localRot, Look look, bool seated)
    {
        var root = Group(name, parent);
        root.localPosition = localPos;
        root.localRotation = localRot;

        Material M(Color c, float smooth = 0.3f) =>
            ColorMaterial(PeopleMaterials, "Person_" + ColorUtility.ToHtmlStringRGB(c), c, smooth);
        var skin = M(look.skin, 0.35f);
        var shirt = M(look.shirt);
        var pants = M(look.pants);
        var shoes = M(look.shoes, 0.6f);
        var dark = M(new Color(0.08f, 0.06f, 0.06f), 0.6f);

        float torsoY, headY, z = seated ? -0.02f : 0f;
        foreach (float s in new[] { -1f, 1f })
        {
            if (seated)
            {
                Part("Thigh", root, PrimitiveType.Capsule, new Vector3(s * 0.1f, 0.55f, 0.15f), Quaternion.Euler(90f, 0f, 0f), new Vector3(0.15f, 0.22f, 0.15f), pants);
                Part("Shin", root, PrimitiveType.Capsule, new Vector3(s * 0.1f, 0.29f, 0.36f), Quaternion.identity, new Vector3(0.13f, 0.25f, 0.13f), pants);
                Part("Shoe", root, PrimitiveType.Cube, new Vector3(s * 0.1f, 0.04f, 0.42f), Quaternion.identity, new Vector3(0.12f, 0.08f, 0.26f), shoes);
                SeatedArm(root, s, shirt, skin);
            }
            else
            {
                Part("Leg", root, PrimitiveType.Capsule, new Vector3(s * 0.1f, 0.45f, 0f), Quaternion.identity, new Vector3(0.15f, 0.42f, 0.15f), pants);
                Part("Shoe", root, PrimitiveType.Cube, new Vector3(s * 0.1f, 0.04f, 0.04f), Quaternion.identity, new Vector3(0.12f, 0.08f, 0.26f), shoes);
                Part("Arm", root, PrimitiveType.Capsule, new Vector3(s * 0.25f, 1.15f, 0f), Quaternion.Euler(0f, 0f, s * 6f), new Vector3(0.1f, 0.3f, 0.1f), shirt);
                Part("Hand", root, PrimitiveType.Sphere, new Vector3(s * 0.28f, 0.84f, 0f), Quaternion.identity, Vector3.one * 0.09f, skin);
            }
        }

        if (seated)
        {
            Part("Hips", root, PrimitiveType.Cube, new Vector3(0f, 0.56f, z), Quaternion.identity, new Vector3(0.34f, 0.14f, 0.24f), pants);
            torsoY = 0.88f; headY = 1.33f;
        }
        else
        {
            Part("Hips", root, PrimitiveType.Cube, new Vector3(0f, 0.88f, z), Quaternion.identity, new Vector3(0.34f, 0.16f, 0.2f), pants);
            torsoY = 1.2f; headY = 1.65f;
        }
        Part("Torso", root, PrimitiveType.Capsule, new Vector3(0f, torsoY, z), Quaternion.identity, new Vector3(0.38f, 0.3f, 0.23f), shirt);
        Part("Neck", root, PrimitiveType.Cylinder, new Vector3(0f, torsoY + 0.32f, z), Quaternion.identity, new Vector3(0.1f, 0.05f, 0.1f), skin);
        if (look.bartender)
        {
            Part("Vest", root, PrimitiveType.Cube, new Vector3(0f, torsoY, z + 0.05f), Quaternion.identity, new Vector3(0.31f, 0.42f, 0.15f), M(new Color(0.06f, 0.06f, 0.07f), 0.5f));
            Part("Bow Tie", root, PrimitiveType.Cube, new Vector3(0f, torsoY + 0.27f, z + 0.115f), Quaternion.identity, new Vector3(0.08f, 0.035f, 0.02f), M(new Color(0.7f, 0.05f, 0.08f), 0.5f));
        }

        var head = Group("Head", root);
        head.localPosition = new Vector3(0f, headY, z);
        Part("Skull", head, PrimitiveType.Sphere, Vector3.zero, Quaternion.identity, new Vector3(0.2f, 0.24f, 0.22f), skin);
        Part("Hair", head, PrimitiveType.Sphere, new Vector3(0f, 0.05f, -0.03f), Quaternion.identity, new Vector3(0.215f, 0.17f, 0.215f), M(look.hair, 0.2f));
        Part("Nose", head, PrimitiveType.Sphere, new Vector3(0f, -0.01f, 0.11f), Quaternion.identity, new Vector3(0.03f, 0.045f, 0.035f), skin);
        Part("Mouth", head, PrimitiveType.Cube, new Vector3(0f, -0.062f, 0.098f), Quaternion.identity, new Vector3(0.05f, 0.008f, 0.01f), M(new Color(0.45f, 0.12f, 0.12f)));
        foreach (float s in new[] { -1f, 1f })
            Part("Eye", head, PrimitiveType.Sphere, new Vector3(s * 0.045f, 0.02f, 0.094f), Quaternion.identity, Vector3.one * 0.028f, dark);

        var idle = root.gameObject.AddComponent<NpcIdle>();
        var so = new SerializedObject(idle);
        so.FindProperty("head").objectReferenceValue = head;
        so.ApplyModifiedPropertiesWithoutUndo();
        return root;
    }

    // Seated arm joints (person space): the shoulder at the side of the torso, the elbow in front of the chest,
    // the hand resting on the table. Each limb is a capsule spanning two joints, so the arm stays in one piece.
    static readonly Vector3 Shoulder = new Vector3(0.2f, 1.1f, -0.02f), Elbow = new Vector3(0.25f, 0.88f, 0.1f), HandRest = new Vector3(0.18f, 0.84f, 0.36f);

    static void SeatedArm(Transform root, float side, Material shirt, Material skin)
    {
        Vector3 Mirror(Vector3 p) => new Vector3(p.x * side, p.y, p.z);
        Limb("Upper Arm", root, Mirror(Shoulder), Mirror(Elbow), 0.05f, shirt);
        Limb("Forearm", root, Mirror(Elbow), Mirror(Vector3.MoveTowards(HandRest, Elbow, 0.045f)), 0.045f, shirt); // cuff ends inside the hand
        Part("Hand", root, PrimitiveType.Sphere, Mirror(HandRest), Quaternion.identity, Vector3.one * 0.085f, skin);
    }

    /// <summary>A capsule from joint <paramref name="a"/> to joint <paramref name="b"/> (local space), rounded over both joints.</summary>
    static GameObject Limb(string name, Transform parent, Vector3 a, Vector3 b, float radius, Material mat)
    {
        Vector3 d = b - a;
        return Part(name, parent, PrimitiveType.Capsule, (a + b) / 2f, Quaternion.FromToRotation(Vector3.up, d),
                    new Vector3(radius * 2f, d.magnitude / 2f + radius, radius * 2f), mat);
    }

    /// <summary>
    /// Rebuilds the arms of seated people already in the scene (built before the arms were joined).
    /// Returns how many people were fixed.
    /// </summary>
    public static int FixSeatedArms()
    {
        int fixedCount = 0;
        foreach (var idle in Object.FindObjectsByType<NpcIdle>(FindObjectsInactive.Include))
        {
            var root = idle.transform;
            if (root.Find("Thigh") == null) continue; // standing
            Material shirt = null, skin = null;
            var old = new List<GameObject>();
            foreach (Transform c in root)
            {
                if (c.name == "Upper Arm" || c.name == "Forearm") { shirt = c.GetComponent<Renderer>().sharedMaterial; old.Add(c.gameObject); }
                else if (c.name == "Hand") { skin = c.GetComponent<Renderer>().sharedMaterial; old.Add(c.gameObject); }
            }
            if (shirt == null || skin == null) continue;
            foreach (var go in old) Undo.DestroyObjectImmediate(go);
            foreach (float s in new[] { -1f, 1f })
            {
                SeatedArm(root, s, shirt, skin);
            }
            foreach (Transform c in root)
                if (c.name == "Upper Arm" || c.name == "Forearm" || c.name == "Hand") Undo.RegisterCreatedObjectUndo(c.gameObject, "Ręce postaci");
            fixedCount++;
        }
        return fixedCount;
    }

    static GameObject Part(string name, Transform parent, PrimitiveType type, Vector3 pos, Quaternion rot, Vector3 scale, Material mat)
    {
        var go = GameObject.CreatePrimitive(type);
        go.name = name;
        Object.DestroyImmediate(go.GetComponent<Collider>());
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localRotation = rot;
        go.transform.localScale = scale;
        go.GetComponent<Renderer>().sharedMaterial = mat;
        return go;
    }

    // ---------------------------------------------------------------- primitives

    public static Transform Group(string name, Transform parent)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        return go.transform;
    }

    /// <summary>Cube; <paramref name="pos"/> is world space unless <paramref name="local"/>. Static unless under a moving part.</summary>
    public static GameObject Box(string name, Transform parent, Vector3 pos, Vector3 scale, Material mat, bool collider = true, bool local = false, bool isStatic = true)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        go.transform.SetParent(parent, false);
        if (local) go.transform.localPosition = pos; else go.transform.position = pos;
        go.transform.localScale = scale;
        go.GetComponent<Renderer>().sharedMaterial = mat;
        if (!collider) Object.DestroyImmediate(go.GetComponent<Collider>());
        go.isStatic = isStatic;
        return go;
    }

    public static GameObject Cylinder(string name, Transform parent, Vector3 localPos, Quaternion localRot, Vector3 scale, Material mat, bool isStatic = false)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localRotation = localRot;
        go.transform.localScale = scale;
        go.GetComponent<Renderer>().sharedMaterial = mat;
        Object.DestroyImmediate(go.GetComponent<Collider>());
        go.isStatic = isStatic;
        return go;
    }

    public static GameObject Sphere(string name, Transform parent, Vector3 localPos, Vector3 scale, Material mat)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localScale = scale;
        go.GetComponent<Renderer>().sharedMaterial = mat;
        Object.DestroyImmediate(go.GetComponent<Collider>());
        return go;
    }

    public static TextMeshPro Text(string name, Transform parent, Vector3 localPos, Quaternion localRot, Vector2 size,
                                   float fontSize, Color color, TextAlignmentOptions align, string text, TMP_FontAsset font = null)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var tmp = go.AddComponent<TextMeshPro>();
        tmp.font = font != null ? font : AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath);
        tmp.rectTransform.sizeDelta = size;
        // Set the anchored position itself: a RectTransform moved through transform.localPosition can be
        // saved with a stale anchored position (x/y back at 0) if it was not refreshed before saving.
        tmp.rectTransform.anchoredPosition3D = localPos;
        go.transform.localRotation = localRot;
        tmp.text = text;
        tmp.fontSize = tmp.fontSizeMax = fontSize;
        tmp.color = color;
        tmp.alignment = align;
        tmp.textWrappingMode = TextWrappingModes.Normal;
        return tmp;
    }

    public static Material Mat(string name)
    {
        var m = AssetDatabase.LoadAssetAtPath<Material>(MaterialsFolder + "/" + name + ".mat");
        if (m == null) Debug.LogWarning("[Casino] Brak materiału " + name);
        return m;
    }

    /// <summary>Loads or creates a URP Lit material asset with a plain colour.</summary>
    public static Material ColorMaterial(string folder, string name, Color color, float smoothness = 0.5f)
    {
        EnsureFolder(folder);
        string path = folder + "/" + name + ".mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat != null) return mat;
        mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        mat.SetColor("_BaseColor", color);
        mat.SetFloat("_Smoothness", smoothness);
        AssetDatabase.CreateAsset(mat, path);
        return mat;
    }

    public static Mesh SaveMesh(Mesh mesh, string folder, string name)
    {
        EnsureFolder(folder);
        string path = folder + "/" + name + ".asset";
        var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (existing != null)
        {
            existing.Clear();
            EditorUtility.CopySerialized(mesh, existing);
            existing.name = name;
            EditorUtility.SetDirty(existing);
            return existing;
        }
        mesh.name = name;
        AssetDatabase.CreateAsset(mesh, path);
        return mesh;
    }

    public static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        int slash = path.LastIndexOf('/');
        EnsureFolder(path.Substring(0, slash));
        AssetDatabase.CreateFolder(path.Substring(0, slash), path.Substring(slash + 1));
    }
}
