using UnityEngine;

// 손에 드는 무기를 붙이는 소켓. 명세 10 w8·w9. 배치: 모델 프리팹 루트. 소켓은 손 뼈 아래 빈 Transform
// 지금 드는 무기 번호는 CharacterSwitcher가 관리한다. 이 컴포넌트는 손에 붙은 오브젝트만 안다
public class WeaponSockets : MonoBehaviour
{
    [Tooltip("왼손 소켓(손 뼈 아래 빈 Transform). 비우면 왼손에는 붙이지 않는다")]
    [SerializeField] private Transform leftSocket;
    [Tooltip("오른손 소켓(손 뼈 아래 빈 Transform). 비우면 오른손에는 붙이지 않는다")]
    [SerializeField] private Transform rightSocket;

    private GameObject leftHeld;
    private GameObject rightHeld;

    public Transform GetSocket(WeaponData.EWeaponHand hand)
    {
        return hand == WeaponData.EWeaponHand.left ? leftSocket : rightSocket;
    }

    // 그 손에 지금 붙어 있는 무기 오브젝트. 없으면 null
    public GameObject GetHeld(WeaponData.EWeaponHand hand)
    {
        return hand == WeaponData.EWeaponHand.left ? leftHeld : rightHeld;
    }

    // 이전 것을 없애고 data의 parts를 붙인다(null = 맨손). 소켓이 없어 붙이지 못한 항목이 있으면 false
    public bool Attach(WeaponData data)
    {
        Detach(ref leftHeld);
        Detach(ref rightHeld);
        if (!data)
            return true;

        bool all = true;
        foreach (WeaponData.WeaponPart part in data.Parts)
        {
            if (!part.prefab)
                continue;
            Transform socket = GetSocket(part.hand);
            if (!socket)
            {
                all = false;
                continue;
            }
            // 프리팹 루트가 쥐는 위치. 위치·회전은 0, 크기는 프리팹 값(명세 10 w8)
            GameObject held = Instantiate(part.prefab, socket, false);
            held.transform.localPosition = Vector3.zero;
            held.transform.localRotation = Quaternion.identity;
            if (part.hand == WeaponData.EWeaponHand.left)
            {
                Detach(ref leftHeld);
                leftHeld = held;
            }
            else
            {
                Detach(ref rightHeld);
                rightHeld = held;
            }
        }
        return all;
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
