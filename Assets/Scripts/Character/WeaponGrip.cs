using UnityEngine;

// 두손 무기의 받치는 손 위치. 명세 10 w21·w24. 배치: 무기 프리팹 루트. 주무기로 들었을 때만 본다. 없거나 supportPoint가 비면 한손 무기
public class WeaponGrip : MonoBehaviour
{
    [Tooltip("받치는 손(반대쪽 손)의 소켓이 올 위치·회전을 가진 빈 Transform")]
    [SerializeField] private Transform supportPoint;
    [Tooltip("받치는 손 IK 세기. 0이면 끈다")]
    [SerializeField] [Range(0f, 1f)] private float supportWeight = 1f;

    public Transform SupportPoint => supportPoint;
    public float SupportWeight => supportWeight;
}
