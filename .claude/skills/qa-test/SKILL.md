---
name: qa-test
description: Vishamos qa 도구. qa 에이전트가 자동 테스트를 쓰고 실행할 때, 사용자 시나리오 로그를 준비·판정할 때 사용한다. 자동 테스트 도구 현황, 시나리오 판정에 쓰는 Unity 로그(Editor.log·Player.log) 위치와 구간 나누기를 다룬다.
---

# Vishamos qa 도구

## 1. 자동 테스트
- **현재 없음.** Unity Test Framework(`com.unity.test-framework`)가 설치되어 있지 않고, 테스트 실행(`-batchmode -runTests`)은 Unity 에디터가 같은 프로젝트를 열고 있으면 돌지 않는다.
- 그래서 지금 qa는 **구조 검토 + 사용자 시나리오**로 판정하고, 자동 테스트는 "도구 없음"으로 보고한다. 컴파일 확인은 `simple-test`.
- 도입하려면 사용자가 패키지를 추가하고 이 절에 위치(`Assets/Tests/EditMode/`)·asmdef·실행 명령을 적는다.

## 2. 사용자 시나리오 로그
- **판정 기준:** 기존 `Debug.Log` 출력. 전용 시나리오 로그 파일은 두지 않는다.
- **위치:** 에디터 `%LOCALAPPDATA%/Unity/Editor/Editor.log`, 빌드 `%USERPROFILE%/AppData/LocalLow/<회사>/<제품>/Player.log`. 에디터를 다시 켜면 비워진다.
- **구간 나누기:** Editor.log에는 시각이 없다. qa가 시나리오 준비 때 현재 줄 수를 적어 두고, 판정 때 그 뒤 줄만 읽는다. 사용자에게는 확인할 로그 문구를 시나리오에 적어 준다.
- 판정에 쓸 문구가 Console에 없으면 그 지점에 `Debug.Log`를 더하는 작업을 worklist에 올린다. 로그 내용 규칙(서버 주소·받은 바이너리·예외 객체 전체 금지)은 CLAUDE.md "비밀 값 취급"을 따른다. qa 보고에도 로그 원문 대신 판정에 쓴 문구만 옮긴다.
- 전용 기록기(옛 QA-1 `Logs/scenario.log`)는 보류(2026-12-01). 재개: Console에 남기기 어려운 세밀한 이벤트를 자동 판정해야 하는 시나리오가 생길 때. 그때 이벤트 목록·빌드 처리·수신 스레드에서의 쓰기를 정해 명세로 만든다.

## 3. 가짜 입력
- Synapse·Body·Face 연결이 필요한 시나리오는 실제 앱을 띄워야 하므로 "프로젝트 사이 확인 순서표"로 사용자에게 넘긴다.
