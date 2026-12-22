public enum EInteractionType { trigger }

// 공간 오브젝트에 붙이는 상호작용 하나. 전달은 SpaceManager, 동작은 구현한 컴포넌트가 맡는다(명세 09 i6·i6a).
public interface ISpaceInteraction
{
    string Id { get; }
    EInteractionType Type { get; }
    bool IsActive { get; }

    // 실행할 수 없으면 아무것도 바꾸지 않고 false
    bool Trigger(HumanoidCharacter character);

    // 활성이 아니면 아무것도 하지 않는다
    void Release();
}
