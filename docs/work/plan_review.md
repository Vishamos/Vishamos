# 기획 검토

사용자만 할 수 있는 일만 둔다(`visha-common:design-work` 2절). 결과를 받으면 지운다. 대화로 정한 결정은 명세 `확정(대화)`, 결론이 나지 않은 것은 명세 `보류` 행에 있다.

## 사용자 할 일
- 0-1 명세 01 승인: `해석`·`AI 제안`(설정 키·기본값, 접속·등록 제한 시간, 64KB 초과, 로그 정책, 끊김 판정 등) 확인. 태그는 노션 `[vm-…]` 전환이 끝난 뒤 다시 연결
- 0-3 명세 03·04 승인: `해석`·`AI 제안` 확인. 03은 첫 FBX 내보내기 때 4a 축·크기 설정을 실측해 알려 주면 명세에 적음. 04는 1d·1e 대응표 형식
- 0-4 툰 실루엣 림 확인(명세 05 4g): Console 셰이더 오류 없음, Silhouette/Normal 머티리얼 비교 결과 알려 주기
- 0-5 표정 뼈 모델이 나온 뒤: 표정 대응표 Bone 줄 실행·"현재 포즈를 1로 기록" 확인(명세 04 1b)
- 0-6 잘못된 서버 주소 확인(명세 01 3.2f, 급하지 않음): `ServerHost`를 잘못된 값(예: `a b`)으로 → "재접속을 멈춥니다" 한 줄 뒤 재접속 없음
- 4-2a Face 실측: `FaceRecorder`(`b7ebc6a`)를 Vishamos 프리팹 루트에 붙여 방송처럼 10∼20분 기록 → 요약 CSV 전달(명세 04 1b-10에 씀)
- 0-11 `GameInputMotion` 붙이기(Char-12): `Vishamos_Anim`(게임 캐릭터)의 캐릭터 루트(`HumanoidCharacter`가 있는 오브젝트)에 Add Component → `GameInputMotion`, 기본값 그대로, 저장. 실행 확인은 명세 06 §7(WASD 걷기, 마우스 에임)
- 0-17 키 떼기 누락 진단(Fix-7 `8e1f671`, 명세 07 4.5l-1): `GameInputReceiver` 인스펙터 "임시 진단"의 `Log Key Events` 켜기 → W 누름 → 왼쪽 클릭 누름 → W 뗌 → 클릭 뗌. Console의 `[GameInput]` 줄(특히 `key up rawcode=…`과 `ignored`)을 알려 주기. 끝나면 토글 끄기
- 0-18 Char-24 확인(`09dde24`, 명세 06 a39-1): `Apply Head`를 다시 켜고 game 캐릭터 `HumanoidCharacter`의 `Game Head Face Weight`를 0∼1로 바꿔 머리가 에임과 Face 사이에서 원하는 정도로 섞이는지. 맞는 값을 찾으면 프리팹에 저장
- 0-16 Char-19 뼈 에임 확인(`5720a3d`, 명세 06 a30·a31·a39): (1) `AnimController` Parameters에서 `AimX`·`AimY` 삭제(쓰는 전이·블렌드 트리가 있으면 함께 정리. 남아 있어도 오류는 없음) (2) `GameInputMotion` 인스펙터의 `aimBones`가 Spine 0.2·Chest 0.2·UpperChest 0.2·Neck 0.4인지, 비었으면 채우기 (3) game 캐릭터 실행: 마우스 오른쪽→오른쪽, 위→위를 보며 걷기·숨쉬기 위에 상체·목이 겹쳐 도는지(위아래가 반대면 알려 주기), Face 머리 회전이 Head에만 걸리는지
- 0-12 FPS 게임에서 에임 측정(명세 07 4.5n, 06 a13): 커서를 가운데로 고정하는 게임에서 마우스를 움직일 때 게임 캐릭터 상체가 도는지 알려 주기(Char-19 뒤). 안 돌면 Synapse에 누적 이동량 송신을 요청
- 0-14 수신 끊김 확인(Char-14, 명세 06 a8): 트래킹 중 VishasBody를 끄면 약 0.5초 뒤 팔·척추·손이 0.5초에 걸쳐 Idle로(굳으면 안 됨), 다시 켜면 트래킹으로. Face 앱을 끊으면 머리도 Animator 자세로. qa 시나리오 4와 같음
- 0-15 Char-17 game 캐릭터 확인(명세 06 a6·a38. Track 자리비움은 2026-12-02 확인됨): `Vishamos_Anim`의 `Character Mode`를 `game`으로 저장하고 씬 캐릭터를 `Vishamos_Anim`으로 바꿔서, 몸 트래킹 없이 머리만 Face를 따르는지, 컨트롤러에서 `away`를 보내면 `[설정] 이 캐릭터는 away를 쓰지 않음`이 오는지
