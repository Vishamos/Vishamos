using MyMath;
using UnityEngine;
using UnityEngine.InputSystem;

// 몸: 필터·몸 점·팔·척추·손·손가락과 몸 정면 보정(F7). HumanoidCharacter와 같은 오브젝트에 붙이고 본체가 부른다(명세 02 m26).
// 동작은 명세 02: 팔 m20, 손 m3·m21, Animator 자세 복귀 m5, 상체 m22, 필터 m6, 몸 정면 보정 m9.
public class HumanoidBody : MonoBehaviour
{
    private const int BodyPointCount = (int)EBodyParts.max;

    [Header("필터 (One Euro, 이슈 #4)")]
    [SerializeField] private bool useFilter = false;     // 몸 점·루트·손. 끄면 받은 값 그대로
    [SerializeField] private bool useRootFilter = false; // useFilter가 꺼져 있어도 루트만 거른다
    [SerializeField] [Range(0.01f, 5f)] private float minCutoff = 1f;
    [SerializeField] [Range(0.0f, 10f)] private float beta = 0f;

    [Header("몸 점")]
    // 이 값을 넘는 점만 쓴다. 0.5 근처는 MediaPipe 추측값이라 크게 튄다(이슈 #2, 2026-11-23 실측). 화면을 보며 맞춘다
    [SerializeField] [Range(0.0f, 1f)] private float visibleThreshold = 0.65f;
    // 카메라가 정면이 아닐 때: 모니터를 보고 바로 앉아 누르면 어깨선의 좌우 회전·기울기를 정면으로 저장(config.json)
    [SerializeField] private Key bodyRecenterKey = Key.F7;

    [Header("팔 놓침")]
    [SerializeField] [Min(0f)] private float armDownDelay = 0.5f;            // 안 보인 뒤 Animator 자세로 가기 시작할 때까지(초)
    [SerializeField] [Min(0.01f)] private float armDownDuration = 0.5f;      // Animator 자세로 가기·돌아오기에 걸리는 시간(초)

    [Header("상체")]
    [SerializeField] [Range(0.0f, 1f)] private float chestWeight = 1f; // 상체 회전을 얼마나 반영할지 (0 = 고정)
    // 척추 뼈별 비중 (Spine, Chest, UpperChest 순). 모델에 없는 뼈는 빼고 나머지로 다시 나눈다.
    [SerializeField] private float[] spineWeights = { 0.3f, 0.35f, 0.35f };

    [Header("손")]
    [SerializeField] [Range(0.0f, 10f)] private float handBeta = 0f;
    [SerializeField] private bool applyHands = true;   // 손 뼈(손목) 회전
    [SerializeField] private bool applyFingers = true; // 손가락 마디 회전

    private readonly struct BoneLink
    {
        public readonly HumanBodyBones Bone;   // 돌릴 뼈
        public readonly HumanBodyBones Child;  // 기본 자세의 뼈 방향을 잴 자식 뼈
        public readonly EBodyParts From;       // 트래킹 방향 = 점[To] − 점[From]
        public readonly EBodyParts To;

        public BoneLink(HumanBodyBones bone, HumanBodyBones child, EBodyParts from, EBodyParts to)
        {
            Bone = bone;
            Child = child;
            From = from;
            To = to;
        }
    }

    // 부모 → 자식 순서. BodyFrame은 미러 후 캐릭터 기준이라 Left 뼈에 left_ 점을 그대로 짝짓는다.
    private static readonly BoneLink[] Links =
    {
        new(HumanBodyBones.LeftUpperArm,  HumanBodyBones.LeftLowerArm,  EBodyParts.left_shoulder,  EBodyParts.left_elbow),
        new(HumanBodyBones.LeftLowerArm,  HumanBodyBones.LeftHand,      EBodyParts.left_elbow,     EBodyParts.left_wrist),
        new(HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, EBodyParts.right_shoulder, EBodyParts.right_elbow),
        new(HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand,     EBodyParts.right_elbow,    EBodyParts.right_wrist),
    };

