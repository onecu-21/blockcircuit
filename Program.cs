using BlockCircuit;

if(args.Contains("--mod-tests")){ModTests.Run(args.SkipWhile(a=>a!="--mod-tests").Skip(1).FirstOrDefault());return;}
if(args.Contains("--startup-smoke-test")){Game.RunStartupSmoke();return;}
if(args.Contains("--startup-tests")){WorldLibraryTests.Run();StartupFlowTests.Run();UpdaterTests.Run();return;}
if(args.Contains("--multiplayer-smoke-test")){new Game(smoke:true).RunMultiplayerSmoke();return;}
if(args.Contains("--multiplayer-tests")){MultiplayerTests.Run();CommandTests.Run();return;}
if(args.Contains("--multiplayer-session-benchmark")){MultiplayerSessionBenchmark.Run();return;}
if(args.Contains("--multiplayer-benchmark")){MultiplayerBenchmark.Run();return;}
if(args.Contains("--inventory-smoke-test")){new Game(smoke:true).RunInventorySmoke();return;}
if(args.Contains("--inventory-benchmark")){InventoryBenchmark.Run();return;}
if(args.Contains("--streaming-soak-test")){StreamingSoak.Run();return;}
if(args.Contains("--streaming-smoke-test")){StreamingSmoke.Run();return;}
if(args.Contains("--inventory-tests")){InventoryTests.Run();InventoryGestureTests.Run();CraftingTests.Run();InventoryPersistenceTests.Run();return;}
if(args.Contains("--self-test")){SelfTests.Run();return;}
if(args.Contains("--streaming-tests")){StreamingTerrainTests.Run();StreamingPhysicsTests.Run();ChunkMeshSchedulerTests.Run();WorldStreamingTests.Run();StreamingSaveIntegrityTests.Run();FallingBlockTests.Run();FallingPersistenceTests.Run();return;}
if(args.Contains("--falling-tests")){FallingBlockTests.Run();FallingPersistenceTests.Run();return;}
if(args.Contains("--chunk-tests")){ChunkLifecycleTests.Run();ChunkPersistenceTests.Run();return;}
if(args.Contains("--registry-tests")){RegistryTests.Run();RegistrySettingsTests.Run();return;}
if(args.Contains("--engine-tests")){EngineTests.Run();ChunkLifecycleTests.Run();ChunkPersistenceTests.Run();RegistryTests.Run();RegistrySettingsTests.Run();return;}
if(args.Contains("--gameplay-tests")){GameplayTests.Run();WaterTests.Run();GameModeTests.Run();SkinTests.Run();return;}
if(args.Contains("--terrain-tests")){TerrainTests.Run();WorldSessionTests.Run();return;}
if(args.Contains("--controls-tests")){ControlsTests.Run();SneakTests.Run();CameraTests.Run();return;}
if(args.Contains("--falling-benchmark")){FallingBenchmark.Run();return;}
if(args.Contains("--streaming-benchmark")){StreamingBenchmark.Run();return;}
if(args.Contains("--storage-benchmark")){StorageBenchmark.Run();return;}
if(args.Contains("--physics-benchmark")){PhysicsBenchmark.Run();return;}
if(args.Contains("--benchmark")){EngineBenchmark.Run();return;}
if(args.Contains("--circuit-benchmark")){CircuitBenchmark.Run();return;}
bool smoke=args.Any(a=>a.EndsWith("smoke-test"));
bool terrainPreview=args.Contains("--terrain-smoke-test");
// Mods load for real play only, so smoke tests stay reproducible.
var mods=smoke?null:BlockCircuit.Modding.ModLoader.Load(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"BlockCircuit","mods"));
var game=new Game(smoke,terrainPreview,mods?.Registries);
if(mods is not null)game.ReportMods(mods);
game.Run(smoke,args.Contains("--palette-smoke-test"),args.Contains("--showcase-smoke-test"),
    args.Contains("--engine-smoke-test"),args.Contains("--gameplay-smoke-test"),terrainPreview,args.Contains("--controls-smoke-test"));
