# 작업 목록

## 현재 진행 (갱신: 2026-12-08)
- 진행 중: 없음
- 마지막 완료: 01 3.6d·3.6m 정리 `6517a11`(연결 중 생긴 로그만 보냄), Char-47 `4107e90`, Char-49 `612ebd6`
- 대기: 사용자 질문 "캐릭터 루트에 컴포넌트가 너무 많이 쌓이는데 괜찮은지"(답 전). 확인한 것: `Vishamos.prefab` 루트에 Animator + 스크립트 10개. `BodyColliderShape`는 자식 오브젝트에 붙여도 `HumanoidBody`가 찾지만, `OnDrawGizmos`가 Animator를 자식에서만 찾아 플레이 전에는 Gizmo가 안 보임(부모도 찾게 고치면 됨). `CharacterManager`·`HumanoidCharacter`는 다른 부위를 루트의 `GetComponent`로 찾아 그냥 옮기면 안 됨
- 다음: plan_review 1절 0-15(`BodyColliderShape` 붙인 뒤 머리 묻힘) 결과 반영, 3절 결정(⑤·⑦·⑧·⑨). security는 `a82eaf4`까지 생략(새 통신·프로세스·권한 변경 없음), 다음 push 전에는 그 뒤 커밋만 봄

## 영역
Net(연결), Data(수신 데이터), Char(캐릭터 적용, 테스트 구현), Space(공간), Doc(문서), Fix(명세 밖 버그), QA(검증 도구) / 다음 번호: Net-10, Data-9, Char-50, Space-2, Doc-10, Fix-14, QA-2

## Data. 수신 데이터

## Net. 연결

## Char. 캐릭터 적용
- [ ] Char-23 [P2] 의상 교체 `outfit` 키(모델 프리팹 `outfits` 목록, 오브젝트 켜고 끄기, 같은 id 유지, 모델별 저장) — 기획: 없음(사용자 요청) / 명세: 08 c6·c13, 01 3.6q (보류: 추가 모델(체형·의상)이 나온 뒤, 2026-12-02 사용자)
- [ ] Char-2 [P1] 표정 입 마무리: uLipSync 마이크 세팅·입 블렌딩 결정 — 기획: 없음(사용자 요청) / 이슈: Vishamos-#6 (보류: 녹음 데이터·입모양 블렌드셰이프 준비 뒤, 04 §1b-11)

## Fix. 명세 밖 버그

## 올린 이슈
- VishasBody-#13 한 손을 반대쪽 어깨로 옮기면 좌우가 바뀜(다른 손은 책상 아래)
