# 01. Synapse 연결과 컨트롤러 연동

- 작성: 2026-11-22 (갱신: 2026-11-24 Synapse 참조 판 맞춤, 2026-11-26 Synapse 참조 판 맞춤, 2026-11-30 Synapse `c424b9e` §3a·§5b 반영, 3.2d·3.2f·3.6 컨트롤러 연동, 2026-12-01 §4를 07로 분리, 2026-12-03 Synapse 참조 판 `ca67815`로 맞춤, 2026-12-03 3.6t `game`·3.6d 이름 경고 삭제, 3.6u 캐릭터 목록 요청, 2026-12-07 3.6v 지정한 쌍의 키 목록, 3.6x `motion`, 트래킹의 `set_keys` 3.6p, 감지 키 3.4d·3.6a, 2026-12-08 3.6v `keys.get`·`keys.set` 삭제(컨트롤러가 키를 자기 프리셋에 저장, 사용자 결정), 2026-12-08 3.6d·3.6m 연결 중 생긴 로그만 보냄, 2026-12-09 3.6y 캐릭터 색, 2026-12-28 3.6f-1 64KB 초과 송신 막기, 3.6u-1 동작 목록 요청 `actions.get`)
- 상태: **승인** (2026-12-03 일괄 승인)
- 근거: 노션 `VishaSTD / Vishamos` 2026-11-22 판(1단계 범위 절)
- 참조한 외부 규약 (옮겨 적지 않고 절 번호로 참조한다)
  - Synapse: `Vishamos/VishaSynapse` `docs/protocol/README.md` 2026-12-03 HEAD(`ca67815`. 11 쪽 관련: §3a 공통 연결 동작, §5b 컨트롤러 ↔ 기기 설정·로그. §3 등록은 서버 시그니처 등록 404·등록 전 바이너리 버림을 명시) (아래 "Synapse §"). Body·Face·게임컴 입력 데이터 규약은 `07_data_receive.md`
- `근거` 열 규칙: 기획 태그나 외부 규약 절만 적는다. `해석`·`AI 제안` 행에는 이유를 한 문장 덧붙인다.

항목 구분: `확정` 기획서·규약에 명확한 것 / `확정(사용자 답변)` 대화로 정한 것 / `해석` 모호한 부분을 보충한 것(승인 필요) / `보류` 해당 작업 때 정함 / `확인 필요` 결정이 필요한 것 / `AI 제안` 기획서에 없는 것(승인 필요)

---

## 1. 범위

| 범위 안 | 범위 밖 (다음 단계) |
|---|---|
| 설정 파일, 접속·등록·재접속·종료, 연결 상태 | 캐릭터에 적용(리깅·리타기팅), 스무딩, 블렌드셰이프 보정 |
| 메시지 수신·구분, Body·Face 프레임 해석과 보관 | 놓침·신호 없음일 때 캐릭터 동작 |
| 게임컴 키보드·마우스 입력 수신과 보관(07 §4.5) | 입력을 캐릭터 동작에 연결(키 배정·애니메이션 전환·에임) |
| 송신원별 수신 상태(수신 중 / 신호 없음) | 상태 화면 표시(VishasController), 마이크 립싱크와 `jawOpen` 통합 |

---

## 2. 설정 (`[Vishamos-Net-Connect]`)

| # | 내용 | 구분 | 근거 |
|---|---|---|---|
| 2.1 | 설정 파일 위치: `%LOCALAPPDATA%\VishaSTD\vishamos\config.json`. 에디터와 빌드가 같은 파일을 읽는다. | 확정 | `[Vishamos-Net-Connect]` |
| 2.2 | 서버 주소는 코드·저장소·로그 예시에 넣지 않는다. | 확정 | `[Vishamos-Net-Connect]`, Synapse §1 |
| 2.3 | 키: `ServerHost`(문자열, LAN IP), `ServerPort`(정수, 기본 4000), `ReconnectSeconds`(실수, 기본 3), `RegisterTimeoutSeconds`(실수, 기본 10) | 해석 | 2026-12-03 일괄 승인. Synapse §1 기본 포트, `[Vishamos-Net-Reconnect]`. Synapse의 `config.json` 키 이름 형식(`SocketPort`)에 맞춤 |
| 2.4 | 파일이 없으면 기본값으로 만들고(`ServerHost`는 빈 값) 에러 로그를 남긴 뒤 접속하지 않는다. `ServerHost`가 비어 있어도 같다. | 해석 | 2026-12-03 일괄 승인. 주소 없이 접속을 반복하는 것보다 설정을 채우라고 알리는 쪽이 원인을 찾기 쉬움 |
| 2.5 | 설정은 시작할 때 한 번 읽는다. 실행 중에는 컨트롤러의 `config.set`(3.6)으로 바뀐 키만 반영하고 파일에 저장한다. 그 밖의 키는 다시 실행해야 반영된다. | 확정(대화) | Synapse §3a("로컬 설정에 두고 컨트롤러에서 바꿀 수 있게"), 2026-11-29 |
| 2.6 | 로그에 설정 파일 경로를 쓸 때는 펼친 경로가 아니라 `%LOCALAPPDATA%\VishaSTD\vishamos\config.json`으로 쓴다. | 확정(대화) | 로그가 컨트롤러로도 가므로(3.6) PC 사용자 이름이 담긴 경로를 내보내지 않음 |

---

## 3. 연결 (`[Vishamos-Net-…]`)

### 3.1 연결 상태 (`[Vishamos-Net-Status]`)

| 상태 | 뜻 | 다음 상태 |
|---|---|---|
| 대기중 | 시작 직후, 설정 읽기 | 설정이 있으면 → 연결중 / 주소가 없으면(2.4) 그대로 |
| 연결중 | WebSocket 접속 시도(5초, 3.2e), 접속되면 바로 `client.register` 전송 | 성공 → 등록중 / 실패 → 연결실패 |
| 등록중 | `client.registered` 응답 대기(3.2d) | 수신 → 연결성공 / 시간 초과·끊김 → 연결실패 |
| 연결성공 | 데이터 수신, 컨트롤러 연동(3.6) | 끊김 → 연결실패 |
| 연결실패 | 끊긴 뒤 재접속 대기 | `ReconnectSeconds` 뒤 → 연결중 / 재시도 중단(3.2f)이면 그대로 |

