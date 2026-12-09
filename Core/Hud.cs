using System.Numerics;
using BlockCircuit.Graphics;
using BlockCircuit;

sealed partial class Game
{
    bool helpOpen;
    static readonly (string Key, string Action)[] HelpRows =
    [
        ("W A S D", "Move"), ("Ctrl / W W", "Sprint"), ("Shift", "Sneak / fly down"), ("Space", "Jump / swim up"),
        ("Space Space", "Fly (Creative)"), ("Left mouse", "Mine"), ("Right mouse", "Place / use"), ("Middle mouse", "Pick block"),
        ("E", "Inventory"), ("T or /", "Chat / commands"), ("1 - 9 / wheel", "Hotbar"), ("Q", "Drop item"), ("F1", "Hide HUD"), ("F2", "Screenshot"),
        ("F3 / F4", "Debug"), ("F5", "Camera"), ("F6", "New world"), ("F8", "Multiplayer"), ("F10", "Settings"), ("Ctrl+S / O", "Save / load")
    ];

    void DrawHud(int width, int height, (Cell Hit, Cell Previous)? target)
    {
        var panel = new Color(12, 17, 24, 215);
        var soft = new Color(196, 210, 220, 255);
        string status = $"{world.Mode}    {(int)MathF.Floor(feet.X)}, {(int)MathF.Floor(feet.Y)}, {(int)MathF.Floor(feet.Z)}    {Gfx.GetFPS()} FPS";
        Gfx.DrawRectangleRounded(new(16, 16, Ui.Measure(status, 16) + 28, 36), .3f, 6, panel);
        Ui.Text(status, 30, 26, 16, Color.White);

        if (helpOpen)
        {
            int left = width - 336;
            Gfx.DrawRectangleRounded(new(left, 16, 320, 46 + HelpRows.Length * 24), .04f, 6, panel);
            Ui.Text("Controls", left + 18, 28, 18, accent);
            Ui.Text("H to close", left + 220, 30, 14, soft);
            for (int i = 0; i < HelpRows.Length; i++)
            {
                Ui.Text(HelpRows[i].Key, left + 18, 58 + i * 24, 15, Color.White);
                Ui.Text(HelpRows[i].Action, left + 164, 58 + i * 24, 15, soft);
            }
        }
        else Ui.Pill("H  Controls", width - 78, 16, 15, soft);

        int cx = width / 2, cy = height / 2;
        Gfx.DrawRectangle(cx - 10, cy - 2, 20, 4, new Color(0, 0, 0, 120));
        Gfx.DrawRectangle(cx - 2, cy - 10, 4, 20, new Color(0, 0, 0, 120));
        Gfx.DrawRectangle(cx - 9, cy - 1, 18, 2, Color.White);
        Gfx.DrawRectangle(cx - 1, cy - 9, 2, 18, Color.White);
        if (world.IsStreaming && !world.IsCellAvailable(new((int)MathF.Floor(feet.X), (int)MathF.Floor(feet.Y), (int)MathF.Floor(feet.Z))))
            Ui.Pill("Loading nearby terrain...", cx, cy + 68, 17, accent);
        if (target is { } aimed)
        {
            var block = world.Get(aimed.Hit);
            string text = world.Registries.Blocks.GetInfo(block).Name +
                (block is Block.Wire or Block.Lever or Block.Lamp ? $"  |  Power {world.Power.GetValueOrDefault(aimed.Hit)}" : "");
            Ui.Pill(text, cx, cy + 24, 16, Color.White);
        }

        SyncHotbar();
        const int slot = 64, step = 68;
        int count = palette.Hotbar.Length, start = cx - (count * step - 4) / 2, top = height - slot - 16;
        Gfx.DrawRectangleRounded(new(start - 8, top - 8, count * step + 12, slot + 16), .15f, 6, panel);
        for (int i = 0; i < count; i++)
        {
            int x = start + i * step;
            var block = palette.Hotbar[i];
            bool selected = i == palette.SelectedSlot;
            Gfx.DrawRectangle(x, top, slot, slot, selected ? new Color(72, 92, 108, 255) : new Color(34, 46, 58, 235));
            if (selected) Gfx.DrawRectangleLinesEx(new(x - 2, top - 2, slot + 4, slot + 4), 3, Color.White);
            if (world.Items is { } bag) DrawItem(bag.Slots[i], x + 12, top + 12, 40);
            else renderer.DrawIcon(block, x + 12, top + 12, 40, world.Registries.Blocks);
            Ui.Shadowed((i + 1).ToString(), x + 5, top + 4, 12, soft);
            int amount = world.Items is { } owned ? owned.Slots[i]?.Count ?? 0 : world.Inventory[(int)block];
            if (amount > 0 && !world.InfiniteBlocks)
            {
                string number = amount.ToString();
                Ui.Shadowed(number, x + slot - Ui.Measure(number, 17) - 4, top + slot - 20, 17, Color.White);
            }
        }

        int line = top - 42;
        if (world.HasHealth)
        {
            for (int i = 0; i < 10; i++)
                DrawHeart(start + i * 22, top - 34, vitals.Health >= i * 2 + 2 ? 2 : vitals.Health == i * 2 + 1 ? 1 : 0);
            if (vitals.Air < Vitals.MaximumAir)
                for (int i = 0; i < (vitals.Air * 10 + Vitals.MaximumAir - 1) / Vitals.MaximumAir; i++)
                    Gfx.DrawCircleLines(start + count * step - 18 - i * 22, top - 26, 8, Color.White);
            line -= 30;
        }
        string name = world.Items is { } held ? ItemName(held.Slots[palette.SelectedSlot]) : world.Registries.Blocks.GetInfo(palette.Selected).Name;
        if (name != "Empty" || player.Flying)
            Ui.Pill((name == "Empty" ? "" : name) + (player.Flying ? name == "Empty" ? "Flying" : "  |  Flying" : ""), cx, line, 16, Color.White);
        if (messageTime > 0) Ui.Pill(message, cx, line - 40, 16, Color.White);
    }

    static void DrawHeart(int x, int y, int fill)
    {
        // Pixel heart: nine columns by eight rows, two pixels each. A half heart fills the left side.
        ReadOnlySpan<int> rows = [0b011000110, 0b111101111, 0b111111111, 0b111111111, 0b011111110, 0b001111100, 0b000111000, 0b000010000];
        for (int row = 0; row < rows.Length; row++)
        for (int column = 0; column < 9; column++)
        {
            if ((rows[row] & 1 << 8 - column) == 0) continue;
            bool red = fill == 2 || fill == 1 && column <= 4;
            Gfx.DrawRectangle(x + column * 2 + 1, y + row * 2 + 1, 2, 2, new Color(0, 0, 0, 150));
            Gfx.DrawRectangle(x + column * 2, y + row * 2, 2, 2, red ? new Color(232, 56, 66, 255) : new Color(62, 66, 74, 255));
        }
    }
}
