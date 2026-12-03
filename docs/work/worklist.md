# 작업 목록

## 현재 진행 (갱신: 2026-12-04)
- 진행 중: 없음
- 마지막 완료: 명세 02 §2-1 팔 IK(테스트) m28∼m34 작성
- 대기: Char-32∼34 실행 확인은 컨트롤러 `game`·키 목록 뒤(VishasController-#4 답 없음). Vishamos-#12 S2∼S4 사용자 확인
- 다음: Char-35 developer에 넘기기 → 사용자가 `armIK` MotionProfile·CharacterPreset 만들어 FK와 비교
- 미커밋: 사용자가 바꾼 `CharacterSwitcher.prefab`(startCharacter 수정 추정, 사용자 확인 전)

## 영역
Net(연결), Data(수신 데이터), Char(캐릭터 적용, 테스트 구현), Doc(문서), Fix(명세 밖 버그), QA(검증 도구) / 다음 번호: Net-10, Data-7, Char-36, Doc-10, Fix-10, QA-2

## Net. 연결

## Char. 캐릭터 적용
- [ ] Char-35 [P1] 팔 IK 테스트: MotionProfile `armIK`로 켜는 화면 평면 투본 IK — 기획: 없음(사용자 요청) / 명세: 02 §2-1 m28∼m34
- [ ] Char-23 [P2] 의상 교체 `outfit` 키(모델 프리팹 `outfits` 목록, 오브젝트 켜고 끄기, 같은 id 유지, 모델별 저장) — 기획: 없음(사용자 요청) / 명세: 08 c6·c13, 01 3.6q (보류: 추가 모델(체형·의상)이 나온 뒤, 2026-12-02 사용자)
- [ ] Char-2 [P1] 표정 입 마무리: uLipSync 마이크 세팅·입 블렌딩 결정 — 기획: 없음(사용자 요청) / 이슈: Vishamos-#6 (보류: 녹음 데이터·입모양 블렌드셰이프 준비 뒤, 04 §1b-11)

## Fix. 명세 밖 버그

## 올린 이슈
- VishasController-#4 Vishamos 컨트롤러 연동(설정 키, `recenter`, `away`, 댓글로 `character`·`action_keys`·`set_keys`·`outfit` 추가와 `upper_mode`·`stance_keys` 삭제) — 참조 `docs/protocol/README.md @6785e02`(2026-12-02 댓글: `detect.state`·detect 입력·`move_keys`, 2026-12-03 댓글: 캐릭터 설정 저장)