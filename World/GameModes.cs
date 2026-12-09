namespace BlockCircuit;

/// <summary>Sandbox is the behaviour from before modes existed: limited blocks, flight and no health.
/// Older worlds keep it; new worlds choose one of the other three.</summary>
public enum GameMode { Sandbox, Creative, Survival, Adventure }

public sealed partial class World
{
    public GameMode Mode { get; set; }
    /// <summary>The saved player's health; meaningful only when the mode has health.</summary>
    public int PlayerHealth { get; set; } = Vitals.MaximumHealth;
    public bool InfiniteBlocks => Mode == GameMode.Creative;
    public bool CanModifyBlocks => Mode != GameMode.Adventure;
    public bool CanFly => Mode is GameMode.Sandbox or GameMode.Creative;
    public bool HasHealth => Mode is GameMode.Survival or GameMode.Adventure;

    static bool ValidModeState(GameMode mode, int health) =>
        Enum.IsDefined(mode) && health is > 0 and <= Vitals.MaximumHealth;
    internal static void RequireModeState(GameMode mode, int health)
    {
        if (!ValidModeState(mode, health)) throw new InvalidDataException("Invalid game mode or health.");
    }
}
