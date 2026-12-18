using System;
using System.IO;
using System.Linq;
using UnityEngine;

/// <summary>
/// Save slots for the casino: the wallet (dollars and tokens) and where the player stands, as JSON files in
/// <see cref="Application.persistentDataPath"/>/saves (on Windows: %USERPROFILE%\AppData\LocalLow\&lt;company&gt;\&lt;product&gt;).
/// Movement settings and "rules already seen" belong to the player and stay outside the slots.
/// </summary>
public static class SaveSystem
{
    public const int SlotCount = 3;
    const int Version = 1;

    [Serializable]
    public class SaveData
    {
        public int version;
        public string savedAt;   // local time, "yyyy-MM-dd HH:mm"
        public int money;
        public int tokens;
        public float x, y, z;    // the player's feet
        public float yaw;        // where the player looks
        public string place;     // room name, for the slot list
    }

    static string Folder => Path.Combine(Application.persistentDataPath, "saves");
    public static string SlotPath(int slot) => Path.Combine(Folder, "slot" + slot + ".json");

    public static bool Exists(int slot) => File.Exists(SlotPath(slot));

    /// <summary>The slot's data, or null when it is empty or unreadable.</summary>
    public static SaveData Read(int slot)
    {
        try
        {
            if (!Exists(slot)) return null;
            var data = JsonUtility.FromJson<SaveData>(File.ReadAllText(SlotPath(slot)));
            return data != null && data.version >= 1 ? data : null;
        }
        catch (Exception e)
        {
            Debug.LogWarning("[Casino] Nie można odczytać zapisu " + slot + ": " + e.Message);
            return null;
        }
    }

    public static bool Write(int slot, Vector3 feet, float yaw)
    {
        var data = new SaveData
        {
            version = Version,
            savedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm"),
            money = MoneyManager.Money,
            tokens = TokenManager.Tokens,
            x = feet.x, y = feet.y, z = feet.z,
            yaw = yaw,
            place = CasinoAreas.NameAt(feet),
        };
        try
        {
            Directory.CreateDirectory(Folder);
            // Write a temporary file first, so a crash mid-write cannot destroy the previous save.
            string path = SlotPath(slot), tmp = path + ".tmp";
            File.WriteAllText(tmp, JsonUtility.ToJson(data, true));
            if (File.Exists(path)) File.Delete(path);
            File.Move(tmp, path);
            return true;
        }
        catch (Exception e)
        {
            Debug.LogError("[Casino] Zapis " + slot + " nieudany: " + e.Message);
            return false;
        }
    }

    /// <summary>Restores the wallet from <paramref name="data"/>; the caller moves the player.</summary>
    public static void ApplyWallet(SaveData data)
    {
        MoneyManager.SetMoney(data.money);
        TokenManager.SetTokens(data.tokens);
    }

    /// <summary>Short description of a slot for the menu.</summary>
    public static string Describe(int slot)
    {
        var d = Read(slot);
        if (d == null) return "<color=#8A8A8A>Slot " + slot + ": pusty</color>";
        return "<b>Slot " + slot + "</b>  <size=80%>" + d.savedAt + "</size>\n<size=85%><color=#7CFC7C>$" + d.money +
               "</color>  <color=#FFD24A>" + d.tokens + " żet.</color>  <color=#B0B0B0>" + d.place + "</color></size>";
    }

    /// <summary>The first game still holding the player's tokens (a round running, chips on the table), or null.</summary>
    public static ICasinoGame BusyGame() =>
        UnityEngine.Object.FindObjectsByType<MonoBehaviour>().OfType<ICasinoGame>().FirstOrDefault(g => g.RoundInProgress);
}

/// <summary>Names of the rooms by position (the same layout as the floor plan by the kitchen door).</summary>
public static class CasinoAreas
{
    static readonly (string name, float x0, float x1, float z0, float z1)[] Rooms =
    {
        ("Kuchnia", -3f, 3f, -13.2f, -8.05f),
        ("Sala główna", -8.1f, 8.1f, -8.05f, 8.1f),
        ("Koło fortuny", -15.4f, -8.1f, -6.2f, 2.1f),
        ("Craps", -15.4f, -8.2f, 2.1f, 9.4f),
        ("Poker", 8.1f, 17.3f, -8.2f, 2.7f),
        ("Blackjack", 17.3f, 26.5f, -8.2f, 2.7f),
        ("Baccarat", 26.5f, 35.8f, -8.2f, 2.7f),
        ("Wyścigi konne", 8.1f, 15.4f, 2.7f, 10.6f),
    };

    public static string NameAt(Vector3 p)
    {
        foreach (var r in Rooms)
            if (p.x >= r.x0 && p.x <= r.x1 && p.z >= r.z0 && p.z <= r.z1) return r.name;
        return "Kasyno";
    }
}