    // 아래 → 위 순서. spineWeights와 같은 순서
    private static readonly HumanBodyBones[] SpineBones =
    {
        HumanBodyBones.Spine, HumanBodyBones.Chest, HumanBodyBones.UpperChest,
    };

    // 팔
    private Transform[] bones;
    private Vector3[] restDir;    // 기본 자세의 뼈 방향 (캐릭터 기준)
    private Quaternion[] restRot; // 기본 자세의 뼈 회전 (캐릭터 기준)
    private Quaternion[] armRestLocal;  // 기본 자세의 부모 기준 회전 (Controller가 비었을 때의 Animator 자세)
    private Quaternion[] armTrackLocal; // 스무딩한 트래킹 자세 (부모 기준). 놓치면 마지막 값 유지(명세 06 a18)
    private LostFade[] armFade;      // Return 0 = 트래킹 자세, 1 = Animator 자세

    // 상체
    private readonly Transform[] spine = new Transform[3];
    private readonly Quaternion[] spineRestRot = new Quaternion[3]; // 캐릭터 기준
    private readonly Quaternion[] spineRestLocal = new Quaternion[3];
    private readonly Quaternion[] spineTrackLocal = new Quaternion[3];
    private LostFade spineFade = new(1f); // 시작은 Animator 자세(명세 06 a8)
    private Quaternion shoulderRestFrameInv;                         // 기본 자세의 어깨선 좌표계의 역회전
    private bool hasSpine;

    // 손: 손가락 마디 하나 = 뼈 하나
    private struct FingerBone
    {
        public Transform Bone;
        public Vector3 RestDir;    // 캐릭터 기준
        public Quaternion RestRot; // 캐릭터 기준
        public Quaternion RestLocal;  // 기본 자세, 부모 기준
        public Quaternion TrackLocal; // 스무딩한 트래킹 자세, 부모 기준
        public int From, To;      // EHandParts 번호. 트래킹 방향 = Pos[To] − Pos[From]
    }

    private class HandRig
    {
        public Transform Hand;
        public Quaternion HandRestRot;      // 캐릭터 기준
        public Quaternion HandRestFrameInv; // 기본 자세 손 좌표계의 역회전
        public Quaternion HandRestLocal;    // 기본 자세, 부모 기준
        public Quaternion HandTrackLocal;   // 스무딩한 트래킹 자세, 부모 기준
        public FingerBone[] Fingers;        // 엄지·검지·중지·약지·새끼 × 뿌리·중간·끝. 없는 뼈는 Bone == null
        public LostFade Fade = new(1f);     // 시작은 Animator 자세(명세 06 a8)
    }

    private HandRig leftRig, rightRig;
    private readonly HandTrack leftHand = new();
    private readonly HandTrack rightHand = new();

    // 몸 필터 (캐릭터 기준 좌표, 골반 원점)
    private readonly EuroPoints bodyFilter = new(BodyPointCount);
    private readonly Vector3[] bodyPos = new Vector3[BodyPointCount];
    private readonly bool[] bodyVisible = new bool[BodyPointCount];
    private Quaternion bodyFrontInv = Quaternion.identity; // 몸·손·루트 방향에 곱한다

    private HumanoidCharacter owner;

    public bool UseFilter => useFilter;
    public bool UseRootFilter => useRootFilter;
    public float MinCutoff => minCutoff;
    public float Beta => beta;
    public Quaternion FrontInv => bodyFrontInv;

