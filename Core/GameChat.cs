using System.Numerics;
using BlockCircuit.Graphics;
using BlockCircuit;

/// <summary>Chat box and slash commands (T or / to open). Guests send text to the host; everyone else runs it locally.</summary>
sealed partial class Game
{
    bool chatOpen;
    string chatText="";
    readonly List<(string Line,double At)> chatLog=[];
    readonly List<string> chatHistory=[];
    int chatHistoryIndex=-1;
    const int ChatVisibleSeconds=10,ChatMaximumLines=8;

    bool ChatAvailable=>!FrontendVisible&&!paused&&!multiplayerOpen&&!settingsOpen&&!newWorldOpen&&!inventoryOpen&&!NetworkConnecting&&HasPlayableWorld;

    void AddChat(string line){
        line=CommandProcessor.Clean(line)??"";if(line.Length==0)return;
        chatLog.Add((line,Gfx.GetTime()));if(chatLog.Count>100)chatLog.RemoveAt(0);
        GameLog.Write(logPath,"chat",line);
    }

    /// <summary>Opens the box. An opening slash is kept so "/" starts a command.</summary>
    void OpenChat(string initial){
        chatOpen=true;chatText=initial;chatHistoryIndex=-1;
        while(Gfx.GetCharPressed()!=0){} // drop the character of the key that opened the box
        ResetSimulation();Gfx.EnableCursor();
    }
    void CloseChat(){
        chatOpen=false;chatText="";
        if(FrontendVisible||paused)Gfx.EnableCursor();else Gfx.DisableCursor();
    }

    /// <summary>Called every frame before other key handling.</summary>
    void UpdateChat(bool smoke){
        if(chatOpen&&!ChatAvailable){CloseChat();return;}
        if(chatOpen){
            int c;while((c=Gfx.GetCharPressed())!=0)
                if(c>=32&&c!=127&&c<=0x10ffff&&!(c is >=0xd800 and <=0xdfff)&&chatText.Length<CommandProcessor.MaximumLength)chatText+=char.ConvertFromUtf32(c);
            if(Gfx.IsKeyPressed(KeyboardKey.Backspace)&&chatText.Length>0)chatText=chatText.Remove(chatText.Length-(chatText.Length>=2&&char.IsSurrogatePair(chatText,chatText.Length-2)?2:1));
            if(Gfx.IsKeyPressed(KeyboardKey.Up)&&chatHistory.Count>0){chatHistoryIndex=Math.Min(chatHistoryIndex+1,chatHistory.Count-1);chatText=chatHistory[^(chatHistoryIndex+1)];}
            if(Gfx.IsKeyPressed(KeyboardKey.Down)){chatHistoryIndex=Math.Max(chatHistoryIndex-1,-1);chatText=chatHistoryIndex<0?"":chatHistory[^(chatHistoryIndex+1)];}
            if(Gfx.IsKeyPressed(KeyboardKey.Enter)){string text=chatText.Trim();CloseChat();if(text.Length>0)SubmitChat(text);}
            return;
        }
        if(smoke||!ChatAvailable)return;
        if(Gfx.IsKeyPressed(KeyboardKey.T))OpenChat("");
        else if(Gfx.IsKeyPressed(KeyboardKey.Slash))OpenChat("/");
    }

    void SubmitChat(string text){
        if(chatHistory.Count==0||chatHistory[^1]!=text)chatHistory.Add(text);if(chatHistory.Count>50)chatHistory.RemoveAt(0);
        if(NetworkClientActive){
            // The host echoes chat and command replies back, so nothing is added locally.
            if(!multiplayerClient!.Say(text))Notice("Not connected.");
            return;
        }
        if(CommandProcessor.IsCommand(text)){
            foreach(var reply in CommandProcessor.Run(LocalCommands(),text))if(reply.Length>0)AddChat(reply);
            return;
        }
        string line=$"<{networkName}> {text}";
        if(multiplayerHost is not null)multiplayerHost.Broadcast(line);else AddChat(line);
    }

    OperatorCommands LocalCommands(){
        string name=ValidPlayerName(networkName)?networkName:"Player";
        var me=new LocalPlayerAccess(name,()=>feet,TeleportSelf,GiveSelf);
        return new OperatorCommands(world,multiplayerHost,line=>{if(multiplayerHost is not null)multiplayerHost.Broadcast(line);else AddChat(line);},
            ()=>{if(multiplayerHost is not null){LeaveMultiplayer();AddChat("Session closed.");}else AddChat("Nothing to stop. Press Esc for the menu.");},me);
    }
    string TeleportSelf(Vector3 position){
        var cell=new Cell((int)MathF.Floor(position.X),(int)MathF.Floor(position.Y),(int)MathF.Floor(position.Z));
        if(!MultiplayerContent.ValidPose(new NetPose(position,yaw,pitch)))return "That position is outside the playable area.";
        if(!world.IsStreaming&&!world.Inside(cell))return "That position is outside this world.";
        feet=position;previousFeet=position;player.VerticalVelocity=0;
        return $"Teleported to {position.X:0.#} {position.Y:0.#} {position.Z:0.#}.";
    }
    string GiveSelf(ItemStack stack){
        if(world.Items is null)world.EnableSlotInventory(palette.Hotbar);
        if(world.Items is null||!world.Items.TryAdd(stack))return "Your inventory has no room for that.";
        return $"Gave you {stack.Count} {stack.Id}.";
    }

    /// <summary>Moves lines from the network sessions into the visible log. Call once per frame.</summary>
    void PumpChat(){
        if(multiplayerHost is not null)foreach(var line in multiplayerHost.DrainChat())AddChat(line);
        if(multiplayerClient is not null)foreach(var line in multiplayerClient.DrainChat())AddChat(line);
    }

    void DrawChat(int width,int height){
        if(hudHidden&&!chatOpen)return;
        double now=Gfx.GetTime();
        var lines=chatLog.Where(l=>chatOpen||now-l.At<ChatVisibleSeconds).TakeLast(chatOpen?ChatMaximumLines+4:ChatMaximumLines).ToArray();
        int bottom=height-136,rowHeight=22,boxWidth=Math.Min(440,width-32);
        for(int i=0;i<lines.Length;i++){
            int y=bottom-(lines.Length-i)*rowHeight;
            double age=now-lines[i].At;float fade=chatOpen?1f:(float)Math.Clamp((ChatVisibleSeconds-age)/2,0,1);
            Gfx.DrawRectangle(16,y,boxWidth,rowHeight,new Color(12,17,24,(int)(170*fade)));
            DrawTextFit(lines[i].Line,24,y+3,15,boxWidth-16,new Color(255,255,255,(int)(255*fade)));
        }
        if(!chatOpen)return;
        int top=bottom+4;
        Gfx.DrawRectangle(16,top,boxWidth,28,new Color(12,17,24,235));Gfx.DrawRectangleLinesEx(new Rectangle(16,top,boxWidth,28),1,accent);
        string shown=chatText+((int)(now*2)%2==0?"_":"");
        DrawTextFit(shown,24,top+6,16,boxWidth-16,Color.White);
        Ui.Text("Enter: send   Esc: cancel   /help",20,top+34,12,new Color(196,210,220,255));
    }
}
