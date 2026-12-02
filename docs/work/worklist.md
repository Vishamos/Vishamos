# 작업 목록

## 현재 진행 (갱신: 2026-12-02)
- 진행 중: Char-27 체인 정리 developer에 맡김(02 m27). F7∼F10 InputAction 전환 `65667b0`(실행 확인은 사용자가 넘김). 이전: Char-26 후속 `TrackedBone` `68f3fed`(뼈 캐시 필드 27→12), `TrackedBone.Blend` `14d80c5`(owner 참조는 가중치 한도·모드 때문에 유지, 메인 권장). `/code-review high` 결과 동작 차이 없음, 지적 4건 수정 `05084ad`. 코드 작업 끝, 0-14 사용자 확인 완료(2026-12-02). 사용자 평가: Char-26은 쪼개 넣기일 뿐 개선 아님 → 팔 비틀림 전에 체인 구조(SpineChain·ArmChain) 정리, 완료 기준은 "비틀림을 체인 한 단계 추가로 넣을 수 있는가". 확인용 view 필드 숨김 `0ee221d`. 인스펙터 지연은 대응표 드로어 캐시로 수정 `247945d`(효과 미확인, 사용자 확인 대기). Char-17∼21·Fix-8 실행 확인은 사용자가 쓰면서 판단(시나리오 06 폐기·Vishamos-#11 닫음)
- qa: Char-17∼21 구조 검토 통과(막을 위험 없음)
- 마지막 완료: Char-26 `1237e9d`(본체+`HumanoidBody`·`HumanoidHead`·`HumanoidRoot`·`HumanoidAway`). Char-25 `37e6771`(놓침 복귀 `LostFade`, Face 공용 `FaceLostFade`. 표정·시선 시작값이 0→1로 바뀜: Face 첫 수신 전 무표정·가운데에서 시작, 사용자 확인 대기. 컴포넌트가 없으면 `transform.root`에 자동 추가). Fix-8 `9390319`. Char-21 `49aa26c`. Char-20 `de8ee11`
- 대기: 사용자 컨트롤러 1차 연동 실사용 확인(plan_review 0-6∼0-8 컨트롤러 부분, Controller 설정 하위 탭 `fc0f623`). 캐릭터 1차 목표는 Char-17∼21(2026-12-02 사용자 지정). Char-22·23은 추가 모델(체형·의상)이 나올 때까지 보류. Char-22 전까지 게임 캐릭터 확인은 씬의 프리팹을 `Vishamos_Anim`으로 손으로 바꿔서 함
- 다음: 팔 비틀림 명세 의논(design-work). 모델에 twist 본 있음, Rotation Constraint(y만)는 안 먹힘. 가설: Constraint가 스크립트 LateUpdate 전에 돌아 Animator 자세를 따름, 또는 기준이 아래팔이라 비틀림 0. 가를 측정: HumanoidBody(또는 applyHands) 끄고 손목 비트는 애니메이션에서 twist 본이 도는지. 제안: 손 회전의 아래팔 축 twist 성분(swing-twist)을 비율(인스펙터)만큼 twist 본 Transform(인스펙터 연결)에 코드로 넣음. 척추 숙임(m22 밖)은 사용자가 화면에서 필요하다 할 때만. 그 뒤 받은 이슈 Vishamos-#10(`detect.state`) 명세. 구성별 SO 묶음은 보류(06 a40). Char-22·23·2는 보류

## 영역
Net(연결), Data(수신 데이터), Char(캐릭터 적용, 테스트 구현), Doc(문서), Fix(명세 밖 버그), QA(검증 도구) / 다음 번호: Net-8, Data-7, Char-28, Doc-10, Fix-9, QA-2

## Char. 캐릭터 적용
- [ ] Char-27 [P1] `HumanoidBody` 체인 정리(`SpineChain`·`ArmChain`, 동작 그대로, 완료 기준: 팔 비틀림을 체인 한 단계로 넣을 수 있음) — 기획: 없음(사용자 요청) / 명세: 02 m27
- [ ] Char-22 [P2] 캐릭터 교체 `character` 키(목록·생성·상태 초기화) — 기획: 없음(사용자 요청) / 명세: 08 c1∼c5·c7, 01 3.6n (보류: 추가 모델(체형·의상)이 나온 뒤, 2026-12-02 사용자)
- [ ] Char-23 [P2] 의상 교체 `outfit` 키(체형 원본 프리팹 `outfits` 목록, 오브젝트 켜고 끄기, 캐릭터 교체 때 같은 id 유지) — 기획: 없음(사용자 요청) / 명세: 08 c6, 01 3.6q (보류: 추가 모델(체형·의상)이 나온 뒤, 2026-12-02 사용자)
- [ ] Char-2 [P1] 표정 입 마무리: uLipSync 마이크 세팅·입 블렌딩 결정 — 기획: 없음(사용자 요청) / 이슈: Vishamos-#6 (보류: 녹음 데이터·입모양 블렌드셰이프 준비 뒤, 04 §1b-11)

## Fix. 명세 밖 버그

## 올린 이슈
- VishasController-#4 Vishamos 컨트롤러 연동(설정 키, `recenter`, `away`, 댓글로 `character`·`action_keys`·`set_keys`·`outfit` 추가와 `upper_mode`·`stance_keys` 삭제) — 참조 `docs/protocol/README.md @5dcedbc`