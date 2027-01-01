using UnityEngine;

// 손에 드는 무기를 붙이는 소켓. 명세 10 w8·w9. 배치: 모델 프리팹 루트. 소켓은 손 뼈 아래 빈 Transform
// 지금 드는 무기 번호는 CharacterManager가 관리한다. 이 컴포넌트는 손에 붙은 오브젝트만 안다(명세 10 w14)
public class WeaponSockets : MonoBehaviour
{
    [Tooltip("왼손 소켓(손 뼈 아래 빈 Transform). 비우면 왼손에는 붙이지 않는다")]
    [SerializeField] private Transform leftSocket;
    [Tooltip("오른손 소켓(손 뼈 아래 빈 Transform). 비우면 오른손에는 붙이지 않는다")]
    [SerializeField] private Transform rightSocket;

    public enum EMirrorAxis { None, X, Y, Z }

    [Tooltip("왼손에 붙인 무기의 로컬 크기에서 부호를 바꿀 축. 모델의 손 뼈 축에 맞춰 고른다. None이면 반전하지 않는다")]
    [SerializeField] private EMirrorAxis leftMirrorAxis = EMirrorAxis.X;

    private GameObject leftHeld;
    private GameObject rightHeld;
    private WeaponData leftData;
    private WeaponData rightData;
    private WeaponFunctions leftFunctions;
    private WeaponFunctions rightFunctions;

    // 주무기를 드는 손과 보조무기 유무(받치는 손 IK가 본다, 명세 10 w21)
    public WeaponData.EWeaponHand MainHand { get; private set; } = WeaponData.EWeaponHand.right;
    public bool HasSub { get; private set; }

    public void SetRoles(WeaponData.EWeaponHand mainHand, bool hasSub)
    {
        MainHand = mainHand;
        HasSub = hasSub;
    }

    public Transform GetSocket(WeaponData.EWeaponHand hand)
    {
        return hand == WeaponData.EWeaponHand.left ? leftSocket : rightSocket;
    }

    // 그 손에 지금 붙어 있는 무기 오브젝트. 없으면 null
    public GameObject GetHeld(WeaponData.EWeaponHand hand)
    {
        return hand == WeaponData.EWeaponHand.left ? leftHeld : rightHeld;
    }

    public WeaponData GetData(WeaponData.EWeaponHand hand)
    {
        return hand == WeaponData.EWeaponHand.left ? leftData : rightData;
    }

    // 그 손에 든 무기의 기능 컴포넌트(명세 10 w41). 없으면 null
    public WeaponFunctions GetFunctions(WeaponData.EWeaponHand hand)
    {
        return hand == WeaponData.EWeaponHand.left ? leftFunctions : rightFunctions;
    }

    // 그 손에 data의 프리팹을 붙인다(null = 비움). 이미 같은 무기가 붙어 있으면 아무것도 하지 않는다. 소켓이 없어 붙이지 못했으면 false
    public bool SetHand(WeaponData.EWeaponHand hand, WeaponData data)
    {
        bool left = hand == WeaponData.EWeaponHand.left;
        if ((left ? leftData : rightData) == data)
            return true;

        ETransitionPart part = left ? ETransitionPart.leftHand : ETransitionPart.rightHand;
        TransitionManager.Begin(part, GetHeld(hand));
        bool attached = Replace(hand, data);
        TransitionManager.End(part, GetHeld(hand));
        return attached;
    }

    private bool Replace(WeaponData.EWeaponHand hand, WeaponData data)
    {
        bool left = hand == WeaponData.EWeaponHand.left;
        Detach(ref (left ? ref leftHeld : ref rightHeld));
        if (left)
            leftFunctions = null;
        else
            rightFunctions = null;
        if (left)
            leftData = data;
        else
            rightData = data;
        if (!data || !data.Prefab)
            return true;

        Transform socket = GetSocket(hand);
        if (!socket)
            return false;
        // 프리팹 루트가 쥐는 위치. 위치·회전은 0, 크기는 프리팹 값(명세 10 w8)
        GameObject held = Instantiate(data.Prefab, socket, false);
        held.transform.localPosition = Vector3.zero;
        held.transform.localRotation = Quaternion.identity;
        if (left)
        {
            held.transform.localScale = Mirror(held.transform.localScale);
            leftHeld = held;
            leftFunctions = held.GetComponent<WeaponFunctions>();
        }
        else
        {
            rightHeld = held;
            rightFunctions = held.GetComponent<WeaponFunctions>();
        }
        return true;
    }

    // 왼손 반전: 프리팹 크기의 한 축에 -1을 곱한다(명세 10 w33)
    private Vector3 Mirror(Vector3 scale)
    {
        switch (leftMirrorAxis)
        {
            case EMirrorAxis.X: scale.x = -scale.x; break;
            case EMirrorAxis.Y: scale.y = -scale.y; break;
            case EMirrorAxis.Z: scale.z = -scale.z; break;
        }
        return scale;
    }

    private static void Detach(ref GameObject held)
    {
        if (!held)
            return;
        held.SetActive(false); // Destroy는 프레임 끝이라 그동안 보이지 않게 한다
        Destroy(held);
        held = null;
    }
}
