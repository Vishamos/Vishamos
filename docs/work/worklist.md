# 작업 목록

## 현재 진행 (갱신: 2026-12-03)
- 진행 중: 없음
- 마지막 완료: Char-34 `characters.get`·동작 이름 자동 모으기 `fc698f6`(컴파일 확인, 실행 미확인)
- 참고: 구성은 구성마다 Animator Controller 따로(Char-32) 유지. 자세(앉기·줌)는 a45 보류, 지금은 선 자세만
- 대기: Char-32∼34 실행 확인은 컨트롤러가 `game`·키 목록을 보낼 수 있게 된 뒤(VishasController-#4에 12-03 규약 변경 댓글 올림). Vishamos-#12 S2∼S4도 컨트롤러 UI 뒤. S8 Silhouette/Normal 비교 결과는 사용자 미기재
- 다음: push 뒤 Vishamos-#14에 `fc698f6` 완료 댓글(규약 §2.3). 첫 플레이 뒤 생기는 MotionProfile `.asset` 변경(`collectedSets`) 커밋. 그 뒤 컨트롤러 작업 대기. 남은 작업은 모두 보류(Char-23·Char-2, 06 a44·a45)

## 영역
Net(연결), Data(수신 데이터), Char(캐릭터 적용, 테스트 구현), Doc(문서), Fix(명세 밖 버그), QA(검증 도구) / 다음 번호: Net-10, Data-7, Char-35, Doc-10, Fix-10, QA-2

## Net. 연결

## Char. 캐릭터 적용
- [ ] Char-23 [P2] 의상 교체 `outfit` 키(모델 프리팹 `outfits` 목록, 오브젝트 켜고 끄기, 같은 id 유지, 모델별 저장) — 기획: 없음(사용자 요청) / 명세: 08 c6·c13, 01 3.6q (보류: 추가 모델(체형·의상)이 나온 뒤, 2026-12-02 사용자)
- [ ] Char-2 [P1] 표정 입 마무리: uLipSync 마이크 세팅·입 블렌딩 결정 — 기획: 없음(사용자 요청) / 이슈: Vishamos-#6 (보류: 녹음 데이터·입모양 블렌드셰이프 준비 뒤, 04 §1b-11)

## Fix. 명세 밖 버그

## 올린 이슈
- VishasController-#4 Vishamos 컨트롤러 연동(설정 키, `recenter`, `away`, 댓글로 `character`·`action_keys`·`set_keys`·`outfit` 추가와 `upper_mode`·`stance_keys` 삭제) — 참조 `docs/protocol/README.md @6785e02`(2026-12-02 댓글: `detect.state`·detect 입력·`move_keys`, 2026-12-03 댓글: 캐릭터 설정 저장)