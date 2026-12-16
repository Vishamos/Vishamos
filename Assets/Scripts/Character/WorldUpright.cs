using UnityEngine;

// 파티클이 부모의 위치만 따라가고 회전은 월드 기준으로 유지되게 한다. 명세 10 w55
// 배치: 무기 프리팹의 빈 자식 오브젝트. effect의 Custom Simulation Space에 이 오브젝트를 연결
[DefaultExecutionOrder(100)] // 손뼈를 움직이는 LateUpdate(HumanoidCharacter 등)보다 뒤
public class WorldUpright : MonoBehaviour
{
    [Tooltip("이 오브젝트를 Custom Simulation Space로 쓰는 파티클 시스템")]
    [SerializeField] private ParticleSystem effect;

    private void LateUpdate()
    {
        transform.rotation = Quaternion.identity;
        // Unity의 파티클 자동 갱신은 LateUpdate보다 먼저라 트래킹 전 손 회전으로 월드 방향을 계산한다. 그래서 여기서 직접 진행시킨다
        if (effect && effect.gameObject.activeInHierarchy)
            effect.Simulate(Time.deltaTime, false, false, false);
    }
}
