namespace BlockCircuit;

/// <summary>BlockCircuit's Java-style, dry-land movement profile. Units are blocks and seconds.</summary>
public static class PhysicsProfile
{
    public const int TickRate = 20;
    public const float TickSeconds = 1f / TickRate;
    public const float GravityPerTick = .08f;
    public const float JumpPerTick = .42f;
    public const float VerticalDrag = .98f;
    public const float AirDrag = .91f;
    public const float DefaultSlipperiness = .6f;
    public const float GroundDrag = DefaultSlipperiness * AirDrag;
    // 0.1 ground acceleration * 0.98 input damping, with steady pre-drag displacement.
    public const float WalkSpeed = .098f / (1f - GroundDrag) * TickRate;
    public const float SprintSpeed = WalkSpeed * 1.3f;
    public const float SneakSpeed = WalkSpeed * .3f;
    public const float AirAcceleration = .02f * TickRate;
    public const float JumpRepeatSeconds = .5f;
    // Sprint jumping adds 0.2 block/tick along the movement direction.
    public const float SprintJumpBoost = .2f * TickRate;
    // Creative-style flight: about 10.9 block/s level, 21.8 sprinting, 7.5 vertical.
    public const float FlightAcceleration = .049f * TickRate;
    public const float FlightSprintMultiplier = 2f;
    public const float FlightVerticalAcceleration = .15f * TickRate;
    public const float FlightVerticalDrag = .6f;
    public const float WaterDrag = .8f;
    public const float WaterSpeedFactor = .5f;
    public const float SwimAcceleration = .04f * TickRate;
    public const float SinkAcceleration = .02f * TickRate;
}
