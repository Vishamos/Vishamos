# 작업 목록

## 현재 진행 (갱신: 2026-12-03)
- 진행 중: Char-32 구성별 Controller 교체 (Developer)
- 마지막 완료: 명세 06 a28·a35·a36·a44, 08 c17, 01 3.6t, 규약 §2 `game` (구성별 Controller, 게임별 키 저장 Vishamos-#13)
- 참고: `Anim_Sword`·`Anim_Rifle`은 구성 교체 확인용 임시 세팅. 새 방식은 Override도 그대로 받으니 바꿀 필요 없음
- 대기: Vishamos-#12 S2∼S4는 컨트롤러 UI가 생긴 뒤. S8 Silhouette/Normal 비교 결과는 사용자 미기재
- 다음: Char-32 → Char-33(둘 다 "써 보면서 판단"이라 실행 확인 뒤 명세 조정 가능). 보류: Char-23·2, 전환 연출(06 a44)

## 영역
Net(연결), Data(수신 데이터), Char(캐릭터 적용, 테스트 구현), Doc(문서), Fix(명세 밖 버그), QA(검증 도구) / 다음 번호: Net-10, Data-7, Char-34, Doc-10, Fix-10, QA-2

## Net. 연결

## Char. 캐릭터 적용
- [ ] Char-32 [P1] 구성 교체를 구성별 Controller 통째 교체로 변경, 구성별 이름 확인 — 기획: 없음(사용자 요청) / 명세: 06 a28·a35·a36·a36-1, 01 3.6d
- [ ] Char-33 [P1] `game` 키와 (캐릭터, 게임)별 키 목록 저장 — 기획: 없음(사용자 요청) / 명세: 08 c17·c13·c15, 01 3.6t·3.6p / 이슈: Vishamos-#13
- [ ] Char-23 [P2] 의상 교체 `outfit` 키(모델 프리팹 `outfits` 목록, 오브젝트 켜고 끄기, 같은 id 유지, 모델별 저장) — 기획: 없음(사용자 요청) / 명세: 08 c6·c13, 01 3.6q (보류: 추가 모델(체형·의상)이 나온 뒤, 2026-12-02 사용자)
- [ ] Char-2 [P1] 표정 입 마무리: uLipSync 마이크 세팅·입 블렌딩 결정 — 기획: 없음(사용자 요청) / 이슈: Vishamos-#6 (보류: 녹음 데이터·입모양 블렌드셰이프 준비 뒤, 04 §1b-11)

## Fix. 명세 밖 버그

## 올린 이슈
- VishasController-#4 Vishamos 컨트롤러 연동(설정 키, `recenter`, `away`, 댓글로 `character`·`action_keys`·`set_keys`·`outfit` 추가와 `upper_mode`·`stance_keys` 삭제) — 참조 `docs/protocol/README.md @6785e02`(2026-12-02 댓글: `detect.state`·detect 입력·`move_keys`, 2026-12-03 댓글: 캐릭터 설정 저장)