    public void Init(HumanoidCharacter owner, Animator animator, Quaternion toLocal)
    {
        this.owner = owner;

        bones = new Transform[Links.Length];
        restDir = new Vector3[Links.Length];
        restRot = new Quaternion[Links.Length];
        armRestLocal = new Quaternion[Links.Length];
        armTrackLocal = new Quaternion[Links.Length];
        armFade = new LostFade[Links.Length];
        System.Array.Fill(armFade, new LostFade(1f)); // 시작은 Animator 자세(명세 06 a8)

        for (int i = 0; i < Links.Length; i++)
        {
            Transform bone = animator.GetBoneTransform(Links[i].Bone);
            Transform child = animator.GetBoneTransform(Links[i].Child);
            if (!bone || !child)
            {
                Debug.LogWarning($"[Humanoid] 뼈 없음: {Links[i].Bone} 또는 {Links[i].Child}. 이 뼈는 움직이지 않습니다.");
                continue;
            }

            bones[i] = bone;
            restDir[i] = toLocal * (child.position - bone.position);
            restRot[i] = toLocal * bone.rotation;
            armRestLocal[i] = armTrackLocal[i] = bone.localRotation;
        }

        // 상체: 척추 뼈 중 있는 것과, 기본 자세의 어깨선(왼위팔 → 오른위팔)을 저장한다.
        for (int k = 0; k < SpineBones.Length; k++)
        {
            spine[k] = animator.GetBoneTransform(SpineBones[k]); // Chest·UpperChest는 선택 뼈라 null일 수 있음
            if (spine[k])
            {
                spineRestRot[k] = toLocal * spine[k].rotation;
                spineRestLocal[k] = spineTrackLocal[k] = spine[k].localRotation;
                hasSpine = true;
            }
        }

        Transform leftArm = animator.GetBoneTransform(HumanBodyBones.LeftUpperArm);
        Transform rightArm = animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
        if (hasSpine && leftArm && rightArm)
            shoulderRestFrameInv = Quaternion.Inverse(ShoulderFrame(toLocal * (rightArm.position - leftArm.position)));
        else
        {
            Debug.LogWarning("[Humanoid] 척추 또는 위팔 뼈가 없어 상체는 움직이지 않습니다.");
            hasSpine = false;
        }

        bodyFrontInv = Quaternion.Inverse(FileIO.GetBodyFront);

        leftRig = CaptureHand(animator, toLocal, HumanBodyBones.LeftHand, HumanBodyBones.LeftThumbProximal);
        rightRig = CaptureHand(animator, toLocal, HumanBodyBones.RightHand, HumanBodyBones.RightThumbProximal);
    }

    // HumanBodyBones에서 손가락 뼈는 엄지·검지·중지·약지·새끼 순서로 뿌리(Proximal)·중간·끝(Distal) 3개씩 이어져 있다.
    // firstFinger = LeftThumbProximal 또는 RightThumbProximal. 손가락 f, 마디 s의 뼈 = firstFinger + f*3 + s
    private static HumanBodyBones FingerBoneId(HumanBodyBones firstFinger, int f, int s) => firstFinger + f * 3 + s;

    // EHandParts에서 손가락 f의 첫 점: 엄지 1(cmc), 검지 5, 중지 9, 약지 13, 새끼 17. 마디 s = 점 (첫 점 + s) → (첫 점 + s + 1)
    private static int FingerPointBase(int f) => 1 + f * 4;

