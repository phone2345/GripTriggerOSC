# GripTriggerOSC

[English](README.md) | [繁體中文](README.zh-TW.md) | [简体中文](README.zh-CN.md) | [日本語](README.ja.md) | **한국어**

SteamVR 컨트롤러의 트리거와 그립이 "눌렸는지" 감지하고, 상태가 바뀔 때 OSC로 VRChat과 같은 PC의 다른 OSC 프로그램에 전송합니다. Windows x64와 Linux x64를 지원하며, 게임이 받는 입력에는 영향을 주지 않습니다.

## 설치

[Releases](https://github.com/phone2345/GripTriggerOSC/releases/latest)에서 다운로드하세요. 모두 .NET이 포함된 단일 실행 파일이므로 다른 것을 설치할 필요가 없습니다.

| 플랫폼 | 파일 |
| --- | --- |
| Windows x64 | `GripTriggerOSC-win-x64.exe` |
| Linux x64 | `GripTriggerOSC-linux-x64` |

1. SteamVR을 실행합니다.
2. 프로그램을 실행합니다.
   - Windows: `GripTriggerOSC-win-x64.exe`를 실행합니다. 디지털 서명이 없어 SmartScreen 경고가 표시될 수 있습니다.
   - Linux: 터미널에서 `chmod +x GripTriggerOSC-linux-x64 && ./GripTriggerOSC-linux-x64`를 실행합니다.
3. GripTriggerOSC가 백그라운드에서 실행 중이라고 표시된 뒤 창이 자동으로 닫힙니다. 문제가 있으면 창이 열린 채로 이유를 표시합니다.

메시지는 시스템 언어에 맞춰 영어, 번체 중국어, 간체 중국어, 일본어, 한국어로 표시됩니다. 그 밖의 언어에서는 영어로 표시됩니다. 언어 파일은 `src/GripTriggerOSC.Common/languages`에 있습니다.

다운로드한 파일은 실행기입니다. 프로그램을 고정된 폴더에 복사하고 SteamVR에 등록한 뒤 SteamVR과 함께 자동으로 시작되도록 설정하고, 버튼을 읽어 전송하는 백그라운드 프로그램 `GripTriggerOSC-Reader`를 시작합니다. 이후에는 다운로드한 파일을 삭제해도 됩니다.

| 플랫폼 | 설치 폴더 |
| --- | --- |
| Windows | `%LOCALAPPDATA%\GripTriggerOSC` |
| Linux | `~/.local/share/GripTriggerOSC` |

다음부터는 백그라운드 프로그램이 SteamVR과 함께 시작됩니다. 창은 표시되지 않으며, 메시지는 설치 폴더의 `log.txt`에 기록됩니다. SteamVR을 종료하면 프로그램도 종료됩니다.

- 자동 시작 끄기: SteamVR 설정의 "시작 오버레이 앱 선택"에서 GripTriggerOSC를 끕니다. 프로그램이 이 설정을 다시 켜지 않습니다.
- 업데이트: SteamVR을 종료한 뒤 새 버전을 한 번 실행합니다.
- 백그라운드 프로그램이 이미 실행 중이면 실행기는 실행 중이라는 안내만 표시합니다.
- Windows 방화벽 확인 창이 나타날 수 있습니다. mDNS가 UDP 5353을 수신해야 하기 때문이며, 같은 PC의 서비스만 처리합니다.

### 디버그 모드

누름과 뗌을 확인하려면 SteamVR 설정의 "시작 오버레이 앱 선택"에서 "GripTriggerOSC 디버그 모드"를 켭니다. 기본값은 꺼짐입니다. 백그라운드 프로그램이 다음에 시작될 때 콘솔 창이 표시됩니다.

- Windows: B로 SteamVR 바인딩 화면을 열고 Q로 종료합니다. 창을 닫아도 프로그램이 종료됩니다.
- Linux: 터미널에 `log.txt`의 내용을 표시합니다. 닫아도 프로그램은 종료되지 않습니다.

디버그 모드는 창 표시만 바꿉니다. SteamVR과 함께 시작하려면 같은 목록의 GripTriggerOSC도 켜져 있어야 합니다.

### 실행 옵션

| 옵션 | 기능 |
| --- | --- |
| (없음) | SteamVR에 등록하고 백그라운드 프로그램 시작 |
| `--extract <폴더>` | 설치하지 않고 프로그램 파일을 폴더에 쓰기만 함 |
| `--uninstall` | SteamVR에서 등록 해제 |

SteamVR 없이 OSC를 테스트하려면 설치 폴더의 `GripTriggerOSC-Reader --simulate`를 실행합니다. 창이 열리고 버튼 4개가 차례로 눌립니다.

## 누르는 힘 조정

기준값은 SteamVR 바인딩 설정에서 정합니다.

1. 바인딩 화면을 엽니다: SteamVR 설정 → 컨트롤러 → 컨트롤러 바인딩 관리에서 GripTriggerOSC를 선택합니다. 디버그 창에서는 B 키로도 열 수 있습니다.
2. 현재 바인딩을 편집하고 트리거 또는 그립의 "버튼" 모드에서 고급 설정을 엽니다.
3. 다음 두 값을 조정하고 저장합니다.
   - **클릭 활성화 기준**(기본값 0.5): 이 값을 넘으면 누른 것으로 봅니다. 클수록 더 세게 눌러야 합니다.
   - **클릭 비활성화 기준**(기본값 0.4): 이 값보다 낮아지면 뗀 것으로 봅니다. 경계에서 상태가 반복해서 바뀌지 않도록 위 값보다 작게 설정하세요.

| 컨트롤러 | 트리거 | 그립 |
| --- | --- | --- |
| Index(knuckles) | 당긴 정도 | 쥐는 힘(그냥 쥐고 있을 때 반응하지 않도록 터치 감지는 사용하지 않음) |
| Oculus / Meta Touch | 당긴 정도 | 당긴 정도 |
| HP Reverb G2 | 당긴 정도 | 당긴 정도 |
| Vive, Vive Cosmos, WMR | 당긴 정도 | 켜짐/꺼짐만 있으며 기준값 없음 |

다른 컨트롤러는 기본 바인딩이 없지만 같은 화면에서 직접 설정할 수 있습니다.

SteamVR 안의 이름은 SteamVR 언어에 맞춰 표시됩니다. 지원 언어는 영어, 번체 중국어, 간체 중국어, 일본어, 한국어, 독일어, 프랑스어, 스페인어, 포르투갈어(브라질), 러시아어입니다.

## VRChat 파라미터

VRChat 액션 메뉴에서 Options → OSC → Enabled를 켭니다. 아바타에는 다음 중 필요한 것만 추가하세요. 형식은 모두 **Bool**입니다.

| 파라미터 이름 | 의미 |
| --- | --- |
| `CtrlInput/LeftTriggerClick` | 왼쪽 트리거 눌림 |
| `CtrlInput/LeftGripClick` | 왼쪽 그립 눌림 |
| `CtrlInput/RightTriggerClick` | 오른쪽 트리거 눌림 |
| `CtrlInput/RightGripClick` | 오른쪽 그립 눌림 |

대소문자를 구분합니다. 다른 플레이어에게도 보이게 하려면 Expression Parameters에서 동기화(Synced)로 설정하세요.

파라미터를 추가하기 전에 해당 아바타로 OSC를 사용한 적이 있다면 액션 메뉴의 OSC에서 Reset Config를 선택하세요.

VRChat의 OSC 포트는 자동으로 찾으며, 찾지 못하면 `127.0.0.1:9000`으로 전송합니다. 아바타를 바꾸면 현재 상태를 다시 보냅니다.

## 다른 프로그램에서 받기

같은 PC의 OSCQuery 서비스를 자동으로 찾습니다. 버튼 상태를 받으려면:

1. mDNS로 `_oscjson._tcp` 서비스를 공개합니다.
2. `/?HOST_INFO`에서 `OSC_PORT`(UDP)를 제공합니다.
3. 노드 트리 `/`에 필요한 전체 주소를 공개하고 `ACCESS`를 2 또는 3(쓰기 가능)으로 설정합니다.

```
/CtrlInput/LeftTriggerClick
/CtrlInput/LeftGripClick
/CtrlInput/RightTriggerClick
/CtrlInput/RightGripClick
```

이 주소를 사용하는 것이 좋습니다. `/avatar/parameters/CtrlInput/...`도 받을 수 있지만, VRChat도 같은 파라미터를 전송하므로 보낸 쪽을 구분할 수 없습니다.

- 상태가 바뀌면 두 주소 모두로 전송하지만, 공개한 주소만 받습니다. 상위의 `/avatar`나 `/CtrlInput`만 공개하면 받을 수 없습니다.
- 값은 OSC Bool이며 형식 태그 `T` / `F`만 사용합니다. 인수 데이터는 없습니다.
- 처음 연결되면 현재 상태를 한 번 받고, 이후에는 바뀔 때만 받습니다. 프로그램이 정상 종료될 때는 모두 false를 전송합니다.
- 노드 트리는 5초마다 다시 읽으며, 3번 연속 실패하면 오프라인으로 봅니다.
- 같은 PC의 프로그램만 IPv4로 지원합니다.

이 프로그램도 `GripTriggerOSC-` 뒤에 6글자가 붙은 이름으로 OSCQuery 서비스를 공개하며, HTTP로 현재 `VALUE`를 읽을 수 있습니다.

## 제거

1. 등록을 해제합니다(SteamVR이나 백그라운드 버전이 실행 중이어도 됩니다).
   - Windows: `%LOCALAPPDATA%\GripTriggerOSC\GripTriggerOSC.exe --uninstall`
   - Linux: `~/.local/share/GripTriggerOSC/GripTriggerOSC --uninstall`
2. "SteamVR에서 제거했습니다"가 표시되면 설치 폴더를 삭제합니다.

## 빌드

.NET 10 SDK가 필요합니다.

- Windows: `powershell -ExecutionPolicy Bypass -File build.ps1`
- Linux: `bash build.sh`

실행 파일은 `dist/win-x64`와 `dist/linux-x64`에 생성됩니다. `v1.0.0` 같은 태그를 푸시하면 GitHub Actions가 테스트와 빌드를 실행하고 Release를 자동으로 만듭니다.

엔드투엔드 테스트는 가짜 OSCQuery 수신기와 `--simulate`를 사용해 실제 패킷을 확인합니다. 먼저 다른 GripTriggerOSC를 종료하세요.

```
dist/win-x64/GripTriggerOSC.exe --extract dist/files
dotnet run --project tests/FakeReceiver -c Release -- dist/files/GripTriggerOSC-Reader.exe
```

이 프로젝트는 [MIT 라이선스](LICENSE.txt)를 따릅니다. 타사 구성 요소의 라이선스는 [THIRD-PARTY-NOTICES.txt](THIRD-PARTY-NOTICES.txt)를 참고하세요.
