using System.Buffers.Binary;
using System.Diagnostics;
using System.Net;

namespace BlockCircuit;

public static class SkinTests
{
    public static void Run()
    {
        int checks = 0;
        void Check(bool value, string name)
        {
            if (!value) throw new InvalidOperationException("Skin test failed: " + name);
            checks++;
        }

        // Header-only images are enough here: decoding needs a window.
        static byte[] Png(int width, int height, int length = 64)
        {
            var data = new byte[length];
            ReadOnlySpan<byte> signature = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];
            signature.CopyTo(data);
            BinaryPrimitives.WriteInt32BigEndian(data.AsSpan(8), 13);
            "IHDR"u8.CopyTo(data.AsSpan(12));
            BinaryPrimitives.WriteInt32BigEndian(data.AsSpan(16), width);
            BinaryPrimitives.WriteInt32BigEndian(data.AsSpan(20), height);
            return data;
        }

        Check(SkinFile.TryValidate(Png(64, 64), out int tall) && tall == 64 && SkinFile.TryValidate(Png(64, 32), out int old) && old == 32,
            "both Minecraft skin sizes are accepted");
        Check(!SkinFile.TryValidate(Png(128, 128), out _) && !SkinFile.TryValidate(Png(64, 65), out _) &&
              !SkinFile.TryValidate(Png(64, 64, SkinFile.MaximumBytes + 1), out _) && !SkinFile.TryValidate(new byte[64], out _),
            "wrong sizes, oversized files and non-PNG data are rejected");

        foreach (bool slim in new[] { false, true })
        foreach (bool legacy in new[] { false, true })
        foreach (var part in Enum.GetValues<SkinPart>())
        foreach (bool outer in new[] { false, true })
        {
            if (SkinFile.Box(part, outer, slim && !legacy, legacy) is not { } box) continue;
            foreach (var face in SkinFile.Faces(box))
                if (face.X < 0 || face.Y < 0 || face.X + face.Width > 64 || face.Y + face.Height > (legacy ? 32 : 64))
                    throw new InvalidOperationException($"Skin test failed: {part} leaves the image");
        }
        checks++;
        var head = SkinFile.Faces(SkinFile.Box(SkinPart.Head, false, false, false)!.Value);
        Check(head[4] == new SkinFace(8, 8, 8, 8) && head[5] == new SkinFace(24, 8, 8, 8) && head[2] == new SkinFace(8, 0, 8, 8),
            "head faces follow the standard layout");
        var left = SkinFile.Faces(SkinFile.Box(SkinPart.LeftArm, false, false, true)!.Value);
        Check(left[4] == new SkinFace(44, 20, 4, 12, true), "a 64x32 skin mirrors the right arm for the left");

        var hostSkin = Png(64, 64, 100);
        var guestSkin = Png(64, 32, 120);
        var world = new World(false);
        using var host = new MultiplayerHost(world, 0, "", "Host", IPAddress.Loopback, hostSkin);
        var hostPose = new NetPose(world.Spawn(), 0, 0);
        MultiplayerClient Join(string name, byte[]? skin)
        {
            var connect = NetPeer.ConnectAsync("127.0.0.1", host.Port);
            while (!connect.IsCompleted) host.Pump(hostPose);
            return new MultiplayerClient(connect.GetAwaiter().GetResult(), name, "", Guid.NewGuid(), null, skin);
        }
        using var first = Join("First", guestSkin);
        using var second = Join("Second", null);
        var timer = Stopwatch.StartNew();
        while (timer.Elapsed.TotalSeconds < 10 && !(first.Skins.Count == 1 && second.Skins.Count == 2))
        {
            host.Pump(hostPose);
            first.Pump(first.LocalPose ?? hostPose);
            second.Pump(second.LocalPose ?? hostPose);
            Thread.Sleep(5);
        }
        Check(first.Skins.TryGetValue(host.LocalPlayerId, out var seenHost) && seenHost.SequenceEqual(hostSkin), "a guest receives the host skin");
        Check(second.Skins.TryGetValue(first.LocalPlayerId, out var seenGuest) && seenGuest.SequenceEqual(guestSkin) &&
              host.Skins.ContainsKey(first.LocalPlayerId) && !host.Skins.ContainsKey(second.LocalPlayerId),
            "guest skins reach the other players, and players without one stay default");
        Console.WriteLine($"Skin tests: {checks} passed");
    }
}
