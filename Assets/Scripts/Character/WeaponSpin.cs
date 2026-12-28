using UnityEngine;

// 누르는 동안 무기의 도는 부분(고리와 칼날)을 돌린다. 손잡이는 손에 그대로 있다. 명세 10 w81. 배치: 무기 프리팹, WeaponFunctions의 기능 칸에 연결
public class WeaponSpin : WeaponFunction
{
    private const float RestStep = 180f; // 양날이 점대칭이라 반 바퀴마다 처음 모양과 같다
    private const float MinSpeed = 30f;

    [Tooltip("돌릴 오브젝트. 원점을 중심으로 자기 X축으로 돈다")]
    [SerializeField] private Transform rotor;
    [Tooltip("도는 빠르기(도/초). 음수면 반대로 돈다")]
    [SerializeField] private float speed = 900f;
    [Tooltip("누른 뒤 제 빠르기가 될 때까지의 시간(초)")]
    [SerializeField, Min(0.01f)] private float startTime = 0.2f;
    [Tooltip("뗀 뒤 멈출 때까지의 최소 시간(초). 처음 모양에서 멈추려고 조금 더 돌 수 있다")]
    [SerializeField, Min(0.01f)] private float stopTime = 0.4f;

    private Quaternion restRotation;
    private float angle;
    private float current;
    private bool pressed;
    private float stopSpeed;
    private float stopDistance;
    private float stopRemain;

    private void Awake()
    {
        if (rotor)
            restRotation = rotor.localRotation;
        enabled = false;
    }

    public override void Enter()
    {
        if (!rotor)
            return;
        pressed = true;
        enabled = true;
    }

    public override void Exit()
    {
        if (!pressed)
            return;
        pressed = false;
        stopSpeed = Mathf.Max(current, Mathf.Abs(speed) * 0.5f, MinSpeed); // 짧게 눌러도 남은 반 바퀴를 느리게 기어가지 않게
        float end = Mathf.Ceil((angle + stopSpeed * stopTime * 0.5f) / RestStep) * RestStep;
        stopDistance = stopRemain = end - angle;
    }

    private void Update()
    {
        float max = Mathf.Abs(speed);
        if (pressed)
        {
            current = Mathf.MoveTowards(current, max, max / startTime * Time.deltaTime);
            angle += current * Time.deltaTime;
        }
        else
        {
            current = Mathf.Max(MinSpeed, stopSpeed * Mathf.Sqrt(stopRemain / stopDistance)); // 일정하게 줄어 남은 각도에서 딱 멈춘다
            float step = Mathf.Min(current * Time.deltaTime, stopRemain);
            stopRemain -= step;
            angle += step;
            if (stopRemain <= 0f)
            {
                angle = 0f;
                current = 0f;
                enabled = false;
            }
        }
        angle %= 360f;
        rotor.localRotation = restRotation * Quaternion.Euler(speed < 0f ? -angle : angle, 0f, 0f);
    }
}
