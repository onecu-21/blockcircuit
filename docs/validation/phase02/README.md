# Phase 02 validation — .NET 10

Debug and Release each built with 0 warnings and 0 errors and passed the existing 270 checks plus 37 Registry and 16 settings checks, 323 in total. All 7 Release OpenGL modes also passed. In the 125 engine frames, 0 rebuilds / uploads in 118 still frames and 0 VBOs after shutdown were confirmed.

Changes: Content/ Registry and the persistent ID table, Events/, World.cs and World/RegistryPersistence.cs and AtomicSave.cs, int chunk IDs, Registry-based mesh / icon / palette / hotbar and tick events, and the checks dedicated to the old save format kept. The detailed contract follows [registries.md](../../registries.md).

The originals of the mesh / circuit / physics CPU benchmarks and managed allocation are kept in this folder. With int IDs the filled array of a chunk grows from 4096 bytes to 16384 bytes, and dynamic content IDs are preserved. No numeric improvement is claimed as an optimization result. GPU frame latency and long-run memory were not measured in this CPU sample.

Following the user's instruction, work went only as far as git add, with no new commit or push. Phase 03 starts after this verification.
