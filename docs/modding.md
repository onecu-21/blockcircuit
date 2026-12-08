# 모드 API

Fabric과 같은 구조와 이름을 쓰는 C# API다. **Java로 만든 Fabric 모드(jar)는 실행할 수 없다.** 게임이 C#이라 모드도 .NET 10 DLL이다.

## 설치

모드 DLL을 `%LOCALAPPDATA%\BlockCircuit\mods`에 넣고 게임을 다시 켠다. 타이틀 화면에 불러온 수와 문제 수가 나오고, 자세한 내용은 `game.log`에 있다. 모드는 플레이어 권한으로 실행되는 일반 코드이므로 믿는 것만 넣는다.

## 만들기

`examples/ruby-mod/`가 전체 예제다.

```powershell
dotnet build examples/ruby-mod -c Release
Copy-Item examples/ruby-mod/bin/Release/net10.0/RubyMod.dll "$env:LOCALAPPDATA/BlockCircuit/mods/"
```

| Fabric | 여기 |
|---|---|
| jar 안의 `fabric.mod.json` | DLL에 포함한 `fabric.mod.json` (`schemaVersion`, `id`, `version`, `name`, `environment`, `entrypoints.main/client`, `depends`) |
| `ModInitializer`, `ClientModInitializer` | 같은 이름의 인터페이스 |
| `Identifier.of` | `Identifier.Of` |
| `Registry.register(Registries.BLOCK, …)` | `Registry.Register(Registries.BLOCK, …)`, `Registries.ITEM` |
| `ServerTickEvents.START/END_SERVER_TICK` | 같은 이름 |
| `PlayerBlockBreakEvents.BEFORE/AFTER` | 같은 이름. `BEFORE`가 `false`를 반환하면 취소 |
| `UseBlockCallback.EVENT` | 같은 이름. 레버와 `.Interactable()` 블록에서만 발생 |
| `data/<modid>/recipe/*.json` | `crafting_shaped`, `crafting_shapeless` |
| `assets/<modid>/textures/block/<name>.png` | 16×16, 같은 이름의 블록에 자동 적용 |

- `depends`의 게임 id는 `blockcircuit`(현재 0.6.0)이다. 버전 조건은 `*`, `1.2.3`, `>=`, `>`, `<=`, `<`를 공백으로 이어 쓴다.
- 등록은 `OnInitialize` 안에서만 가능하다. 블록을 등록하면 같은 id의 아이템도 생긴다.
- 월드 변경은 `world.Get`, `world.SetBlockState`를 쓴다.
- 이벤트는 싱글플레이와 호스트에서만 발생한다. 예외를 던진 리스너는 해제하고 로그에 남긴다.
- 초기화에 실패하거나 의존성이 없는 모드는 건너뛴다.
- 멀티플레이는 블록·아이템·레시피 구성이 같아야 접속된다.
- 모드를 빼도 월드의 모드 블록은 Stone으로 보일 뿐 원래 id가 저장에 남는다.
- 텍스처를 적용할 수 있는 블록은 내장 블록을 포함해 256개까지다.

## 없는 것

Mixin(게임 코드 변조), 블록 엔티티, 몹·엔티티, 명령어, GUI, 아이템 텍스처, 모드 설정 화면은 지원하지 않는다.
