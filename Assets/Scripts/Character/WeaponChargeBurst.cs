using UnityEngine;

// 충전된 이펙트를 터뜨린다. 명세 10 w51. 배치: 무기 프리팹, WeaponFunctions의 기능2 칸에 연결
public class WeaponChargeBurst : WeaponFunction
{
    [Tooltip("터뜨릴 충전 스크립트")]
    [SerializeField] private WeaponChargeEffect charge;

    public override void Enter()
    {
        if (charge)
            charge.Burst();
    }
}
