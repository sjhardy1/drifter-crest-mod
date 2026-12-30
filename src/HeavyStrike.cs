namespace DrifterCrest;

/// <summary>
/// The needle strike is heavy damage, like Hunter's, Reaper's, Beast's and Shaman's: it breaks
/// what only heavy hits break, and enemies react to it as they do to theirs. Every needle strike
/// in the game also breaks cocoons. The game's own heavy needle strikes are set up this way.
/// </summary>
internal static class HeavyStrike
{
    internal const SpecialTypes SpecialTypes = global::SpecialTypes.CocoonBreak | global::SpecialTypes.Heavy;

    /// <summary>For once the attack exists: Needleforge makes every attack a plain needle one.</summary>
    internal static void Apply(DamageEnemies damager)
    {
        damager.attackType = AttackTypes.Heavy;
        damager.specialType |= SpecialTypes;
    }
}
