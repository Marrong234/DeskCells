# PoC 결과

환경: Windows 11 Pro 26H2(26300.10251), 1920×1080 한 대, 배율 100%. 2026-12-23 측정.
전제: 테두리는 아이콘 위에 그리고, Windows 11만 지원한다.

## 요약

| 단계 | 자동 검사 | 남은 확인 |
|---|---|---|
| 1. 테두리 표시 | 통과 | 다른 배율, 보조 모니터 |
| 2. 입력 통과 | 통과 | 더블클릭, 휠, 아이콘 드래그, 파일 드롭 |
| 3. 창 계층 | 통과 | 잠금, 절전, 전체 화면 앱, 가상 데스크톱, 배경화면 변경 |

방식 A(독립 창)를 유지한다. 방식 B(`SetParent`)는 필요하지 않았다.

## PoC 1
- 세로선 x=836, 두께 4px이 정확히 834~837에, 가로선 y=200이 198~201에 그려짐(오차 0px).
- 유휴 60초 CPU 0.000%, Private 62MB, Working Set 99MB. 아래 `APPWINDOW` 수정 직전 빌드에서 측정했다.
- 발견: WPF가 `WS_EX_APPWINDOW`를 붙여 작업 표시줄 버튼이 생길 수 있었다. 제거했다.

## PoC 2
- 변 6곳과 구역 내부에서 `WindowFromPoint`가 `SysListView32`를 반환.
- 실제 입력 결과가 프로그램 유무와 관계없이 같음: 클릭, 테두리에서 시작한 범위 선택(16개), 우클릭 메뉴.

## PoC 3
- 처음 구현(항상 맨 아래)은 **실패**했다. `Win+D`가 `Progman`을 오버레이 위로 올려 테두리가 사라졌다.
- 해결: `EVENT_SYSTEM_FOREGROUND`와 `EVENT_OBJECT_REORDER`를 받아 `GetShellWindow()` 바로 위로 이동한다. 문서화된 API만 쓴다.
- `Win+D` 왕복 20회 실패 0회. 바탕화면이 드러난 뒤 테두리가 보이기까지 평균 115ms, 최대 129ms(화면 읽기 시간 포함).
- 일반 창이 테두리를 가림. 바탕화면을 클릭한 뒤에도 같음.
- Explorer 재시작 요청부터 복구까지 774ms. 아이콘 31개의 위치 변화 없음.
- 강제 종료 후 테두리가 남지 않음.

## 프로그램과 무관한 Windows 동작
`Win+D` 상태에서 새 창을 열었다 닫으면 다시 `Win+D`를 눌러도 이전 창이 복원되지 않는다. 프로그램을 끈 상태에서도 같았다.

## 다시 실행하기
`DesktopZones.exe`를 실행하고, (600,200)을 덮는 일반 창을 하나 연 상태에서 실행한다. `Check-Idle.ps1` 외에는 마우스와 키보드를 조작하며, `Check-Explorer.ps1`은 Explorer를 재시작하고 앱을 종료한다.

```
powershell -ExecutionPolicy Bypass -File tests/poc/Check-Idle.ps1
powershell -ExecutionPolicy Bypass -File tests/poc/Check-Desktop.ps1            # -InputOnly: 앱 없이 기준값 측정
powershell -ExecutionPolicy Bypass -File tests/poc/Check-Explorer.ps1
```
