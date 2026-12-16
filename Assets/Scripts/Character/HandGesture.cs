using Newtonsoft.Json.Linq;
using UnityEngine;

// 손 하나의 손 모양(주먹·펼치기) 인식. 명세 13. 손 21점(HandTrack, 캐릭터 기준)에서 네 손가락의 굽힘 각으로 판정한다.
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
            Release(profile, 0f, 0f);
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
                Release(profile, 0f, 0f);
                candidate = null;
                candidateTime = 0f;
            }
            return;
        }
        lostTime = 0f;

        float min = float.MaxValue;
        float max = 0f;
        for (int f = 0; f < FingerCount; f++)
        {
            bend[f] = FingerBend(pos, FirstFingerPoint + f * FingerPointStride);
            min = Mathf.Min(min, bend[f]);
            max = Mathf.Max(max, bend[f]);
        }

        WeaponFunctionInput.EShape? raw = Classify(min, max, profile);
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

        Release(profile, min, max);
        active = raw;
        candidateTime = 0f;
        if (raw.HasValue)
        {
            WeaponFunctionInput.OnGesture(hand, raw.Value, true);
            Log(profile, raw.Value.ToString(), min, max);
        }
    }

    // g7·g8: 인정된 모양은 경계를 margin만큼 넓혀 유지한다
    private WeaponFunctionInput.EShape? Classify(float min, float max, MotionProfile profile)
    {
        float margin = profile.BendMargin;
        float fistLimit = profile.FistBend - (active == WeaponFunctionInput.EShape.fist ? margin : 0f);
        float openLimit = profile.OpenBend + (active == WeaponFunctionInput.EShape.open ? margin : 0f);
        if (min >= fistLimit)
            return WeaponFunctionInput.EShape.fist;
        if (max <= openLimit)
            return WeaponFunctionInput.EShape.open;
        return null;
    }

    private void Release(MotionProfile profile, float min, float max)
    {
        if (!active.HasValue)
            return;
        WeaponFunctionInput.OnGesture(hand, active.Value, false);
        Log(profile, "none", min, max);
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

    private void Log(MotionProfile profile, string shape, float min, float max)
    {
        if (profile.LogGesture)
            Debug.Log($"[제스처] {hand} {shape} 굽힘 최소 {min:F0}° 최대 {max:F0}°");
    }
}
