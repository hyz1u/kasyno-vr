using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using static CasinoBuild;

/// <summary>
/// Red carpet from the kitchen door that branches to the wheel of fortune room (west) and the poker room (east)
/// and runs on north to the plinko console.
/// Gold edging runs only along the outer edges, so the junction reads as one carpet.
/// </summary>
static class CarpetBuilder
{
    // Strips (x0, x1, z0, z1). Doorways: kitchen x -0.7..0.7 at z -8, wheel room z -2.7..-1.3 at x -8.1,
    // poker room z -3.45..-2.05 at x 8.1.
    const float MainHalf = 0.9f, MainTop = -1.3f, Kitchen = -8.0f;
    const float WestZ0 = -2.7f, WestZ1 = -1.3f, WestEnd = -8.2f;
    const float EastZ0 = -3.45f, EastZ1 = -2.05f, EastEnd = 8.2f, PokerEnd = 10.6f;
    const float BlackjackDoor = 17.3f, BlackjackEnd = 19.9f; // middle of the poker room's east wall, end in the blackjack room
    const float BorderW = 0.06f, BorderOut = 0.02f; // edging straddles the edge, 2 cm outside
    const float PlinkoGap = 0.2f; // the carpet ends this far in front of the plinko console
    const float BaccaratDoor = 26.5f, BaccaratEnd = 29.0f; // middle of the blackjack room's east wall, end in the baccarat room
    const float WheelEnd = -13.6f;  // the runner stops in front of the wheel's pedestal
    const float CrapsGap = 1.7f;    // the craps branch ends this far in front of the table centre (before the player)
    const float RacingEnd = 10.2f;  // the racing room branch ends a little before the console

    [MenuItem("Casino/Połącz dywan z pokojami (poker, koło fortuny, blackjack)")]
    static void Build()
    {
        Undo.IncrementCurrentGroup();
        int group = Undo.GetCurrentGroup();
        var carpet = BuildCarpet();
        Undo.CollapseUndoOperations(group);
        Undo.SetCurrentGroupName("Połącz dywan");
        if (carpet == null) return;
        EditorSceneManager.MarkSceneDirty(carpet.gameObject.scene);
        Debug.Log("[Casino] Dywan prowadzi teraz od kuchni do pokoju z kołem fortuny, do pokoju z pokerem i dalej do blackjacka. Zapisz scenę.", carpet);
    }

