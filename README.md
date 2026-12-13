# Malco

StarCraft: Remastered 화면 안에 일꾼 수, 유닛·건물 수, 업그레이드 진행, 명령선 같은 정보를 그려 주는 HUD입니다. 게임 상태는 BWRAPI의 `BwrApi.Client`로 읽고, 그림은 게임 화면 안에 직접 그립니다. 별도 창은 없고 작업 표시줄 알림 영역(트레이)에 아이콘만 둡니다.

Malco는 Blizzard Entertainment와 관계가 없는 비공식 도구입니다. StarCraft는 Blizzard Entertainment의 상표입니다.

## 지원 환경

- Windows 64비트, StarCraft: Remastered(x64·x86 게임 모두 지원). Malco는 x64 프로그램 하나로 두 판 모두에 붙습니다.
- Malco와 StarCraft는 같은 권한(둘 다 일반 권한 또는 둘 다 관리자)으로 실행해야 합니다. 다르면 트레이에 "실행 권한이 다름"이 표시됩니다.
- `BwrApi.Client`가 지원하지 않는 게임 판에서는 트레이에 "지원하지 않는 게임 버전"이 표시되고 HUD가 그려지지 않습니다.
- Malco를 켰을 때 StarCraft가 켜져 있지 않으면 Battle.net 앱에 실행을 요청합니다(트레이 메뉴와 설정의 "Malco를 켤 때 스타크래프트도 실행", 기본 켬)(Battle.net이 꺼져 있으면 앱부터 뜹니다). 32·64비트는 Battle.net 앱의 설정을 따릅니다. 요청은 게임이 뜰 때까지 5초마다, 30초 동안만 하고, 그 뒤에는 게임이 켜지기를 기다립니다. 업데이트로 Malco가 다시 켜질 때와 게임을 끈 뒤에는 요청하지 않습니다.

## 설치·업데이트·제거

- `Malco-<버전>-Setup.exe`를 실행하면 `%LOCALAPPDATA%\Programs\Malco`에 설치합니다(관리자 권한 불필요). 시작 메뉴의 Malco가 `Malco.Launcher.exe`를 엽니다. 설치 중 한국어·영어를 고르며 재설치해도 HUD 설정과 언어는 유지됩니다.
- Launcher가 시작할 때마다 서명된 업데이트 정보를 확인합니다(ECDSA P-256). 새 버전이 있으면 패치 노트와 함께 묻고, 필수 업데이트면 설치 전에는 Malco가 켜지지 않습니다. 새 버전이 시작 직후 오류로 끝나면 이전 버전으로 돌아갑니다.
- 실행 중에는 4시간마다 새 버전을 확인합니다. 선택 업데이트는 트레이 메뉴와 알림으로 알리고, 필수 업데이트는 경기가 끝난 뒤에 적용합니다.
- 제거는 Windows "앱 및 기능"에서 합니다. 설치 폴더의 설정·로그·내려받은 버전을 함께 지웁니다.
- 설정과 기록: `<설치 위치>\data\hud-layout.json`(설정), `<설치 위치>\logs\malco.log`, `logs\launcher.log`.
- `Malco.exe --quit`은 실행 중인 Malco를 끝냅니다.

## 기능

HUD 위젯(위치·크기·켜짐을 바꿀 수 있는 것):

- 일꾼 수(전체·쉬는 일꾼), 유닛 수, 건물 수
- 완료한 업그레이드·연구, 지금 시작할 수 있는 업그레이드·연구, 곧 끝나는 연구(남은 시간 `m:ss`)

게임 화면 위 표시:

- 선택한 유닛의 현재·예약 명령선, 생산 건물의 랠리 지점 선
- 미네랄·가스 일꾼 수 배지
- 공격받는 유닛 강조(처음에는 꺼짐)
- 해처리·레어·하이브 아래 라바 생성까지 남은 시간
- 에그·코쿤 위 변태 대상 아이콘, 수송선 탑승 정보
- 버로우한 유닛, 마법 남은 시간(선택 칸에도 표시, 패러사이트·옵티컬 플레어는 선택 칸에만)
- 기술 준비 표시(유닛 위 또는 선택 칸에 마나와 기술 사용 가능 여부, 처음에는 꺼짐)

글자는 게임 글꼴로 그리고, 아이콘은 게임 설치 자료에서 읽어 `data\icons.bin`에 보관합니다. Malco에는 게임 아이콘이 들어 있지 않고, 설정 화면의 기능 설명에 쓰는 게임 화면 사진만 들어 있습니다.

## 설정

설정은 게임 안에서 엽니다.

- 경기·리플레이 중과 메인 로비에서 `Ctrl+Shift+F8` 또는 트레이 메뉴 "Malco 설정".
- 게임 설정 화면(F10 → 설정, 메인 로비 설정)의 Malco 탭에서도 열 수 있습니다.
- 탭: 일반(G), 화면 정보판(S), 전장 위(B), 유닛 위 표시(U). 검색은 `Ctrl+F`, 닫기는 `O` 또는 `Esc`입니다. 바꾸면 바로 적용·저장합니다.
- 일반 탭에서 HUD 표시, "Malco를 켤 때 스타크래프트도 실행", 언어(한국어·English), 설정 되돌리기를 고릅니다.
- HUD 배치 편집(H): 경기·리플레이 중에만 쓸 수 있습니다. 위젯을 끌어 옮기고, 가장자리를 끌거나 방향키로 크기를 바꾸고, 아이콘 크기(작게·보통·크게)와 켜짐을 고릅니다. Enter 완료, `Esc` 취소입니다. 혼자 하는 일반 경기는 편집 중 일시정지합니다.
- 트레이 메뉴: Malco 설정, HUD 표시(이번 실행에만 적용), 표시 항목, 업데이트(있을 때), 종료.

