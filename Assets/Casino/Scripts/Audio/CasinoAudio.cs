using UnityEngine;

/// <summary>
/// Shared casino sounds, loaded from Resources/Audio:
/// <list type="bullet">
/// <item><b>ding</b> - short tick, e.g. each peg of the wheel of fortune passing the pointer.</item>
/// <item><b>wygrana</b> - end-of-round fanfare. Every game calls <see cref="PlayRoundWon"/> when a round
/// ends with the player getting a prize (wheel of fortune, slot machine, poker pot, and any future game).</item>
/// </list>
/// </summary>
public static class CasinoAudio
{
    const string TickPath = "Audio/ding";
    const string WinPath = "Audio/wygrana";

    static AudioClip tick, win;
    static AudioSource winSource;

    public static AudioClip Tick => tick != null ? tick : (tick = Resources.Load<AudioClip>(TickPath));
    public static AudioClip Win => win != null ? win : (win = Resources.Load<AudioClip>(WinPath));

    /// <summary>Plays the "wygrana" fanfare at the game's position. A new fanfare cuts off one still playing.</summary>
    public static void PlayRoundWon(Vector3 position, float volume = 0.9f)
    {
        if (Win == null) return;
        if (winSource == null)
        {
            var go = new GameObject("Casino Win Sound");
            Object.DontDestroyOnLoad(go);
            winSource = CreateSource(go, 0.6f);
        }
        winSource.transform.position = position;
        winSource.Stop();
        winSource.clip = Win;
        winSource.volume = volume;
        winSource.Play();
    }

    /// <summary>Plays the "ding" tick through a game's own source (so fast ticks overlap naturally).</summary>
    public static void PlayTick(AudioSource source, float volume = 0.6f)
    {
        if (source == null || Tick == null) return;
        source.pitch = Random.Range(0.94f, 1.06f);
        source.PlayOneShot(Tick, volume);
    }

    /// <summary>A mostly-3D audio source with a falloff suited to a room-scale VR casino.</summary>
    public static AudioSource CreateSource(GameObject owner, float spatialBlend = 0.8f)
    {
        var source = owner.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.spatialBlend = spatialBlend;
        source.rolloffMode = AudioRolloffMode.Linear;
        source.minDistance = 2f;
        source.maxDistance = 18f;
        return source;
    }
}
