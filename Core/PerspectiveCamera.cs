using System.Numerics;
using BlockCircuit.Graphics;
using BlockCircuit;

sealed partial class Game
{
    // Minecraft's F5 order: first person, behind the player, then facing the player.
    int perspective;
    Vector3 perspectiveCameraPosition;

    void CyclePerspective()
    {
        perspective = (perspective + 1) % 3;
        Notice(perspective switch
        {
            1 => "Third person: rear view. F5 changes perspective.",
            2 => "Third person: front view. F5 changes perspective.",
            _ => "First person. F5 changes perspective."
        });
    }

    Camera3D BuildCamera(Vector3 eye)
    {
        var position = eye;
        var look = Forward;
        if (perspective != 0)
        {
            var offset = perspective == 1 ? -Forward : Forward;
            position = CameraRig.ResolvePosition(world, eye, offset);
            look = -offset;
        }
        else
        {
            var right = Vector3.Normalize(new(-Forward.Z, 0, Forward.X));
            var bob = view.BobOffset;
            position += right * bob.X + Vector3.UnitY * (bob.Y + view.EyeHeight - player.EyeHeight);
        }
        perspectiveCameraPosition = position;
        return new Camera3D
        {
            Position = position,
            Target = position + look,
            Up = Vector3.UnitY,
            FovY = settings.FieldOfView * view.FovScale,
            Projection = CameraProjection.Perspective
        };
    }

    void DrawPlayerAvatar(Vector3 interpolatedFeet)
    {
        if (perspective == 0 || Vector3.DistanceSquared(perspectiveCameraPosition,
            interpolatedFeet + new Vector3(0, player.EyeHeight, 0)) < .65f * .65f) return;
        MyModel().Draw(interpolatedFeet, yaw, pitch, WalkSwing(Guid.Empty, interpolatedFeet), player.BodyHeight);
    }
}
