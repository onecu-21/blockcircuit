using System.Numerics;

namespace BlockCircuit;

public static class ControlsTests
{
    public static void Run()
    {
        int passed = 0;
        void Check(bool value, string description)
        {
            if (!value) throw new InvalidOperationException("FAIL: " + description);
            Console.WriteLine("PASS: " + description); passed++;
        }
        var controls = new PlayerControls();
        Check(!controls.Sample(0, true, false, false, false, false), "one Space press remains a jump");
        Check(controls.Sample(.2, true, false, false, false, false), "two Space presses toggle flight");
        Check(!controls.Sample(.25, true, false, false, false, false), "third Space press does not toggle flight again");
        Check(!controls.Sample(.7, true, false, false, false, false), "slow Space presses do not toggle flight");
        controls.Reset();
        controls.Sample(1, true, false, false, false, false);
        controls.Reset();
        Check(!controls.Sample(1.1, true, false, false, false, false), "opening a menu clears pending double taps");
        controls.Sample(2, false, true, true, false, false);
        Check(!controls.Sprinting, "one W press walks");
        controls.Sample(2.1, false, false, false, false, false);
        controls.Sample(2.2, false, true, true, false, false);
        Check(controls.Sprinting, "double W starts sprinting");
        controls.Sample(2.3, false, false, true, false, false);
        Check(controls.Sprinting, "sprint continues while forward is held");
        controls.Sample(2.4, false, false, true, false, true);
        Check(!controls.Sprinting, "sneaking cancels sprinting");
        controls.Sample(3, false, false, true, true, false);
        Check(controls.Sprinting, "Ctrl starts forward sprinting");
        controls.Sample(3.1, false, false, false, true, false);
        Check(!controls.Sprinting, "Ctrl without forward does not sprint");
        Check(PlayerControls.ShouldUseLever(Block.Lever, false) && !PlayerControls.ShouldUseLever(Block.Lever, true) &&
              !PlayerControls.ShouldUseLever(Block.Stone, false), "right click uses levers unless Shift bypasses interaction");
        Check(PlayerControls.ScrollSlot(0, 1, 9) == 8 && PlayerControls.ScrollSlot(8, -1, 9) == 0 &&
              PlayerControls.ScrollSlot(8, 0, 9) == 8, "mouse wheel wraps all nine hotbar slots");

        controls.Reset();
        Check(!controls.Use(10, false, true), "a button already held after a reset does not place");
        Check(controls.Use(10, true, true) && !controls.Use(10.1, false, true) && controls.Use(10.2, false, true) &&
              !controls.Use(10.3, false, true), "holding right click repeats placement every 0.2 seconds");
        controls.Use(10.35, false, false);
        Check(controls.Use(10.36, true, true), "a new click places without waiting for the repeat interval");
        controls.Reset();
        Check(controls.MiningReady(true), "mining starts immediately");
        controls.BlockMined();
        bool waited = true;
        for (int tick = 0; tick < PlayerControls.MiningDelayTicks; tick++) waited &= !controls.MiningReady(true);
        Check(waited && controls.MiningReady(true), "holding left click waits five ticks after a broken block");
        controls.BlockMined();
        controls.MiningReady(false);
        Check(controls.MiningReady(true), "releasing left click clears the mining wait");

        TestMovement(Check);
        TestView(Check);
        Console.WriteLine($"Controls tests: {passed} passed.");
    }

    static void TestMovement(Action<bool, string> check)
    {
        var floor = new World(false);
        for (int x = 0; x < World.Size; x++)
        for (int z = 0; z < World.Size; z++) floor.Set(new(x, 0, z), Block.Stone);
        float dt = PhysicsProfile.TickSeconds;

        float JumpTick(float speed)
        {
            var body = new PlayerBody { Position = new(3.5f, 1, 8.5f) };
            for (int tick = 0; tick < 20; tick++) body.Step(floor, Vector3.UnitX, speed, false, 0, dt);
            float start = body.Position.X;
            body.Step(floor, Vector3.UnitX, speed, true, 0, dt);
            return body.Position.X - start;
        }
        check(Math.Abs(JumpTick(PhysicsProfile.WalkSpeed) - PhysicsProfile.WalkSpeed * dt) < .001f &&
              Math.Abs(JumpTick(PhysicsProfile.SprintSpeed) - PhysicsProfile.SprintSpeed * dt - .2f) < .001f,
            "only a sprint jump adds the forward boost");

        var flyer = new PlayerBody { Position = new(3.5f, 10, 8.5f), Flying = true };
        for (int tick = 0; tick < 40; tick++) flyer.Step(floor, Vector3.UnitX, PhysicsProfile.WalkSpeed, false, 0, dt);
        float before = flyer.Position.X;
        flyer.Step(floor, Vector3.UnitX, PhysicsProfile.WalkSpeed, false, 0, dt);
        check(Math.Abs((flyer.Position.X - before) / dt - 10.89f) < .3f, "level flight settles near 10.9 blocks per second");
        before = flyer.Position.X;
        flyer.Step(floor, Vector3.Zero, PhysicsProfile.WalkSpeed, false, 0, dt);
        check(flyer.Position.X > before + .4f && flyer.Flying, "releasing the keys in flight glides before stopping");
        var glider = new PlayerBody { Position = new(3.5f, 20, 8.5f), Flying = true };
        for (int tick = 0; tick < 20; tick++) glider.Step(floor, Vector3.UnitX, PhysicsProfile.WalkSpeed, false, 1, dt);
        var start = glider.Position;
        glider.Flying = false;
        glider.Step(floor, Vector3.Zero, PhysicsProfile.WalkSpeed, false, 0, dt);
        check(glider.Position.X > start.X + .4f && glider.Position.Y > start.Y + .2f,
            "turning flight off keeps the horizontal and upward momentum");
        for (int tick = 0; tick < 100; tick++) flyer.Step(floor, Vector3.Zero, PhysicsProfile.WalkSpeed, false, -1, dt);
        check(!flyer.Flying && flyer.Grounded && Math.Abs(flyer.Position.Y - 1) < .001f, "flying down onto the ground ends flight");
    }

    static void TestView(Action<bool, string> check)
    {
        var view = new ViewMotion();
        for (int frame = 0; frame < 120; frame++) view.Update(1f / 60, 5.6f, true, true, 1.62f);
        check(view.FovScale > 1.14f && view.BobOffset.Length() > 0, "sprinting widens the view and bobs the camera");
        for (int frame = 0; frame < 120; frame++) view.Update(1f / 60, 0, true, false, 1.27f);
        check(Math.Abs(view.FovScale - 1) < .001f && view.BobOffset.Length() < .001f && Math.Abs(view.EyeHeight - 1.27f) < .001f,
            "standing still restores the view and eases to the sneaking eye height");
        view.Swing();
        view.Update(.1f, 0, true, false, 1.62f);
        bool swinging = view.SwingProgress > 0;
        view.Update(1, 0, true, false, 1.62f);
        check(swinging && view.SwingProgress == 0, "an arm swing starts and finishes");
    }
}
