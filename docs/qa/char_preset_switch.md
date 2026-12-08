# 캐릭터 프리셋 전환과 누적 확인

> 결과(2026-12-08): qa 판정 끝(Vishamos-#12 댓글). 남은 사용자 확인: S8 림 비교는 plan_review 0-4.

Char-30·31(캐릭터 프리셋·설정 저장) 에디터 설정과, 그 전에 쌓인 동작 확인(Char-25·28·29, Net-8·9, 툰 림)을 한 플레이 세션에서 본다.
사용자확인 이슈: Vishamos-#12

- 켜는 순서: Synapse → Unity 플레이 → 컨트롤러, Face, Body, 게임컴 입력
- 판정 로그: Unity Console(Editor.log). 아래 "로그"의 문구를 본다. 에디터를 다시 켜면 Editor.log가 덮어써지므로 실행 뒤 에디터를 다시 켜기 전에 판정을 요청한다
- 시나리오는 위에서부터 순서대로 한다. S1은 `Vishamos_Anim`을 쓰므로 준비 ⑤(삭제)보다 먼저 한다

## 준비: 에디터 설정 (Char-30·31, `b2a9559`·`2ea3f34`)
S1을 끝낸 뒤 ①∼④를 한다. ⑤는 맨 마지막(S7 뒤).
1. ① `Assets/Scripts/SO/`(`CharacterSO.cs`)를 에디터에서 삭제한다.
2. ①-2 `Assets/Scripts/Network/ICalibration.cs`를 에디터에서 `ECharacterMode.cs`로 이름 바꾼다(안에 enum만 남음, Net-8).
3. ② `MotionProfile` 2개를 만든다(Project 우클릭 → Vishamos). 프리팹 인스펙터에서 이 항목들이 빠져 옛 값은 보이지 않는다.
   - tracking: mode tracking, controller `TrackingController`
   - game: mode game, controller `AnimController`, animSets `Anim_Sword`·`Anim_Rifle`, actions(mouse 1 → Action/Once1 once, mouse 2 → Action/Hold1 hold), setKeys(key 49 → 0, key 50 → 1), moveKeys 기본 WASD
4. ③ `CharacterPreset` 2개: 대화·게임. id는 컨트롤러 preset id, model은 `Vishamos_Track`.
5. ④ 씬의 `Vishamos_Track`을 지우고, `CharacterSwitcher`에 `presets`·`spawnPoint`·`startCharacter`를 넣는다.
6. ⑤(마지막) `Vishamos_Anim` Variant를 삭제한다.

- 틀리면: 컴파일 오류(① 누락 시 옛 `CharacterSO` 참조), 플레이 시 캐릭터가 안 뜸(④ 누락)

## S1. 아래팔 트위스트본 (Char-28, `6327eb0`, 명세 02 m17)
1. `Vishamos_Track`·`Vishamos_Anim`의 `HumanoidBody`에 `Left/Right Twist Bone`을 연결한다(game 캐릭터에 `HumanoidBody`가 없으면 붙인다). 트위스트본의 Rotation Constraint를 끈다.
2. Animator만 켠 상태에서 손목을 비튼다.
3. 트래킹으로 손바닥을 뒤집고, 좌우 방향을 본다.
4. 손을 화면 밖으로 뺐다 넣는다.
5. game 모드에서 2∼4를 본다.
6. `Twist Ratio`를 0, 1로 바꿔 본다.
- 기대: 아래팔 메시가 손목 회전의 절반쯤 따라 돈다. 4에서 튀지 않는다. 6에서 0이면 고정, 1이면 손과 같이 돈다. ±180° 근처는 튈 수 있다(알려진 한계).

## S2. 캐릭터 프리셋 전환 (Char-30, 명세 08)
1. 플레이를 시작한다.
2. 컨트롤러 `character`로 대화 ↔ 게임을 오간다.
3. 대화 캐릭터에서 트래킹, 자리비움(자동: 얼굴·몸을 모두 가리고 10초, Console `[모션] 자리비움 켜짐`·`꺼짐`)을 본다.
4. 게임 캐릭터에서 걷기, 에임, 클릭, 1/2 구성 교체를 본다.
- 기대: 시작 캐릭터가 뜨고 방향이 맞다. 전환마다 Console에 `[캐릭터] … → …`. 3·4가 이전과 같이 동작한다.

## S3. 설정 저장 (Char-31, 명세 08)
1. 컨트롤러로 `action_keys`·`move_keys`·`root_locked`(F10 포함)를 바꾼다.
2. 플레이를 멈췄다 다시 켠다.
3. 플레이를 멈춘 뒤 git 변경을 본다.
- 기대: 2에서 바꾼 값이 유지된다. 3에서 에셋(`Assets/`)에 git 변경이 없다(저장은 config.json에만).

## S4. 컨트롤러 설정 키 (Net-8, `f5997fa`, 동작 불변)
1. 컨트롤러에서 `config.get`을 보낸다.
2. `reconnect_sec`를 5, 100으로 보낸다.
3. 캐릭터를 끈 상태에서 `root_locked`를 보낸다.
4. 대화 캐릭터에서 `action_keys`를 보낸다.
5. `body_stats`를 보낸 뒤 config.json을 본다.
- 기대: 1의 답에 키가 다 있다(recenter 없음, 게임 캐릭터면 `action_keys`·`set_keys`). 2는 5 저장, 100은 경고. 3은 "캐릭터가 없어" 경고. 4는 "게임 캐릭터가 없어" 경고. 5는 config.json이 바뀌지 않는다.

## S5. 게임컴 입력 (Net-9, `2fd18af`, 동작 불변)
1. 게임 캐릭터에서 게임컴 키·마우스·휠을 쓴다.
2. 컨트롤러 설정 화면에서 `config.get`·`config.set`을 해 본다.
- 기대: 이전처럼 걷고 에임한다. 설정 응답이 이전과 같다.

## S6. `move_keys`·`detect` (Char-29, `2e4d877`, 명세 06 a40∼a42)
1. 컨트롤러로 `move_keys`를 화살표·좌우만 보낸다.
2. `detect` 구성 항목(`Equip` `EquipSword`→1, `null`→0)을 넣고 감지 값을 바꾼다.
3. hold 항목(`Pose` `Crouch`)을 넣고 감지 값을 바꾼다.
4. 같은 값을 반복해 보낸다.
5. 인스펙터에서 종류 `detect`를 고른다.
- 기대: 1은 그 키로만 걷는다. 2는 구성이 바뀐다. 3은 앉기가 유지된다. 4는 변화가 없다. 5는 입력란이 보인다.

## S7. Face 놓침 복귀 (Char-25, `247945d`, 명세 02 m25)
1. `Vishamos_Track` 프리팹 루트에 `FaceLostFade`를 붙인다(Hold 0.5, Return 0.5).
2. Face 앱을 끊는다.
3. Body에서 몸을 놓치게 한다(화면 밖으로 나가기).
- 기대: 2는 머리·표정·시선이 0.5초 뒤 함께 복귀. 3은 팔·상체·손이 내려간다. 인스펙터 지연이 이전보다 줄었다.

## S8. 툰 실루엣 림 (명세 05 4g)
1. Console에 셰이더 오류가 있는지 본다.
2. Silhouette/Normal 머티리얼을 번갈아 적용해 비교한다.
- 기대: 셰이더 오류가 없다. 2의 차이(림이 보이는지)를 알려 준다.
