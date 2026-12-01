# 기획 검토

사용자만 할 수 있는 일만 둔다(`visha-common:design-work` 2절). 결과를 받으면 지운다. 대화로 정한 결정은 명세 `확정(대화)`, 결론이 나지 않은 것은 명세 `보류` 행에 있다.

## 사용자 할 일
- 0-1 명세 01 승인: `해석`·`AI 제안`(설정 키·기본값, 접속·등록 제한 시간, 64KB 초과, 로그 정책, 끊김 판정 등) 확인. 태그는 노션 `[vm-…]` 전환이 끝난 뒤 다시 연결
- 0-3 명세 03·04 승인: `해석`·`AI 제안` 확인. 03은 첫 FBX 내보내기 때 4a 축·크기 설정을 실측해 알려 주면 명세에 적음. 04는 1d·1e 대응표 형식
- 0-4 툰 실루엣 림 확인(명세 05 4g): Console 셰이더 오류 없음, Silhouette/Normal 머티리얼 비교 결과 알려 주기
- 0-5 표정 뼈 모델이 나온 뒤: 표정 대응표 Bone 줄 실행·"현재 포즈를 1로 기록" 확인(명세 04 1b)
- 0-6 Net-6 연결 확인(명세 01 3.1·3.2d·3.2f): ① 서버를 끈 채 실행 → 대기중 → 연결중 → 연결실패가 약 3초 간격으로 반복, 예외 없음 ② `RegisterTimeoutSeconds`를 1로 두고 실행 → 등록중 → 연결실패(등록 응답 시간 초과) → 재접속(서버가 1초 안에 답하면 생략) ③ 서버 켜고 컨트롤러 없이 연결성공 → Unity 로그에 404가 반복되지 않음 ④ `ServerHost`를 잘못된 값(예: `a b`)으로 → "재접속을 멈춥니다" 한 줄 뒤 재접속 없음. 컨트롤러 쪽(config.get·set, log)은 Controller가 연동한 뒤. 연동 뒤 ①의 컨트롤러 log가 `연결 예외 <예외 종류>`이고 서버 주소·예외 문장이 없음(Fix-5)
- 0-7 Net-7 보정 키 확인(명세 01 3.6i∼3.6l): ① 컨트롤러 없이 F7(어깨 보일 때 저장, 안 보이면 경고)·F8(얼굴 추적 끄면 경고)·F9·F10(로그 "루트 이동 고정/해제")이 예전처럼 동작 ② 컨트롤러 연동 뒤 `config.set` `{"recenter":"body"}`(head·root도), `{"root_locked":false}`→답에 `root_locked:false`, F10 뒤 `config.get`이 따라 바뀜, `{"recenter":"x"}`→`[설정] recenter 값이 잘못됨`, 보정 키만 보내면 `config.json` 안 바뀜, 캐릭터 비활성화 뒤 `recenter`→`[설정] 캐릭터가 없어 recenter를 처리하지 못함`·답에 `root_locked` 없음
- 0-8 Data-5 Body 수신 통계(명세 07 4.3j): 지금은 Play 중 BodyReceiver 인스펙터 `View Body Stats` 체크 → 5초마다 Unity 콘솔에 `[Body 통계] …`, 체크 풀면 멈춤. 컨트롤러 연동 뒤: `config.set {"body_stats":true}` → 5초마다 `[Body 통계] …` 한 줄(Unity 콘솔·컨트롤러), 트래커 끄면 `수신 0개`, 다시 켜면 지연 증가가 0 근처로, `false`로 멈춤·`config.json` 안 바뀜, `"yes"`면 `[설정] body_stats 값이 잘못됨`, config.set으로 켜면 인스펙터 체크도 켜짐. 포즈 지연 원인 구분에 씀
- 4-2a Face 실측: `FaceRecorder`(`b7ebc6a`)를 Vishamos 프리팹 루트에 붙여 방송처럼 10∼20분 기록 → 요약 CSV 전달(명세 04 1b-10에 씀)
- 0-10 Animator Controller 만들기(명세 06 a3·a4): 레이어 Base(Idle·자리비움 상태, `Away`로 전환)·`Lower`(하체 마스크, 이동 블렌드 트리)·`Upper`(상체 마스크, 에임 블렌드 트리), 파라미터 `Direction`·`Speed`·`AimX`·`AimY`(float, `Look`은 `AimX`·`AimY`로)·`Away`(bool)·`Stance`(int, 0 기본자세, 06 a21), 클립은 Humanoid·제자리. Apply Root Motion 끔, Culling `Always Animate`. Char-10 실행 확인 전에 필요
- 0-11 `GameInputMotion` 붙이기(Char-12): 캐릭터 루트(`HumanoidCharacter`가 있는 오브젝트)에 Add Component → `GameInputMotion`, 기본값 그대로, 프리팹 Apply. 0-10 뒤 실행 확인은 명세 06 §7(WASD 하체 걷기, `upperMode` animation에서 마우스 에임·1초 복귀, 파라미터 없으면 `[모션]` 경고 한 줄)
- 0-12 FPS 게임에서 에임 측정(명세 07 4.5n, 06 a13): 커서를 가운데로 고정하는 게임에서 마우스를 움직일 때 `upperMode` animation 상체가 도는지 알려 주기. 안 돌면 Synapse에 누적 이동량 송신을 요청
- 0-13 자리비움 확인(Char-13, 명세 06 §4·§7, 0-10 뒤): ① 얼굴·몸 모두 가리고 10초 → 자리비움 클립 전신, 하나라도 잡히면 복귀 ② 몸만 화면 밖·얼굴 추적 중이면 자리비움 안 됨 ③ Console `[모션] 자리비움 켜짐(자동/수동)`·`꺼짐` 한 줄씩 ④ 컨트롤러 연동 뒤 `config.set {"away":true}` → 얼굴이 잡혀 있어도 바로 자리비움, false면 복귀, `config.get` 답에 `away`. Body·Face 둘 다 연결하지 않고 실행해도 10초 뒤 자리비움이 됨(의도대로)
- 0-14 수신 끊김 확인(Char-14, 명세 06 a8, 0-10 뒤): 트래킹 중 VishasBody를 끄면 약 0.5초 뒤 팔·척추·손이 0.5초에 걸쳐 Idle로(굳으면 안 됨), 다시 켜면 트래킹으로. Face 앱을 끊으면 머리도 Animator 자세로. qa 시나리오 4와 같음
- 0-15 자세 전환 확인(Char-15, 명세 06 a21∼a24, 0-10 뒤): `HumanoidCharacter` 인스펙터 `Stance Keys`에 예: key·49(숫자 1)·1 추가 → `upper_mode` animation에서 1 누르면 Console `[모션] 자세 0 → 1`, 자세 바뀌고 다른 키까지 유지 / tracking에서는 안 바뀜, 모드 전환 시 0 / 자리비움 켜져도 그대로. 컨트롤러 연동 뒤 `stance_keys` 교체·`config.get`, 범위 밖 항목 섞이면 `[설정] stance_keys 값이 잘못됨`