    private HandRig CaptureHand(Animator animator, Quaternion toLocal, HumanBodyBones handId, HumanBodyBones firstFinger)
    {
        var rig = new HandRig { Fingers = new FingerBone[15] };

        for (int f = 0; f < 5; f++)
        {
            for (int s = 0; s < 3; s++)
            {
                Transform bone = animator.GetBoneTransform(FingerBoneId(firstFinger, f, s));
                if (!bone)
                    continue;

                // 마디 방향: 다음 마디 뼈 → 없으면(끝 마디) 첫 자식 Transform → 없으면 부모에서 이어지는 방향
                Vector3 dir;
                Transform next = s < 2 ? animator.GetBoneTransform(FingerBoneId(firstFinger, f, s + 1)) : null;
                if (next)
                    dir = next.position - bone.position;
                else if (bone.childCount > 0)
                    dir = bone.GetChild(0).position - bone.position;
                else if (bone.parent)
                    dir = bone.position - bone.parent.position;
                else
                    continue;

                int i = f * 3 + s;
                rig.Fingers[i].Bone = bone;
                rig.Fingers[i].RestDir = toLocal * dir;
                rig.Fingers[i].RestRot = toLocal * bone.rotation;
                rig.Fingers[i].RestLocal = rig.Fingers[i].TrackLocal = bone.localRotation;
                rig.Fingers[i].From = FingerPointBase(f) + s;
                rig.Fingers[i].To = FingerPointBase(f) + s + 1;
            }
        }

        // 손 좌표계: 손목 → 중지 뿌리(앞), 새끼 뿌리 → 검지 뿌리(옆). 모델의 손가락 뿌리 뼈 위치로 잰다.
        Transform hand = animator.GetBoneTransform(handId);
        Transform index = animator.GetBoneTransform(FingerBoneId(firstFinger, 1, 0));
        Transform middle = animator.GetBoneTransform(FingerBoneId(firstFinger, 2, 0));
        Transform little = animator.GetBoneTransform(FingerBoneId(firstFinger, 4, 0));
        if (hand && index && middle && little)
        {
            rig.Hand = hand;
            rig.HandRestRot = toLocal * hand.rotation;
            rig.HandRestLocal = rig.HandTrackLocal = hand.localRotation;
            rig.HandRestFrameInv = Quaternion.Inverse(HandFrame(
                toLocal * (middle.position - hand.position),
                toLocal * (index.position - little.position)));
        }
        else
            Debug.LogWarning($"[Humanoid] {handId}: 손 또는 검지·중지·새끼 뿌리 뼈가 없어 손 뼈는 움직이지 않습니다.");

        return rig;
    }

    // 손 좌표계. 기본 자세와 트래킹에 같은 식을 쓰므로 위 방향 부호(손바닥/손등)는 결과에 영향이 없다.
    private static Quaternion HandFrame(Vector3 forward, Vector3 side)
    {
        Vector3 up = Vector3.Cross(forward, side);
        if (forward.sqrMagnitude < 1e-8f || up.sqrMagnitude < 1e-8f)
            return Quaternion.identity;
        return Quaternion.LookRotation(forward, up);
    }

    // 어깨선 방향(캐릭터 왼쪽 → 오른쪽)으로 상체 좌표계를 만든다.
    // 위 방향은 세계 위(+y) 기준이라 좌우 기울기(roll)와 비틀림(yaw)만 담기고, 앞뒤 숙임(pitch)은 담기지 않는다.
    private static Quaternion ShoulderFrame(Vector3 right)
    {
        Vector3 forward = Vector3.Cross(right, Vector3.up); // 오른쪽 × 위 = 앞 (+z)
        if (forward.sqrMagnitude < 1e-8f)
            return Quaternion.identity; // 어깨선이 수직이면 계산 불가
        Vector3 up = Vector3.Cross(forward, right);          // 어깨선에 수직인 위
        return Quaternion.LookRotation(forward, up);
    }

    public void OnBodyFrame(BodyFrame frame, bool restarted)
    {
        if (restarted)
        {
            bodyFilter.Reset();
            leftHand.RequestReset();
            rightHand.RequestReset();
        }

        if (!frame.BodyDetected) // 놓치면 모든 점을 안 보임으로(팔은 내려감), 다시 잡히면 필터 초기화
        {
            System.Array.Clear(bodyVisible, 0, BodyPointCount);
            bodyFilter.Reset();
            leftHand.RequestReset();
            rightHand.RequestReset();
            return;
        }

        bodyFilter.Filter(frame.PosePosition, bodyPos, frame.TimestampMs, useFilter, minCutoff, beta);
        for (int i = 0; i < BodyPointCount; i++)
            bodyVisible[i] = frame.PoseVisibility[i] > visibleThreshold;

        leftHand.Update(frame.LeftHandDetected, frame.LeftHand, frame.TimestampMs, useFilter, minCutoff, handBeta);
        rightHand.Update(frame.RightHandDetected, frame.RightHand, frame.TimestampMs, useFilter, minCutoff, handBeta);
    }

