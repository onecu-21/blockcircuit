# 브랜치와 자동 릴리스

개발은 **Developing**, 배포는 **main**을 사용한다. main은 GitHub 기본 브랜치를 유지하며 대소문자를 구분한다.

| 이벤트 | 빌드·검사·패키징 | GitHub Release |
|---|---|---|
| Developing push | 실행 | 발행하지 않음 |
| main push | 실행 | Linux와 Windows 검사 성공 후 발행 |
| main/Developing 대상 PR | 실행 | 발행하지 않음 |
| Actions 수동 실행 | 실행 | 발행하지 않음 |

main에 반영해 push한 커밋을 배포한다. 빌드·검사·패키징 실패 시 릴리스하지 않는다. 브랜치 보호 규칙이나 승인 정책은 별도 설정이며 이번 파일 변경으로 설정하지 않는다.

## 작업 순서

처음 Developing을 원격에 만들 때, 변경을 커밋한 뒤 실행한다.

~~~powershell
git push -u origin Developing
~~~

이후 Developing에서 개발하고 main으로 PR을 만들어 반영한다. PR 병합으로 main이 갱신되면 자동 배포된다. 로컬에서 직접 반영하려면 작업이 커밋된 상태에서 실행한다.

~~~powershell
git switch main
git pull --ff-only origin main
git merge Developing
git push origin main
git switch Developing
~~~

기존 feature/inventory-crafting은 로컬 Developing으로 이름을 바꿔 이력을 보존했다. 이 안내를 추가한 작업은 git add까지만 수행한다. 원격 Developing 생성과 워크플로 활성화는 사용자가 커밋·push한 뒤 이루어진다.

## 릴리스 산출물

태그와 제목은 워크플로 실행 번호로 만든다. 예를 들어 태그 build-42, 제목 BlockCircuit build-42다. 자동 빌드 번호이며 프로젝트의 의미적 버전과는 별도로 관리한다.

- BlockCircuit-windows-x64.zip: self-contained .NET 10 Windows x64 게임, GLFW·shaderc·VC 런타임, 레시피, 라이선스와 문서. 전체 압축을 풀고 BlockCircuit.exe를 실행한다.
- BlockCircuit-source.zip: 검사한 checkout의 커밋에서 git archive로 만든 소스. 로컬 미커밋 파일이나 bin/obj/artifacts를 섞지 않는다.
- SHA256SUMS.txt: 두 ZIP의 SHA256 값.

Windows 작업이 scripts/package-release.ps1로 ZIP 필수 파일을 검사하고 체크섬을 생성한다. release 작업은 전송받은 ZIP의 체크섬을 다시 검사한다. 배포 커밋은 BUILD-INFO.txt와 GitHub 태그로 확인한다.

같은 실행을 재시도하면 같은 build-N 태그를 쓴다. 처음에는 draft를 만들고 업로드가 끝난 뒤 공개한다. 실패해 남은 draft는 재시도할 수 있고 이미 공개한 릴리스는 그대로 둔다. main push의 release 작업만 contents: write를 가지며 나머지 작업은 읽기 권한이다. 개인 토큰 대신 GITHUB_TOKEN을 사용한다. [GitHub 권한 문서](https://docs.github.com/en/actions/reference/workflows-and-actions/workflow-syntax), [공식 gh release create](https://cli.github.com/manual/gh_release_create).

Releases에서 최신 ZIP을 받을 수 있다. Developing 시험 빌드는 Actions 성공 실행의 release-packages 또는 BlockCircuit-windows-x64 아티팩트를 이용한다.

## 로컬 검증

PowerShell 7에서 CI와 같은 publish와 패키징을 수행한다.

~~~powershell
dotnet publish -c Release -r win-x64 --self-contained true -o dist/windows
Copy-Item -LiteralPath (Join-Path $env:WINDIR 'System32/vcruntime140.dll') -Destination dist/windows/
./scripts/package-release.ps1
~~~

소스 ZIP은 항상 커밋된 HEAD 기준이다. 패키지에 포함된 소스와 실행 파일을 일치시키려면 커밋된 checkout에서 실행한다.

2026-11-06 로컬에서 actionlint 1.7.12 Actions 검사, PowerShell 구문 검사, 실제 self-contained publish, ZIP 필수 파일·SHA256 검사를 통과했다. 게시할 실행 파일을 직접 실행한 --startup-smoke-test도 37개 항목이 통과했다. GitHub 서버에서의 업로드·공개는 아직 실행하지 않았다.
