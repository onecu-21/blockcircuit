namespace BlockCircuit;

/// <summary>Input gestures independent of rendering and fixed simulation ticks.</summary>
public sealed class PlayerControls
{
    public const double DoubleTapSeconds = .3;
    double lastJump = double.NegativeInfinity, lastForward = double.NegativeInfinity;
    public const double UseRepeatSeconds = .2;
    public const int MiningDelayTicks = 5;
    double nextUse = double.PositiveInfinity;
    int miningDelay;
    public bool Sprinting { get; private set; }

    public void StopSprint() => Sprinting = false;

    /// <summary>True on a fresh press, then every four ticks' worth of time while held.</summary>
    public bool Use(double now, bool pressed, bool held)
    {
        if (!pressed && !held) { nextUse = double.PositiveInfinity; return false; }
        if (!pressed && now < nextUse - 1e-9) return false;
        nextUse = now + UseRepeatSeconds;
        return true;
    }

    /// <summary>Call once per tick. False while waiting after a broken block; releasing clears the wait.</summary>
    public bool MiningReady(bool held)
    {
        if (!held) { miningDelay = 0; return false; }
        if (miningDelay == 0) return true;
        miningDelay--;
        return false;
    }

    public void BlockMined() => miningDelay = MiningDelayTicks;

    public bool Sample(double now, bool jumpPressed, bool forwardPressed, bool forwardHeld, bool sprintHeld, bool sneak)
    {
        if (!double.IsFinite(now)) throw new ArgumentOutOfRangeException(nameof(now));
        bool toggleFlight = false;
        if (jumpPressed)
        {
            toggleFlight = now >= lastJump && now - lastJump <= DoubleTapSeconds;
            lastJump = toggleFlight ? double.NegativeInfinity : now;
        }
        if (forwardPressed)
        {
            if (now >= lastForward && now - lastForward <= DoubleTapSeconds) Sprinting = true;
            lastForward = now;
        }
        if (sprintHeld && forwardHeld) Sprinting = true;
        if (!forwardHeld || sneak) Sprinting = false;
        return toggleFlight;
    }

    public void Reset()
    {
        lastJump = lastForward = double.NegativeInfinity;
        Sprinting = false;
        nextUse = double.PositiveInfinity;
        miningDelay = 0;
    }

    public static bool ShouldUseLever(Block target, bool sneaking) => target == Block.Lever && !sneaking;
    public static int ScrollSlot(int current, float wheel, int count)
    {
        if (count <= 0) throw new ArgumentOutOfRangeException(nameof(count));
        int direction = wheel > 0 ? -1 : wheel < 0 ? 1 : 0;
        return ((current + direction) % count + count) % count;
    }
}
