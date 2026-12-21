# 작업 목록

## 현재 진행 (갱신: 2026-12-21)
- 진행 중: Char-73 코드 완료·커밋 전(`Assets/Scripts/Character/` OutfitAttacher.cs(+.meta)·CharacterPreset·CharacterManager·CharacterColor·EyeTextureSet). 그 뒤 08 구현 현황, #37 확인필요 / Char-74 (Developer)
- 마지막 완료: Char-72 셰이더 sampler 수정 `4ce269e` (에디터 콘솔 오류 0)
- qa: #24 판정 완료(2026-12-20). 팔 IK는 기본 `direction3D`로 비교해 무효, `planar` 재비교 필요
- 대기: 분석 데이터 폴더 기획(04 1b-12 저장 위치 번복 여부) 사용자 답
- 다음: 사용자확인 이슈(셰이더 컴파일·Hide Mask 토글, 프리셋 `model`·`outfits` 다시 넣기, Default·Doom 확인) → Blender 쪽 옷 FBX·머티리얼 JSON

## 영역
Net(연결), Data(수신 데이터), Char(캐릭터 적용, 테스트 구현), Space(공간), Doc(문서), Fix(명세 밖 버그), QA(검증 도구) / 다음 번호: Net-11, Data-10, Char-75, Space-7, Doc-10, Fix-15, QA-2

## Data. 수신 데이터
- [ ] Data-9 [P2] Face 기록을 컨트롤러로 켜고 끄기 `face_record` — 기획: 없음(사용자 요청) / 명세: 04 §1b-12 (보류 대기: 04 §1b-10)

## Net. 연결

## Space. 공간

## Char. 캐릭터 적용
- [ ] Char-2 [P1] 표정 입 마무리: uLipSync 마이크 세팅·입 블렌딩 결정 — 기획: 없음(사용자 요청) / 이슈: Vishamos-#6 (보류: 녹음 데이터·입모양 블렌드셰이프 준비 뒤, 04 §1b-11)
- [ ] Char-73 [P1] 기본 모델 + 옷 의상: 프리셋 `model`, 옷 뼈 다시 붙이기, 마스크 넣기 — 기획: 없음(사용자 요청) / 명세: 08 c6·c6c∼c6e, 11 k10·k13·k16 / 이슈: Vishamos-#37
- [ ] Char-74 [P1] 머티리얼 설정 JSON 적용 에디터 도구 — 기획: 없음(사용자 요청) / 명세: 05 §9 / 이슈: Vishamos-#38

## 올린 이슈
