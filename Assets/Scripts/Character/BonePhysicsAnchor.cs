using SPCR;
using UnityEngine;

// 매달려 흔들리는 피직스 부위의 부위 루트. 위치만 부모를 따라가고 회전은 월드 기준으로 둔다. 크게 옮겨지면(공간 전환 등) 피직스 본을 휘두르지 않고 함께 옮긴다. 명세 12 p8
// 배치: 첫 피직스 본과 같은 위치의 빈 자식 오브젝트. 본 피직스 컨트롤러의 Root Transform에 이 오브젝트를 연결
[DefaultExecutionOrder(100)] // 손뼈를 움직이는 LateUpdate(HumanoidCharacter 등)보다 뒤, 본 피직스(20000)보다 앞
public class BonePhysicsAnchor : MonoBehaviour
{
    [Tooltip("이 오브젝트를 Root Transform으로 쓰는 본 피직스")]
    [SerializeField] private SPCRJointDynamicsController controller;
    [Tooltip("한 프레임에 이 거리(m)보다 많이 움직이면 순간이동으로 본다")]
    [SerializeField, Min(0.01f)] private float warpDistance = 0.5f;

    private Vector3 lastPosition;

    private void OnEnable()
    {
        transform.rotation = Quaternion.identity;
        lastPosition = transform.position;
    }

    private void LateUpdate()
    {
        // 플러그인의 Warp는 이동과 회전이 겹치면 본을 엉뚱한 곳으로 옮긴다. 회전을 없애 이동만 남긴다
        transform.rotation = Quaternion.identity;
        Vector3 position = transform.position;
        if (controller && (position - lastPosition).sqrMagnitude > warpDistance * warpDistance)
            controller.Warp();
        lastPosition = position;
    }
}