설정 창은 `127.0.0.1`의 임의 포트로만 Malco와 통신합니다.

## 수집하는 정보

설치본은 익명 사용 통계를 `https://api.horangmalco.com/`로 보냅니다. 보내는 내용은 코드(`src/Malco.Telemetry`, `src/Malco/Telemetry`)에 있는 것이 전부이고, 설정에서 끄는 항목은 없습니다. 개발 빌드(설치본이 아닌 실행)는 환경 변수 `MALCO_TELEMETRY_URL`을 지정했을 때만 보냅니다.

- 설치마다 무작위로 만든 ID(`data\telemetry-installation-id.txt`), Malco 버전, 언어, 실행 방식(설치본·개발)
- 게임에 붙은 결과: 게임 판(x64·x86), 붙는 데 걸린 시간 구간, 실패 이유, 지원하지 않는 판이면 그 판의 식별값(이미지 크기·빌드 시각)
- 경기 시작·끝: 종족, 경기 종류(일반·리플레이·관전), 경기 시간(초), 켜져 있는 기능 이름, 설정 요약(켜진 기능·항목 개수, 언어, 곧 끝나는 연구 표시 방식)
- 오류 종류별 횟수, 업데이트 결과(이전·새 버전, 성공·취소·실패·되돌림, 필수 여부)

플레이어 이름, 파일 경로, 채팅, 맵 이름 같은 자유 문자열은 보내지 않습니다. 서버는 요청의 IP 주소를 받을 수 있습니다. 서버 쪽 규약은 서버 저장소를 따릅니다.

## 소스에서 빌드

필요한 것: Windows, .NET SDK 10, NativeAOT용 Visual Studio C++ 도구. `BwrApi.Client`(NuGet, C ABI 1.0) 패키지를 복원할 수 있어야 합니다.

```powershell
.\build.ps1 -Configuration Release [-PackageSource <BwrApi.Client 패키지 폴더>] [-PackagesPath <NuGet 폴더>] [-ArtifactsPath <출력 폴더>] [-Version <x.y.z>] [-SkipTests]
```

- 복원·빌드·시험·`Malco.exe`와 `Malco.Launcher.exe`의 `dotnet publish`를 한 번에 합니다. 결과는 `<ArtifactsPath>\publish\Malco\release_win-x64`와 `...\Malco.Launcher\release_win-x64`입니다.
- `-PackageSource`는 공개 feed에 없는 `BwrApi.Client` 패키지가 있는 폴더입니다. 패키지 버전은 `src/Malco/Malco.csproj`의 `BwrApiClientVersion`과 `src/Malco/packages.lock.json`이 정합니다.
- 제품 버전은 `Directory.Build.props`의 `Version` 하나입니다. `-Version`은 이번 빌드만 덮어씁니다.
- Launcher의 업데이트 주소와 서명 공개키는 `Malco.Launcher.csproj`의 `MalcoFeedUrl`·`MalcoFeedPublicKey`(빌드 때 `-p:`로 바꿀 수 있음)입니다.

## 릴리스 만들기

- `create-release-payload.ps1`: 본체 publish 폴더와 Launcher 실행 파일로 `payload.zip`(본체, `bwrapi.dll`·`bwrapi-inject.exe`, 고지 파일, `launcher\Malco.Launcher.exe`)을 만듭니다. Launcher에 feed 주소·공개키가 없으면 실패합니다.
- `package-installer.ps1`: 서명된 feed와 payload를 확인한 뒤 Inno Setup으로 `Malco-<버전>-Setup.exe`를 만듭니다(`packaging/installer`).
- 서명 feed 생성·게시는 별도의 서버 저장소가 맡습니다.

## 저장소 구조

- `src/Malco/`: HUD 본체(NativeAOT). `Link/`(게임 연결·읽기), `Scene/`(표시 → 도형), `Shell/`(트레이·단축키·종료), `Panel/`(게임 안 설정 창과 로컬 서버), `Settings/`·`Configuration/`(설정), `Shared/`(게임 자료 해석), `Updates/`, `Telemetry/`
- `src/Malco.Launcher/`: 시작·업데이트·되돌리기(NativeAOT)
- `src/Malco.Telemetry/`: 익명 사용 통계 전송 라이브러리
- `tests/`: `Malco.ContractTests`(본체), `Malco.Launcher.Tests`, `Malco.Telemetry.Tests`
- `packaging/installer/`: Inno Setup 스크립트와 언어 파일, `branding/`: 아이콘
- `build.ps1`, `create-release-payload.ps1`, `package-installer.ps1`: 빌드·릴리스 스크립트

## 라이선스·고지

[MIT 라이선스](LICENSE)입니다. 배포되는 `versions\<버전>\licenses\`에 `BwrApi.Client`와 .NET 런타임의 라이선스·고지가 들어 있습니다(`LICENSE.txt`는 Malco 라이선스).

- Malco를 사용해 만든 제품에는 Malco를 사용했다고 밝혀 주세요.
- Malco로 게임 핵이나 경기의 공정성을 해치는 도구를 만들지 마세요.
