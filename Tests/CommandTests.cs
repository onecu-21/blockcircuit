using System.Net;
using System.Numerics;

namespace BlockCircuit;

/// <summary>Slash commands and chat: parsing and permissions with a fake sender, then real loopback TCP.</summary>
public static class CommandTests
{
    sealed class Fake(bool op,params string[] players):ICommandContext
    {
        public readonly List<string> Calls=[];
        public string Sender=>"Alice";
        public bool IsOperator=>op;
        public IReadOnlyList<string> Players=>players;
        public string Teleport(string? target,Vector3 position){Calls.Add($"tp {target??"-"} {position.X} {position.Y} {position.Z}");return "ok";}
        public string TeleportToPlayer(string? target,string destination){Calls.Add($"tpto {target??"-"} {destination}");return "ok";}
        public string Spawn(string? target){Calls.Add($"spawn {target??"-"}");return "ok";}
        public string Give(string? target,string item,int count){Calls.Add($"give {target??"-"} {item} {count}");return "ok";}
        public string Say(string text){Calls.Add("say "+text);return "said";}
        public string Kick(string target){Calls.Add("kick "+target);return "ok";}
        public string Stop(){Calls.Add("stop");return "ok";}
    }

    public static void Run()
    {
        int checks=0;
        void Check(bool value,string message){if(!value)throw new InvalidOperationException(message);Console.WriteLine("PASS: "+message);checks++;}
        string One(Fake f,string line){var r=CommandProcessor.Run(f,line);return string.Join("|",r);}

        var op=new Fake(true,"Alice","Bob","Mary Ann");
        Check(One(op,"/help").Contains("/give")&&One(new Fake(false),"/help")!.Contains("/spawn")&&!One(new Fake(false),"/help").Contains("/give"),"help lists only the commands a sender may use");
        Check(One(op,"/list")=="Players (3): Alice, Bob, Mary Ann","list shows everyone online");
        Check(One(op,"/nope").StartsWith("Unknown command"),"unknown commands are reported");
        One(op,"/tp 1 2.5 -3");One(op,"/tp Bob 10 64 10");One(op,"/tp Bob");One(op,"/tp Bob Alice");One(op,"/tp mary ann");One(op,"/tp Bob mary ann");
        Check(op.Calls.SequenceEqual(["tp - 1 2.5 -3","tp Bob 10 64 10","tpto - Bob","tpto Bob Alice","tpto - Mary Ann","tpto Bob Mary Ann"]),"tp accepts coordinates or players, with an optional target and spaced names");
        Check(One(op,"/tp Zed 1 2 3").StartsWith("No such player")&&One(op,"/tp 1 2").StartsWith("No such player")&&One(op,"/tp").StartsWith("Usage"),"tp rejects unknown players and incomplete input");
        Check(One(op,"/tp NaN 1 2").StartsWith("No such player")&&!op.Calls.Any(c=>c.Contains("NaN")),"non-finite coordinates are never sent");
        op.Calls.Clear();One(op,"/give stone");One(op,"/give bob stone 5");One(op,"/give Mary Ann stone 7");
        Check(op.Calls.SequenceEqual(["give - stone 1","give Bob stone 5","give Mary Ann stone 7"]),"give parses an optional player, the item and the count");
        Check(One(op,"/give stone 0").Contains("positive")&&One(op,"/give stone x").Contains("positive")&&One(op,"/give stone 10000").Contains("9999")&&One(op,"/give").StartsWith("Usage"),"give validates the count");
        op.Calls.Clear();One(op,"/kick bob");One(op,"/stop");One(op,"/say hi there");One(op,"/spawn bob");
        Check(op.Calls.SequenceEqual(["kick Bob","stop","say hi there","spawn Bob"])&&One(op,"/kick Zed").StartsWith("No such player"),"kick, stop, say and spawn reach the sender context");

        var guest=new Fake(false,"Alice","Bob");
        Check(One(guest,"/tp 1 2 3").Contains("permission")&&One(guest,"/give stone").Contains("permission")&&One(guest,"/kick Bob").Contains("permission")&&One(guest,"/stop").Contains("permission")&&guest.Calls.Count==0,"guests cannot teleport, give, kick or stop");
        One(guest,"/spawn");One(guest,"/spawn alice");
        Check(guest.Calls.SequenceEqual(["spawn -","spawn Alice"])&&One(guest,"/spawn Bob").Contains("permission"),"guests may only send themselves to spawn");
        Check(CommandProcessor.Clean("  hi\u0007 there  ")=="hi there"&&CommandProcessor.Clean("\u0001  ")is null&&CommandProcessor.Clean(new string('x',999))!.Length==CommandProcessor.MaximumLength,"chat text drops control characters and is length limited");
        var items=GameRegistries.Default.Items;
        Check(CommandItems.Resolve(items,"stone") is not null&&CommandItems.Resolve(items,"Stone")==CommandItems.Resolve(items,"stone")&&CommandItems.Resolve(items,"nonsense:thing") is null&&CommandItems.Resolve(items,"zzz") is null,"item names resolve case-insensitively and unknown names do not");

        // Real TCP: a guest, the host console and the chat relay.
        var world=new World(false);world.EnableSlotInventory();
        for(int x=8;x<=32;x++)for(int z=8;z<=32;z++)world.Set(new(x,9,z),Block.Stone);
        var pose=new NetPose(world.Spawn(),0,0);
        using var host=new MultiplayerHost(world,0,"k","Hosty",IPAddress.Loopback);
        var clients=new List<MultiplayerClient>();
        MultiplayerClient Join(string name){var c=new MultiplayerClient(NetPeer.ConnectAsync("127.0.0.1",host.Port).GetAwaiter().GetResult(),name,"k",Guid.NewGuid(),world.Registries);clients.Add(c);return c;}
        void Pump(){host.Pump(pose);foreach(var c in clients)c.Pump(pose);}
        var amy=Join("Amy");var ben=Join("Ben");
        MultiplayerTests.Until(()=>amy.Ready&&ben.Ready,"both guests ready",pump:Pump);
        var hostLines=new List<string>();
        var console=new OperatorCommands(world,host,host.Broadcast,()=>hostLines.Add("stopped"));
        Check(string.Join("|",CommandProcessor.Run(console,"/list"))=="Players (2): Amy, Ben","the console lists the connected guests");
        amy.Say("hello everyone");
        MultiplayerTests.Until(()=>ben.DrainChat() is {Count:>0} lines&&lines.Contains("<Amy> hello everyone"),"chat reaches the other guest",pump:Pump);
        Check(host.DrainChat().Contains("<Amy> hello everyone"),"the host also sees guest chat");
        Thread.Sleep(450);amy.Say("/tp 1 2 3");var denied=new List<string>();
        MultiplayerTests.Until(()=>{denied.AddRange(amy.DrainChat());return denied.Any(l=>l.Contains("permission"));},"a guest's /tp is refused by the host",pump:Pump);
        Check(world.NetworkPlayers.Values.All(p=>p.Position.X!=1),"a refused teleport did not move the guest");
        string tpReply=string.Join("|",CommandProcessor.Run(console,"/tp Amy 15.5 10.01 15.5"));
        Check(tpReply.StartsWith("Teleported Amy"),"the console teleports a guest");
        MultiplayerTests.Until(()=>amy.LocalPose is {} p&&Math.Abs(p.Position.X-15.5f)<1.5f&&Math.Abs(p.Position.Z-15.5f)<1.5f,"the guest receives the new position",pump:Pump);
        Check(host.GuestPosition("Amy") is {} where&&Math.Abs(where.X-15.5f)<1.5f,"the host tracks the teleported position");
        Check(string.Join("|",CommandProcessor.Run(console,"/give Ben stone 12")).StartsWith("Gave 12")&&
              string.Join("|",CommandProcessor.Run(console,"/give Ben nonsense")).StartsWith("Unknown item"),"the console gives items and rejects unknown ones");
        MultiplayerTests.Until(()=>ben.World!.Items!.Totals().GetValueOrDefault("blockcircuit:stone")>=12,"the guest sees the given stack",pump:Pump);
        Thread.Sleep(450);amy.Say("/spawn");
        MultiplayerTests.Until(()=>amy.LocalPose is {} p&&Math.Abs(p.Position.X-15.5f)>3,"/spawn sends a guest back to spawn",pump:Pump);
        string kicked=string.Join("|",CommandProcessor.Run(console,"/kick Ben"));
        MultiplayerTests.Until(()=>ben.Error is not null,"a kicked guest is disconnected",pump:Pump);
        Check(kicked=="Kicked Ben."&&ben.Error!.Contains("Kicked"),"kick disconnects the guest with a reason");
        CommandProcessor.Run(console,"/say maintenance");
        MultiplayerTests.Until(()=>amy.DrainChat().Contains("[Server] maintenance"),"console /say reaches guests",pump:Pump);
        CommandProcessor.Run(console,"/stop");
        Check(hostLines.Count==1,"/stop calls the stop action");
        foreach(var c in clients)c.Dispose();
        Console.WriteLine($"Command tests passed: {checks}");
    }
}
