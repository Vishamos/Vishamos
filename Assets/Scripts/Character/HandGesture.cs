using Newtonsoft.Json.Linq;
using UnityEngine;

// 손 하나의 손 모양(주먹·펼치기·검지 펴기) 인식. 명세 13. 손 21점(HandTrack, 캐릭터 기준)에서 네 손가락의 굽힘 각으로 판정한다.
// 인정된 모양의 눌림·뗌은 WeaponFunctionInput으로 보낸다. 방송 화면에 띄우는 것은 없다(g14)
public class HandGesture
{
    private const int FingerCount = 4; // 검지·중지·약지·소지(엄지는 보지 않음, g7)
    private const int FirstFingerPoint = (int)EHandParts.index_finger_mcp;
    private const int FingerPointStride = 4;

    // 전체 스위치 g12. 캐릭터와 관계없는 전역 값이며 config.json Gesture에 저장한다
    private static bool? enabled;

    public static bool Enabled
    {
        get => enabled ??= FileIOManager.SavedGesture ?? true;
        private set => enabled = value;
    }

    private readonly WeaponData.EWeaponHand hand;
    private readonly float[] bend = new float[FingerCount];
    private WeaponFunctionInput.EShape? active; // 인정된 모양. null = 없음
    private WeaponFunctionInput.EShape? candidate; // 새로 판정 중인 모양. null = 없음
    private float candidateTime;
    private float lostTime;

    public HandGesture(WeaponData.EWeaponHand hand)
    {
        this.hand = hand;
    }

    // 명세 01 3.6z·13 g12
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void RegisterConfigKeys()
    {
        SocketManager.RegisterConfigKey("gesture", value =>
        {
            if (value.Type != JTokenType.Boolean)
                return SocketManager.EConfigResult.Invalid;
            Enabled = (bool)value;
            FileIOManager.SetGesture(Enabled);
            return SocketManager.EConfigResult.Applied;
        }, () => new JValue(Enabled));
    }

    // 매 프레임 부른다. visible = 검출 비트가 1이고 몸·수신·책상 아래 놓침이 아님(g11)
    public void Update(bool visible, Vector3[] pos, float dt, MotionProfile profile)
    {
        if (!Enabled)
        {
            Release(profile);
            candidate = null;
            candidateTime = 0f;
            lostTime = 0f;
            return;
        }

        if (!visible)
        {
            lostTime += dt;
            if (lostTime >= profile.GestureLost)
            {
                Release(profile);
                candidate = null;
                candidateTime = 0f;
            }
            return;
        }
        lostTime = 0f;

        for (int f = 0; f < FingerCount; f++)
            bend[f] = FingerBend(pos, FirstFingerPoint + f * FingerPointStride);

        WeaponFunctionInput.EShape? raw = Classify(profile);
        if (raw == active)
        {
            candidate = raw;
            candidateTime = 0f;
            return;
        }
        if (raw != candidate)
        {
            candidate = raw;
            candidateTime = 0f;
            return;
        }
        candidateTime += dt;
        if (candidateTime < profile.GestureHold)
            return;

        Release(profile);
        active = raw;
        candidateTime = 0f;
        if (raw.HasValue)
        {
            WeaponFunctionInput.OnGesture(hand, raw.Value, true);
            Log(profile, raw.Value.ToString());
        }
    }

    // g5b·g7·g8: 인정된 모양은 경계를 margin만큼 넓혀 유지한다
    private WeaponFunctionInput.EShape? Classify(MotionProfile profile)
    {
        float index = bend[0];
        float restMin = Mathf.Min(bend[1], Mathf.Min(bend[2], bend[3]));
        float restMax = Mathf.Max(bend[1], Mathf.Max(bend[2], bend[3]));

        float margin = Margin(WeaponFunctionInput.EShape.fist, profile);
        if (Mathf.Min(index, restMin) >= profile.FistBend - margin)
            return WeaponFunctionInput.EShape.fist;
        margin = Margin(WeaponFunctionInput.EShape.open, profile);
        if (Mathf.Max(index, restMax) <= profile.OpenBend + margin)
            return WeaponFunctionInput.EShape.open;
        margin = Margin(WeaponFunctionInput.EShape.point, profile);
        if (index <= profile.OpenBend + margin && restMin >= profile.FistBend - margin)
            return WeaponFunctionInput.EShape.point;
        return null;
    }

    private float Margin(WeaponFunctionInput.EShape shape, MotionProfile profile) => active == shape ? profile.BendMargin : 0f;

    private void Release(MotionProfile profile)
    {
        if (!active.HasValue)
            return;
        WeaponFunctionInput.OnGesture(hand, active.Value, false);
        Log(profile, "none");
        active = null;
    }

    // 손목 → 뿌리 → 중간 → 끝마디 → 끝 점을 이은 네 선분의 이웃 각 세 개의 합(곧게 펴면 0°)
    private static float FingerBend(Vector3[] pos, int firstPoint)
    {
        Vector3 previous = pos[firstPoint] - pos[(int)EHandParts.wrist];
        float sum = 0f;
        for (int s = 0; s < 3; s++)
        {
            Vector3 next = pos[firstPoint + s + 1] - pos[firstPoint + s];
            sum += Vector3.Angle(previous, next);
            previous = next;
        }
        return sum;
    }

    private void Log(MotionProfile profile, string shape)
    {
        if (profile.LogGesture)
            Debug.Log($"[제스처] {hand} {shape} 굽힘 검지 {bend[0]:F0}° 중지 {bend[1]:F0}° 약지 {bend[2]:F0}° 소지 {bend[3]:F0}°");
    }
}