    // 기본 자세의 어깨선은 +x(ShoulderFrame = identity)이므로, 지금 어깨선 좌표계가 곧 카메라의 어긋남이다
    [ContextMenu("Recenter Body (몸 정면 저장)")]
    public void RecenterBody()
    {
        int l = (int)EBodyParts.left_shoulder;
        int r = (int)EBodyParts.right_shoulder;
        Vector3 right = bodyPos[r] - bodyPos[l];
        if (!bodyVisible[l] || !bodyVisible[r] || right.sqrMagnitude < 1e-8f)
        {
            SocketManager.Report("warn", "[Humanoid] 두 어깨가 보일 때만 몸 정면을 저장할 수 있습니다."); // 명세 01 §3.6j
            return;
        }
        Quaternion front = ShoulderFrame(right);
        bodyFrontInv = Quaternion.Inverse(front);
        FileIO.SaveBodyFront(front);
        Debug.Log("[Humanoid] 몸 정면을 저장했습니다.");
    }

    public void HandleKeys(Keyboard keyboard)
    {
        if (bodyRecenterKey != Key.None && keyboard[bodyRecenterKey].wasPressedThisFrame)
            RecenterBody();
    }

    // 손목 점이 안 보이면 팔이 멈춰 있으므로 손도 함께 멈춘다(이슈 #2)
    public void ApplyHands(Quaternion space, bool bodyLost)
    {
        ApplyHand(leftRig, leftHand, space, !bodyLost && bodyVisible[(int)EBodyParts.left_wrist]);
        ApplyHand(rightRig, rightHand, space, !bodyLost && bodyVisible[(int)EBodyParts.right_wrist]);
    }

    // 안 보이는 동안의 트래킹 자세는 부모 기준으로 두므로 팔이 움직여도 손이 아래팔에 붙어 간다.
    private void ApplyHand(HandRig rig, HandTrack track, Quaternion space, bool wristVisible)
    {
        if (rig == null)
            return;

        bool visible = track.Visible && wristVisible;
        rig.Fade.Update(visible, armDownDelay, armDownDuration);
        float weight = (1f - rig.Fade.Return) * owner.UpperWeightLimit;

        Vector3[] p = track.Pos; // 손목 원점, 캐릭터 기준

        // 손 회전(기본 자세 → 트래킹). 손 뼈가 없으면 identity
        Quaternion handDelta = Quaternion.identity;
        if (rig.Hand)
        {
            Quaternion target = Quaternion.identity;
            if (visible)
            {
                Vector3 forward = bodyFrontInv * (p[(int)EHandParts.middle_finger_mcp] - p[(int)EHandParts.wrist]);
                Vector3 side = bodyFrontInv * (p[(int)EHandParts.index_finger_mcp] - p[(int)EHandParts.pinky_mcp]);
                handDelta = HandFrame(forward, side) * rig.HandRestFrameInv;
                target = space * (handDelta * rig.HandRestRot);
            }
            if (applyHands)
                owner.BlendBone(rig.Hand, ref rig.HandTrackLocal, rig.HandRestLocal, visible, target, weight);
        }

        if (!applyFingers)
            return;

        // 뿌리 → 끝 순서로 적용한다. 각 마디에 절대 회전을 넣으므로 부모 마디의 영향은 덮어써진다.
        for (int i = 0; i < rig.Fingers.Length; i++)
        {
            ref FingerBone finger = ref rig.Fingers[i];
            if (!finger.Bone)
                continue;
            bool hasTarget = false;
            Quaternion target = Quaternion.identity;
            if (visible)
            {
                Vector3 dir = bodyFrontInv * (p[finger.To] - p[finger.From]);
                if (dir.sqrMagnitude >= 1e-10f)
                {
                    // 손 회전을 먼저 적용한 자세에서 출발해 남은 방향 차이만 더한다.
                    // 기본 자세에서 바로 돌리면 손의 비틀림(roll)을 물려받지 못해 마디 메시가 꼬인다.
                    Vector3 handRestDir = handDelta * finger.RestDir;
                    target = space * (Quaternion.FromToRotation(handRestDir, dir) * handDelta * finger.RestRot);
                    hasTarget = true;
                }
            }
            owner.BlendBone(finger.Bone, ref finger.TrackLocal, finger.RestLocal, hasTarget, target, weight);
        }
    }

