# PoC 개발 계획

작성일: 2026-12-23. 상태: PoC 1~6 자동 검사 통과([결과](poc-results.md))

## 1. 측정한 환경

| 항목 | 값 |
|---|---|
| OS | Windows 11 Pro 26H2, 빌드 26300.10251, x64 |
| 화면 | 1920×1080 한 대, 96 DPI(100%) |
| SDK | .NET SDK 10.0.405 |

바탕화면을 읽기 전용으로 조사한 결과:

- 창 계층은 `Progman > SHELLDLL_DefView > SysListView32`이다. 24H2 이후 자료에 흔히 나오는 자식 `WorkerW`는 **없었다**. `Progman`에는 `WS_EX_NOREDIRECTIONBITMAP`이 있었다. 비공개 메시지 `0x052C`는 보내지 않았다.
- `IFolderView::GetSpacing`은 **76×100px**, 자동 정렬은 꺼짐, 아이콘 크기는 48이다.
- 아이콘 31개의 위치가 모두 `x = 14 + 76·열`, `y = 2 + 100·행`과 일치했다.
- 레지스트리 `IconSpacing`(-1125, 즉 75px)과 `GetDefaultSpacing`(96×49)은 실제 간격과 다르다. 격자 계산에 쓰지 않는다.

이 PC 한 대, 배율 하나에서 얻은 결과다. 다른 배율, 다중 모니터, Windows 10은 확인하지 못했다.

## 2. 기술 결정

### 언어와 UI: C# / WPF / .NET 10

| 후보 | 장점 | 단점 |
|---|---|---|
| **WPF (선택)** | 투명 창, 벡터 도형, 설정 UI가 내장됨 | 투명 창의 렌더링 비용, 런타임 크기 |
| WinUI 3 | 최신 UI | 투명 클릭 통과 오버레이에 별도 작업이 많고 배포가 무거움 |
| C++ / Win32 | 가볍고 제어 범위가 넓음 | 다각형 편집기와 설정 UI를 직접 만들어야 함 |
| Tauri / Electron | 웹 UI | 바탕화면 연동은 결국 네이티브 코드이고 메모리 부담이 큼 |

.NET 10(LTS)과 .NET 11(STS)은 모두 2028-11-14에 지원이 끝난다. 1년 더 검증된 10을 쓴다. .NET 8은 2026-11-10에 지원이 끝났다.

WPF 유지 조건은 PoC 1에서 측정한다. 미달하면 오버레이만 Win32로 바꾸고 설정창은 WPF로 둔다.

### 창 배치: 독립 창(A)을 먼저 검증

| 방식 | 장점 | 단점 |
|---|---|---|
| **A. 최상위 창을 Z 순서 맨 아래에 배치** | 문서화된 API만 사용, Explorer와 분리됨 | `Win+D` 때 가려질 수 있음, 테두리가 아이콘 위에 그려짐 |
| B. `SetParent`로 `Progman`에 삽입 | `Win+D`에 강하고 아이콘 뒤에 그릴 수 있음 | 비공개 구조에 의존, 입력 큐가 Explorer와 연결됨, DPI 모드가 다르면 자식 프로세스의 DPI 모드가 강제로 재설정됨 |
| C. Explorer에 DLL 주입 | 제어 범위가 가장 넓음 | Explorer를 충돌시킬 수 있고 보안 제품이 차단할 수 있음. **채택하지 않음** |

B는 A가 PoC 3에서 실패할 때만 검토한다. 테두리를 셀 경계에 두므로 A에서도 아이콘을 거의 가리지 않을 것으로 예상하며, PoC 4에서 확인한다.

### 격자: Shell COM API

`IShellWindows` → `IShellBrowser` → `IFolderView`를 쓴다. `SysListView32`에 메시지를 보내는 방식은 Explorer 메모리에 접근해야 하므로 쓰지 않는다. 아이콘 위치는 **읽기만** 한다.

## 3. PoC 단계

한 단계가 성공 기준을 통과해야 다음으로 간다. 결과는 `docs/poc-results.md`에 실패까지 기록한다.

### PoC 1. 테두리 표시
- 범위: 화면 전체 크기의 투명 창에 하드코딩한 닫힌 도형 하나.
- 성공: 지정한 물리 픽셀 좌표와 오차 1px 이하. 작업 표시줄과 `Alt+Tab`에 나타나지 않고 포커스를 뺏지 않음. 유휴 60초 평균 CPU 1% 미만, Private 메모리 150MB 미만.
- 방법: 화면 캡처의 픽셀 검사, 프로세스 카운터 측정.

