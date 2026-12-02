# 작업 목록

## 현재 진행 (갱신: 2026-12-02)
- 진행 중: 없음. 다음 세션에서 Char-26 developer(model opus, 02 m26)부터. 인스펙터 지연은 대응표 드로어 캐시로 수정 `247945d`(효과 미확인, 사용자 확인 대기). Char-17∼21·Fix-8 실행 확인은 사용자가 쓰면서 판단(시나리오 06 폐기·Vishamos-#11 닫음)
- qa: Char-17∼21 구조 검토 통과(막을 위험 없음)
- 마지막 완료: Char-25 `37e6771`(놓침 복귀 `LostFade`, Face 공용 `FaceLostFade`. 표정·시선 시작값이 0→1로 바뀜: Face 첫 수신 전 무표정·가운데에서 시작, 사용자 확인 대기. 컴포넌트가 없으면 `transform.root`에 자동 추가). Fix-8 `9390319`. Char-21 `49aa26c`. Char-20 `de8ee11`
- 대기: 사용자 컨트롤러 1차 연동 실사용 확인(plan_review 0-6∼0-8 컨트롤러 부분, Controller 설정 하위 탭 `fc0f623`). 캐릭터 1차 목표는 Char-17∼21(2026-12-02 사용자 지정). Char-22·23은 추가 모델(체형·의상)이 나올 때까지 보류. Char-22 전까지 게임 캐릭터 확인은 씬의 프리팹을 `Vishamos_Anim`으로 손으로 바꿔서 함
- 다음: Char-26 뒤 사용자가 새 컴포넌트를 프리팹에 붙이고 인스펙터 값 다시 넣기. 그 뒤 받은 이슈 Vishamos-#10(`detect.state`) 명세. 구성별 SO 묶음은 보류(06 a40). Char-22·23·2는 보류

## 영역
Net(연결), Data(수신 데이터), Char(캐릭터 적용, 테스트 구현), Doc(문서), Fix(명세 밖 버그), QA(검증 도구) / 다음 번호: Net-8, Data-7, Char-27, Doc-10, Fix-9, QA-2

## Char. 캐릭터 적용
- [ ] Char-26 [P1] `HumanoidCharacter` 역할별 컴포넌트 나누기(Char-25 뒤, 같은 파일) — 기획: 없음(사용자 요청) / 명세: 02 m26
- [ ] Char-22 [P2] 캐릭터 교체 `character` 키(목록·생성·상태 초기화) — 기획: 없음(사용자 요청) / 명세: 08 c1∼c5·c7, 01 3.6n (보류: 추가 모델(체형·의상)이 나온 뒤, 2026-12-02 사용자)
- [ ] Char-23 [P2] 의상 교체 `outfit` 키(체형 원본 프리팹 `outfits` 목록, 오브젝트 켜고 끄기, 캐릭터 교체 때 같은 id 유지) — 기획: 없음(사용자 요청) / 명세: 08 c6, 01 3.6q (보류: 추가 모델(체형·의상)이 나온 뒤, 2026-12-02 사용자)
- [ ] Char-2 [P1] 표정 입 마무리: uLipSync 마이크 세팅·입 블렌딩 결정 — 기획: 없음(사용자 요청) / 이슈: Vishamos-#6 (보류: 녹음 데이터·입모양 블렌드셰이프 준비 뒤, 04 §1b-11)

## Fix. 명세 밖 버그

## 올린 이슈
- VishasController-#4 Vishamos 컨트롤러 연동(설정 키, `recenter`, `away`, 댓글로 `character`·`action_keys`·`set_keys`·`outfit` 추가와 `upper_mode`·`stance_keys` 삭제) — 참조 `docs/protocol/README.md @5dcedbc`