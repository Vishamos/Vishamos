# 작업 목록

## 현재 진행 (갱신: 2026-12-24)
- 진행 중: 모드 자세와 모드별 동작(양손 상호작용) — Char-75 (Developer). 그 뒤 `Roof` 크리스마스 밤 꾸미기(Vishamos-#43). 배치, 밤 조명(`Lighting` 켬, 기본값), 하늘 돔·보름달(`Moon 1`)·별(`NightStars`), 눈(`Snow`), 굴뚝 연기까지 `Roof.prefab`에 저장·커밋함. 배치는 사용자가 요청한 것만 Unity MCP로 함. 남은 것: 플레이 화면(60fps)·OBS 확인(사용자, Vishamos-#43). security 완료 @ce8dcdc(높음·중간 없음)
- 마지막 완료: Shift 달리기(06 a27) e6daa19
- qa: #24 판정 완료(2026-12-20). 팔 IK는 기본 `direction3D`로 비교해 무효, `planar` 재비교 필요
- 대기: 분석 데이터 폴더 기획(04 1b-12 저장 위치 번복 여부) 사용자 답 / 서브모듈 `Assets/Imports` 커밋(사용자, 양손잡기 클립 포함, Vishamos-#44) 뒤 참조 갱신
- 다음: 셰이더 Hide Mask 토글·Default·Doom·Santa 확인 → Blender 쪽 옷 FBX·머티리얼 JSON

## 영역
Net(연결), Data(수신 데이터), Char(캐릭터 적용, 테스트 구현), Space(공간), Doc(문서), Fix(명세 밖 버그), QA(검증 도구) / 다음 번호: Net-11, Data-10, Char-76, Space-10, Doc-10, Fix-15, QA-2

## Data. 수신 데이터
- [ ] Data-9 [P2] Face 기록을 컨트롤러로 켜고 끄기 `face_record` — 기획: 없음(사용자 요청) / 명세: 04 §1b-12 (보류 대기: 04 §1b-10)

## Net. 연결

## Space. 공간

## Char. 캐릭터 적용
- [ ] Char-75 [P1] 모드(무기)의 자세 유지 `poseState`와 동작 항목의 `weapon` 조건 — 기획: 없음(사용자 요청) / 명세: 06 §3 a48-1∼a48-4, 01 §3.6p, 10 w2
- [ ] Char-2 [P1] 표정 입 마무리: uLipSync 마이크 세팅·입 블렌딩 결정 — 기획: 없음(사용자 요청) / 이슈: Vishamos-#6 (보류: 녹음 데이터·입모양 블렌드셰이프 준비 뒤, 04 §1b-11)

## 올린 이슈
