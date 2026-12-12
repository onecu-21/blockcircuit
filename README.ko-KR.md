# Block Circuit — .NET 복셀 샌드박스

[English](README.md) · 한국어

> 한국어 문서는 [GitHub Wiki](https://github.com/onecu-21/blockcircuit/wiki)에도 있습니다.

Block Circuit은 C# / .NET 10으로 만들고 Vulkan으로 그리는 3D 복셀 게임입니다. 싱글플레이, IP 직접 접속 멀티플레이, 채굴, 블록 건축, 레버·전선·램프 회로가 있습니다. Minecraft에서 영감을 받은 독립 프로토타입이며, Minecraft의 코드나 에셋은 쓰지 않습니다.

**설치 가능한 블록 179종과 막대 아이템**, 36칸 인벤토리(9칸 핫바 포함), 2×2 / 3×3 제작이 들어 있습니다. 검색할 수 있는 블록 라이브러리와 절차적으로 만든 픽셀 텍스처도 그대로 있습니다. 새 세계는 블록마다 128개로 시작하며, 핫바에 들어가지 않는 것은 인벤토리에서 꺼낼 수 있습니다.

세계 데이터는 16×16×16 청크로 나뉩니다. 바뀐 청크만 다시 메시를 만듭니다(greedy meshing, GPU 메시 캐시). 플레이어 주변의 청크는 백그라운드에서 생성·적재하고, 먼 청크는 저장한 뒤 메모리와 GPU에서 해제합니다. 예전의 40×28×40 영역을 넘어 음수 좌표로도 걸어갈 수 있습니다. 새 지형은 높이 0–63에 생성되며, 건축과 비행은 255까지 올라갑니다. float 정밀도 때문에 플레이 좌표는 X/Z ±1,000,000으로 제한하고, 저장 좌표는 정수 범위 전체를 유지합니다. 구조, 검증 방법, 계획은 [ENGINE-NOTES.md](ENGINE-NOTES.md)를 보세요.

그 밖의 기능: **20 TPS 고정 시뮬레이션, 바뀐 회로망만 갱신, 실행 취소 / 다시 실행, 충돌이 있는 비행, 설정 화면**. 핫바 배치와 화면·마우스 설정은 실행을 넘어 유지됩니다.

## 내려받기

`main`에 푸시한 것이 Linux와 Windows 검사를 통과할 때마다 GitHub Release(`main-N`)가 게시됩니다. [Releases](https://github.com/onecu-21/blockcircuit/releases/latest)를 보세요.

| 파일 | 용도 |
|---|---|
| `BlockCircuit-client-win-x64.msi` | Windows용 게임 설치 파일. `Program Files\BlockCircuit`에 설치하고 시작 메뉴 바로가기를 만듭니다. |
| `BlockCircuit-client-linux-x64-jit.zip` | 네이티브 라이브러리를 포함한 Linux 클라이언트. |
| `BlockCircuit-server-win-x64-jit.exe`, `BlockCircuit-server-linux-x64-jit` | 창 없는 전용 서버. |
| `*.sha256` | SHA-256 체크섬. |

.NET을 따로 설치할 필요는 없습니다. 클라이언트는 Windows 또는 Linux x64와 Vulkan 1.1을 지원하는 GPU나 드라이버가 필요합니다. 자세한 내용은 [docs/RELEASE-RUNNING.md](docs/RELEASE-RUNNING.md)에 있습니다.

**업데이트.** 설치한 Windows 빌드는 시작할 때 최신 릴리스를 확인합니다. 새 빌드가 있으면 타이틀 화면에 **Update to v0.1.N**이 나타나며, 누르면 MSI를 내려받아 SHA-256을 확인하고 설치 프로그램을 시작합니다. 로컬 빌드는 스스로 업데이트하지 않습니다.

소스: **Code → Download ZIP**을 쓰거나 저장소를 clone하세요. `bin/`, `obj/`, `dist/`는 빌드가 만듭니다. 개발은 `Developing`에서 하며, `main`에 푸시하면 릴리스됩니다. [docs/releases.md](docs/releases.md)를 보세요.

## 첫 실행

타이틀 화면에서 **Singleplayer → 세계 선택 / Create New World → Game과 World 설정 → 입장**을 고릅니다. **Esc → Save and Quit to Title**은 저장하고 돌아갑니다. 기존 저장은 목록에 나타나며, 새 세계를 만들어도 이전 세계는 건드리지 않습니다. [시작 화면 UX 설명](docs/startup-ux.md)과 [검증 기록](docs/validation/startup-ux/README.md)을 보세요.

## 그래픽과 자연 지형

![실제 게임에서 본 시드 2026의 새 조명과 자연 지형](terrain-preview.png)

따뜻한 조명이 태양을 따르고, 환경광, 카메라 각도를 따라가는 하늘과 태양, 거리 안개가 있습니다. 잔디, 흙, 돌, 잎의 지나친 픽셀 노이즈와 격자 이음새를 줄였습니다. **F1**을 누르면 스크린샷용으로 HUD를 숨깁니다.

새 세계는 생성 화면에서 이름, 시드, 지형 종류를 정해 만듭니다. 자연 지형(버전 3)에는 넓은 평원과 숲, 드문 큰 산, 호수와 사막이 있고 지하에는 동굴과 작은 광맥이 있습니다. 물은 흐르지 않으며, Space로 헤엄쳐 올라옵니다. 구현과 참고 자료는 [GRAPHICS-TERRAIN.md](GRAPHICS-TERRAIN.md)에 있습니다.

저장한 세계는 원래 블록 상태 그대로 불러옵니다. 스트리밍 지형은 예전 영역 밖에 생성되며, 모래·붉은 모래·자갈은 중력을 따릅니다. 세계마다 저장 폴더가 따로 있습니다.

엔진 자세히 보기: [구조](docs/architecture.md), 단계별 상태와 검증 조건이 있는 [로드맵](docs/roadmap.md), [.NET 10 기준선](docs/baseline/2026-11-04/README.md).

## IP 직접 접속 멀티플레이

타이틀 화면의 **Multiplayer**에서 호스트의 IP, 포트, 비밀번호를 입력하고 **JOIN BY IP**를 누릅니다. 개인 세계는 열지 않습니다. 호스트가 되려면 Singleplayer에서 공유할 세계를 연 뒤 **F8 → HOST WORLD**를 고릅니다. 기본 포트는 TCP **25565**이며 **호스트 1명과 게스트 최대 8명**입니다. 같은 PC에서는 127.0.0.1을, 같은 네트워크에서는 호스트의 LAN IP를 쓰세요.

건축, 채굴, 회로, 플레이어 위치는 공유합니다. 인벤토리와 제작 재료는 플레이어마다 따로이며, 다시 접속한 플레이어는 같은 로컬 프로필에서 아이템을 돌려받습니다. 개인 세계에서 접속할 때는 먼저 저장하고, **F8 → LEAVE / CLOSE SESSION**으로 돌아옵니다. 타이틀 화면에서 접속했다면 타이틀 화면으로 돌아가며, Esc → **Disconnect**도 타이틀로 돌아갑니다. 공유 세계는 호스트가 저장합니다. 인터넷으로 플레이하려면 TCP 포트를 인터넷에서 닿을 수 있게 직접 설정해야 합니다.

창 없는 **전용 서버**는 따로 내려받습니다. `--bind 0.0.0.0 --port 25565 --world data/world.json`으로 실행하고, 비밀번호는 `BLOCKCIRCUIT_SERVER_PASSWORD` 환경 변수에 설정합니다. `--help`에 모든 옵션이 나옵니다.

[멀티플레이](docs/multiplayer.md)와 [실제 TCP·그래픽 검증](docs/validation/multiplayer/README.md)을 보세요.

## 조작

지원하는 동작은 [Minecraft 공식 조작](https://www.minecraft.net/article/minecraft-controls)의 PC 기본값을 따릅니다. 예전 8칸 핫바 배치는 유지하고 9번 칸에 유리를 더했습니다. 스크린샷은 데이터 폴더의 `screenshots/`에 저장됩니다.

이 게임만의 추가 단축키: 회로 디버거(F4), 새 세계(F6), 설정(F10), 저장 / 불러오기(Ctrl+S / O), 실행 취소 / 다시 실행(Ctrl+Z / Y). 보조 손 교체(F)와 채팅(T)은 지원하지 않으며 배정도 없습니다.

| 입력 | 동작 |
|---|---|
| WASD / 마우스 | 이동 / 시점 |
| Space | 점프. 누르고 있으면 착지 후 계속 점프 |
| 물속에서 Space | 위로 헤엄. 둑 위로 올라오기 |
| 왼쪽 Ctrl / W 두 번 | 달리기 |
| 왼쪽 Shift | 웅크리기. 땅에서는 낭떠러지로 떨어지지 않음 |
| 마우스 왼쪽 누르고 있기 | 채굴. 시간은 재료에 따라 다름 |
| 마우스 오른쪽 | 레버 전환 / 블록 설치(누르고 있으면 계속 설치). Shift와 함께면 전환 대신 설치 |
| 1–9 / 마우스 휠 | 핫바 칸 선택 |
| 마우스 가운데 버튼 | 바라보는 블록을 현재 핫바 칸에 배정 |
| E | 칸 인벤토리와 2×2 제작 열기 / 닫기. **LIBRARY**는 검색 화면으로 전환 |
| 제작대 우클릭 | 3×3 제작 열기 |
| Q / Ctrl+Q | 아이템 하나 / 선택한 묶음 전체 버리기 |
| Ctrl+Z / Ctrl+Y | 마지막 편집 실행 취소 / 다시 실행 |
| Space 두 번 | 비행 전환 (블록 충돌은 유지) |
| 비행 중 Space / 왼쪽 Shift | 상승 / 하강. 바닥에 닿으면 비행 종료. 비행을 꺼도 관성은 유지 |
| H | 조작 도움말 보이기 / 숨기기 |
| F1 | HUD 보이기 / 숨기기 |
| F6 | 현재 세계를 저장하고 타이틀로 돌아가 새 세계 화면 열기 |
| F8 | IP 멀티플레이 호스트, 접속, 나가기 |
| F3 | 엔진 디버그 정보 보이기 / 숨기기 |
| F4 | 회로 디버그 정보와 신호 세기 보이기 / 숨기기 |
| F2 | 스크린샷 |
| F5 | 1인칭 → 뒤에서 본 3인칭 → 앞에서 본 3인칭 |
| Ctrl+S / Ctrl+O | 세계 저장 / 불러오기 |
| F10 | 설정 열기 / 닫기 |
| Esc | 열린 화면 닫기 또는 게임 메뉴 열기. 저장하고 타이틀로 돌아갈 수 있음 |
| 창 닫기 | 자동 저장 후 종료 |

인벤토리나 제작 창이 열려 있으면 이동과 채굴이 멈춥니다. 왼쪽 클릭은 옮기기·합치기·바꾸기, 오른쪽 클릭은 나누기 또는 하나 놓기, 끌기는 분배, Shift 클릭은 빠른 이동입니다. 결과 칸을 클릭하면 재료를 써서 제작하고, Shift 클릭하면 공간이 허용하는 만큼 반복합니다. 제작 재료와 커서의 아이템도 저장됩니다. 자세한 내용과 JSON 레시피 34개는 [인벤토리와 제작](docs/inventory.md)을 보세요.

예전 블록 라이브러리는 **LIBRARY**로 엽니다. 바꿀 칸은 아래 칸을 클릭하거나, 검색창에 입력 중이 아닐 때 **1–9**로 고른 뒤 원하는 블록을 클릭합니다. **E(검색 중이 아닐 때) / Esc / CLOSE**로 닫고 고른 블록을 설치하세요. 칸에 배정해도 수량은 늘지 않으며, 설치하면 하나 줄고 채굴하면 돌아옵니다.

왼쪽 분류 버튼으로 재료를 고르고 검색창을 클릭하면 `diamond`, `cherry`, `blue`처럼 **영어 블록 이름**으로 검색합니다. 검색은 현재 분류 안에서 하므로 전체를 찾으려면 `All blocks`를 고르세요. 페이지는 마우스 휠, `PREV` / `NEXT`, 또는 검색창에 입력 중이 아닐 때 **PageUp / PageDown**으로 넘깁니다.

싱글플레이에서 실행 취소는 **성공한 채굴·설치·레버 동작 128개**까지 기억합니다. 멀티플레이는 공유 수량과 편집의 충돌을 피하려고 실행 취소 / 다시 실행을 지원하지 않습니다. 받침을 캘 때 회수된 전선과 레버, 인벤토리 수량은 같은 동작으로 되돌아옵니다. 새 편집을 하면 다시 실행 기록이 지워지고, 세계를 불러오면 둘 다 지워집니다. 플레이어 몸 안에 블록을 되돌리는 것은 거부합니다. 기록은 종료하면 사라집니다. 시뮬레이션이 세계를 직접 바꾸면(블록 낙하, 청크 해제 등) 수량 복원이 충돌하지 않도록 편집 기록을 지웁니다.

추가 문서: [물리](docs/physics.md)(20 TPS 이동, 점프, 입력 버퍼, 검증), [스트리밍](docs/streaming.md)(작업 예산, 저장, 좌표 한계), [낙하 블록](docs/falling-blocks.md)(대상, 착지와 저장 규칙), [레지스트리](docs/registries.md)(등록, 이벤트, 모드 ID 유지), [저장](docs/storage.md)(청크 상태, 원자적 저장, 복구).

## 화면과 조작 설정

**F10**에서 목표 FPS(30 / 60 / 120 / 144 / 240 / 무제한), 시야각(60–100°), 마우스 감도, 그리기 거리(32–128블록)를 바꿉니다. 기본값은 60 FPS, FOV 72°, 감도 1.00×, 64블록이며 감도 범위는 0.40×–2.40×입니다. 이동, 채굴, 설치, 회로 변화는 FPS와 관계없이 초당 20틱으로 돌아갑니다.

변경은 바로 적용됩니다. **SAVE**는 설정과 핫바 9칸, 선택한 칸을 앱 데이터 폴더의 `settings.json`에 저장합니다. Ctrl+S나 정상적인 세계 종료도 저장합니다. **RESET DEFAULTS**는 설정과 핫바를 되돌립니다. 설정 파일이 없으면 기본값으로 시작하고, 읽을 수 없거나 형식이 잘못되면 기본값으로 시작하며 안내를 보여 줍니다.

## 캐릭터 스킨

Minecraft Java 형식의 64×64 PNG(예전 64×32 형식도 가능, 최대 48 KB)를 게임 창에 끌어다 놓습니다. 겉 레이어와 3픽셀 팔(slim) 스킨을 지원하며, slim 여부는 오른팔의 네 번째 열이 투명한지로 판별합니다. 파일은 앱 데이터 폴더의 `skin.png`로 복사되며 설정의 **REMOVE SKIN**으로 지웁니다. 3인칭(F5), 1인칭 팔, 다른 멀티플레이어에게 보입니다. 접속 중에 바꾼 스킨은 다시 접속한 뒤에 다른 사람에게 보입니다.

## 모드

Fabric과 비슷한 구조의 C# 모드 API가 있습니다(Java Fabric 모드는 실행할 수 없음). DLL을 앱 데이터 폴더의 `mods`에 넣습니다. [docs/modding.md](docs/modding.md)를 보세요.

## 블록 라이브러리

공기와 설치할 수 없는 기반암을 빼고 **179**종이 있습니다.

| 분류 | 수 | 대표 블록 |
|---|---:|---|
| 자연 | 14 | 잔디, 흙, 모래, 붉은 모래, 자갈, 점토, 눈, 얼음, 진흙, 이끼, 균사체 |
| 목재 | 25 | 참나무, 자작나무, 가문비나무, 정글나무, 아카시아, 짙은 참나무, 맹그로브, 벚나무의 원목·판자·잎과 제작대 |
| 석재 | 39 | 돌, 조약돌, 석재 벽돌, 화강암, 섬록암, 안산암, 심층암, 흑암, 사암, 흑요석, 석영, 프리즈머린 |
| 광물 | 22 | 석탄·철·구리·금·레드스톤·청금석·다이아몬드·에메랄드·석영 광석, 광물 블록, 산화 단계별 구리 |
| 유리 | 17 | 투명 유리와 16색 |
| 양털 | 16 | 16색 |
| 콘크리트 | 16 | 16색 |
| 테라코타 | 16 | 16색 |
| 장식 | 11 | 호박, 수박, 건초 더미, 스펀지, 발광석, 바다 랜턴, 벌집, 꿀, 슬라임, 마그마, 자수정 |
| 회로 | 3 | 신호 전선, 레버, 회로 램프 |

나무결, 벽돌 줄눈, 광석, 천은 게임이 만드는 텍스처로 구별합니다. 일반 재료와 장식은 정육면체 건축 블록입니다. **모래, 붉은 모래, 자갈은 받침이 없으면 떨어져 착지하며**, 떨어지는 블록의 위치·속도·블록 데이터는 저장됩니다. 얼음 미끄러짐, 슬라임 반동, 꿀의 끈적임, 마그마 피해, 스펀지의 물 흡수, 시간에 따른 구리 산화는 구현하지 않았습니다. 발광석과 바다 랜턴은 밝게 보이지만 동적 조명을 내지 않습니다. 레드스톤 광석은 채굴용 블록일 뿐이며, 회로 신호는 `Circuit` 분류의 부품을 씁니다.

## 게임 모드

세계를 만들 때 Game 탭에서 고르며, 나중에 바꿀 수 없습니다.

| 모드 | 블록 | 비행 | 체력 |
|---|---|---|---|
| Creative | 무제한, 즉시 채굴 | 가능 | 없음 |
| Survival | 빈손으로 시작해 채굴로 모음 | 불가 | 낙하·익사 피해, 느린 회복 |
| Adventure | 부수거나 설치할 수 없음. 레버와 제작대는 사용 가능 | 불가 | Survival과 같음 |

죽으면 시작 지점에서 다시 시작하고 아이템은 유지합니다. 배고픔과 몹은 없습니다. 게임 모드가 생기기 전에 만든 세계는 Sandbox로 표시되며 예전처럼 블록 수가 유한하고 비행할 수 있습니다. 멀티플레이는 호스트 세계의 모드를 따르고, 게스트의 체력은 접속할 때마다 채워집니다.

## 세계와 저장

처음 실행하면 **Singleplayer / Multiplayer / Options / Quit Game** 타이틀이 나옵니다. Singleplayer에서 저장한 세계를 고르거나 **Create New World**를 누릅니다. 저장한 세계가 없으면 생성 화면이 먼저 열리고, Cancel은 빈 목록으로 돌아갑니다. 타이틀 화면이나 목록에 있는 동안에는 지형을 생성하지 않고 저장 파일도 쓰지 않습니다.

생성 화면의 **Game** 탭에서 이름을, **World** 탭에서 시드와 **Natural / Classic** 지형을 정합니다. 시드는 -2147483648부터 2147483647까지의 정수이며 비워 두면 무작위입니다. Classic은 예전 시작 지형에서 출발하고 바깥에 새 지형이 이어집니다. **Ctrl+Tab / Ctrl+1 / Ctrl+2**로 탭을 바꿉니다.

세계 목록은 이름 검색, 선택, 두 번 클릭해 입장을 지원합니다. **Edit → Save Name / Make Backup**은 이름 변경과 백업이며, **Delete**는 확인을 받은 뒤 그 세계만 `trash/`로 옮깁니다. 게임 중에는 **Esc → Save and Quit to Title**로 저장하고 돌아갑니다. 저장에 실패하면 오류를 보여 주고 현재 세계에 남습니다. 조사한 공식 흐름과 화면별 동작은 [시작 화면 UX](docs/startup-ux.md)에 있습니다.

청크 지형과 지하 통로는 플레이어가 움직이면 계속 이어집니다. 아직 적재되지 않은 지형은 충돌 경계로 취급하며, 준비되면 지나갈 수 있습니다. 새 세계에는 시드에 따른 산, 평원, 동굴, 광석, 나무가 생깁니다. 플레이어에게는 중력과 블록 충돌이 있고, 맨 아래 기반암은 캘 수 없습니다.

플레이 중 Ctrl+O는 마지막으로 저장한 상태로 돌아가며, 창을 닫으면 현재 상태를 자동 저장합니다.

앱 데이터 폴더는 Windows에서 `%LOCALAPPDATA%\BlockCircuit`, Linux에서 `~/.local/share/BlockCircuit`입니다(.NET의 `LocalApplicationData`). 새 세계는 그 아래 `worlds/<GUID>/world.json`과 `world-info.json`에 저장되므로 이름이 같은 세계도 폴더가 다릅니다. `settings.json`, `multiplayer-profile.json`, `backups/`, `trash/`는 앱 데이터 폴더에 있습니다.

앱 데이터 루트의 `game.log`에 저장 결과와 설정·불러오기 오류가 기록됩니다. 오류가 표시되면 확인하세요.

**이전 버전의 저장도 불러옵니다.** 앱 데이터 폴더의 `world.json`이나 복구용 `world.json.bak`은 기존 세계로 인식되며, 목록을 여는 것만으로는 원본을 옮기거나 다시 쓰지 않습니다. 지형, 블록 수, 회로, 플레이어 위치는 유지됩니다. v1 저장을 변환할 때는 당시에 없던 블록의 시작 수량을 채웁니다. 예전 영역은 다시 생성하지 않고, 광석과 나무는 그 바깥의 새 영역에 배치합니다. 핫바 배치는 별도의 `settings.json`에 남습니다.

현재 저장 형식은 **v4**입니다. `world.json`에 세계 메타데이터와 청크 참조가 있고, `world.json.chunks/`에 16³ 청크별 문자열 ID 팔레트와 상태가 있습니다. 바뀐 청크만 새 파일로 쓰고, 저장이 끝날 때까지 이전 파일을 유지합니다. v1 / v2 / v3 파일도 읽으며, 처음 v4로 저장할 때 원본을 `backups/`에 보존합니다. 손상된 현재 저장은 검증된 `world.json.bak`에서 복구할 수 있습니다. 정상 v4 저장이나 Trash 항목을 옮길 때는 JSON, `.chunks/`, `.bak`을 함께 두세요. **Make Backup**이 만드는 v3 백업은 단독 파일입니다. 게임을 끄고 세계 폴더의 `world.json`으로 복사하면 복원됩니다. 형식과 한계는 [저장](docs/storage.md)을 보세요.

## 회로 만들기

1. 평평한 땅에 `Lever`를 놓습니다(기본 핫바 7번).
2. 레버 옆에 `Signal Wire`를 놓습니다(6번).
3. 전선 끝에 `Circuit Lamp`를 놓습니다(8번).
4. 레버를 보고 **마우스 오른쪽 버튼**을 누르면 전선과 램프가 켜집니다.

시작 위치 앞에 예제 회로가 있습니다. 레버는 신호 15를 내고 전선이나 램프를 하나 지날 때마다 1씩 줄어듭니다. 신호는 면으로 맞닿은 6방향 이웃에만 전달되며, 대각선 연결이나 일반 블록을 통한 전달은 없습니다. 램프는 신호를 받지만 넘겨주지 않습니다. 전선과 레버는 바로 아래에 단단한 블록이 필요하고, 받침을 캐면 회수됩니다. 전선을 끊으면 끊긴 부분은 바로 꺼집니다.

회로는 기본 레버, 전선, 램프까지입니다. 피스톤, 리피터, 비교기, 몹은 없습니다.

## 소스에서 실행하고 검증하기

.NET 10 SDK를 설치하고 이 폴더에서 실행합니다.

```bash
dotnet run -c Release
```

Linux는 데스크톱 디스플레이, Vulkan 드라이버, X11 라이브러리가 필요합니다. Windows와 Linux x64가 대상이며 macOS는 확인하지 않았습니다.

```bash
dotnet build -c Release
dotnet run -c Release -- --self-test
dotnet run -c Release -- --engine-tests
dotnet run -c Release -- --gameplay-tests
dotnet run -c Release -- --terrain-tests
dotnet run -c Release -- --controls-tests
dotnet run -c Release -- --streaming-tests
dotnet run -c Release -- --inventory-tests
dotnet run -c Release -- --multiplayer-tests
dotnet run -c Release -- --startup-tests
dotnet run -c Release -- --startup-smoke-test
dotnet run -c Release -- --benchmark
dotnet run -c Release -- --circuit-benchmark
dotnet run -c Release -- --physics-benchmark
dotnet run -c Release -- --storage-benchmark
dotnet run -c Release -- --streaming-benchmark
dotnet run -c Release -- --falling-benchmark
dotnet run -c Release -- --inventory-benchmark
dotnet run -c Release -- --multiplayer-benchmark
dotnet run -c Release -- --multiplayer-session-benchmark
dotnet run -c Release -- --streaming-soak-test
```

`./scripts/validate.ps1`은 빌드한 뒤 모든 headless 검사를 실행합니다. 네이티브 스모크 테스트와 벤치마크까지 하려면 `-Graphics -Benchmarks`를 붙이세요. CI는 Linux와 Windows에서 headless 검사, 예제 모드, 네이티브 Vulkan 스모크 테스트(검증 레이어를 켠 소프트웨어 Vulkan), 게시한 실행 파일을 확인합니다. 이전 검증의 로그와 스크린샷은 [시작 화면 UX](docs/validation/startup-ux/README.md), [Phase 05](docs/validation/phase05/README.md), [멀티플레이](docs/validation/multiplayer/README.md)에 있으며, 작성 당시의 상태를 적은 기록입니다.

`--benchmark`는 CPU 메시 생성과 편집 부하를 `benchmark-results.json`에, `--circuit-benchmark`는 회로 계산 부하를 `circuit-benchmark-results.json`에 씁니다. CPU 벤치마크는 실제 GPU FPS 측정과 구분합니다. 결과와 측정 범위는 [엔진 노트](ENGINE-NOTES.md)에 있습니다.

디스플레이가 있는 컴퓨터에서 아래 명령은 각각 30프레임을 그리고 미리보기 PNG를 저장한 뒤 종료합니다. 스모크 테스트는 기존 저장을 불러오거나 덮어쓰지 않습니다.

```bash
dotnet run -c Release -- --smoke-test
dotnet run -c Release -- --palette-smoke-test
dotnet run -c Release -- --showcase-smoke-test
dotnet run -c Release -- --terrain-smoke-test
```

| 명령 | 출력 | 내용 |
|---|---|---|
| `--smoke-test` | `smoke-test.png` | 기본 세계와 게임 화면 |
| `--palette-smoke-test` | `palette-preview.png` | 블록 라이브러리 |
| `--showcase-smoke-test` | `blocks-preview.png` | 전체 블록 전시 |

실제 Vulkan 장치에서 GPU 캐시 갱신과 수명을 확인하려면:

```bash
dotnet run -c Release -- --engine-smoke-test
dotnet run -c Release -- --gameplay-smoke-test
dotnet run -c Release -- --controls-smoke-test
dotnet run -c Release -- --streaming-smoke-test
dotnet run -c Release -- --inventory-smoke-test
dotnet run -c Release -- --multiplayer-smoke-test
```

`--engine-smoke-test`는 멈춘 장면에서 메시 재생성이나 GPU 업로드가 없는지, 블록 편집과 청크 경계에서 필요한 청크가 갱신되는지, 램프 전원이 모양에 반영되는지, 청크를 없애고 세계를 다시 불러올 때 GPU 자원이 해제되는지 확인하고 `engine-smoke-results.json`을 씁니다. `--gameplay-smoke-test`는 새 게임플레이 기능을 검증하고 `gameplay-smoke-results.json`과 `gameplay-preview.png`를 씁니다. 범위와 측정값은 [엔진 노트](ENGINE-NOTES.md)를 보세요.

## 릴리스 빌드

```bash
dotnet publish -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=false -o dist/publish
```

Windows 설치 파일은 WiX로 `Installer/BlockCircuit.wxs`에서 만듭니다(`wix build Installer/BlockCircuit.wxs -d Version=0.1.N -d SourceDir=dist/publish -arch x64 -o BlockCircuit-client-win-x64.msi`). CI는 `main`에 푸시할 때마다 이 과정을 모두 합니다. 게시하고, `Assets` 폴더 없이 게시한 실행 파일을 시험하고, MSI를 만들어 모두 릴리스에 첨부합니다. `package.py`와 `scripts/package-release.ps1`은 소스와 Windows ZIP을 만드는 예전 로컬 패키징 도구입니다.

## 라이선스

제3자 구성 요소의 라이선스는 `licenses/`에 있습니다. UI 글꼴 IBM Plex Sans는 SIL Open Font License 1.1을 따르며 전문은 `Assets/fonts/OFL.txt`에 있습니다. 의존성 목록은 프로젝트 파일에 있습니다.
