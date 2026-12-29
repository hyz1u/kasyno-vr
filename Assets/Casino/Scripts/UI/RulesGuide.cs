using System;
using UnityEngine;

/// <summary>
/// The rules sheet of one table game on the shared rules panel. It opens by itself when the player comes to a game
/// they have never played, and hides when they walk away or start playing. Once the game has been played it only
/// opens with the ZASADY button. Closing it without playing keeps it closed until the player comes back to the table.
/// </summary>
public class RulesGuide
{
    const float LeaveMargin = 0.8f; // metres past the opening distance at which the sheet hides

    readonly FloatingPanel panel;
    readonly string playedKey;
    readonly Transform spot;
    readonly float openDistance;
    readonly Func<string> text;

    float hideDistance, lastDistance;
    bool showing, dismissed;

    public RulesGuide(FloatingPanel panel, string playedKey, Transform spot, float openDistance, Func<string> text)
    {
        this.panel = panel;
        this.playedKey = playedKey;
        this.spot = spot;
        this.openDistance = openDistance;
        this.text = text;
    }

    public void Enable() { if (panel != null) panel.Closed += OnClosed; }
    public void Disable() { if (panel != null) panel.Closed -= OnClosed; }

    /// <summary>Call every frame with the headset.</summary>
    public void Tick(Transform head)
    {
        if (panel == null || spot == null || head == null) return;
        Vector3 d = head.position - spot.position;
        d.y = 0f;
        lastDistance = d.magnitude;

        if (showing)
        {
            if (lastDistance > hideDistance) panel.Hide();
            return;
        }
        if (lastDistance > openDistance + LeaveMargin) dismissed = false;
        if (lastDistance < openDistance && !dismissed && !panel.IsVisible && PlayerPrefs.GetInt(playedKey, 0) == 0) Show();
    }

    public void Show()
    {
        if (panel == null) return;
        // The ZASADY button can be pressed with a ray from further away: then leaving is measured from there.
        hideDistance = Mathf.Max(openDistance, lastDistance) + LeaveMargin;
        showing = true;
        panel.Show(text());
    }

    /// <summary>The player has started playing: hides the sheet and stops it from opening by itself.</summary>
    public void Played()
    {
        if (showing) panel.Hide();
        if (PlayerPrefs.GetInt(playedKey, 0) == 1) return;
        PlayerPrefs.SetInt(playedKey, 1);
        PlayerPrefs.Save();
    }

    void OnClosed()
    {
        if (!showing) return;
        showing = false;
        dismissed = true;
    }
}
