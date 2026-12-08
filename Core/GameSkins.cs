using System.Numerics;
using Raylib_cs;
using BlockCircuit;

sealed partial class Game
{
    byte[]? localSkin;
    bool localSkinRead;
    SkinModel? localModel, defaultModel;
    readonly Dictionary<Guid, (byte[] Png, SkinModel Model)> peerModels = [];
    readonly Dictionary<Guid, (Vector3 Position, float Phase, float Swing, double Time)> walks = [];

    string SkinPath => Path.Combine(dataDirectory, "skin.png");

    byte[]? LocalSkin()
    {
        if (localSkinRead) return localSkin;
        localSkinRead = true;
        try
        {
            if (File.Exists(SkinPath) && new FileInfo(SkinPath).Length <= SkinFile.MaximumBytes)
            {
                var data = File.ReadAllBytes(SkinPath);
                if (SkinFile.TryValidate(data, out _)) localSkin = data;
            }
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException) { GameLog.Write(logPath, "skin", error.Message); }
        return localSkin;
    }

    SkinModel MyModel()
    {
        if (localModel is not null) return localModel;
        if (LocalSkin() is { } png) localModel = SkinModel.Load(png);
        return localModel ?? (defaultModel ??= SkinModel.Default());
    }

    SkinModel PeerModel(Guid id)
    {
        var skins = multiplayerHost?.Skins ?? multiplayerClient?.Skins;
        if (skins is not null && skins.TryGetValue(id, out var png))
        {
            if (peerModels.TryGetValue(id, out var cached) && ReferenceEquals(cached.Png, png)) return cached.Model;
            if (SkinModel.Load(png) is { } model)
            {
                if (cached.Model is not null) cached.Model.Dispose();
                peerModels[id] = (png, model);
                return model;
            }
        }
        return defaultModel ??= SkinModel.Default();
    }

    /// <summary>Leg swing in degrees, advanced by the distance walked since the last frame.</summary>
    float WalkSwing(Guid id, Vector3 position)
    {
        double now = Raylib.GetTime();
        if (!walks.TryGetValue(id, out var walk)) walk = (position, 0, 0, now);
        float seconds = (float)Math.Clamp(now - walk.Time, .001, .1);
        var moved = position - walk.Position;
        float distance = MathF.Min(1, MathF.Sqrt(moved.X * moved.X + moved.Z * moved.Z));
        float phase = (walk.Phase + distance * 2.4f) % MathF.Tau;
        float target = MathF.Min(1, distance / seconds / 4.3f) * 45;
        float swing = walk.Swing + (target - walk.Swing) * MathF.Min(1, seconds * 10);
        walks[id] = (position, phase, swing, now);
        return MathF.Sin(phase) * swing;
    }

    /// <summary>Dropping a 64x64 or 64x32 PNG onto the window changes the skin.</summary>
    unsafe void AcceptDroppedSkin()
    {
        if (!Raylib.IsFileDropped()) return;
        var dropped = Raylib.LoadDroppedFiles();
        string? file = dropped.Count == 1 ? System.Runtime.InteropServices.Marshal.PtrToStringUTF8((nint)dropped.Paths[0]) : null;
        Raylib.UnloadDroppedFiles(dropped);
        if (file is null || !file.EndsWith(".png", StringComparison.OrdinalIgnoreCase)) { Report("Drop one PNG skin file."); return; }
        try
        {
            if (new FileInfo(file).Length > SkinFile.MaximumBytes) { Report("That image is too large for a skin."); return; }
            var data = File.ReadAllBytes(file);
            if (!SkinFile.TryValidate(data, out _) || SkinModel.Load(data) is not { } model) { Report("A skin is a 64x64 or 64x32 PNG."); return; }
            Directory.CreateDirectory(dataDirectory);
            File.WriteAllBytes(SkinPath, data);
            localModel?.Dispose();
            localModel = model;
            localSkin = data;
            localSkinRead = true;
            Report(NetworkActive ? "Skin changed. Others see it after you reconnect." : "Skin changed.");
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            Report("Could not read or save the skin.");
            GameLog.Write(logPath, "skin", error.Message);
        }

        void Report(string text)
        {
            Notice(text);
            frontendStatus = text;
        }
    }

    void RemoveSkin()
    {
        try { File.Delete(SkinPath); }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException) { GameLog.Write(logPath, "skin", error.Message); return; }
        localModel?.Dispose();
        localModel = null;
        localSkin = null;
        localSkinRead = true;
    }

    void DisposeSkins()
    {
        localModel?.Dispose();
        defaultModel?.Dispose();
        foreach (var peer in peerModels.Values) peer.Model.Dispose();
        localModel = defaultModel = null;
        peerModels.Clear();
    }
}
