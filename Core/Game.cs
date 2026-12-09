using System.Numerics;
using System.Diagnostics;
using BlockCircuit.Graphics;
using BlockCircuit;

sealed partial class Game
{
    World world;
    readonly PlayerBody player=new();
    readonly GameClock clock=new();
    readonly GameSettings settings;
    Vector3 previousFeet;
    Vector3 feet {get=>player.Position;set=>player.Position=value;}
    float yaw=MathF.PI,pitch=-.18f;bool paused;
    BlockRenderer renderer=null!;
    bool debugOverlay,circuitDebug,hudHidden;double rendererCpuMilliseconds;
    Cell? mining;float mineTime;string message="E: inventory  |  Double SPACE: fly  |  F5: perspective";float messageTime=8;
    readonly string dataDirectory;
    string savePath=>activeSavePath??Path.Combine(dataDirectory,"world.json");
    string settingsPath=>Path.Combine(dataDirectory,"settings.json");
    string logPath=>Path.Combine(dataDirectory,"game.log");
    readonly Color ink=new(22,29,40,255),accent=new(87,231,182,255);
    public Game(bool smoke=false,bool terrainPreview=false,GameRegistries? registries=null,string? dataRoot=null)
    {
        dataDirectory=dataRoot??Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"BlockCircuit");
        startup=new StartupFlow(smoke);
        worldLibrary=new WorldLibrary(dataDirectory,registries);
        world=smoke?(terrainPreview?new World(seed:2026,legacyTerrain:false,registries:registries):new World(registries:registries)):new World(false,registries:registries);
        starterCircuitPending=false;
        palette.Blocks=world.Registries.Blocks;
        settings=smoke?new GameSettings():GameSettings.Load(settingsPath);
        settings.ApplyToPalette(palette);
        feet=world.Spawn();previousFeet=feet;
        recipeBook=RecipeBook.LoadDefault(world.Registries.Items);
        inventoryGesture.Performed=SendInventoryGesture;
        if(!smoke&&settings.LoadWarning is {} warning){Notice(warning);GameLog.Write(logPath,"settings",warning);}
    }
    /// <summary>Shows the outcome of mod loading on the title screen and in the log.</summary>
    public void ReportMods(BlockCircuit.Modding.ModLoadResult mods)
    {
        BlockCircuit.Modding.ModLoader.Report=text=>GameLog.Write(logPath,"mod",text);
        foreach(var mod in mods.Loaded)GameLog.Write(logPath,"mod",$"Loaded {mod.Id} {mod.Version}");
        foreach(var problem in mods.Problems)GameLog.Write(logPath,"mod",problem);
        if(mods.Loaded.Count+mods.Problems.Count==0)return;
        frontendStatus=$"Mods loaded: {mods.Loaded.Count}"+(mods.Problems.Count==0?"":$"  |  Problems: {mods.Problems.Count} (see game.log)");
    }
    Vector3 Forward=>Vector3.Normalize(new(MathF.Sin(yaw)*MathF.Cos(pitch),MathF.Sin(pitch),MathF.Cos(yaw)*MathF.Cos(pitch)));
    void Notice(string text){message=text;messageTime=5;}
    public void Run(bool smoke,bool paletteSmoke=false,bool showcaseSmoke=false,bool engineSmoke=false,bool gameplaySmoke=false,bool terrainSmoke=false,bool controlsSmoke=false)
    {
        Gfx.SetConfigFlags(ConfigFlags.ResizableWindow|ConfigFlags.Msaa4xHint);
        try{Gfx.InitWindow(1280,800,"Block Circuit | build, mine, connect");}
        catch(Exception error){GameLog.Write(logPath,"graphics",error.Message);throw;}
        if(!smoke)Updater.CheckInBackground();
        Gfx.SetWindowMinSize(960,640);Gfx.SetTargetFPS(smoke?60:settings.TargetFps);Gfx.SetExitKey(KeyboardKey.Null);if(FrontendVisible)Gfx.EnableCursor();else Gfx.DisableCursor();
        renderer=new BlockRenderer(world.Registries.Blocks){DrawDistance=settings.DrawDistance};
        if(paletteSmoke)ToggleInventory();
        if(showcaseSmoke)SetupShowcase();
        if(terrainSmoke){feet=new(34,24,36);previousFeet=feet;yaw=-2.42f;pitch=-.46f;hudHidden=true;}
        int frames=0;
        using var verifier=engineSmoke?new EngineSmokeVerifier():null;
        if(engineSmoke)debugOverlay=true;
        try
        {
            while(!Gfx.WindowShouldClose()&&!exitRequested)
            {
                PumpMultiplayer();
                PumpChat();UpdateChat(smoke);
                AcceptDroppedSkin();
                if(!smoke&&FrontendVisible){
                    UpdateFrontend();
                    if(FrontendVisible){
                        if(Gfx.IsKeyPressed(KeyboardKey.Escape))BackFromFrontend();
                        RenderFrontend();
                        if(Gfx.IsKeyPressed(KeyboardKey.F2))TryScreenshot();
                        continue;
                    }
                }
                if(!smoke)EnsureStreaming();
                verifier?.BeforeFrame(world,frames);
                if(gameplaySmoke)AdvanceGameplaySmoke(frames);
                if(controlsSmoke)AdvanceControlsSmoke(frames);
                if(Gfx.IsKeyPressed(KeyboardKey.F1))hudHidden=!hudHidden;
                if(!chatOpen&&!inventoryOpen&&!settingsOpen&&!multiplayerOpen&&!newWorldOpen&&Gfx.IsKeyPressed(KeyboardKey.H))helpOpen=!helpOpen;
                if(Gfx.IsKeyPressed(KeyboardKey.F3))debugOverlay=!debugOverlay;
                if(Gfx.IsKeyPressed(KeyboardKey.F4))circuitDebug=!circuitDebug;
                double frameSeconds=Gfx.GetFrameTime();if(!double.IsFinite(frameSeconds)||frameSeconds<0)frameSeconds=0;messageTime-=(float)Math.Min(frameSeconds,.25);
                bool uiToggled=false;
                bool control=Gfx.IsKeyDown(KeyboardKey.LeftControl)||Gfx.IsKeyDown(KeyboardKey.RightControl);
                bool screenshotRequested=!smoke&&Gfx.IsKeyPressed(KeyboardKey.F2);
                if(Gfx.IsKeyPressed(KeyboardKey.Escape))
                {
                    if(chatOpen)CloseChat();
                    else if(multiplayerOpen)CloseMultiplayer();
                    else if(newWorldOpen)CloseNewWorld();
                    else if(settingsOpen)CloseSettings();
                    else if(inventoryOpen)ToggleInventory();
                    else {paused=!paused;if(paused)Gfx.EnableCursor();else Gfx.DisableCursor();}
                    uiToggled=true;
                }
                if(!smoke&&Gfx.IsKeyPressed(KeyboardKey.F8)){if(multiplayerOpen)CloseMultiplayer();else OpenMultiplayer();uiToggled=true;}
                if(!multiplayerOpen&&!newWorldOpen&&Gfx.IsKeyPressed(KeyboardKey.F10))
                {if(settingsOpen)CloseSettings();else OpenSettings();uiToggled=true;}
                if(!smoke&&!multiplayerOpen&&Gfx.IsKeyPressed(KeyboardKey.F6)){if(newWorldOpen)CloseNewWorld();else OpenNewWorld();uiToggled=true;}
                if(!chatOpen&&!paused&&!multiplayerOpen&&!settingsOpen&&!newWorldOpen&&(!inventoryOpen||!searchFocused)&&Gfx.IsKeyPressed(KeyboardKey.E)){ToggleInventory();uiToggled=true;}
                if(!multiplayerOpen&&!inventoryOpen&&!settingsOpen&&!newWorldOpen&&Gfx.IsKeyPressed(KeyboardKey.F5)){CyclePerspective();uiToggled=true;}
                if(!smoke&&!chatOpen&&!multiplayerOpen&&!inventoryOpen&&!settingsOpen&&!newWorldOpen&&control)
                {
                    if(Gfx.IsKeyPressed(KeyboardKey.S)&&!Gfx.IsKeyDown(KeyboardKey.W)){TrySave();uiToggled=true;}
                    if(Gfx.IsKeyPressed(KeyboardKey.O)){TryLoad();uiToggled=true;}
                }
                if(!paused&&!chatOpen&&!multiplayerOpen&&!NetworkConnecting&&!inventoryOpen&&!settingsOpen&&!newWorldOpen&&!showcaseSmoke&&!engineSmoke&&!gameplaySmoke&&!terrainSmoke&&!controlsSmoke&&!uiToggled)
                {
                    if(startup.AcceptGameplayInput(Gfx.IsMouseButtonDown(MouseButton.Left),Gfx.IsMouseButtonDown(MouseButton.Right),Gfx.IsKeyDown(KeyboardKey.Enter))){CaptureInput();clock.Advance(frameSeconds,SimulationTick);}
                    else if(NetworkActive)clock.Advance(frameSeconds,IdleNetworkTick);
                    else ResetSimulation();
                }
                else if(gameplaySmoke&&!settingsOpen){clock.Advance(1d/60,SimulationTick);CheckGameplaySmoke(frames);}
                else if(NetworkActive)clock.Advance(frameSeconds,IdleNetworkTick);
                else {ResetSimulation();if(gameplaySmoke)CheckGameplaySmoke(frames);}
                UpdateView((float)Math.Min(frameSeconds,.25));
                Render(CurrentEye());
                if(screenshotRequested)TryScreenshot();
                verifier?.AfterFrame(world,renderer,frames);
                frames++;
                int limit=engineSmoke?EngineSmokeVerifier.FrameCount:gameplaySmoke?90:controlsSmoke?60:30;
                if(smoke&&frames==limit)
                {
                    Gfx.TakeScreenshot(controlsSmoke?"controls-preview.png":terrainSmoke?"terrain-preview.png":gameplaySmoke?"gameplay-preview.png":engineSmoke?"engine-preview.png":paletteSmoke?"palette-preview.png":showcaseSmoke?"blocks-preview.png":"smoke-test.png");break;
                }
            }
            if(!smoke&&HasPlayableWorld){LeaveMultiplayer();if(HasPlayableWorld)TrySave();}
        }
        finally{FinishFrontendJobs();LeaveMultiplayer();StopStreaming(false);DisposeSkins();renderer.Dispose();Gfx.CloseWindow();}
        verifier?.Complete(renderer);
        if(gameplaySmoke)FinishGameplaySmoke();
        if(controlsSmoke)FinishControlsSmoke();
    }
    float MineDuration(Block b)=>world.InfiniteBlocks?0:world.Registries.Blocks.GetInfo(b).Hardness;
    bool TrySave()
    {
        if(!HasPlayableWorld)return true;
        if(NetworkClientActive){Notice("The host saves the shared world. Leave the session to return to the title.");return false;}
        try
        {
            if(streamer is not null)streamer.FlushSaves(feet,yaw,pitch);
            else world.Save(savePath,feet,yaw,pitch);settings.CapturePalette(palette);settings.Save(settingsPath);
            if(activeEntry is not null)activeEntry=worldLibrary.MarkPlayed(activeEntry.Id);
            frontendStatus="";Notice("World saved.");GameLog.Write(logPath,"save","World and settings saved.");return true;
        }
        catch(Exception e){Notice("Save failed: "+e.Message);GameLog.Write(logPath,"save-error",e.Message);frontendStatus="Save failed: "+e.Message;return false;}
    }
    void TryLoad()
    {
        if(!HasPlayableWorld)return;
        if(NetworkActive||NetworkConnecting){Notice("Leave multiplayer with F8 before loading another world.");return;}
        try
        {
            StopStreaming(false);
            var state=world.Load(savePath);
            world.EnableStreaming();world.EnableSlotInventory(palette.Hotbar);SyncHotbar();feet=state.Position;yaw=state.Yaw;pitch=state.Pitch;
            player.VerticalVelocity=0;player.Flying=false;vitals.Reset(world.PlayerHealth);ResetSimulation();
            Notice(world.LastLoadRecovered?"Recovered the previous saved world. Edit history cleared.":"World loaded. Edit history cleared.");
            if(world.LastLoadRecovered)GameLog.Write(logPath,"load-recovery","Recovered the previous valid saved world.");
        }
        catch(Exception e){Notice("Load failed: "+e.Message);GameLog.Write(logPath,"load-error",e.Message);}
    }
    void SetupShowcase()
    {
        world=new World(false);
        for(int x=0;x<World.Size;x++)for(int z=0;z<World.Size;z++)world.Set(new(x,0,z),Block.Stone);
        int index=0;
        foreach(var block in world.Registries.Blocks.Placeable)
        {
            int x=3+(index%17)*2,z=3+(index/17)*2;world.Set(new(x,1,z),block.Id);index++;
        }
        feet=new(20,21,37);previousFeet=feet;yaw=MathF.PI;pitch=-.75f;
    }
    void Render(Vector3 eye)
    {
        if(FrontendVisible){RenderFrontend();return;}
        int width=Gfx.GetScreenWidth(),height=Gfx.GetScreenHeight();
        bool drawSettings=settingsOpen,drawMultiplayer=multiplayerOpen;
        var camera=BuildCamera(eye);
        var target=world.Raycast(eye,Forward);
        Gfx.BeginDrawing();Gfx.ClearBackground(new Color(171,201,214,255));renderer.DrawSky(camera,width,height);Gfx.BeginMode3D(camera);
        long renderStart=Stopwatch.GetTimestamp();
        renderer.DrawWorld(world,camera,(float)width/height);
        renderer.DrawFallingBlocks(world,clock.Alpha,camera);
        DrawDroppedItems();
        DrawPlayerAvatar(Vector3.Lerp(previousFeet,feet,clock.Alpha));
        DrawRemotePlayers();
        rendererCpuMilliseconds=Stopwatch.GetElapsedTime(renderStart).TotalMilliseconds;
        if(circuitDebug)DrawCircuitLines(eye);
        // Wires and levers are flat models, so a full-cube crack overlay would float around them.
        if(mining is {} broken&&world.Get(broken) is not (Block.Wire or Block.Lever))renderer.DrawCracks(broken,mineTime/MineDuration(world.Get(broken)));
        if(!hudHidden&&target is {} hit)Gfx.DrawCubeWires(hit.Hit.Center,1.015f,1.015f,1.015f,Color.White);
        Gfx.EndMode3D();
        if(world.Get(new((int)MathF.Floor(camera.Position.X),(int)MathF.Floor(camera.Position.Y),(int)MathF.Floor(camera.Position.Z)))==Block.Water)
            Gfx.DrawRectangle(0,0,Gfx.GetScreenWidth(),Gfx.GetScreenHeight(),new Color(28,70,170,110));
        if(!hudHidden&&perspective==0)DrawHand();
        DrawPeerNames(camera);
        if(hudHidden&&!multiplayerOpen&&!paused&&!inventoryOpen&&!settingsOpen&&!newWorldOpen){Gfx.EndDrawing();return;}
        DrawHud(width,height,target);
        DrawChat(width,height);
        if(paused&&!settingsOpen&&!multiplayerOpen&&!newWorldOpen)DrawPauseMenu();
        if(debugOverlay)DrawEngineOverlay();
        if(circuitDebug)DrawCircuitPanel(target);
        if(inventoryOpen&&!settingsOpen)DrawPalette();
        if(drawSettings&&settingsOpen)DrawSettingsPanel();
        if(newWorldOpen)DrawNewWorldPanel();
        if(drawMultiplayer&&multiplayerOpen)DrawMultiplayerPanel();
        Gfx.EndDrawing();
    }
}
