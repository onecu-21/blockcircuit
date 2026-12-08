using System.Numerics;

namespace BlockCircuit;

/// <summary>Per-frame camera and hand animation. Visual only: aiming and physics never read it.</summary>
public sealed class ViewMotion
{
    const float SwingSeconds = .3f;
    float distance, bobWeight, swingTime = SwingSeconds;
    public float FovScale { get; private set; } = 1;
    public float EyeHeight { get; private set; } = 1.62f;
    /// <summary>Sideways (X) and vertical (Y) camera offset in blocks.</summary>
    public Vector2 BobOffset => new(MathF.Sin(distance) * .035f * bobWeight, -MathF.Abs(MathF.Cos(distance)) * .05f * bobWeight);
    /// <summary>0 at rest, rising to 1 across one swing.</summary>
    public float SwingProgress => swingTime >= SwingSeconds ? 0 : swingTime / SwingSeconds;

    public void Swing()
    {
        // Holding the mine button keeps one steady rhythm instead of restarting every frame.
        if (swingTime >= SwingSeconds) swingTime = 0;
    }

    public void Update(float seconds, float horizontalSpeed, bool grounded, bool sprinting, float eyeHeight)
    {
        float Ease(float current, float target) => current + (target - current) * (1 - MathF.Exp(-12 * seconds));
        FovScale = Ease(FovScale, sprinting ? 1.15f : 1);
        EyeHeight = Ease(EyeHeight, eyeHeight);
        bool walking = grounded && horizontalSpeed > .1f;
        bobWeight = Ease(bobWeight, walking ? Math.Min(1, horizontalSpeed / PhysicsProfile.WalkSpeed) : 0);
        if (walking) distance = (distance + horizontalSpeed * seconds * 1.9f) % MathF.Tau;
        swingTime = Math.Min(SwingSeconds, swingTime + seconds);
    }
}
