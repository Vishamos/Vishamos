---
name: simple-test
description: Vishamos(Unity C#) 최소 확인. 코드를 고친 뒤 developer나 메인 스레드가 컴파일 오류가 없는지 확인할 때 사용한다. Unity 에디터를 띄우지 않고 dotnet build로 Assembly-CSharp를 컴파일한다.
---

# 최소 확인 (컴파일)

## 실행
프로젝트 루트에서:
```bash
dotnet build Assembly-CSharp.csproj -nologo -v q -clp:ErrorsOnly
```
- 통과: 출력에 `오류 0개`(영문 `0 Error(s)`), 종료 코드 0. 경고는 실패로 보지 않는다.
- 실패: `<파일>(<줄>,<열>): error CS…` 줄을 보고 고친다.
- 에디터 스크립트(`Editor/` 폴더)를 고쳤으면 `Assembly-CSharp-Editor.csproj`도 같은 방식으로 빌드한다.
- 출력은 `Temp/Bin/`·`obj/`에 생기며 git에서 제외되어 있다. Unity 에디터가 열려 있어도 실행해도 된다.

## 한계 (보고에 적는다)
- `.csproj`는 Unity 에디터가 만든다. **새 `.cs` 파일**을 추가했는데 `.csproj`에 아직 없으면(`grep -c "<새 파일 이름>" Assembly-CSharp.csproj`가 0) 그 파일은 컴파일되지 않는다. 이때:
  1. 다른 작업을 마친 뒤 한 번 더 확인한다(에디터가 열려 있으면 그사이 갱신될 수 있음).
  2. 아직 없으면 임시 복사본으로 빌드한다. 같은 폴더에 두어야 상대 경로가 맞고, `*.csproj`는 git에서 제외되어 있다. 통과하면 **정식 통과**로 본다.
     - `Assembly-CSharp.csproj`를 프로젝트 루트에 `Assembly-CSharp.simpletest.csproj`로 복사한다.
     - 복사본의 아무 `<Compile Include="Assets\…" />` 줄 다음에 새 파일마다 `<Compile Include="Assets\<경로, 역슬래시>" />` 줄을 더한다.
     - `dotnet build Assembly-CSharp.simpletest.csproj -nologo -v q -clp:ErrorsOnly`로 빌드하고, 판정은 위와 같다.
     - 끝나면 복사본을 지운다.
  3. 커밋에 필요한 짝 `.meta`(`vishamos-git`)가 없으면 먼저 Unity MCP `refresh_unity`를 부르고 `.meta`가 생겼는지 확인한다(플레이 중에는 부르지 않음). MCP가 꺼져 있거나 플레이 중이거나 그래도 생기지 않을 때만 멈춘다. 그때는 구현·확인을 모두 끝낸 상태로 "커밋 대기: `.meta` 생성(사용자가 에디터에 포커스)"이라고 보고하고, 커밋할 파일 목록과 메시지 초안을 함께 넘긴다. 사용자가 포커스하면 메인 스레드가 `.meta`를 확인하고 그대로 커밋한다(developer를 다시 부르지 않음).
- `.csproj`나 `dotnet`이 없으면 우회하지 않고 중단 보고한다(`setup-check`).
- 컴파일만 본다. 실행 동작(씬, 인스펙터 연결, 트래킹 수신)은 사용자가 확인할 것으로 보고에 적는다.