| # | 내용 | 구분 | 근거 |
|---|---|---|---|
| 3.1a | 상태는 위 5개로 닫는다. 이름은 Synapse §3a와 같게 쓴다(로그도 이 이름). 상태가 바뀔 때마다 로그를 한 줄 남긴다(`이전 → 다음`, 끊김이면 종료 코드·이유). | 확정(사용자 답변) | `[Vishamos-Net-Status]`. 표시는 로그만, 화면 표시는 VishasController |
| 3.1b | 상태를 화면에 표시하지 않는다. | 확정(사용자 답변) | `[Vishamos-Net-Status]`, CLAUDE.md 안전 규칙 1 |
| 3.1c | 다른 스크립트가 현재 상태를 읽을 수 있게 한다(나중에 Controller로 보낼 때 씀). | AI 제안 | 2026-12-03 일괄 승인. 상태를 바깥에 알릴 경로가 하나는 있어야 함 |
| 3.1d | 지금 코드의 4개 상태(연결 안 됨·접속 중·등록 대기·연결됨)를 위 5개로 바꾼다. "연결 안 됨"은 시작 직후(대기중)와 끊긴 뒤(연결실패)로 나뉜다. | 확정(대화) | Synapse §3a, 2026-11-30 |

### 3.2 접속·등록 (`[Vishamos-Net-Connect]`, `[Vishamos-Net-Register]`)

| # | 내용 | 구분 | 근거 |
|---|---|---|---|
| 3.2a | 실행하면 자동으로 접속한다. 주소: `ws://<ServerHost>:<ServerPort>` | 확정 | `[Vishamos-Net-Connect]`, Synapse §1 |
| 3.2b | 접속 직후 기다리지 않고 텍스트로 `{"to":0,"from":11,"type":"client.register","data":""}`를 보낸다. 서버가 먼저 보내는 메시지는 없다(옛 `[0,0]` 대기 제거). | 확정 | `[Vishamos-Net-Register]`, Synapse §3, §9 |
| 3.2c | `client.registered`를 받기 전에 온 바이너리는 버린다. | 해석 | 2026-12-03 일괄 승인. `[Vishamos-Net-Register]` "받은 뒤부터 처리". 서버도 등록 전에는 전달하지 않으므로 실제로는 오지 않음 |
| 3.2d | `client.register`를 보낸 뒤 `RegisterTimeoutSeconds`(기본 10초) 안에 `client.registered`가 오지 않으면 연결을 끊고 3.3에 따라 다시 접속한다(끊김 이유: `등록 응답 시간 초과`). | 확정 | Synapse §3a |
| 3.2f | 다시 시도해도 같은 결과인 경우 재시도를 멈춘다: `ServerHost`·`ServerPort`로 주소를 만들 수 없을 때, **등록 전**에 에러 404를 받았을 때. 에러 로그 한 줄(`재접속을 멈춥니다: <이유>`)을 남기고 다시 실행할 때까지 연결 안 됨으로 둔다. 등록 뒤의 404는 41이 없어서 오는 것이라(Synapse §5b) 멈추지 않는다(3.6g). | 확정 | Synapse §3a, §5b |
| 3.2e | 접속 시도 자체의 시간 제한: 5초. 접속되면 바로 `client.register`를 보내므로 §3a의 "5초 안에 등록 전송"을 함께 지킨다. | AI 제안 | 2026-12-03 일괄 승인. 서버 PC가 꺼져 있으면 `ConnectAsync`가 OS 기본 시간(수십 초)까지 걸려 재접속 3초 간격이 의미 없어짐 |

### 3.3 재접속 (`[Vishamos-Net-Reconnect]`)

| # | 내용 | 구분 | 근거 |
|---|---|---|---|
| 3.3a | 끊기면 정상 종료·비정상 종료(`Closed`·`Aborted`·예외) 모두 `ReconnectSeconds`(기본 3초) 뒤 새 소켓으로 다시 접속하고 다시 등록한다. 접속 실패도 같다. | 확정(사용자 답변) | `[Vishamos-Net-Reconnect]` |
| 3.3b | 재접속 시도는 한 번에 하나만 돈다(중복 루프 금지). | 확정 | `[Vishamos-Net-Reconnect]`. 옛 코드는 코루틴이 2개 생겨 연결이 10초마다 끊겼음(§8) |
| 3.3c | 끊긴 소켓은 정리(Dispose)한 뒤 새 소켓을 만든다. | 해석 | 2026-12-03 일괄 승인. `ClientWebSocket`은 재사용할 수 없음 |

### 3.4 수신 (`[Vishamos-Net-Receive]`)

| # | 내용 | 구분 | 근거 |
|---|---|---|---|
| 3.4a | 연결 중에는 수신 대기(`ReceiveAsync`)를 항상 걸어 둔다. `ClientWebSocket`은 수신 대기 중일 때만 서버 ping에 pong을 자동으로 보낸다. | 확정 | `[Vishamos-Net-Receive]`, Synapse §7 |
| 3.4b | 한 메시지는 `EndOfMessage`가 올 때까지 이어 붙여 하나로 처리한다. | 확정 | `[Vishamos-Net-Receive]` |
| 3.4c | 이어 붙인 길이가 64KB를 넘으면 그 메시지를 버리고 경고 로그를 남긴다(연결은 유지). | 해석 | 2026-12-03 일괄 승인. Synapse §4. 서버가 64KB 초과를 끊으므로 실제로는 오지 않음 |
| 3.4d | 텍스트는 UTF-8 JSON으로 읽는다(키는 소문자). `type`이 `client.registered`면 3.1 상태 전환, `error`면 `data.code`·`data.message`를 경고 로그, `from` 121의 `obs.input.key`·`obs.input.mouse`·`obs.input.wheel`과 `from` 41의 `obs.input.key`(07 4.5p)면 07 §4.5. 그 밖의 `type`은 로그 후 무시. | 확정 | Synapse §4.1, §5, §6 |
| 3.4e | 바이너리는 07 §4로 넘긴다. | 확정 | `[Vishamos-Data-Route]` |
| 3.4f | 수신·해석은 메시지마다 새 배열을 만들지 않는다(버퍼 재사용). 초당 약 120개(Body 60 + Face 60)가 들어온다. | AI 제안 | 2026-12-03 일괄 승인. 메시지마다 할당하면 GC가 쌓여 프레임이 튈 수 있음 |
| 3.4g | 메시지 내용을 매번 로그로 쓰지 않는다. | AI 제안 | 2026-12-03 일괄 승인. 옛 코드는 수신마다 로그를 남겼음. 초당 120줄이면 로그 파일과 성능에 부담 |
| 3.4h | 해석 중 예외는 `e.Message`까지만 로그에 쓴다(예외 객체 전체·스택을 쓰지 않음). | 확정 | CLAUDE.md 비밀 값 취급 |
| 3.4i | 수신은 화면 프레임 수와 무관하게 받는 대로 읽는다(메인 스레드 밖). 바이너리(Body·Face·마우스 이동)는 송신원마다 가장 최근 프레임 하나만 남기고(덮어쓴 것은 버림), 메인 스레드가 매 프레임 그 최신 값을 해석·보관(07 4.2a)한다. 마우스 이동은 받은 시각도 함께 남긴다(07 4.5f). 텍스트(등록·에러·config·log·게임컴 입력)는 대기열에 넣어 매 프레임 모두 처리한다. Body 수신 통계(07 4.3j)의 수신 수·seq·도착 간격은 버린 프레임을 포함해 받은 시점 기준으로 센다. | 확정(대화) | 2026-11-30 송출컴(60Hz) 빌드에서 포즈 지연이 시간이 갈수록 커지고 재시작하면 풀림. `await` 이어 실행이 프레임당 한 번이라 Body 60 + Face 60(초당 120개)을 따라가지 못해 쌓인 것으로 추정 |

