using System.Numerics;

namespace BlockCircuit;

/// <summary>
/// Full-authority commands for whoever controls the process: the server console, or the person playing on the host
/// (including a singleplayer world). <paramref name="local"/> is the sender's own player when there is one.
/// </summary>
public sealed class OperatorCommands(World world,MultiplayerHost? host,Action<string> broadcast,Action stop,LocalPlayerAccess? local=null):ICommandContext
{
    public string Sender=>local?.Name??"Server";
    public bool IsOperator=>true;
    public IReadOnlyList<string> Players
    {
        get{
            var names=new List<string>();
            if(local is not null)names.Add(local.Name);
            if(host is not null)names.AddRange(host.GuestNames);
            return names;
        }
    }
    bool IsLocal(string? target)=>target is null?local is not null:local is not null&&string.Equals(target,local.Name,StringComparison.OrdinalIgnoreCase);
    string NoTarget=>"The console must name a player.";
    Vector3? PositionOf(string name)=>IsLocal(name)?local!.Position():host?.GuestPosition(name);

    public string Teleport(string? target,Vector3 position)
    {
        if(IsLocal(target))return local!.Teleport(position);
        if(target is null)return NoTarget;
        return host?.TeleportGuest(target,position)??"No such player: "+target;
    }
    public string TeleportToPlayer(string? target,string destination)
    {
        if(PositionOf(destination) is not {} position)return "No such player: "+destination;
        return Teleport(target,position+new Vector3(0,.2f,0));
    }
    public string Spawn(string? target)=>Teleport(target,world.Spawn());
    public string Give(string? target,string item,int count)
    {
        if(CommandItems.Resolve(world.Registries.Items,item) is not {} id)return "Unknown item: "+item;
        var stack=new ItemStack(id,count);
        if(IsLocal(target))return local!.Give(stack);
        if(target is null)return NoTarget;
        return host?.GiveGuest(target,stack)??"No such player: "+target;
    }
    public string Say(string text){broadcast($"[{Sender}] {text}");return "";}
    public string Kick(string target)
    {
        if(IsLocal(target))return "You cannot kick yourself.";
        return host?.KickGuest(target)??"No such player: "+target;
    }
    public string Stop(){stop();return local is null?"Stopping the server.":host is null?"Stopping.":"Stopping the session.";}
}

/// <summary>The sender's own character, supplied by the game because it owns that player's position and inventory.</summary>
public sealed record LocalPlayerAccess(string Name,Func<Vector3> Position,Func<Vector3,string> Teleport,Func<ItemStack,string> Give);
