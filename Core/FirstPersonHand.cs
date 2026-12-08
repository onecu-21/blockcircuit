using System.Numerics;
using Raylib_cs;
using BlockCircuit;

sealed partial class Game
{
    readonly ViewMotion view = new();

    void UpdateView(float seconds)
    {
        var moved = feet - previousFeet;
        float speed = MathF.Sqrt(moved.X * moved.X + moved.Z * moved.Z) / PhysicsProfile.TickSeconds;
        if (mining is not null) view.Swing();
        view.Update(seconds, speed, player.Grounded, controls.Sprinting && speed > .1f, player.EyeHeight);
    }

    /// <summary>The held block, or a bare arm, drawn over the world in its own fixed camera.</summary>
    void DrawHand()
    {
        var held = world.Items is { } bag
            ? (bag.Slots[palette.SelectedSlot] is { } stack && world.Registries.Blocks.TryGetBlock(stack.Id, out var block) ? block : Block.Air)
            : palette.Selected;
        float swing = MathF.Sin(view.SwingProgress * MathF.PI);
        var bob = view.BobOffset;
        var camera = new Camera3D
        {
            Position = Vector3.Zero, Target = -Vector3.UnitZ, Up = Vector3.UnitY,
            FovY = 70, Projection = CameraProjection.Perspective
        };
        Raylib.BeginMode3D(camera);
        // A single convex box needs only back-face culling, so it can ignore world depth.
        Rlgl.DrawRenderBatchActive();
        Rlgl.DisableDepthTest();
        Rlgl.PushMatrix();
        try
        {
            Rlgl.Translatef(.62f - swing * .25f + bob.X, -.52f - swing * .12f + bob.Y, -1.05f - swing * .15f);
            Rlgl.Rotatef(-swing * 55, 1, 0, 0);
            if (held == Block.Air)
            {
                Rlgl.Rotatef(12, 0, 1, 0);
                Rlgl.Rotatef(24, 1, 0, 0);
                Raylib.DrawCube(Vector3.Zero, .2f, .2f, .75f, new Color(211, 169, 129, 255));
            }
            else
            {
                Rlgl.Rotatef(18, 1, 0, 0);
                Rlgl.Rotatef(42, 0, 1, 0);
                Rlgl.Scalef(.29f, .29f, .29f);
                renderer.DrawHeldCube(world.Registries.Blocks.GetInfo(held).TextureBlock);
            }
        }
        finally
        {
            Rlgl.PopMatrix();
            Rlgl.DrawRenderBatchActive();
            Rlgl.EnableDepthTest();
            Raylib.EndMode3D();
        }
    }
}
