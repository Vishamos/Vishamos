# 기획 검토

사용자만 할 수 있는 일만 둔다(`visha-common:design-work` 2절). 결과를 받으면 지운다. 대화로 정한 결정은 명세 `확정(대화)`, 결론이 나지 않은 것은 명세 `보류` 행에 있다.

## 사용자 할 일
- 0-1 명세 01 승인: `해석`·`AI 제안`(설정 키·기본값, 접속·등록 제한 시간, 64KB 초과, 로그 정책, 끊김 판정 등) 확인. 태그는 노션 `[vm-…]` 전환이 끝난 뒤 다시 연결
- 0-3 명세 03·04 승인: `해석`·`AI 제안` 확인. 03은 첫 FBX 내보내기 때 4a 축·크기 설정을 실측해 알려 주면 명세에 적음. 04는 1d·1e 대응표 형식
- 0-4 툰 실루엣 림 확인(명세 05 4g): Console 셰이더 오류 없음, Silhouette/Normal 머티리얼 비교 결과 알려 주기
- 0-5 표정 뼈 모델이 나온 뒤: 표정 대응표 Bone 줄 실행·"현재 포즈를 1로 기록" 확인(명세 04 1b)
- 0-6 잘못된 서버 주소 확인(명세 01 3.2f, 급하지 않음): `ServerHost`를 잘못된 값(예: `a b`)으로 → "재접속을 멈춥니다" 한 줄 뒤 재접속 없음
- 4-2a Face 실측: `FaceRecorder`(`b7ebc6a`)를 Vishamos 프리팹 루트에 붙여 방송처럼 10∼20분 기록 → 요약 CSV 전달(명세 04 1b-10에 씀)
- 0-11 `GameInputMotion` 붙이기(Char-12): `Vishamos_Anim`(게임 캐릭터)의 캐릭터 루트(`HumanoidCharacter`가 있는 오브젝트)에 Add Component → `GameInputMotion`, 기본값 그대로, 저장. 실행 확인은 Char-19 뒤 명세 06 §7(WASD 걷기, 마우스 에임)
- 0-12 FPS 게임에서 에임 측정(명세 07 4.5n, 06 a13): 커서를 가운데로 고정하는 게임에서 마우스를 움직일 때 게임 캐릭터 상체가 도는지 알려 주기(Char-19 뒤). 안 돌면 Synapse에 누적 이동량 송신을 요청
- 0-14 수신 끊김 확인(Char-14, 명세 06 a8): 트래킹 중 VishasBody를 끄면 약 0.5초 뒤 팔·척추·손이 0.5초에 걸쳐 Idle로(굳으면 안 됨), 다시 켜면 트래킹으로. Face 앱을 끊으면 머리도 Animator 자세로. qa 시나리오 4와 같음
- 0-15 Char-17·18 확인(명세 06 a5·a6·a16·a38): ① `Vishamos_Anim`의 `HumanoidCharacter` → `Character Mode`를 `game`으로 바꾸고 저장(`Vishamos_Track`은 기본값 tracking, `Away State` `afk` 그대로). ② Track: 얼굴·몸을 10초 넘게 가리면 `afk`로 부드럽게 바뀌고 Console `[모션] 자리비움 켜짐(자동)`, 다시 보이면 원래 상태로 `꺼짐`. 컨트롤러 `away` true/false도 같은지. ③ 씬 캐릭터를 `Vishamos_Anim`으로 바꿔: 몸 트래킹 없이 머리만 Face를 따름, `away`를 보내면 컨트롤러에 `[설정] 이 캐릭터는 away를 쓰지 않음`
