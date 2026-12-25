using System;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using UnityEngine;

// 손 하나의 손 모양(주먹·펼치기·검지 펴기·V) 인식. 명세 13. 손 21점(HandTrack, 캐릭터 기준)에서 네 손가락의 굽힘 각으로 판정한다.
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

    // fist·point가 인정되면 무기보다 먼저 묻는다. true면 가져간 것이라 그 모양의 눌림·뗌을 무기로 보내지 않는다(14 t3·p6)
    public static Func<HandGesture, WeaponFunctionInput.EShape, bool> ShapeTaker;
    // 가져간 모양의 끝. true = 모양이 바뀜, false = 안 보임·제스처 끔·캐릭터 바뀜
    public static event Action<HandGesture, bool> TakenEnded;

    private static readonly List<HandGesture> hands = new List<HandGesture>(); // 트래킹을 적용 중인 손

    public static IReadOnlyList<HandGesture> Hands => hands;

    private readonly WeaponData.EWeaponHand hand;
    private Transform wrist;
    private Transform middle;
    private Transform indexTip;
    private int updatedFrame = -1;
    private bool taken;
    private readonly float[] bend = new float[FingerCount];
    private WeaponFunctionInput.EShape? active; // 인정된 모양. null = 없음
    private WeaponFunctionInput.EShape? candidate; // 새로 판정 중인 모양. null = 없음
    private float candidateTime;
    private float lostTime;

    public HandGesture(WeaponData.EWeaponHand hand)
    {
        this.hand = hand;
    }

    // 화면에 보이는 모델 손: 손목과 중지 뿌리의 가운데(14 t2). 중지 뼈가 없으면 손목
    public Vector3 Position => middle ? (wrist.position + middle.position) * 0.5f : wrist.position;

    // 검지 끝마디. 뼈가 없으면 Position(14 p2)
    public Vector3 IndexTip => indexTip ? indexTip.position : Position;

    public bool Live => updatedFrame == Time.frameCount; // 이번 프레임에 Update를 부른 손
    public bool Visible { get; private set; }
    public WeaponFunctionInput.EShape? Shape => active;

    public void SetBones(Transform wrist, Transform middle, Transform indexTip)
    {
        this.wrist = wrist;
        this.middle = middle;
        this.indexTip = indexTip;
    }

    // 더는 Update를 부르지 않을 때(캐릭터 바뀜 등) 가져간 쪽만 끝낸다. 무기로 가는 눌림·뗌은 바뀌지 않는다
    public void EndTaken()
    {
        hands.Remove(this);
        updatedFrame = -1;
        if (taken)
            TakenEnded?.Invoke(this, false);
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ClearSubscribers()
    {
        ShapeTaker = null;
        TakenEnded = null;
        hands.Clear();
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
        updatedFrame = Time.frameCount;
        Visible = visible;
        if (wrist && !hands.Contains(this))
            hands.Add(this);

        if (!Enabled)
        {
            Release(profile, false);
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
                Release(profile, false);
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

        Release(profile, true);
        active = raw;
        candidateTime = 0f;
        if (raw.HasValue)
        {
            taken = (raw == WeaponFunctionInput.EShape.fist || raw == WeaponFunctionInput.EShape.point)
                && wrist && ShapeTaker != null && ShapeTaker(this, raw.Value);
            if (!taken)
                WeaponFunctionInput.OnGesture(hand, raw.Value, true);
            Log(profile, raw.Value.ToString());
        }
    }

    // g5b·g5d·g7·g8: 인정된 모양은 경계를 margin만큼 넓혀 유지한다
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
        margin = Margin(WeaponFunctionInput.EShape.victory, profile);
        if (Mathf.Max(index, bend[1]) <= profile.OpenBend + margin && Mathf.Min(bend[2], bend[3]) >= profile.FistBend - margin)
            return WeaponFunctionInput.EShape.victory;
        return null;
    }

    private float Margin(WeaponFunctionInput.EShape shape, MotionProfile profile) => active == shape ? profile.BendMargin : 0f;

    private void Release(MotionProfile profile, bool changed)
    {
        if (!active.HasValue)
            return;
        if (taken)
        {
            taken = false;
            TakenEnded?.Invoke(this, changed);
        }
        else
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
