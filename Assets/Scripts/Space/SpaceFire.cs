using UnityEngine;

// 벽난로 불빛의 일렁임(명세 09 r2). BakedSpace 셰이더가 구운 불빛에 곱하는 전역 값을 넣는다.
public class SpaceFire : MonoBehaviour
{
    private static readonly int FlickerId = Shader.PropertyToID("_SpaceFlicker");

    [Tooltip("불빛이 밝아지고 어두워지는 폭. 0이면 일렁이지 않는다")]
    [SerializeField] [Range(0f, 1f)] private float amount = 0.22f;
    [Tooltip("일렁이는 빠르기")]
    [SerializeField] [Min(0f)] private float speed = 2.2f;

    private void Update()
    {
        float t = Time.time * speed;
        float slow = Mathf.PerlinNoise(t * 0.45f, 0.3f);
        float fast = Mathf.PerlinNoise(t * 2.1f, 7.7f);
        Shader.SetGlobalFloat(FlickerId, (slow * 0.6f + fast * 0.4f - 0.5f) * 2f * amount);
    }

    private void OnDisable()
    {
        Shader.SetGlobalFloat(FlickerId, 0f);
    }
}
