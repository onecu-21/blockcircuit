using System.Globalization;
using System.Numerics;

namespace BlockCircuit;

/// <summary>What a command sender can do. Implementations enforce the real effect; the processor only parses and checks permission.</summary>
public interface ICommandContext
{
    string Sender { get; }
    bool IsOperator { get; }
    /// <summary>Everyone online, including the sender when they are a player.</summary>
    IReadOnlyList<string> Players { get; }
    /// <summary>A null target means the sender.</summary>
    string Teleport(string? target, Vector3 position);
    string TeleportToPlayer(string? target, string destination);
    string Spawn(string? target);
    string Give(string? target, string item, int count);
    string Say(string text);
    string Kick(string target);
    string Stop();
}

/// <summary>Parses chat lines that start with a slash. Simulation code, so it is covered by the headless suites.</summary>
public static class CommandProcessor
{
    public const int MaximumLength = 256;
    public static bool IsCommand(string text) => text.StartsWith('/');

    /// <summary>Removes control characters and limits the length. Null when nothing is left.</summary>
    public static string? Clean(string? text)
    {
        if (text is null) return null;
        text = new string(text.Where(c => !char.IsControl(c)).ToArray()).Trim();
        if (text.Length > MaximumLength) text = text[..MaximumLength];
        return text.Length == 0 ? null : text;
    }

    public static IReadOnlyList<string> Run(ICommandContext context, string line)
    {
        var parts = (Clean(line) ?? "").TrimStart('/').Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 0) return ["Type /help for the command list."];
        string name = parts[0].ToLowerInvariant();
        string[] args = parts[1..];
        bool op = context.IsOperator;
        try
        {
            switch (name)
            {
                case "help" or "?":
                    return op
                        ? ["/help  /list  /say <text>  /spawn [player]", "/tp [player] <x y z | player>  /give [player] <item> [count]", "/kick <player>  /stop"]
                        : ["/help  /list  /say <text>  /spawn"];
                case "list":
                    return [$"Players ({context.Players.Count}): " + (context.Players.Count == 0 ? "none" : string.Join(", ", context.Players))];
                case "say":
                    return args.Length == 0 ? ["Usage: /say <text>"] : [context.Say(string.Join(' ', args))];
                case "spawn":
                {
                    var rest = args;
                    string? target = TakePlayer(context, ref rest);
                    if (rest.Length != 0) return ["Usage: /spawn [player]"];
                    if (target is not null && !op && !Same(target, context.Sender)) return [Denied];
                    return [context.Spawn(target)];
                }
                case "tp":
                    if (!op) return [Denied];
                    return [Teleport(context, args)];
                case "give":
                    if (!op) return [Denied];
                    return [Give(context, args)];
                case "kick":
                    if (!op) return [Denied];
                    if (args.Length == 0) return ["Usage: /kick <player>"];
                    return [Match(context, string.Join(' ', args)) is { } who ? context.Kick(who) : "No such player: " + string.Join(' ', args)];
                case "stop":
                    return op ? [context.Stop()] : [Denied];
                default:
                    return [$"Unknown command /{name}. Type /help."];
            }
        }
        catch (Exception e) when (e is FormatException or OverflowException or ArgumentException)
        {
            return ["Invalid command: " + e.Message];
        }
    }

    const string Denied = "You do not have permission to use that command.";
    static bool Same(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
    static string? Match(ICommandContext c, string text) => c.Players.FirstOrDefault(p => Same(p, text));

    /// <summary>Consumes the longest leading run of tokens that spells an online player's name (names may contain spaces).</summary>
    static string? TakePlayer(ICommandContext c, ref string[] args)
    {
        for (int n = args.Length; n >= 1; n--)
            if (Match(c, string.Join(' ', args[..n])) is { } player) { args = args[n..]; return player; }
        return null;
    }

    static bool TryFloat(string text, out float value) =>
        float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out value) && float.IsFinite(value);

    static string Teleport(ICommandContext c, string[] args)
    {
        const string usage = "Usage: /tp [player] <x y z>  or  /tp [player] <destination player>";
        if (args.Length >= 3 && TryFloat(args[^3], out float x) && TryFloat(args[^2], out float y) && TryFloat(args[^1], out float z))
        {
            var rest = args[..^3];
            string? target = null;
            if (rest.Length != 0 && ((target = TakePlayer(c, ref rest)) is null || rest.Length != 0)) return "No such player: " + string.Join(' ', args[..^3]);
            return c.Teleport(target, new Vector3(x, y, z));
        }
        if (args.Length == 0) return usage;
        // Split "[target] destination" at every position and take the first split where both names exist.
        for (int split = 0; split < args.Length; split++)
        {
            string? target = split == 0 ? null : Match(c, string.Join(' ', args[..split]));
            string? destination = Match(c, string.Join(' ', args[split..]));
            if ((split == 0 || target is not null) && destination is not null) return c.TeleportToPlayer(target, destination);
        }
        return "No such player: " + string.Join(' ', args) + ". " + usage;
    }

    static string Give(ICommandContext c, string[] args)
    {
        const string usage = "Usage: /give [player] <item> [count]";
        var rest = args;
        string? target = TakePlayer(c, ref rest);
        if (rest.Length is < 1 or > 2) return usage;
        int count = 1;
        if (rest.Length == 2 && (!int.TryParse(rest[1], NumberStyles.None, CultureInfo.InvariantCulture, out count) || count < 1)) return "The count must be a positive whole number (or that player is not online).";
        if (count > 9999) return "The count is limited to 9999.";
        return c.Give(target, rest[0], count);
    }
}

public static class CommandItems
{
    /// <summary>Accepts namespace:path, the path alone, or the display name; spaces count as underscores.</summary>
    public static ContentId? Resolve(ItemRegistry items, string text)
    {
        text = text.Trim().ToLowerInvariant().Replace(' ', '_');
        if (text.Contains(':'))
        {
            try { var id = new ContentId(text); return items.TryGetRuntimeId(id, out _) ? id : null; }
            catch (ArgumentException) { return null; }
        }
        for (int i = 0; i < items.Count; i++)
        {
            var id = items.GetId(i);
            string path = id.ToString()[(id.ToString().IndexOf(':') + 1)..];
            if (path == text || items.Get(i).Name.ToLowerInvariant().Replace(' ', '_') == text) return id;
        }
        return null;
    }
}
