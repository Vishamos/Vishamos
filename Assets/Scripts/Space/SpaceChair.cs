using UnityEngine;

// 의자에 앉기(명세 09 i6b·i11∼i14). 의자 오브젝트에 붙인다.
// 캐릭터의 LateUpdate(GameInputMotion -10, HumanoidCharacter 0)가 이번 프레임의 앉은 위치를 쓰도록 먼저 돈다(i13)
[DefaultExecutionOrder(-20)]
public class SpaceChair : MonoBehaviour, ISpaceInteraction
{
    [Tooltip("앉은 캐릭터의 root가 놓이는 좌면 윗면 위치(앞쪽 끝 근처). +Z가 앉아서 보는 쪽")]
    [SerializeField] private Transform sitPoint;
    [Tooltip("캐릭터 Controller의 Base 레이어에 있는 앉기 상태 이름")]
    [SerializeField] private string sitState = "Sit";
    [Tooltip("앉고 일어설 때 자세가 바뀌는 시간(초). 위치는 바로 바뀐다")]
    [SerializeField] [Min(0f)] private float sitFade = 0f;

    [Tooltip("켜면 앉은 캐릭터가 sitPoint의 앞뒤·좌우 기울기까지 따라간다(흔들의자)")]
    [SerializeField] private bool followTilt = false;

    private HumanoidCharacter seated;

    public string Id => "sit";
    public EInteractionType Type => EInteractionType.trigger;
    public bool IsActive => seated && seated.IsPoseHeldBy(this);

    public bool Trigger(HumanoidCharacter character)
    {
        if (!sitPoint)
            return false;
        if (IsActive && seated == character)
            return true;
        TransitionManager.Begin(ETransitionPart.character, character.gameObject);
        bool held = character.HoldPose(this, sitState, sitFade);
        if (held)
        {
            seated = character;
            Place();
        }
        TransitionManager.EndMove(ETransitionPart.character, character.gameObject);
        return held;
    }

    public void Release()
    {
        if (seated is null)
            return;
        HumanoidCharacter character = seated;
        seated = null;
        if (!character)
        {
            CharacterManager.PlaceCurrent();
            return;
        }
        TransitionManager.Begin(ETransitionPart.character, character.gameObject);
        character.ReleasePose(this, sitFade);
        CharacterManager.PlaceCurrent(); // 다른 의자로 옮겨 앉았으면 아무것도 하지 않는다
        TransitionManager.EndMove(ETransitionPart.character, character.gameObject);
    }

    private void LateUpdate()
    {
        if (seated is null)
            return;
        if (IsActive && sitPoint)
            Place();
        else
            AutoRelease();
    }

    // SpaceManager를 거치지 않고 꺼지거나 파괴될 때(i14)
    private void OnDisable()
    {
        if (seated is not null)
            AutoRelease();
    }

    private void AutoRelease()
    {
        Release();
        Debug.Log("[공간] 앉기를 유지할 수 없어 해제했습니다.");
    }

    private void Place()
    {
        if (followTilt)
        {
            seated.transform.SetPositionAndRotation(sitPoint.position, sitPoint.rotation);
            return;
        }
        Vector3 forward = Vector3.ProjectOnPlane(sitPoint.forward, Vector3.up);
        Quaternion rotation = forward.sqrMagnitude > 1e-6f ? Quaternion.LookRotation(forward) : seated.transform.rotation;
        seated.transform.SetPositionAndRotation(sitPoint.position, rotation);
    }

#if UNITY_EDITOR
    private void OnDrawGizmos()
    {
        Camera cam = Camera.current;
        if (!sitPoint || !cam || cam.cameraType != CameraType.SceneView)
            return;
        Gizmos.color = Color.cyan;
        Gizmos.DrawWireSphere(sitPoint.position, 0.05f);
        Gizmos.DrawRay(sitPoint.position, sitPoint.forward * 0.3f);
    }
#endif
}
