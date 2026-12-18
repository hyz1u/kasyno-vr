/// <summary>
/// A game that can hold the player's tokens for a while (a spin, a hand, chips on the table). Saving and loading
/// are refused while any game reports <see cref="RoundInProgress"/>: a save would lose the tokens on the table, and
/// a load followed by the round's payout would duplicate them.
/// </summary>
public interface ICasinoGame
{
    /// <summary>Name shown to the player, e.g. "Ruletka".</summary>
    string GameTitle { get; }

    /// <summary>A round is running or the player's tokens lie on the table.</summary>
    bool RoundInProgress { get; }
}
