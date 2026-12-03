# 작업 목록

## 현재 진행 (갱신: 2026-12-03)
- 진행 중: 없음
- 마지막 완료: Char-30 `b2a9559`, Char-31 `2ea3f34`, 보안 점검 낮음 2건 수정 `133dd96`. #12 준비 ①∼⑤ 반영(사용자), MotionProfile 인스펙터 표시·툴팁 `4379f4b`·`fa6f9b5`(명세 밖 편의), 게임 프로필 actions·setKeys 채움 `120914c`(사용자)
- 참고: `Anim_Sword`·`Anim_Rifle`은 구성 교체 확인용 임시 세팅(2026-12-03 사용자). 모션 세팅은 사용자가 이어서 함
- 대기(사용자 에디터): `Vishamos.prefab` 루트에 `GameInputMotion`·`FaceLostFade` 붙이기. `95c5163`에서 `Vishamos_Anim.prefab`을 지울 때 `GameInputMotion`이 빠져 게임 입력·detect가 동작하지 않았음(설정값은 `git show 95c5163^:Assets/Prefab/Vishamos_Anim.prefab`). 없으면 경고 로그가 나오게 함, FaceLostFade 자동 추가는 캐릭터 루트로 고침 `de36193`
- 대기: 사용자 확인 Vishamos-#12(에디터 설정과 누적 확인, `docs/qa/char_preset_switch.md`)
- 다음: #12 결과를 qa가 판정(Char-30·31 포함). 척추 앞뒤 숙임(02 m22 밖)은 사용자가 화면에서 필요하다 할 때만. 보류: Char-23·2(아래 항목), 구성별 동작 목록(06 a40)

## 영역
Net(연결), Data(수신 데이터), Char(캐릭터 적용, 테스트 구현), Doc(문서), Fix(명세 밖 버그), QA(검증 도구) / 다음 번호: Net-10, Data-7, Char-32, Doc-10, Fix-10, QA-2

## Net. 연결

## Char. 캐릭터 적용
- [ ] Char-23 [P2] 의상 교체 `outfit` 키(모델 프리팹 `outfits` 목록, 오브젝트 켜고 끄기, 같은 id 유지, 모델별 저장) — 기획: 없음(사용자 요청) / 명세: 08 c6·c13, 01 3.6q (보류: 추가 모델(체형·의상)이 나온 뒤, 2026-12-02 사용자)
- [ ] Char-2 [P1] 표정 입 마무리: uLipSync 마이크 세팅·입 블렌딩 결정 — 기획: 없음(사용자 요청) / 이슈: Vishamos-#6 (보류: 녹음 데이터·입모양 블렌드셰이프 준비 뒤, 04 §1b-11)

## Fix. 명세 밖 버그
- [ ] Fix-9 [P2] 싱글톤 이름을 `Manager`로 끝나게 바꾸기(coding-rule 명명): `FileIO`, `BodyReceiver`, `FaceReceiver`, `GameInputReceiver` → 예: `FileIOManager`, `BodyManager`, `FaceManager`, `GameInputManager`. `.cs`와 `.meta`를 함께 옮겨 GUID 유지(에디터가 열려 있으면 사용자가 에디터에서 이름 변경), 코드·문서(`ARCHITECTURE.md`, 명세 구현 현황, 프로토콜 README) 참조 갱신 — 기획: 없음(2026-12-03 사용자 요청, `Vishamos.prefab`에 `GameInputReceiver`를 붙여 캐릭터가 삭제된 일)

## 올린 이슈
- VishasController-#4 Vishamos 컨트롤러 연동(설정 키, `recenter`, `away`, 댓글로 `character`·`action_keys`·`set_keys`·`outfit` 추가와 `upper_mode`·`stance_keys` 삭제) — 참조 `docs/protocol/README.md @6785e02`(2026-12-02 댓글: `detect.state`·detect 입력·`move_keys`, 2026-12-03 댓글: 캐릭터 설정 저장)