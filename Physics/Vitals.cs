using System.Numerics;

namespace BlockCircuit;

/// <summary>Health and breath for one player, advanced once per 20 TPS tick.</summary>
public sealed class Vitals
{
    public const int MaximumHealth = 20;
    public const int MaximumAir = 300;
    const int RegenerationTicks = 80;
    int rest, drowning;

    public int Health { get; private set; } = MaximumHealth;
    public int Air { get; private set; } = MaximumAir;

    public void Reset(int health = MaximumHealth)
    {
        Health = Math.Clamp(health, 1, MaximumHealth);
        Air = MaximumAir;
        rest = drowning = 0;
    }

    /// <summary>Applies fall damage and drowning. Returns true when the player has died.</summary>
    public bool Tick(World world, PlayerBody body)
    {
        int damage = body.TakeFallDamage();
        Vector3 eye = body.Position + new Vector3(0, body.EyeHeight, 0);
        bool submerged = world.Get(new((int)MathF.Floor(eye.X), (int)MathF.Floor(eye.Y), (int)MathF.Floor(eye.Z))) == Block.Water;
        if (!submerged) { Air = MaximumAir; drowning = 0; }
        else if (Air > 0) Air--;
        else if (++drowning >= 20) { damage += 2; drowning = 0; }

        if (damage > 0)
        {
            Health = Math.Max(0, Health - damage);
            rest = 0;
        }
        else if (Health < MaximumHealth && ++rest >= RegenerationTicks)
        {
            Health++;
            rest = 0;
        }
        return Health == 0;
    }
}