### 3.5 종료 (`[Vishamos-Net-Receive]`)

| # | 내용 | 구분 | 근거 |
|---|---|---|---|
| 3.5a | 앱을 끄거나 에디터 플레이를 멈추면 재접속을 멈추고, 연결을 정상 종료(1000)한 뒤 수신 대기를 취소한다. | 확정 | `[Vishamos-Net-Receive]` |
| 3.5b | 정상 종료는 최대 1초만 기다리고, 넘으면 강제로 끊는다. | AI 제안 | 2026-12-03 일괄 승인. 서버가 응답하지 않을 때 종료가 멈추지 않게 함 |
| 3.5c | 플레이를 멈춘 뒤 비동기 작업이 남아 로그·예외를 내지 않아야 한다. | AI 제안 | 2026-12-03 일괄 승인. 옛 코드는 플레이 종료 후에도 수신 루프가 살아 있었음 |


### 3.6 컨트롤러 연동 (Synapse §5b)

| type | 방향 | `data` |
|---|---|---|
| `config.get` | 41 → 11 | `""` |
| `config.get` | 11 → 41 | 아래 키 전체. 예: `{"reconnect_sec":3,"register_timeout_sec":10}` |
| `config.set` | 41 → 11 | 바꿀 키만 |
| `log` | 11 → 41 | `{"level":"error"\|"warn"\|"info","message":"<로그 줄>","time":<Unix ms>}` |
| `detect.state` | 41 → 11 | `{"group":"<묶음 이름>","value":"<보낼 값>"\|null}` (3.6s) |

| 키 | 형식·허용 범위 | `config.json` 키 | 적용 시점 |
|---|---|---|---|
| `reconnect_sec` | 수, 0 초과 60 이하 | `ReconnectSeconds` | 다음 재접속부터 |
| `register_timeout_sec` | 수, 0 초과 60 이하 | `RegisterTimeoutSeconds` | 다음 등록부터 |
| `root_locked` | true/false. 전역 값(08 c14) | `RootLocked`(08 c15, 저장값이 없으면 true) | 바로 |
| `recenter` | `"body"`·`"head"`·`"root"`. 쓰기 전용(`config.get` 답에 없음) | 없음(보정 값은 각 기능이 저장: `BodyFront`·`FaceFront`) | 바로 |
| `body_stats` | true/false. Body 수신 통계(07 4.3j) | 없음(저장 안 함. 켤 때 false) | 바로 |
| `frame_stats` | true/false. 프레임 통계(3.6aa) | 없음(저장 안 함. 켤 때 false) | 바로 |
| `face_record` | true/false. Face 값 기록(04 1b-12) | 없음(저장 안 함. 켤 때 false) | 바로 |
| `version` | 문자열. 읽기 전용(3.6ab) | 없음(빌드에 들어 있음) | - |

