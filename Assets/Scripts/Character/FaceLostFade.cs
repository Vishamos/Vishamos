using UnityEngine;

// Face 놓침 복귀 가중치를 한 번만 계산해 머리·표정·시선이 함께 읽는다(명세 02 m25·m11, 04 1e-5).
// 캐릭터 루트에 붙인다. 같은 프레임의 첫 읽기에서 계산하므로 실행 순서에 기대지 않는다.
public class FaceLostFade : MonoBehaviour
{
    [SerializeField] [Min(0f)] private float holdTime = 0.5f;          // 놓친 뒤 마지막 값을 유지하는 시간(초)
    [SerializeField] [Min(0.01f)] private float returnDuration = 0.5f; // 복귀에 걸리는 시간(초)

    private LostFade fade = new(1f);
    private int lastFrame = -1;

    // 0 = Face 값, 1 = 복귀 상태(SmoothStep 적용)
    public float Return
    {
        get
        {
            Refresh();
            return fade.Return;
        }
    }

    // 없으면 경고 한 줄 뒤 루트에 기본값으로 만든다(방송 화면에는 표시하지 않음)
    public static FaceLostFade Find(Component owner)
    {
        FaceLostFade found = owner.GetComponentInParent<FaceLostFade>(true);
        if (found)
            return found;
        Debug.LogWarning("[FaceLostFade] 캐릭터 루트에 FaceLostFade가 없어 기본값(0.5초·0.5초)으로 만듭니다. 루트에 컴포넌트를 붙이세요.");
        return owner.transform.root.gameObject.AddComponent<FaceLostFade>();
    }

    private void Refresh()
    {
        if (lastFrame == Time.frameCount)
            return;
        FaceReceiver face = FaceReceiver.Instance;
        if (!face || face.State == EReceiveState.None)
            return;
        lastFrame = Time.frameCount;
        fade.Update(face.State == EReceiveState.Receiving && face.Frame.Tracking, holdTime, returnDuration);
    }
}