### PoC 2. 마우스 입력 통과
- 범위: `WS_EX_LAYERED | WS_EX_TRANSPARENT | WS_EX_NOACTIVATE`.
- 성공: 테두리 위와 구역 내부에서 클릭, 더블클릭, 우클릭, 휠, 범위 선택, 아이콘 드래그, 탐색기 파일 드롭이 모두 프로그램이 없을 때와 같음.
- 방법: 테두리 좌표에서 `WindowFromPoint`가 `SysListView32`를 반환하는지 자동 검사하고, 위 7가지를 수동 확인.

### PoC 3. 창 계층 통합 (가장 큰 위험)
- 범위: 방식 A의 Z 순서 유지, Explorer 재시작 복구(`TaskbarCreated`).
- 성공: 일반 창을 가리지 않음. `Win+D` 진입과 복귀 각 20회 후에도 테두리가 보임. Explorer 재시작 후 5초 안에 복구. 프로그램 강제 종료 후 바탕화면이 정상.
- 추가 확인: 잠금과 해제, 절전 복귀, 전체 화면 앱, 가상 데스크톱, 배경화면 변경.
- 실패 시: 방식 B를 별도 실험으로 비교하고 결과를 본 뒤 결정.

### PoC 4. 격자 인식과 Snapping
- 범위: 간격과 원점 계산, 구역 경계를 가장 가까운 셀 경계에 맞춤.
- 미확정: 셀의 원점. 여백 14px은 `(76-48)/2`와 같아 가로 경계는 `76·열`로 추정된다. 세로 경계는 실측이 필요하다.
- 성공: 아이콘 크기 3종(작게, 보통, 크게)에서 격자에 맞춘 모든 아이콘의 예측 오차 1px 이하. 테두리가 아이콘 이미지와 겹치지 않음. 크기 변경을 2초 안에 반영. 실행 전후 아이콘 좌표가 동일.
- 추가 확인: 배율 100/125/150%, 보조 모니터, 자동 정렬 켬, "아이콘을 그리드에 맞춤" 끔, 아이콘 0개. 격자를 못 읽으면 Snapping만 끈다.

### PoC 5. 다각형 생성과 편집
- 범위: 편집 모드에서만 입력을 받음. 꼭짓점 추가, 이동, 삭제와 색상, 두께, 이름 변경, JSON 저장(`%LOCALAPPDATA%\DesktopZones`).
- 성공: 꼭짓점 3개 미만과 자기 교차를 거부. 저장 후 재실행하면 같은 모양. 편집 종료 후 PoC 2 검사를 다시 통과. 손상된 JSON에서도 실행되고 원본을 보존.
- 방법: 도형과 저장은 단위 테스트, 편집은 수동 확인.

### PoC 6. 바로가기로 설정창 실행
- 범위: 단일 인스턴스. 두 번째 실행은 기존 프로세스에 신호를 보내고 종료.
- 성공: 바로가기를 20회 실행해도 프로세스는 하나이고 설정창이 1초 안에 앞으로 옴. 설정창을 닫아도 테두리는 유지. 명시적 종료 수단이 있음.
- 방법: Explorer가 바로가기를 실행하게 하고 프로세스 수, 창 활성화, 시간을 스크립트로 검사.

## 4. 범위 밖

아이콘 이동과 자동 분류, 자동 시작, 자동 업데이트, 설치 프로그램, 플러그인, 클라우드 동기화, 텔레메트리. 네트워크 코드는 넣지 않는다.

## 5. 구조

```
src/DesktopZones/          WPF 앱
tests/DesktopZones.Tests/  격자 계산, 도형, 저장 테스트
docs/                      계획과 결과
```

앱 프로젝트는 하나로 유지한다. DI 컨테이너, MVVM 프레임워크, 계층별 프로젝트 분리는 필요가 확인될 때 도입한다. Win32 선언은 PoC 1에서 `Microsoft.Windows.CsWin32`(빌드 시에만 쓰는 소스 생성기)를 우선 사용한다.

## 6. 참고 자료

- [Window Features](https://learn.microsoft.com/en-us/windows/win32/winmsg/window-features): 레이어드 창의 입력 통과
- [SetParent](https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-setparent): DPI 모드 불일치
- [The Old New Thing](https://devblogs.microsoft.com/oldnewthing/20130412-00/?p=4683): 프로세스 간 부모/자식 창의 위험
- [IFolderView](https://learn.microsoft.com/en-us/windows/win32/api/shobjidl_core/nn-shobjidl_core-ifolderview), [GetSpacing](https://learn.microsoft.com/en-us/windows/desktop/api/shobjidl_core/nf-shobjidl_core-ifolderview-getspacing)
- [.NET 지원 정책](https://learn.microsoft.com/en-us/dotnet/core/releases-and-support)