| # | 내용 | 구분 | 근거 |
|---|---|---|---|
| 3.6a | `from`이 41이고 `type`이 `config.get`·`config.set`·`detect.state`(3.6s)·`characters.get`(3.6u)·`actions.get`(3.6u-1)·`spaces.get`·`space_images.get`(09)·`obs.input.key`(07 4.5p)인 텍스트만 처리한다. 연결됨 상태에서만 처리한다. | 확정 | Synapse §5b, VishasBody §6.1 선례 |
| 3.6b | 키 이름은 VishasBody §6.2와 같은 소문자·밑줄 형식으로 한다. 서버 주소·포트, 정면 보정 값(`FaceFront`·`BodyFront`)은 키에 넣지 않는다. | 확정(대화) | 안전 규칙 2, 2026-11-29. 기기끼리 같은 형식이면 컨트롤러 화면이 같아짐 |
| 3.6c | `config.set`: 모르는 키는 무시한다. 범위를 벗어난 키는 적용하지 않고 `log` warn `[설정] <키> 값이 잘못됨`을 보내며(Unity 로그에만 `: <받은 값>`을 붙인다. 한 줄 JSON, 앞 200자. 2026-12-03 AI 제안, 원인 확인용), 같은 메시지의 나머지 키는 적용한다. 적용한 값은 `config.json`에 저장한다(읽지 못한 설정 파일은 덮어쓰지 않음, `FileIOManager`와 같음). 처리 뒤 `config.get` 답과 같은 형식으로 현재 값을 41에 보낸다. | 확정 | Synapse §5b, VishasBody §6.2 선례 |
| 3.6d | `log`로 보내는 것은 연결됨 상태에서 생긴(3.6e) 연동·상태 변경만: 연결성공으로의 상태 전환(3.1a, `info`), 서버 에러(3.4d, `warn`. 3.6g 제외), 설정 오류(3.6c `warn`, 설정 저장 실패 `error`), 보정 실패(3.6j·3.6k `warn`), `body_stats`를 켰을 때의 Body 수신 통계(07 4.3j, `info`), `frame_stats`를 켰을 때의 프레임 통계(3.6aa, `info`), Face 기록의 시작·끝(`info`)과 실패(`warn`)(04 1b-12), `set_keys` 항목의 구성 번호·무기 이름이 캐릭터 `weapons`에 없거나 쓸 수 없는 무기임(10 w6. 보조무기도 같음, 10 w11c)(`warn`, 항목마다 한 줄, 연결 뒤 받은 목록일 때. 키 코드는 넣지 않음). Unity 로그를 통째로 넘기지 않고, 이 지점에서 Unity 로그와 같은 문장을 따로 보낸다. 끊김 이유(3.1a), 재시도 중단(3.2f), 설정 파일을 읽지 못함·주소 없음(2.4)은 연결이 없을 때 생겨 보낼 수 없으므로 Unity 로그에만 남긴다. 캐릭터·그 밖의 앱 로그도 Unity 로그에서 본다. | 확정(대화) | 2026-11-30. 2026-12-08 사용자 결정: 도착할 수 없는 항목을 뺌. a28 이름 경고는 2026-12-03 Unity 로그만으로 바꿈(구성별 Controller라 일부 구성에만 있는 이름이 정상, 06 a28) |
| 3.6e | 연결됨 전에 생긴 로그는 컨트롤러로 보내지 않는다(Unity 로그에만 남김). 연결됨 뒤에 생긴 로그만 보낸다. | 확정(대화) | 2026-12-02 사용자 결정. 모아 두었다 보내면 재접속 반복 줄이 쌓이고, 컨트롤러가 꺼져 있으면 404로 버려짐. 설정 파일 오류처럼 연결 전에만 생기는 로그는 어차피 접속하지 못해 보낼 수 없음 |
| 3.6f | 송신은 한 번에 하나씩 한다(`ClientWebSocket`은 동시 송신 불가). 로그를 보내다 생긴 로그는 다시 보내지 않는다(되먹임 방지). | 확정 | .NET `ClientWebSocket` 제약 |
| 3.6f-1 | 보낼 메시지(JSON 전체, UTF-8)가 64KB(65536바이트)를 넘으면 보내지 않고 `log` warn `[Synapse] <type> 메시지가 64KB를 넘어 보내지 않음`을 남긴다(Unity 로그와 컨트롤러). 연결은 유지한다 | 확정(대화) | 2026-12-28 VishaSynapse-#31 사용자 결정. 넘는 메시지를 보내면 서버가 연결을 끊음(1009, Synapse 02 §6.5b). 문구는 AI 제안 |
| 3.6g | 등록 뒤 받은 에러 404는 41이 접속해 있지 않다는 뜻이므로 로그를 남기지 않는다. | 확정 | Synapse §5b("`log`는 이 404를 무시해도 된다"). 남기면 그 로그가 다시 41로 가서 404가 반복됨 |
| 3.6h | 컨트롤러로 보내는 메시지·로그에 서버 주소, 받은 바이너리, 예외 객체 전체를 넣지 않는다. | 확정 | CLAUDE.md 비밀 값 취급, Synapse §5b |
| 3.6m | 예외에서 온 로그는 Unity 로그에는 `e.Message`까지 남기고, 컨트롤러 `log`에는 고정 문구와 예외 종류 이름만 보낸다(예외 문장에 서버 주소·경로가 들어갈 수 있음). 끊김 이유(3.1a)는 컨트롤러로 보내지 않는다(3.6d). 서버 에러 `message`(3.4d)를 `log`로 보낼 때는 200자로 자른다. | 확정(대화) | security 2026-11-30, 2.6과 같은 방식 |
| 3.6i | 보정 키는 3.6a∼3.6c 구조를 그대로 쓴다. `recenter`는 `body` = 몸 정면 저장(F7, 명세 02 m9), `head` = 머리 정면 저장(F8), `root` = 루트 원점 다시 잡기(F9). `root_locked`는 루트 이동 고정(F10과 같은 값을 바꿈). F7∼F10은 로컬 예비 키로 남기고, 키 배치를 바꾸는 기능은 두지 않는다(Controller 전역 단축키가 맡음). | 확정(대화) | 2026-11-30, 이슈 #7 |
| 3.6j | `recenter`를 실행하지 못하면(몸: 두 어깨가 안 보임, 머리: 얼굴 추적 중 아님) Unity 로그와 같은 문장을 `log` warn으로 보낸다. 단축키로 실행한 경우도 같다. 성공은 따로 알리지 않는다. 값이 세 가지 밖이면 3.6c의 `[설정] recenter 값이 잘못됨`. | 해석 | 2026-12-03 일괄 승인. 방송 중에는 Unity 로그를 볼 수 없음 |
| 3.6k | 캐릭터가 없으면 `recenter`는 적용하지 않고 `log` warn `[설정] 캐릭터가 없어 <키>를 처리하지 못함`을 보낸다. `root_locked`는 전역 값이라 캐릭터가 없어도 바꿔 저장하고 `config.get` 답에 넣는다(08 c14). | 해석 | 2026-12-03 일괄 승인. 캐릭터 교체·로딩 중 |
| 3.6l | 저장할 값이 없는 키(`recenter`, `body_stats`, `frame_stats`, `face_record`, `weapon`, `sub_weapon`, `colors`·`toon_colors`·`eye`(11 k14))만 있는 `config.set`은 `config.json`을 다시 쓰지 않는다. | 해석 | 2026-12-03 일괄 승인. 저장할 값이 없음. 2026-12-03 `root_locked`·캐릭터 키 저장(08 c13)에 맞춤 |
| 3.6o | 자리비움은 컨트롤러 키로 받지 않고 Vishamos 안 자동 판정만 쓴다(06 a15) | 확정(대화) | 2026-12-05 사용자 "자리비움은 현재 기능만 두고 컨트롤러 제어만 뺌" |
| 3.6p | 게임 입력 목록 `action_keys`·`set_keys`·`move_keys`(명세 06 a34·a35·a43, 아래 규칙은 셋 모두 같음): `action_keys` = 배열, 항목 `{"input":"key"\|"mouse","code":<정수>,"layer":"<레이어 이름>","state":"<상태 이름>","type":"once"\|"hold"}`, 선택 `"weapon":"<주무기 id>"\|null`(그 주무기일 때만, `null`은 맨손, 06 a48-4. 문자열·`null`이 아니면 형식 오류. 있던 항목만 `config.get` 답에 그대로 넣음). `set_keys` = 배열, 항목 `{"input":"key"\|"mouse","code":<정수>,"set":<정수>}`, `"set"` 대신 `"weapon":"<주무기 id>"\|null`과 선택 `"sub_weapon":"<보조무기 id>"\|null`도 된다(`set`·`weapon`은 항목마다 하나만, `sub_weapon`은 `weapon`과만, 10 w11c). 두 형식 모두 선택 `"pose":"<자세 상태 이름>"\|null`을 더할 수 있다(`null`은 자세 없음, 없으면 주무기의 기본 자세, 06 a48-5. 문자열·`null`이 아니면 형식 오류. 있던 항목만 `config.get` 답에 그대로 넣음). `key`는 code 0∼255, `mouse`는 1∼5, set은 0 이상. 두 목록 모두 항목의 입력 부분을 `{"input":"detect","group":"<문자열, 1자 이상>","value":<문자열\|null>}`(선택 `"from":<문자열\|null>`, `code` 없음)로도 쓸 수 있다(06 a41·a42). `move_keys` = `{"forward":[<정수>…],"back":[…],"left":[…],"right":[…]}`, 각 rawcode 0∼255, 빈 배열 허용, 네 방향 모두 있어야 한다(06 a43). 빈 배열 허용. 형식이 틀린 항목이 하나라도 있으면 그 목록 전체를 적용하지 않고 3.6c(동작 이름이 Controller에 없는 것은 형식 오류가 아니라 06 a28, 무기 이름이 목록에 없는 것은 10 w6). 캐릭터가 없으면 3.6c `[설정] 캐릭터가 없어 <키>를 처리하지 못함`, `set_keys`는 두 움직임 모두에서 받고 쓴다. `action_keys`·`move_keys`는 움직임이 `animator`일 때만 받고, `tracking`이면 `[설정] 게임 캐릭터가 없어 <키>를 처리하지 못함`(warn). `config.get` 답에 있고(`set_keys`는 캐릭터가 있을 때, 나머지 둘은 `animator`일 때만), 적용한 목록은 지금 프리셋 id와 게임(3.6t) 아래에 저장한다(08 c13·c15·c17). 시작 값은 08 c17. 옛 `stance_keys`는 `set_keys`로 바뀐다 | 확정(대화) | 2026-12-01 승인. 2026-12-01 06 재작성에 맞춤. preset 목록은 컨트롤러가 가짐. 2026-12-02 대화 캐릭터 경고·구성 번호 경고 추가(qa). 2026-12-02 `detect` 입력·`move_keys` 추가(Vishamos-#10 대화, 형식은 AI 제안 승인). 2026-12-03 Vishamos가 저장(08 c12), 게임별 저장(Vishamos-#13). 2026-12-07 트래킹에서도 무기 키(Vishamos-#19 "무기만 바꿉시다") |
| 3.6n | 캐릭터 전환: `config.set`의 `character` 키(명세 08 c4). 바뀐 id는 저장한다(08 c13·c15 `LastCharacter`). 공간 전환은 명세 09(`space` s9, `space_pose` s8a, 배경 면 `space_faces`·`space_face_fit` §1a, 처리 순서 s9·f14, 배치 오브젝트 §1b, 상호작용 `space_interact` §1c, 목록 요청 `spaces.get` s11·`space_images.get` f9. 처리 조건은 3.6u와 같음) | 확정(대화) | 2026-12-01 승인. 2026-12-01 캐릭터가 2개(대화·게임)가 됨 |
| 3.6x | 움직임 고르기: `config.set`의 `motion` 키 = `"tracking"` 또는 `"animator"`(명세 08 c20). `config.get` 답에 지금 값(캐릭터가 있을 때만). 저장한다(08 c15 `LastMotion`). 값이 둘 중 하나가 아니거나 (같은 메시지의 `character`를 적용한 뒤의) 캐릭터가 지원하지 않으면 3.6c `[설정] motion 값이 잘못됨`. 처리 순서는 `character` → `motion` → `game` → 나머지(10 w12a) | AI 제안 | 2026-12-07 체형과 움직임을 나누는 것은 사용자 결정(Vishamos-#19), 이름·형식은 이슈가 Vishamos에 맡김 |
| 3.6q | 의상: `config.set`의 `outfit` 키 = 의상 id 문자열(명세 08 c6·c6b). `config.get` 답에 있고(캐릭터가 있을 때만), 프리셋별로 저장하며 시작 값은 저장값, 없으면 프리셋 `outfits` 첫 항목. 목록에 없는 id면 3.6c | 확정(대화) | 2026-12-02 승인. 2026-12-03 저장. 2026-12-08 프리셋별로 바꿈(08 c6) |
| 3.6r | 설정 키 처리 구조(코드): `SocketManager`는 접속·수신·메시지 종류별 분기와 `config.get`·`config.set`의 공통 처리(3.6a∼3.6c·3.6l, 결과 `log`, 답 송신)만 한다. 키별 처리(값 검사·해석·적용·`config.get` 답에 넣을 현재 값)는 그 기능 쪽이 키 이름으로 등록한 처리기가 한다(예: `action_keys`·`set_keys`는 각 기능 컴포넌트, `reconnect_sec`·`register_timeout_sec`는 `SocketManager` 자신). 새 키를 더할 때 `SocketManager`를 고치지 않아도 되는 것이 완료 기준이다(다음 키: `move_keys` 06 a43, `character`·`outfit` 08). `config.get`·`config.set`이 아닌 41의 메시지 종류(`detect.state`, 3.6s)도 같은 방식으로 그 기능이 `type` 이름으로 처리기를 등록하고, `SocketManager`는 `data`를 넘기기만 한다. 게임컴 입력(`obs.input.key`·`obs.input.mouse`·`obs.input.wheel`, 07 §4.5)도 같은 등록으로 옮겨 JSON 해석을 `GameInputReceiveManager`가 맡는다(07 4.5a∼4.5m 동작은 그대로). `SocketManager`에 남는 종류는 Synapse 자체 메시지(`client.registered`·`error`)와 `config.get`·`config.set`뿐이다. 송신원(`from`)·연결 상태 확인은 등록할 때 정한 송신원으로 `SocketManager`가 공통으로 한다 컨트롤러에 보이는 동작(키 이름, 값 형식, 결과 `log` 문구·레벨, `config.get` 답 내용, `config.json` 저장 여부)은 바꾸지 않는다 | 확정(대화) | 2026-12-02 사용자 "SocketManager 분리 진행". 메시지 종류 등록은 AI 제안(2026-12-02 승인). `obs.input.*` 이전은 2026-12-02 사용자 "Net-9에 정리 함께" |
| 3.6s | 화면 감지 결과 `detect.state`(41 → 11): `data` 형식과 보내는 때는 `Vishamos/VishasController:docs/tech_spec/08_screen_detect.md` §4.11, §5.5∼5.7, §6 @1114720가 기준이다(Synapse 규약 `Vishamos/VishaSynapse:docs/protocol/README.md` §5f @ca67815에는 `type`·방향만 있고 `data`는 컨트롤러 명세를 따름, VishaSynapse-#20). Vishamos는 묶음(`group`)마다 마지막 값을 보관하고, 값이 바뀌면 06 a42대로 감지 입력으로 쓴다. 캐릭터 모드와 관계없이 보관만은 하고, 쓰는 것은 지금 움직임이 쓰는 목록(06 a6·a41)뿐이다. `data`가 객체가 아니거나 `group`이 1자 이상 문자열이 아니거나 `value`가 문자열·`null`이 아니면 그 메시지를 버리고 Unity 로그에 처음 한 번만 경고한다(07 4.5m와 같은 방식). 답장은 보내지 않고, 컨트롤러 `log`로도 보내지 않는다(자주 오는 상태 값이라 3.6d 대상 아님). 묶음 이름·값을 로그에 남기지 않는다 | AI 제안 | 2026-12-02 승인. 받는 형식은 Vishamos-#10. 모르는 `group`·`value` 무시는 06 a42-3 |
| 3.6t | 게임 지정: `config.set`의 `game` 키 = 게임 id 문자열(1자 이상, 컨트롤러 preset이 정함) 또는 `null`(지정 없음). 게임 입력 목록 3종(3.6p)을 (캐릭터, 게임) 쌍마다 저장·불러오는 데 쓴다(08 c17). `config.get` 답에 있다(캐릭터와 관계없이). 저장하고 시작 값은 저장값, 없으면 `null`. 형식이 틀리면 3.6c `[설정] game 값이 잘못됨`. 같은 `config.set`에서는 `character` → `game` → 목록 → `weapon` → `sub_weapon`(10 w12a) 순서로 처리한다(3.6r 처리기 구조에서도 메시지 안의 키 순서와 관계없이) | AI 제안 | 2026-12-03 승인("써 보면서 판단"), Vishamos-#13 |
| 3.6y | 캐릭터 색: `config.set`의 `colors`(의상별 색 항목 이름 → 색), `toon_colors`(그림자·림·외곽선), `eye`(눈 텍스처 id) 키(명세 11 k20∼k26). 형식·오류·`config.get` 답·처리 순서·저장하지 않음은 명세 11, `characters.get`의 `eyes`·`colors`는 11 k26 | AI 제안 | 2026-12-09 승인. 명세 11 |
| 3.6z | 무기 기능 목록 `weapon_func_keys`(명세 10 w42∼w46)와 제스처 전체 스위치 `gesture`(명세 13 g12). 형식·저장·`config.get` 답은 그 명세를 따른다. | AI 제안 | 2026-12-16 승인 |
| 3.6aa | 프레임 통계: `frame_stats`가 켜져 있으면 5초마다 한 줄을 Unity 로그와 컨트롤러 `log` `info`로 보낸다. 형식 `[프레임 통계] 평균 <f>FPS, 가장 느린 프레임 <m>ms`. 평균 = 프레임 수 ÷ 실제 지난 시간, 가장 느린 프레임 = 그 구간의 `Time.unscaledDeltaTime` 최댓값. FPS는 소수 첫째 자리, ms는 정수. 켜거나 끌 때 구간을 처음부터 다시 잰다. 기본 꺼짐이고 화면에 표시하지 않는다. 값이 true/false가 아니면 3.6c. 씬에 오브젝트를 더하지 않고 동작한다 | 확정(대화) | 2026-12-17 평균과 가장 느린 프레임을 함께 보내는 것에 "네 그게 좋겠네요". 빌드로 방송해 에디터 통계를 볼 수 없음. 형식·반올림은 AI 제안(구현 세부) |
| 3.6ab | 빌드 버전: `config.get` 답의 읽기 전용 키 `version`(문자열). 빌드는 `<버전>+<커밋 7자>[-dirty] (<빌드 시각 yyyy-MM-dd HH:mm, 빌드 PC 시간>)`, 예: `0.1+6ebb002 (2026-12-24 14:59)`. `-dirty`는 빌드할 때 `Assets`·`Packages`·`ProjectSettings`에 커밋하지 않은 변경이 있었다는 뜻이다(문서 변경은 세지 않음). git 정보를 읽지 못하면 커밋 자리에 `unknown`을 넣고 빌드는 계속한다. 에디터 실행은 `<버전> (editor)`. `config.set`으로 오면 무시한다(log 없음). 방송 화면에는 표시하지 않는다 | 확정(대화) 내부 확인용·표시 안 함, 형식 세부 AI 제안 | 2026-12-25 승인 "버전은 내부에만 알아보면 되니". 요청 Vishamos-#46 |
| 3.6ac | 같은 값을 Player Settings의 Version(`bundleVersion`)에도 넣는다(`Application.version`으로 읽는 값). 빌드하는 동안만 바꾸고 끝나면(실패해도) `+` 앞의 원래 버전으로 되돌린다. 앞의 버전(`0.1`)은 사용자가 Player Settings에서 정한다 | 확정(대화) Player Settings에 적용, 되돌리기는 해석 | 2026-12-25 "유니티 플레이어 세팅에도 적용". 되돌리지 않으면 빌드할 때마다 `ProjectSettings.asset`이 바뀌어 다음 빌드가 늘 `-dirty`가 됨 |
| 3.6ad | 상태 목록 `states`(동작은 06 a51∼a51-11): `config.set`의 배열, 빈 배열 허용. 항목 = `{"id":"<이름>","enter":[{"input":"key"\|"mouse","code":<정수>}…]}`에 선택 필드 `weapon`·`sub_weapon`·`pose`(값은 3.6p `set_keys`와 같음, `sub_weapon`은 `weapon`과만), `look_lock`·`move_lock`(bool, 없으면 `false`), `action_keys`·`weapon_func_keys`(최상위 키와 같은 형식, 없으면 빈 목록). 크기: 상태 32개까지, `id`는 1∼64자이고 목록 안에서 겹치지 않음, `enter`는 1∼8개(`detect`는 받지 않음, 감지 키는 `key`로 됨), 상태마다 `action_keys`·`weapon_func_keys`는 각각 64개까지. 하나라도 어긋나면 목록 전체를 적용하지 않고 3.6c `[설정] states 값이 잘못됨`. 모르는 필드는 무시한다. 받는 조건·`config.get` 답·저장은 `action_keys`와 같다(`animator`일 때만, (캐릭터, 게임)별, 시작 값은 저장값 없으면 빈 목록). 같은 `config.set`에서는 다른 목록 뒤, `weapon` 앞에 처리하므로 함께 온 `weapon`이 시작 상태의 무기를 덮는다. 상태가 무기를 정하는 preset은 `weapon`을 함께 보내지 않는다 | AI 제안 | Vishamos-#45의 제안 형식. 크기·검사·처리 순서는 2026-12-25 승인 |
| 3.6ae | 전환 연출 고르기: `config.set`의 `transition` 키 = 객체(종류 → 연출 id). 형식·처리 순서·저장은 명세 15 x23∼x23b. `config.get` 답에 있고 저장한다 | AI 제안 | 2026-12-25 [토큰털기] 확인 없이 진행 |
| 3.6af | 방송 카메라: `config.set`의 `camera_frame`(구도 id), `camera_adjust`(지금 구도의 조정값 객체 또는 `null`) 키. 형식·오류·처리 순서·저장·`config.get` 답은 명세 17 k16∼k20 | AI 제안 | 2027-01-01 Vishamos-#54 |
| 3.6w | 무기 고르기: `config.set`의 `weapon` 키 = 주무기 `id` 문자열 또는 `null`(맨손), `sub_weapon` 키 = 보조무기 `id` 문자열 또는 `null`(없음). 형식·오류·`config.get` 답은 명세 10 w11a, 처리 순서와 저장하지 않음은 10 w12·w12a. 대화·게임 캐릭터 모두 받는다 | AI 제안 | 2026-12-07 승인. 10 w11a |
| 3.6u | 캐릭터 목록 요청: 41이 `characters.get`(`data` = `""`)을 보내면 Vishamos가 같은 `type`으로 명세 08 c18의 목록을 답한다. 요청을 받았을 때만 보내고 `config.get` 답에는 넣지 않는다. 처리 조건은 `config.get`과 같다(등록된 상태, 송신원 41, 3.6a). 읽기 전용이고 저장하지 않으며 `log`는 보내지 않는다 | 확정(대화) | 2026-12-03 "별도 요청 메시지", Vishamos-#14. 메시지 이름·처리 조건은 AI 제안(2026-12-03 승인) |
| 3.6u-1 | 동작 목록 요청: 41이 `actions.get`(`data` = `{"character":"<id>","set":<구성 번호>}`)을 보내면 같은 `type`으로 명세 08 c18-2의 답을 보낸다. 처리 조건·저장하지 않음은 3.6u와 같다. 없는 캐릭터·번호면 `actions`를 빈 배열로 답하고 `log` warn `[캐릭터] actions.get의 캐릭터나 구성 번호가 없음`. `character`가 문자열이 아니거나 `set`이 정수가 아니면 답하지 않고 버린다(Unity 로그만) | 확정(대화) | 2026-12-28 VishaSynapse-#31 사용자 결정(무기별로 따로 요청). 형식은 AI 제안(2026-12-28 승인), 형식 오류 처리는 AI 제안 |

---

## 5. 확인 방법 (사용자 테스트)

명세의 동작이 곧 확인 기준이다. 사용자가 코드를 쓴 뒤 아래로 확인한다.

| 확인 | 기대 결과 | 명세 |
|---|---|---|
| 설정 파일 없이 실행 | 파일이 기본값으로 생기고, 에러 로그 1줄, 접속 시도 없음 | 2.4 |
| 서버를 끈 채 실행 | 연결중 → 연결실패가 약 3초(+최대 5초)마다 반복, 예외 없음 | 3.2e, 3.3a |
| 서버를 켬 | 3초 안에 연결성공. 로그에 `등록중 → 연결성공` | 3.2b, 3.1a |
| 서버를 끔·다시 켬 | 연결실패 → 재접속 → 연결성공. 재접속 루프가 하나뿐(로그 간격이 일정) | 3.3a, 3.3b |
| 연결된 채 5분 이상 둠 | 서버가 끊지 않음(ping 자동 응답) | 3.4a |
| 에디터 플레이 중지 | 이후 Synapse 관련 로그·예외 없음, 서버 로그에 정상 종료 | 3.5 |
| Profiler에서 수신 중 GC Alloc | 메시지마다 할당이 없음 | 3.4f |

---

## 6. 지금 코드에서 바뀌는 것 (참고)

| 지금 (`Socket.cs`, `MessagePacker.cs`) | 이 명세 |
|---|---|
| 서버가 보내는 `[0,0]`을 기다린 뒤 바이너리 `[0,1,0x0a]`로 등록, 시그니처 10 | 접속 직후 JSON `client.register`, 시그니처 11 (3.2b) |
| 서버 주소가 코드에 있음 | 설정 파일 (2.1) |
| `Closed`일 때 재접속 코루틴이 2개 생겨 10초마다 끊김, `Aborted`면 재접속 안 함 | 3초 간격, 루프 하나, 모든 종료 상태에서 재접속 (3.3) |
| 수신 버퍼 1KB, `EndOfMessage` 확인 없음, `[1]`을 길이 확인 없이 읽음 | 64KB까지 이어 붙임, 길이·형식 확인 (3.4b, 07 4.1b) |
| 종료 처리 없음 | 정상 종료 (3.5) |
| 수신마다 로그, `Take().ToArray()`로 매번 할당 | 로그 없음, 버퍼 재사용 (3.4f, 3.4g) |

`MicManager`·`CharacterManager`는 이 명세 범위 밖이다(worklist Fix 항목).

---

## 7. 외부 규약과 다른 점 (그쪽 저장소에서 고칠 것)

- 없음(2026-11-25 확인). Synapse 쪽은 이 문서 범위, Body·Face 쪽은 07 §7.

---

## 구현 현황

| 항목 | 상태 | 커밋 |
|---|---|---|
| §2 설정 | 완료. 2026-11-24 실측: 설정 파일로 접속. 주소가 빈 경우(2.4)는 미확인 | `d341c0c` |
| §3 연결 | 완료. 2026-11-24 실측: 접속·등록·전환 로그, 서버 종료 뒤 재접속, 플레이 중지 시 서버 로그 1000. GC(3.4f): 에디터에서 `UnitySynchronizationContext` 아래 프레임당 약 1.9KB(20회), 비동기 이어 실행 비용. 앱 코드의 배열 생성은 없음 | `d341c0c` |
| §2.3∼2.6, §3.1, §3.2d·3.2f, §3.4h, §3.6 컨트롤러 연동 | 구현. 2026-12-01 Controller 설정 하위 탭(VishasController `fc0f623`)과 연동 확인: `config.get`·`config.set`, warn 로그 표시. 연결 전 로그가 등록 뒤 한꺼번에 오던 것은 3.6e를 바꿔 보내지 않게 함(2026-12-02 확인: 컨트롤러에 `연결성공` 한 줄만 옴, `cda1d15`). 설정 키 저장(재접속 간격·등록 대기)은 사용자 판단으로 생략(문제가 생기면 다시 봄). 설정 파일 읽기 실패 로그는 예외 메시지 대신 예외 종류 이름(메시지에 펼친 경로가 담김, 2.6) | `caeeda9` |
| §3.6i∼3.6l 보정 키(`recenter`, `root_locked`) | 완료. 2026-12-01 컨트롤러로 `recenter` body·head·root, `root_locked` 고정 확인. 캐릭터가 없을 때 보정을 누르면 `[설정] 캐릭터가 없어…` 경고(Controller "캐릭터 없음" 표시는 [새로 고침] 뒤). 캐릭터는 `ICalibration`으로 `SocketManager.Calibration`에 등록 | `a08f7f8` |
| §3.6m 컨트롤러 log의 예외 문장 제한 | 구현(컴파일 확인). 서버 에러 message는 200자. 끊김 이유는 컨트롤러로 가지 않아 쓰이지 않던 `controllerReason` 삭제(동작 같음) | `4da206d`, `6517a11` |
| §3.6p `action_keys`·`set_keys`, §3.6d 동작 이름 경고 | 구현(컴파일 확인, 실행 미확인). 항목 하나라도 틀리면 전체 거부 `[설정] <키> 값이 잘못됨`. 캐릭터가 없으면 `[설정] 캐릭터가 없어 <키>를 처리하지 못함`, tracking이면 `action_keys`·`move_keys`는 `[설정] 게임 캐릭터가 없어 <키>를 처리하지 못함`(모델에 `GameInputMotion`이 없으면 `set_keys`도 같은 문구), `set_keys`는 적용. 이름·구성 번호 경고는 연결 뒤 받은 목록이면 컨트롤러 warn도 | `de8ee11`, `49aa26c`, `3413fe3` |
| §3.4i 수신을 프레임 수와 분리 | 완료. 2026-12-01 사용자 확인: 1시간 이상 실행해도 기본 지연 외 지연 증가 없음. 수신은 `Task.Run` 백그라운드, 바이너리는 송신원별 최신 버퍼(lock), 텍스트는 `ConcurrentQueue`, `Update`에서 꺼냄. 연결 상태 확인은 꺼낼 때, 연결이 끝나면 남은 데이터를 비움. `OnChangeFrameID`는 프레임당 최대 1회 | `efcfc5d` |
| §3.6r 메시지 종류 처리기(`RegisterMessageHandler`, `obs.input.*`는 `GameInputReceiveManager`), §3.6s `detect.state` 수신(`DetectState` 정적: `TryDequeueChange`, 큐 256 초과 시 오래된 것 버림) | 구현(컴파일 확인, 실행 미확인). (type, from)마다 처리기 하나. 송신원이 다르거나 형식이 틀리면 송신원마다 처음 한 번 경고 | `2fd18af`, `ee63381` |
| §3.6p `detect` 입력·`move_keys` | 구현(컴파일 확인, 실행 미확인). `from`은 키가 있을 때만 판정·`config.get`에 냄 | `2e4d877` |
| §3.6t `game`, §3.6d 이름 경고 삭제 | `game` 구현(컴파일 확인, 실행 미확인. `config.get`에 game 없으면 JSON `null`). 이름 경고 삭제는 Char-32 | `fe35dc6` |
| §3.6f-1·§3.6u-1 64KB 초과 송신 막기, `actions.get` | 구현(컴파일 확인, 실행 미확인) | Net-12·Char-89(이 줄을 고친 커밋) |
| §3.6u `characters.get` | 구현(컴파일 확인, 실행 미확인). 답 송신은 `SocketManager.SendToController` | `fc698f6` |
| §3.6x `motion` | 구현. 2026-12-08 사용자 확인: 컨트롤러로 전환. `character` 처리기가 같은 메시지의 `motion`을 함께 읽어 한 번만 만듦 | `3413fe3` |
| §3.6r 설정 키 처리기 등록(`SocketManager.RegisterConfigKey`, 기능 쪽 `[RuntimeInitializeOnLoadMethod]` 정적 등록, `ICalibration` 삭제) | 구현(컴파일 확인, 실행 미확인). `config.get` 답의 키 순서는 앞 두 키 외에 바뀔 수 있음(JSON이라 의미 없음으로 봄) | `f5997fa` |
| §3.6aa 프레임 통계 `frame_stats`(`FrameStats`, 시작할 때 스스로 만들어짐) | 구현, 실사용 확인됨 2026-12-17(컨트롤러로 켜서 평균 60FPS·가장 느린 프레임 17ms 수신) | Net-10 `ea18d0d` |
| §3.6ab·§3.6ac 빌드 버전 `version`(`BuildVersionStamper`, 빌드 중에만 `bundleVersion` 변경) | [토큰털기] 확인 없이 부랴부랴 만듦. 구현. 되돌린 값이 파일에 저장되지 않아 빌드 뒤 늘 `-dirty`가 되던 것을 고침(다음 빌드에서 확인) | Net-11 `5432d0e`, Fix-15 |
| §3.6c·§3.6m 한 키의 처리기가 예외를 내도 나머지 키·저장·답장은 계속(`ApplyConfig`). Unity 로그 error, 컨트롤러에는 키 이름과 예외 종류만 | [토큰털기] 확인 없이 부랴부랴 만듦. 구현(컴파일 확인) | Fix-15 |
| Fix-12 점검(2026-12-05): 설정 저장 실패 처리(Unity 로그 error는 경로 줄임, 컨트롤러는 고정 문구+예외 종류, 3.6c 답장 유지), 객체 아닌 `config.set`도 warn 뒤 답장, 경고 한 번 기록 집합 분리·모르는 type 한 번만 | 구현(컴파일 확인, 실행 미확인) | `be7bbc3` |
| §3.6ad `states`, 연동 규약 §2.10 | [토큰털기] 확인 없이 부랴부랴 만듦. 구현 | Char-77 `c440423` |