    // 보이는 뼈는 트래킹 방향으로, 오래 안 보인 뼈는 Animator 자세로. 둘 사이는 armFade로 섞는다.
    public void ApplyArms(Quaternion space, bool bodyLost)
    {
        for (int i = 0; i < Links.Length; i++)
        {
            if (!bones[i])
                continue;

            int from = (int)Links[i].From;
            int to = (int)Links[i].To;
            bool hasTarget = false;
            Quaternion target = Quaternion.identity;
            bool tracked = !bodyLost && bodyVisible[from] && bodyVisible[to]; // 보이지 않는 점은 추측값이라 쓰지 않음
            if (tracked)
            {
                Vector3 dir = bodyFrontInv * (bodyPos[to] - bodyPos[from]); // 캐릭터 기준 좌표
                if (dir.sqrMagnitude >= 1e-8f)
                {
                    // 기본 자세 방향을 트래킹 방향으로 돌리는 최소 회전. 뼈 축 비틀림(roll)은 반영되지 않는다.
                    target = space * (Quaternion.FromToRotation(restDir[i], dir) * restRot[i]);
                    hasTarget = true;
                }
            }
            armFade[i].Update(tracked, armDownDelay, armDownDuration);

            float weight = (1f - armFade[i].Return) * owner.UpperWeightLimit;
            owner.BlendBone(bones[i], ref armTrackLocal[i], armRestLocal[i], hasTarget, target, weight);
        }
    }

    // 어깨선 회전(delta)을 척추 뼈들에 나눠 준다. 자식 뼈는 부모 회전을 물려받으므로
    // 각 뼈에 "그 뼈까지의 누적 비중"만큼 돌린 절대 회전을 넣는다. 맨 위 뼈는 delta 전체가 된다.
    // 어깨가 안 보이면 팔처럼 armDownDelay 뒤 Animator 자세로 간다(명세 06 a8).
    public void ApplySpine(Quaternion space, bool bodyLost)
    {
        if (!hasSpine)
            return;

        int l = (int)EBodyParts.left_shoulder;
        int r = (int)EBodyParts.right_shoulder;
        bool visible = !bodyLost && bodyVisible[l] && bodyVisible[r];
        Quaternion delta = Quaternion.identity;
        if (visible)
        {
            Vector3 right = bodyFrontInv * (bodyPos[r] - bodyPos[l]); // 미러 후 캐릭터 기준: 왼어깨 → 오른어깨 = +x 쪽
            if (right.sqrMagnitude < 1e-8f)
                visible = false;
            else
            {
                delta = ShoulderFrame(right) * shoulderRestFrameInv; // 기본 어깨선 → 트래킹 어깨선
                delta = Quaternion.Slerp(Quaternion.identity, delta, chestWeight);
            }
        }

        spineFade.Update(visible, armDownDelay, armDownDuration);
        float weight = (1f - spineFade.Return) * owner.UpperWeightLimit;

        float total = 0f;
        for (int k = 0; k < spine.Length; k++)
        {
            if (spine[k])
                total += SpineWeight(k);
        }
        if (total <= 0f)
            return;

        float cumulative = 0f;
        for (int k = 0; k < spine.Length; k++)
        {
            if (!spine[k])
                continue;
            cumulative += SpineWeight(k) / total;
            Quaternion target = space * (Quaternion.Slerp(Quaternion.identity, delta, cumulative) * spineRestRot[k]);
            owner.BlendBone(spine[k], ref spineTrackLocal[k], spineRestLocal[k], visible, target, weight);
        }
    }

    private float SpineWeight(int k) =>
        spineWeights != null && k < spineWeights.Length ? Mathf.Max(0f, spineWeights[k]) : 0f;
}
