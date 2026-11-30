# 02. 캐릭터 적용 (Body·Face → 휴머노이드)

- 작성: 2026-11-30
- 상태: **재료 모음** (Doc-3에서 명세로 정리. 사용자 승인 전, developer 구현 기준 아님)
- 범위: 받은 Body·Face 데이터를 휴머노이드 캐릭터에 적용하는 동작(리타기팅, 놓친 부위 복귀, 보간·필터, 루트). 모델이 지켜야 할 제약은 `03_model_humanoid.md`, 연결 방법은 `04_model_main.md`.
- 참조 규약: `Vishamos/VishasBody:docs/protocol/README.md` §3.1, §3.2 (판은 Doc-3에서 고정)

---

## 재료 (지금 테스트 구현 기준)

| # | 내용 | 구분 | 근거 |
|---|---|---|---|
| m1 | 점 표시 기준 visibility 0.65(인스펙터 조절). 안 보이면 직전 회전 유지 | 해석 | Body §3.1, 테스트 구현 `941f11b` |
| m2 | 쓸 점: 다리·골반 제외 | 해석 | 테스트 구현 |
| m3 | 손 21점: 같은 손 값이 반복된 패킷은 필터에 넣지 않음(구현 여부 확인 필요) | 확인 필요 | Body §3.2, VishasBody#1 |
| m4 | 머리 회전: Neck 0.4 / Head 나머지로 분배 | 확정 | 03 1b |
| m5 | Idle 복귀(Char-5): 인스펙터 클립(`Idle.fbx`의 `Idle_OneFrame`). `Start`에서 T자세 저장 → 클립 1회 샘플링 → 팔·손·손가락 로컬 회전 저장 → T자세 복귀(순서가 바뀌면 방향 기준이 틀어짐, 03 1c). 안 보인 지 `armDownDelay`(0.5초) 뒤 `armDownDuration`에 걸쳐 Idle 회전으로 보간, 손은 아래팔 기준. 클립이 비면 경고 한 줄 후 T자세 기준 | 확정(대화) | plan_review 2026-11-25 4-1, 사용자 확인 2026-11-29 |
| m6 | One Euro 토글(Char-7, `d8685a4`): `useFilter`·`useRootFilter`(기본 false), `minCutoff`(1, 몸·루트·손 공용) — `HumanoidCharacter`·`MainCharacter`. 공통 처리 `EuroPoints`(`OneEuro.cs`), 다시 켤 때 리셋. 필터 `dt` = Body `timestamp_ms` 차이. `poseSmoothTime`은 실행 중 변경 가능 | 확정(대화) | plan_review 2026-11-29, 이슈 #4 |
| m7 | 루트: 원점은 첫 유효 값, 다시 잡기 단축키, 축별 `rootScale`, 기본 고정·F10으로 풀기, 데드존 | 확정(대화) | plan_review 2026-11-23·24 2-9 |
| m8 | Body 항상 미러, 수신할 때 적용 | 확정(대화) | plan_review 2026-11-23 2-6 |
| m9 | 몸 정면 보정: F7로 지금 어깨선 좌표계(좌우 회전·기울기)를 정면으로 저장(`config.json` `BodyFront`), 몸 점·손 점·루트 이동 방향에 역회전을 곱한다. 두 어깨가 보일 때만 저장 | 확정(대화) | plan_review 2026-11-30 |

## 최종 모델 요구사항 (03에 옮길 후보)
- 테스트 모델(유니티짱) 한계: 한쪽 눈 감기·한쪽 눈썹 블렌드셰이프 없음, 눈 뼈 없음(동공 안 움직임). 최종 모델은 이것들이 있어야 한다.

## 정리 후
- `HumanoidCharacter` 머리 주석은 이 명세로 옮긴 뒤 줄인다(주석 최소 방침, 2026-11-24).

## 구현 현황

| 항목 | 상태 | 커밋 |
|---|---|---|
| m5 Idle 복귀 | 구현·사용자 확인 | Char-5 |
| m6 One Euro 토글 | 구현 | `d8685a4` |
| m9 몸 정면 보정 | 구현(사용자 확인 전) | 이 커밋 |
