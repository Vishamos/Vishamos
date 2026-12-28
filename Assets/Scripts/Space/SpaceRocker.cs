using UnityEngine;

// 흔들의자(명세 09 r3∼r5). 의자에 앉아 있는 동안 활대가 바닥을 구르듯 앞뒤로 흔든다.
// SpaceChair(-20)가 이번 프레임의 앉는 자리를 쓰도록 먼저 돈다
[DefaultExecutionOrder(-30)]
public class SpaceRocker : MonoBehaviour
{
    [SerializeField] private SpaceChair chair;
    [Tooltip("흔들리는 부분(의자 모델과 sitPoint의 부모). 원점은 바닥에 닿는 점, +Z가 앞")]
    [SerializeField] private Transform rocker;
    [Tooltip("활대 곡선의 반지름(m). 모델과 맞춰야 바닥에서 뜨거나 묻히지 않는다")]
    [SerializeField] [Min(0.01f)] private float radius = 1.25f;
    [Tooltip("앞뒤로 기우는 각도(도). 0이면 흔들리지 않는다")]
    [SerializeField] [Range(0f, 15f)] private float angle = 4.5f;
    [Tooltip("앉았을 때 무게로 뒤로 기우는 각도(도)")]
    [SerializeField] [Range(0f, 10f)] private float leanBack = 2.5f;
    [Tooltip("한 번 갔다 오는 시간(초)")]
    [SerializeField] [Min(0.1f)] private float period = 3.4f;
    [Tooltip("앉은 뒤 흔들림이 다 커지는 시간(초)")]
    [SerializeField] [Min(0f)] private float startTime = 2f;
    [Tooltip("일어선 뒤 멈추는 시간(초)")]
    [SerializeField] [Min(0f)] private float stopTime = 4f;

    private Vector3 restPosition;
    private Quaternion restRotation;
    private float weight;
    private float phase;

    private void Awake()
    {
        if (!chair || !rocker)
        {
            Debug.LogWarning("[공간] 흔들의자의 chair나 rocker가 비어 흔들리지 않습니다. 프리팹의 SpaceRocker를 고치세요.");
            enabled = false;
            return;
        }
        restPosition = rocker.localPosition;
        restRotation = rocker.localRotation;
    }

    private void LateUpdate()
    {
        bool seated = chair.IsActive;
        if (!seated && weight <= 0f)
            return;
        float time = seated ? startTime : stopTime;
        weight = time > 0f ? Mathf.MoveTowards(weight, seated ? 1f : 0f, Time.deltaTime / time) : seated ? 1f : 0f;
        phase = weight > 0f ? Mathf.Repeat(phase + Time.deltaTime / period, 1f) : 0f;
        Tilt(Mathf.SmoothStep(0f, 1f, weight) * (Mathf.Sin(phase * 2f * Mathf.PI) * angle - leanBack));
    }

    private void Tilt(float degrees)
    {
        Quaternion tilt = Quaternion.Euler(degrees, 0f, 0f);
        Vector3 center = Vector3.up * radius;
        Vector3 roll = Vector3.forward * (radius * degrees * Mathf.Deg2Rad);
        rocker.localPosition = restPosition + restRotation * (center - tilt * center + roll);
        rocker.localRotation = restRotation * tilt;
    }
}