    /// <summary>Lays the carpet (no undo group of its own, so room builders can call it inside theirs).</summary>
    internal static Transform BuildCarpet()
    {
        var decor = GameObject.Find("Casino Decor");
        if (decor == null) return null;
        var old = GameObject.Find("Casino Decor/Carpet Runner");
        if (old != null) Undo.DestroyObjectImmediate(old);
        var carpet = Group("Carpet Runner", decor.transform);
        Undo.RegisterCreatedObjectUndo(carpet.gameObject, "Dywan");

        var runner = Mat("Deco_Runner");
        var gold = Mat("Slot_Trim");
        // With the plinko built, the main strip runs on north to just in front of its console.
        float top = MainTop;
        var pedestal = GameObject.Find("Plinko/Console/Pedestal");
        if (pedestal != null) top = Mathf.Max(MainTop, pedestal.GetComponent<Renderer>().bounds.min.z - PlinkoGap);
        Strip(carpet, "Runner_Main", -MainHalf, MainHalf, Kitchen, top, runner);
        Strip(carpet, "Runner_West", WestEnd, -MainHalf, WestZ0, WestZ1, runner);
        Strip(carpet, "Runner_East", MainHalf, EastEnd, EastZ0, EastZ1, runner);

        float o = BorderOut - BorderW / 2f; // edge-to-border-centre offset (outwards)
        // At the inner corners the branch edging runs on to the inner side of the main strip's edging,
        // and the main edging stops at the branch edging's outer side, so the two meet without a gap or overlap.
        // At the outer corners of the end the end edging covers the corner and the sides stop under its inner side.
        float sideTop = top + BorderOut - BorderW;
        bool longMain = top > WestZ1 + 0.01f;
        // West side of the main strip: below the west branch, and above it when the strip runs on to the plinko.
        BorderZ(carpet, -MainHalf - o, Kitchen, WestZ0 - BorderOut, gold);
        if (longMain) BorderZ(carpet, -MainHalf - o, WestZ1 + BorderOut, sideTop, gold);
        // East side: below and above the east branch.
        BorderZ(carpet, MainHalf + o, Kitchen, EastZ0 - BorderOut, gold);
        // With the racing room built, a second branch runs east to its door, left of the bar.
        var racingRoom = GameObject.Find(RacingRoomBuilder.RootName);
        float raceZ0 = RacingRoomBuilder.Room.doorZ - DoorWidth / 2f, raceZ1 = RacingRoomBuilder.Room.doorZ + DoorWidth / 2f;
        if (racingRoom != null && sideTop > raceZ1)
        {
            BorderZ(carpet, MainHalf + o, EastZ1 + BorderOut, raceZ0 - BorderOut, gold);
            BorderZ(carpet, MainHalf + o, raceZ1 + BorderOut, sideTop, gold);
            Strip(carpet, "Runner_Racing", MainHalf, EastEnd, raceZ0, raceZ1, runner);
            BorderX(carpet, raceZ0 - o, MainHalf + BorderOut - BorderW, EastEnd, gold);
            BorderX(carpet, raceZ1 + o, MainHalf + BorderOut - BorderW, EastEnd, gold);
            var racingDecor = racingRoom.transform.Find("Decor");
            if (racingDecor != null)
            {
                var oldRc = racingDecor.Find("Carpet Runner");
                if (oldRc != null) Undo.DestroyObjectImmediate(oldRc.gameObject);
                var rc = Group("Carpet Runner", racingDecor);
                Undo.RegisterCreatedObjectUndo(rc.gameObject, "Dywan");
                Strip(rc, "Runner", EastEnd, RacingEnd, raceZ0, raceZ1, runner);
                BorderX(rc, raceZ0 - o, EastEnd, RacingEnd + BorderOut, gold);
                BorderX(rc, raceZ1 + o, EastEnd, RacingEnd + BorderOut, gold);
                BorderZ(rc, RacingEnd + o, raceZ0 - BorderOut, raceZ1 + BorderOut, gold);
            }
        }
        else BorderZ(carpet, MainHalf + o, EastZ1 + BorderOut, sideTop, gold);
        // End of the main strip; without the plinko it is also the top edge of the west branch.
        if (longMain)
        {
            BorderX(carpet, top + o, -MainHalf - BorderOut, MainHalf + BorderOut, gold);
            BorderX(carpet, WestZ1 + o, WestEnd, -MainHalf - BorderOut + BorderW, gold);
        }
        else BorderX(carpet, top + o, WestEnd, MainHalf + BorderOut, gold);
        BorderX(carpet, WestZ0 - o, WestEnd, -MainHalf - BorderOut + BorderW, gold);
        BorderX(carpet, EastZ1 + o, MainHalf + BorderOut - BorderW, EastEnd, gold);
        BorderX(carpet, EastZ0 - o, MainHalf + BorderOut - BorderW, EastEnd, gold);

        // Into the poker room, between the two tables; with the blackjack room built, on through its doorway.
        var pokerDecor = GameObject.Find("Poker Room/Decor");
        var blackjackRoom = GameObject.Find(BlackjackRoomBuilder.RootName);
        if (pokerDecor != null)
        {
            var oldPoker = pokerDecor.transform.Find("Carpet Runner");
            if (oldPoker != null) Undo.DestroyObjectImmediate(oldPoker.gameObject);
            var pc = Group("Carpet Runner", pokerDecor.transform);
            Undo.RegisterCreatedObjectUndo(pc.gameObject, "Dywan");
            bool through = blackjackRoom != null;
            float end = through ? BlackjackDoor : PokerEnd;
            Strip(pc, "Runner", EastEnd, end, EastZ0, EastZ1, runner);
            BorderX(pc, EastZ1 + o, EastEnd, end + (through ? 0f : BorderOut), gold);
            BorderX(pc, EastZ0 - o, EastEnd, end + (through ? 0f : BorderOut), gold);
            if (!through) BorderZ(pc, PokerEnd + o, EastZ0 - BorderOut, EastZ1 + BorderOut, gold);
        }
        // Through the blackjack room, between its tables; with the baccarat room built, on through its doorway.
        var blackjackDecor = blackjackRoom != null ? blackjackRoom.transform.Find("Decor") : null;
        var baccaratRoom = GameObject.Find(BaccaratRoomBuilder.RootName);
        if (pokerDecor != null && blackjackDecor != null)
        {
            var oldBj = blackjackDecor.Find("Carpet Runner");
            if (oldBj != null) Undo.DestroyObjectImmediate(oldBj.gameObject);
            var bc = Group("Carpet Runner", blackjackDecor);
            Undo.RegisterCreatedObjectUndo(bc.gameObject, "Dywan");
            bool through = baccaratRoom != null;
            float end = through ? BaccaratDoor : BlackjackEnd;
            Strip(bc, "Runner", BlackjackDoor, end, EastZ0, EastZ1, runner);
            BorderX(bc, EastZ1 + o, BlackjackDoor, end + (through ? 0f : BorderOut), gold);
            BorderX(bc, EastZ0 - o, BlackjackDoor, end + (through ? 0f : BorderOut), gold);
            if (!through) BorderZ(bc, BlackjackEnd + o, EastZ0 - BorderOut, EastZ1 + BorderOut, gold);
        }
        var baccaratDecor = baccaratRoom != null ? baccaratRoom.transform.Find("Decor") : null;
        if (blackjackDecor != null && baccaratDecor != null)
        {
            var oldBc = baccaratDecor.Find("Carpet Runner");
            if (oldBc != null) Undo.DestroyObjectImmediate(oldBc.gameObject);
            var cc = Group("Carpet Runner", baccaratDecor);
            Undo.RegisterCreatedObjectUndo(cc.gameObject, "Dywan");
            Strip(cc, "Runner", BaccaratDoor, BaccaratEnd, EastZ0, EastZ1, runner);
            BorderX(cc, EastZ1 + o, BaccaratDoor, BaccaratEnd + BorderOut, gold);
            BorderX(cc, EastZ0 - o, BaccaratDoor, BaccaratEnd + BorderOut, gold);
            BorderZ(cc, BaccaratEnd + o, EastZ0 - BorderOut, EastZ1 + BorderOut, gold);
        }

        // Into the wheel of fortune room up to the wheel; with the craps room built, a branch north to its table.
        var wheelDecor = GameObject.Find("Wheel Room/Decor");
        if (wheelDecor != null)
        {
            var oldWheel = wheelDecor.transform.Find("Carpet Runner");
            if (oldWheel != null) Undo.DestroyObjectImmediate(oldWheel.gameObject);
            var wc = Group("Carpet Runner", wheelDecor.transform);
            Undo.RegisterCreatedObjectUndo(wc.gameObject, "Dywan");
            Strip(wc, "Runner", WheelEnd, WestEnd, WestZ0, WestZ1, runner);
            BorderX(wc, WestZ0 - o, WheelEnd - BorderOut, WestEnd, gold);
            BorderZ(wc, WheelEnd - o, WestZ0 - BorderOut, WestZ1 + BorderOut, gold);
            if (GameObject.Find(CrapsRoomBuilder.RootName) == null) BorderX(wc, WestZ1 + o, WheelEnd - BorderOut, WestEnd, gold);
            else
            {
                float bx0 = CrapsRoomBuilder.DoorX - 0.7f, bx1 = CrapsRoomBuilder.DoorX + 0.7f;
                float end = CrapsRoomBuilder.TablePos.z - CrapsGap;
                float branchTop = end + BorderOut - BorderW;
                Strip(wc, "Runner_Craps", bx0, bx1, WestZ1, end, runner);
                BorderX(wc, WestZ1 + o, bx1 + BorderOut - BorderW, WestEnd, gold);
                BorderX(wc, WestZ1 + o, WheelEnd - BorderOut, bx0 - BorderOut + BorderW, gold);
                BorderZ(wc, bx0 - o, WestZ1 + BorderOut, branchTop, gold);
                BorderZ(wc, bx1 + o, WestZ1 + BorderOut, branchTop, gold);
                BorderX(wc, end + o, bx0 - BorderOut, bx1 + BorderOut, gold);
            }
        }
        return carpet;
    }

    static void Strip(Transform parent, string name, float x0, float x1, float z0, float z1, Material mat) =>
        Box(name, parent, new Vector3((x0 + x1) / 2f, 0f, (z0 + z1) / 2f), new Vector3(x1 - x0, 0.01f, z1 - z0), mat, false);

    // Edging running along X at height 1 cm above the runner (no face shared with it).
    static void BorderX(Transform parent, float z, float x0, float x1, Material mat) =>
        Box("Border", parent, new Vector3((x0 + x1) / 2f, 0.01f, z), new Vector3(Mathf.Abs(x1 - x0), 0.01f, BorderW), mat, false);

    static void BorderZ(Transform parent, float x, float z0, float z1, Material mat) =>
        Box("Border", parent, new Vector3(x, 0.01f, (z0 + z1) / 2f), new Vector3(BorderW, 0.01f, Mathf.Abs(z1 - z0)), mat, false);
}
