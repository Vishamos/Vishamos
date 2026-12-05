# 기획 검토

사용자만 할 수 있는 일만 둔다(`visha-common:design-work` 2절). 결과를 받으면 지운다. 대화로 정한 결정은 명세 `확정(대화)`, 결론이 나지 않은 것은 명세 `보류` 행에 있다. 여러 단계 실행 확인은 `사용자확인` 이슈(지금: Vishamos-#12)에 있다.

## 사용자 할 일
- 0-3 첫 FBX 내보내기 때: 4a 축·크기 설정을 실측해 알려 주면 명세 03에 적음. 04는 1d·1e 대응표 형식 확인
- 0-5 표정 뼈 모델이 나온 뒤: 표정 대응표 Bone 줄 실행, "현재 포즈를 1로 기록" 확인(명세 04 1b)
- 4-2a 다음 방송·연습 때 Face 실측: `FaceRecorder`(`b7ebc6a`)를 Vishamos 프리팹 루트에 붙여 10∼20분 기록 → 요약 CSV 전달(명세 04 1b-10에 씀)
- 0-12 FPS 게임을 할 때 에임 측정(명세 07 4.5n, 06 a13): 커서를 가운데로 고정하는 게임에서 마우스를 움직일 때 게임 캐릭터 상체가 도는지. 안 돌면 Synapse에 누적 이동량 송신을 요청
- 0-15 높은 손·몸 충돌(명세 02 m37∼m37b, `f93fa23`): 모델 프리팹 루트에 `BodyColliderShape`를 붙이고 Scene 뷰 Gizmo로 머리 구·가슴·배 캡슐을 몸에 맞춤 → 손을 머리 높이로 올리면 팔꿈치가 45° 쪽으로 접히고 머리에 안 묻히는지, 어깨 아래는 예전 각도인지, 가슴·배 표면에서 손이 멈추는지, Game 뷰에 Gizmo가 안 보이는지. 0-14와 함께 확인 가능
- 0-16 손가락 마디 z 보정(명세 02 m38, `27d16e5`): 주먹을 카메라 쪽으로 향할 때 마디가 덜 찌그러지는지, 주먹 쥘 때 손바닥 안쪽으로 접히는지(바깥으로 말리면 z 부호 가정이 틀림), 평소 손동작이 그대로인지. 끄기는 MotionProfile `fingerMinSeg`·`fingerTipMinSeg` = 0
- 0-17 Body 필터 뒤 보간 재확인(명세 02 m19): VishasBody를 최신(`e29ba7d`, OneEuro 적용)으로 띄우고 `poseSmoothTime`을 0.05 → 0.03으로 바꿔 떨림·계단 끊김과 손 지연을 비교. 0.03이 괜찮으면 기본값을 줄임, 아니면 0.05 유지. `useFilter`·`useRootFilter`는 꺼 둔 채로
- 0-18 공간 전환(명세 09 §2 표): 컨트롤러 없이는 F키가 없으므로 컨트롤러 `space`·`space_pose` 연동 뒤, 또는 `Start Space`를 바꿔 켜 보며 캐릭터가 공간 기준점에 서는지, 투명 공간에서 OBS에 캐릭터만 보이는지
- 0-14 팔 IK 반대편 손(명세 02 m30c): 가슴 높이에서 손을 반대편으로 넘겨도 팔꿈치가 `defaultElbowAngle`로 유지되는지, 어깨 앞을 지날 때 튀지 않는지
- 0-19 **공간 `room` 연결(에디터, 높음)**: 씬의 SpaceManager `spaces[room].root`가 씬 오브젝트가 아니라 `Room.prefab` 에셋을 가리켜 `room`으로 바꿔도 배경이 안 나옴. Room 프리팹을 씬(SpaceManager 아래)에 놓고 그 인스턴스를 `root`에 넣기. 지금은 Fix-11 뒤 시작 경고 한 줄과 함께 목록에서 빠짐. 0-18과 함께 확인
- 0-20 점검 수정 실행 확인(2026-12-05, Fix-10∼12):
  ① MotionProfile tracking 모드에 highElbowAngle·highReach·fingerMinSeg·fingerTipMinSeg가 보이는지
  ② 몸을 카메라 밖으로 뺀 채 F7 → 경고 한 줄, 몸 방향 그대로
  ③ 받침 아래 손으로 몸을 잠깐 놓쳤다 다시 잡혀도 팔이 계속 내려가 있는지
  ④ 게임 캐릭터 시작 직후 Animator 동작 레이어 가중치 0, 동작 키로 재생
  ⑤ Body·Face 연결 시 트래킹이 예전과 같은지(NaN 프레임 버리기가 정상 프레임을 버리지 않는지)
  ⑥ 실행 중 마이크를 뽑으면 경고 한 번, 프레임 저하 없음
  ⑦ 시작 Console에 공간·프리셋·FaceExpression 새 경고(없는 대상, 중복 대상)가 나오면 알려 주기
- 0-21 점검에서 나온 결정(하나씩 답하면 명세·작업으로 옮김):
  ① 수정자 키(#15 ④): 게임컴 input-overlay가 Shift·Ctrl·Alt를 좌우 코드(160∼165)로 보내는지 한 번 측정 → 그렇다면 (가) 컨트롤러가 좌우 코드로 보냄 / (나) Vishamos가 160∼165를 16∼18로도 봄(권장: 나, 컨트롤러 키 편집기가 16∼18만 만들므로)
  ② MicManager·SimpleCharacter(옛 2D 캐릭터만 씀): 립싱크(Char-2) 전까지 끄거나 지울지(권장: SimpleCharacter·안 쓰는 MicManager.prefab 삭제, MicManager는 Char-2 때 다시)
  ③ `MainCharacter`·`TestCaptureCharacter.prefab`(어디서도 안 씀) 삭제 여부(권장: 삭제)
  ④ `CharacterSwitcher`·`SpaceManager`를 coding-rule 싱글톤 규칙(`…Manager` + `SingletonMonoBehaviour`)으로 맞출지(권장: 맞춤, 에디터에서 파일 이름 변경 필요)
  ⑤ 부위 컴포넌트(HumanoidBody·Head·Root) 체크를 끄면 "없음"으로 볼지(지금은 F7∼F10 키만 꺼지고 적용은 계속)
  ⑥ 끊긴 뒤의 끊김 이유는 컨트롤러에 도착할 수 없음: 3.6d·규약 README §3 문구를 "연결 중 생긴 것만"으로 고치고 죽은 `controllerReason` 삭제할지(권장: 고침)
  ⑦ `config.json`을 다시 쓸 때 모르는 키가 사라짐: 그대로 둘지
  ⑧ 하위 상태 머신 안 동작 이름(`Sub.Once1`): 쓸 계획이 있으면 실행 확인 뒤 수집기를 경로로 바꿈
  ⑨ 명세 02·05·06·07·08 상태가 "초안": 승인할지(05는 `AI 제안` 9행)
  ⑩ #15 답변: ①∼③ 대부분 맞음(답장에 `outfit` 없음 = Char-23 보류, game이 null이면 저장값 → MotionProfile 기본 목록, 대화 캐릭터면 목록 3종 없음), ④는 위 ①. 이 내용으로 #15에 댓글 달지
