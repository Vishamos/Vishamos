using UnityEngine;
using UnityEngine.InputSystem;

// 몸: 필터·몸 점·팔·척추·손·손가락과 몸 정면 보정(F7). HumanoidCharacter와 같은 오브젝트에 붙이고 본체가 부른다(명세 02 m26).
// 동작은 명세 02: 팔 m20, 손 m3·m21, Animator 자세 복귀 m5, 상체 m22, 필터 m6, 몸 정면 보정 m9, 체인 구성 m27.
public class HumanoidBody : MonoBehaviour
{
    private const int BodyPointCount = (int)EBodyParts.max;

    // 카메라가 정면이 아닐 때: 모니터를 보고 바로 앉아 누르면 어깨선의 좌우 회전·기울기를 정면으로 저장(config.json)
    [SerializeField] private InputAction bodyRecenterAction = new("Recenter Body", InputActionType.Button, "<Keyboard>/f7");

    [Header("아래팔 트위스트본 (명세 02 m17)")]
    // Humanoid Avatar에 없는 뼈라 직접 연결한다. 아래팔의 자식·손과 형제. 비우면 그쪽은 끈다
    [SerializeField] private Transform leftTwistBone;
    [SerializeField] private Transform rightTwistBone;

    private SpineChain spine;
    private ArmChain leftArm, rightArm;
    private SupportHandIK supportHand; // WeaponSockets가 없으면 null
    private readonly HandTrack leftHand = new();
    private readonly HandTrack rightHand = new();
    private readonly HandGesture leftGesture = new(WeaponData.EWeaponHand.left); // 명세 13. 왼손·오른손은 캐릭터 기준(g4)
    private readonly HandGesture rightGesture = new(WeaponData.EWeaponHand.right);

    // 몸 필터 (캐릭터 기준 좌표, 골반 원점)
    private readonly EuroPoints bodyFilter = new(BodyPointCount);
    private readonly Vector3[] bodyPos = new Vector3[BodyPointCount];
    private readonly bool[] bodyVisible = new bool[BodyPointCount];
    private Quaternion bodyFrontInv = Quaternion.identity; // 몸·손·루트 방향에 곱한다

    private HumanoidCharacter owner;
    private MotionProfile motion; // 조절 값(명세 02 m26b). 매 프레임 읽는다
    private BodyColliderShape bodyShape; // 명세 02 m37b·m37d. 없으면 몸 충돌 끔

    public Quaternion FrontInv => bodyFrontInv;

    private void Awake()
    {
        bodyRecenterAction.performed += _ => RecenterBody();
    }

    // Init 전에는 몸 점이 없으므로 키를 받지 않는다
    private void OnEnable()
    {
        if (owner)
            bodyRecenterAction.Enable();
    }

    private void OnDisable()
    {
        bodyRecenterAction.Disable();
        leftGesture.EndTaken();
        rightGesture.EndTaken();
    }

    // Body 트래킹을 적용하지 않는 동안(game) 손 모양이 가져간 것을 끝낸다(14 t6)
    public void EndTakenGestures()
    {
        leftGesture.EndTaken();
        rightGesture.EndTaken();
    }

    public void Init(HumanoidCharacter owner, Animator animator, Quaternion toLocal)
    {
        this.owner = owner;
        motion = owner.Motion;
        leftGesture.SetBones(animator.GetBoneTransform(HumanBodyBones.LeftHand), animator.GetBoneTransform(HumanBodyBones.LeftMiddleProximal),
            animator.GetBoneTransform(HumanBodyBones.LeftIndexDistal));
        rightGesture.SetBones(animator.GetBoneTransform(HumanBodyBones.RightHand), animator.GetBoneTransform(HumanBodyBones.RightMiddleProximal),
            animator.GetBoneTransform(HumanBodyBones.RightIndexDistal));
        bodyShape = GetComponentInChildren<BodyColliderShape>();
        if (!bodyShape)
            bodyShape = GetComponentInParent<BodyColliderShape>();
        if (bodyShape)
            bodyShape.Init(animator);
        if (enabled)
            bodyRecenterAction.Enable();

        // BodyFrame은 미러 후 캐릭터 기준이라 Left 뼈에 left_ 점을 그대로 짝짓는다.
        leftArm = new ArmChain(this, leftHand, animator, toLocal,
            HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand, HumanBodyBones.LeftThumbProximal,
            EBodyParts.left_shoulder, EBodyParts.left_elbow, EBodyParts.left_wrist, leftTwistBone);
        rightArm = new ArmChain(this, rightHand, animator, toLocal,
            HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand, HumanBodyBones.RightThumbProximal,
            EBodyParts.right_shoulder, EBodyParts.right_elbow, EBodyParts.right_wrist, rightTwistBone);
        spine = new SpineChain(this, animator, toLocal);
        WeaponSockets sockets = GetComponent<WeaponSockets>();
        if (sockets)
            supportHand = new SupportHandIK(sockets, animator);

        bodyFrontInv = Quaternion.Inverse(FileIOManager.GetBodyFront);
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

        bodyFilter.Filter(frame.PosePosition, bodyPos, frame.TimestampMs, motion.UseFilter, motion.MinCutoff, motion.Beta);
        for (int i = 0; i < BodyPointCount; i++)
            bodyVisible[i] = frame.PoseVisibility[i] > motion.VisibleThreshold;

        leftHand.Update(frame.LeftHandDetected, frame.LeftHand, frame.TimestampMs, motion.UseFilter, motion.MinCutoff, motion.HandBeta);
        rightHand.Update(frame.RightHandDetected, frame.RightHand, frame.TimestampMs, motion.UseFilter, motion.MinCutoff, motion.HandBeta);
    }

    // 기본 자세의 어깨선은 +x(ShoulderFrame = identity)이므로, 지금 어깨선 좌표계가 곧 카메라의 어긋남이다
    [ContextMenu("Recenter Body (몸 정면 저장)")]
    public void RecenterBody()
    {
        int l = (int)EBodyParts.left_shoulder;
        int r = (int)EBodyParts.right_shoulder;
        Vector3 right = bodyPos[r] - bodyPos[l];
        if (HumanoidCharacter.IsBodyLost() || !bodyVisible[l] || !bodyVisible[r] || right.sqrMagnitude < 1e-8f) // 신호가 끊기면 bodyVisible·bodyPos가 마지막 값으로 남는다
        {
            SocketManager.Report("warn", "[Humanoid] 두 어깨가 보일 때만 몸 정면을 저장할 수 있습니다."); // 명세 01 §3.6j
            return;
        }
        Quaternion front = ShoulderFrame(right);
        bodyFrontInv = Quaternion.Inverse(front);
        FileIOManager.SaveBodyFront(front);
        Debug.Log("[Humanoid] 몸 정면을 저장했습니다.");
    }

    public void ApplySpine(Quaternion space, bool bodyLost)
    {
        spine?.Apply(space, bodyLost);
    }

    // 팔과 손·손가락. 척추·머리 다음에 부른다(척추의 자식이므로)
    public void ApplyArms(Quaternion space, bool bodyLost)
    {
        leftArm?.Apply(space, bodyLost);
        rightArm?.Apply(space, bodyLost);
        float dt = Time.deltaTime;
        leftGesture.Update(leftHand.Visible && leftArm != null && !leftArm.ArmLost, leftHand.Pos, dt, motion);
        rightGesture.Update(rightHand.Visible && rightArm != null && !rightArm.ArmLost, rightHand.Pos, dt, motion);
    }

    // 모드와 관계없이 팔·손 적용이 모두 끝난 뒤 매 프레임 부른다(명세 02 m17)
    public void ApplyTwist()
    {
        leftArm?.ApplyTwist(motion.TwistRatio);
        rightArm?.ApplyTwist(motion.TwistRatio);
    }

    // game 캐릭터의 받치는 손 IK(명세 10 w20∼w25). 에임 뒤·ApplyTwist 앞에 부른다
    public void ApplySupportHand()
    {
        supportHand?.Apply(owner.transform.rotation);
    }

    // m32: 팔꿈치 위치 = 목표 방향 축 위의 점 + 폴 방향 높이. 폴은 FK가 놓은 팔꿈치 쪽(e), 팔이 펴져 정해지지 않으면 fallbackPerp
    // offset은 어깨(s)에서 목표까지(m31 길이 제한 적용 후). 너무 가까우면 false
    private static bool SolveElbow(Vector3 s, Vector3 e, float l1, float l2, Vector3 offset, Vector3 fallbackPerp, out Vector3 elbow)
    {
        elbow = default;
        float dist = offset.magnitude;
        if (dist < 1e-4f)
            return false;
        Vector3 axis = offset / dist;
        float a = Mathf.Clamp((l1 * l1 - l2 * l2 + dist * dist) / (2f * dist), -l1, l1);
        float h = Mathf.Sqrt(Mathf.Max(l1 * l1 - a * a, 0f));
        Vector3 perp = (e - s) - axis * Vector3.Dot(e - s, axis);
        perp = perp.sqrMagnitude < 1e-8f ? fallbackPerp : perp.normalized;
        elbow = s + axis * a + perp * h;
        return true;
    }

    // 놓침 페이드 단위(팔 뼈, 척추, 손) 하나의 이번 프레임 가중치. 0 = Animator 자세
    private float FadeWeight(ref LostFade fade, bool tracked)
    {
        fade.Update(tracked, motion.ArmDownDelay, motion.ArmDownDuration);
        return (1f - fade.Return) * owner.UpperWeightLimit;
    }

    private void Blend(ref TrackedBone bone, bool hasTarget, Quaternion target, float weight) =>
        bone.Blend(hasTarget, target, weight, owner.PoseLerp, owner.HasController);

    // Spine → Chest → UpperChest. 어깨선 회전(delta)을 척추 뼈들에 나눠 준다. 자식 뼈는 부모 회전을 물려받으므로
    // 각 뼈에 "그 뼈까지의 누적 비중"만큼 돌린 절대 회전을 넣는다. 맨 위 뼈는 delta 전체가 된다.
    // 어깨가 안 보이면 팔처럼 armDownDelay 뒤 Animator 자세로 간다(명세 06 a8). 놓침 페이드는 체인 하나.
    private class SpineChain
    {
        // 아래 → 위 순서. spineWeights와 같은 순서
        private static readonly HumanBodyBones[] BoneIds =
        {
            HumanBodyBones.Spine, HumanBodyBones.Chest, HumanBodyBones.UpperChest,
        };

        private readonly HumanoidBody body;
        private readonly TrackedBone[] bones = new TrackedBone[BoneIds.Length]; // Chest·UpperChest는 선택 뼈라 Transform이 null일 수 있음
        private readonly Quaternion shoulderRestFrameInv;                         // 기본 자세의 어깨선 좌표계의 역회전
        private readonly bool valid;
        private LostFade fade = new(1f); // 시작은 Animator 자세(명세 06 a8)

        public SpineChain(HumanoidBody body, Animator animator, Quaternion toLocal)
        {
            this.body = body;

            bool hasSpine = false;
            for (int k = 0; k < BoneIds.Length; k++)
            {
                bones[k] = TrackedBone.Capture(animator.GetBoneTransform(BoneIds[k]), toLocal);
                if (bones[k].Transform)
                    hasSpine = true;
            }

            Transform leftArm = animator.GetBoneTransform(HumanBodyBones.LeftUpperArm);
            Transform rightArm = animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
            if (hasSpine && leftArm && rightArm)
            {
                shoulderRestFrameInv = Quaternion.Inverse(ShoulderFrame(toLocal * (rightArm.position - leftArm.position)));
                valid = true;
            }
            else
                Debug.LogWarning("[Humanoid] 척추 또는 위팔 뼈가 없어 상체는 움직이지 않습니다.");
        }

        public void Apply(Quaternion space, bool bodyLost)
        {
            if (!valid)
                return;

            int l = (int)EBodyParts.left_shoulder;
            int r = (int)EBodyParts.right_shoulder;
            bool visible = !bodyLost && body.bodyVisible[l] && body.bodyVisible[r];
            Quaternion delta = Quaternion.identity;
            if (visible)
            {
                Vector3 right = body.bodyFrontInv * (body.bodyPos[r] - body.bodyPos[l]); // 미러 후 캐릭터 기준: 왼어깨 → 오른어깨 = +x 쪽
                if (right.sqrMagnitude < 1e-8f)
                    visible = false;
                else
                {
                    delta = ShoulderFrame(right) * shoulderRestFrameInv; // 기본 어깨선 → 트래킹 어깨선
                    delta = Quaternion.Slerp(Quaternion.identity, delta, body.motion.ChestWeight);
                }
            }

            float weight = body.FadeWeight(ref fade, visible);

            float total = 0f;
            for (int k = 0; k < bones.Length; k++)
            {
                if (bones[k].Transform)
                    total += Weight(k);
            }
            if (total <= 0f)
                return;

            float cumulative = 0f;
            for (int k = 0; k < bones.Length; k++)
            {
                if (!bones[k].Transform)
                    continue;
                cumulative += Weight(k) / total;
                Quaternion target = space * (Quaternion.Slerp(Quaternion.identity, delta, cumulative) * bones[k].RestRot);
                body.Blend(ref bones[k], visible, target, weight);
            }
        }

        private float Weight(int k)
        {
            float[] w = body.motion.SpineWeights;
            return w != null && k < w.Length ? Mathf.Max(0f, w[k]) : 0f;
        }
    }

    // game 캐릭터가 주무기만 들었을 때 반대 손 소켓을 WeaponGrip.supportPoint에 맞춘다(명세 10 w20∼w24). 팔 IK 계산은 SolveElbow를 같이 쓴다.
    // 위치·회전 목표는 손 뼈가 아니라 소켓이라 손 뼈와 소켓의 월드 상대 관계로 손 목표를 구한다
    private class SupportHandIK
    {
        private readonly WeaponSockets sockets;
        private readonly Transform[] upper = new Transform[2]; // 인덱스 = (int)WeaponData.EWeaponHand
        private readonly Transform[] lower = new Transform[2];
        private readonly Transform[] hand = new Transform[2];
        private readonly GameObject[] cachedHeld = new GameObject[2];
        private readonly WeaponGrip[] grips = new WeaponGrip[2];

        public SupportHandIK(WeaponSockets sockets, Animator animator)
        {
            this.sockets = sockets;
            upper[0] = animator.GetBoneTransform(HumanBodyBones.LeftUpperArm);
            lower[0] = animator.GetBoneTransform(HumanBodyBones.LeftLowerArm);
            hand[0] = animator.GetBoneTransform(HumanBodyBones.LeftHand);
            upper[1] = animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
            lower[1] = animator.GetBoneTransform(HumanBodyBones.RightLowerArm);
            hand[1] = animator.GetBoneTransform(HumanBodyBones.RightHand);
        }

        public void Apply(Quaternion space)
        {
            if (sockets.HasSub)
                return;
            int holder = (int)sockets.MainHand;
            GameObject held = sockets.GetHeld(sockets.MainHand);
            if (!held)
                return;
            WeaponGrip grip = GripOf(holder, held);
            if (!grip || !grip.SupportPoint)
                return;
            float weight = Mathf.Clamp01(grip.SupportWeight);
            if (weight <= 0f)
                return;

            int side = 1 - holder;
            Transform socket = sockets.GetSocket((WeaponData.EWeaponHand)side);
            Transform up = upper[side], low = lower[side], wrist = hand[side];
            if (!socket || !up || !low || !wrist)
                return;

            Vector3 s = up.position;
            Vector3 e = low.position;
            Vector3 w = wrist.position;
            float l1 = (e - s).magnitude;
            float l2 = (w - e).magnitude;
            if (l1 < 1e-4f || l2 < 1e-4f)
                return;

            // 소켓이 지지점에 오도록 손 뼈를 같은 회전·이동으로 옮긴 목표
            Transform point = grip.SupportPoint;
            Quaternion move = point.rotation * Quaternion.Inverse(socket.rotation);
            Vector3 handTarget = point.position - move * (socket.position - w);
            Quaternion handRot = wrist.rotation;
            Quaternion handRotTarget = Quaternion.Slerp(handRot, move * handRot, weight);

            Vector3 offset = Vector3.Lerp(w, handTarget, weight) - s;
            float maxLen = (l1 + l2) * 0.98f; // m31
            if (offset.sqrMagnitude > maxLen * maxLen)
                offset = offset.normalized * maxLen;
            if (!SolveElbow(s, e, l1, l2, offset, space * Vector3.down, out Vector3 elbow))
                return;

            up.rotation = Quaternion.FromToRotation(e - s, elbow - s) * up.rotation;
            Vector3 e2 = low.position;
            low.rotation = Quaternion.FromToRotation(wrist.position - e2, s + offset - e2) * low.rotation;
            wrist.rotation = handRotTarget;
        }

        // 무기를 바꾼 프레임에 새 인스턴스일 때만 GetComponent
        private WeaponGrip GripOf(int index, GameObject held)
        {
            if (!ReferenceEquals(cachedHeld[index], held))
            {
                cachedHeld[index] = held;
                grips[index] = held.GetComponent<WeaponGrip>();
            }
            return grips[index];
        }
    }

    // 위팔 → 아래팔 → 손 → 손가락. 놓침 페이드는 팔 뼈마다 하나, 손·손가락은 함께 하나.
    // 보이는 뼈는 트래킹 방향으로, 오래 안 보인 뼈는 Animator 자세로. 둘 사이는 페이드로 섞는다.
    private class ArmChain
    {
        private struct ArmBone
        {
            public TrackedBone Bone;
            public Vector3 RestDir;  // 기본 자세의 뼈 방향 (캐릭터 기준)
            public LostFade Fade;    // Return 0 = 트래킹 자세, 1 = Animator 자세
            public int From, To;     // EBodyParts 번호. 트래킹 방향 = 점[To] − 점[From]
            public float Weight;     // 이번 프레임 트래킹 가중치(팔 IK 반영 비율, 명세 02 m34)
            public Quaternion IkLocal; // 스무딩한 IK 자세, 부모 기준(명세 02 m35)
            public bool IkValid;       // false면 다음 IK는 그 프레임 FK 회전에서 출발
        }

        // 손가락 마디 하나 = 뼈 하나
        private struct FingerBone
        {
            public TrackedBone Bone;
            public Vector3 RestDir;    // 캐릭터 기준
            public int From, To;      // EHandParts 번호. 트래킹 방향 = Pos[To] − Pos[From]
            public bool Hinge;        // 명세 02 m39: 관절 제한을 쓸 수 있는 손가락(엄지 제외, 세 마디와 축이 모두 있음)
            public Vector3 K, N;      // 굽힘 축(+ = 손바닥 쪽)과 손바닥 방향, 기본 자세 좌표(m39a)
            public float RestBend;    // 앞 마디 대비 기본 자세에서 이미 굽은 각(도)
            public float LastBend;    // 직전 굽힘(도). 투영이 짧을 때 유지(m39d)
        }

        private readonly HumanoidBody body;
        private readonly HandTrack track;
        private readonly int wrist; // EBodyParts 번호
        private readonly Transform wristBone; // 팔 IK에서 손목 위치로 씀

        private ArmBone upper, lower;
        private TrackedBone hand;
        private readonly Quaternion handRestFrameInv; // 기본 자세 손 좌표계의 역회전
        private readonly Vector3[] fingerPoints = new Vector3[21]; // 명세 02 m38 보정본
        private readonly FingerBone[] fingers = new FingerBone[15]; // 엄지·검지·중지·약지·새끼 × 뿌리·중간·끝. 없는 뼈는 Bone.Transform == null
        private LostFade handFade = new(1f); // 시작은 Animator 자세(명세 06 a8)
        private bool deskDown; // 명세 02 m36a 책상 아래 판정(기준선 두 개)
        private LostFade ikHold; // 명세 02 m35a: Return 0 = 마지막 IK 유지, 1 = FK

        // 아래팔 트위스트본(명세 02 m17). 손 회전은 트위스트본의 부모(아래팔) 기준으로 잰다
        private readonly Transform twist;     // 없으면 null
        private readonly Transform twistHand;
        private readonly Quaternion twistRestLocal;
        private readonly Quaternion handRestInParentInv; // 기본 자세 손 회전(부모 기준)의 역회전
        private readonly Vector3 twistAxis;              // 아래팔 → 손 방향(부모 기준, 정규화)

        public ArmChain(HumanoidBody body, HandTrack track, Animator animator, Quaternion toLocal,
            HumanBodyBones upperId, HumanBodyBones lowerId, HumanBodyBones handId, HumanBodyBones firstFinger,
            EBodyParts shoulder, EBodyParts elbow, EBodyParts wrist, Transform twistBone)
        {
            this.body = body;
            this.track = track;
            this.wrist = (int)wrist;
            wristBone = animator.GetBoneTransform(handId);

            Transform handForTwist = animator.GetBoneTransform(handId);
            if (twistBone && twistBone.parent && handForTwist)
            {
                Transform parent = twistBone.parent;
                Vector3 axis = Quaternion.Inverse(parent.rotation) * (handForTwist.position - parent.position);
                if (axis.sqrMagnitude >= 1e-10f)
                {
                    twist = twistBone;
                    twistHand = handForTwist;
                    twistRestLocal = twistBone.localRotation;
                    handRestInParentInv = Quaternion.Inverse(Quaternion.Inverse(parent.rotation) * handForTwist.rotation);
                    twistAxis = axis.normalized;
                }
            }

            upper = CaptureArmBone(animator, toLocal, upperId, lowerId, shoulder, elbow);
            lower = CaptureArmBone(animator, toLocal, lowerId, handId, elbow, wrist);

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
                    fingers[i].Bone = TrackedBone.Capture(bone, toLocal);
                    fingers[i].RestDir = toLocal * dir;
                    fingers[i].From = FingerPointBase(f) + s;
                    fingers[i].To = FingerPointBase(f) + s + 1;
                }
            }

            // 손 좌표계: 손목 → 중지 뿌리(앞), 새끼 뿌리 → 검지 뿌리(옆). 모델의 손가락 뿌리 뼈 위치로 잰다.
            Transform handBone = animator.GetBoneTransform(handId);
            Transform index = animator.GetBoneTransform(FingerBoneId(firstFinger, 1, 0));
            Transform middle = animator.GetBoneTransform(FingerBoneId(firstFinger, 2, 0));
            Transform little = animator.GetBoneTransform(FingerBoneId(firstFinger, 4, 0));
            if (handBone && index && middle && little)
            {
                hand = TrackedBone.Capture(handBone, toLocal);
                handRestFrameInv = Quaternion.Inverse(HandFrame(
                    toLocal * (middle.position - handBone.position),
                    toLocal * (index.position - little.position)));
                CaptureHingeAxes(toLocal * (middle.position - handBone.position),
                    toLocal * (index.position - little.position), firstFinger == HumanBodyBones.RightThumbProximal);
            }
            else
                Debug.LogWarning($"[Humanoid] {handId}: 손 또는 검지·중지·새끼 뿌리 뼈가 없어 손 뼈는 움직이지 않습니다.");
        }

        // 명세 02 m39a: 손가락마다 굽힘 축 k = cross(r, n). 오른손의 손바닥 쪽 = cross(손목→중지 뿌리, 새끼 뿌리→검지 뿌리), 왼손은 반대
        private void CaptureHingeAxes(Vector3 forward, Vector3 side, bool rightHand)
        {
            Vector3 palm = Vector3.Cross(forward, side);
            if (!rightHand)
                palm = -palm;

            for (int f = 1; f < 5; f++)
            {
                int i = f * 3;
                if (!fingers[i].Bone.Transform || !fingers[i + 1].Bone.Transform || !fingers[i + 2].Bone.Transform)
                    continue;
                Vector3 r = fingers[i].RestDir.normalized;
                Vector3 n = palm - r * Vector3.Dot(palm, r);
                if (r.sqrMagnitude < 0.5f || n.sqrMagnitude < 1e-8f)
                    continue;
                n.Normalize();
                Vector3 k = Vector3.Cross(r, n).normalized;

                Vector3 a1 = Vector3.ProjectOnPlane(fingers[i].RestDir, k);
                Vector3 a2 = Vector3.ProjectOnPlane(fingers[i + 1].RestDir, k);
                Vector3 a3 = Vector3.ProjectOnPlane(fingers[i + 2].RestDir, k);
                if (a1.sqrMagnitude < 1e-10f || a2.sqrMagnitude < 1e-10f || a3.sqrMagnitude < 1e-10f)
                    continue;

                for (int s = 0; s < 3; s++)
                {
                    fingers[i + s].Hinge = true;
                    fingers[i + s].K = k;
                    fingers[i + s].N = n;
                }
                fingers[i + 1].RestBend = Vector3.SignedAngle(a1, a2, k);
                fingers[i + 2].RestBend = Vector3.SignedAngle(a2, a3, k);
            }
        }

        private static ArmBone CaptureArmBone(Animator animator, Quaternion toLocal,
            HumanBodyBones boneId, HumanBodyBones childId, EBodyParts from, EBodyParts to)
        {
            Transform bone = animator.GetBoneTransform(boneId);
            Transform child = animator.GetBoneTransform(childId);
            if (!bone || !child)
            {
                Debug.LogWarning($"[Humanoid] 뼈 없음: {boneId} 또는 {childId}. 이 뼈는 움직이지 않습니다.");
                return default;
            }

            return new ArmBone
            {
                Bone = TrackedBone.Capture(bone, toLocal),
                RestDir = toLocal * (child.position - bone.position),
                Fade = new LostFade(1f), // 시작은 Animator 자세(명세 06 a8)
                From = (int)from,
                To = (int)to,
            };
        }

        // HumanBodyBones에서 손가락 뼈는 엄지·검지·중지·약지·새끼 순서로 뿌리(Proximal)·중간·끝(Distal) 3개씩 이어져 있다.
        // firstFinger = LeftThumbProximal 또는 RightThumbProximal. 손가락 f, 마디 s의 뼈 = firstFinger + f*3 + s
        private static HumanBodyBones FingerBoneId(HumanBodyBones firstFinger, int f, int s) => firstFinger + f * 3 + s;

        // EHandParts에서 손가락 f의 첫 점: 엄지 1(cmc), 검지 5, 중지 9, 약지 13, 새끼 17. 마디 s = 점 (첫 점 + s) → (첫 점 + s + 1)
        private static int FingerPointBase(int f) => 1 + f * 4;

        // 손 좌표계. 기본 자세와 트래킹에 같은 식을 쓰므로 위 방향 부호(손바닥/손등)는 결과에 영향이 없다.
        private static Quaternion HandFrame(Vector3 forward, Vector3 side)
        {
            Vector3 up = Vector3.Cross(forward, side);
            if (forward.sqrMagnitude < 1e-8f || up.sqrMagnitude < 1e-8f)
                return Quaternion.identity;
            return Quaternion.LookRotation(forward, up);
        }

        public bool ArmLost { get; private set; } = true; // 몸 놓침·수신 끊김·책상 아래(명세 13 g11)

        // 부모 → 자식 순서. Blend가 부모의 현재 회전을 기준으로 넣으므로 이 순서를 바꾸지 않는다.
        public void Apply(Quaternion space, bool bodyLost)
        {
            bodyLost |= DeskLost(bodyLost); // 명세 02 m36: 팔 전체를 놓침으로
            ArmLost = bodyLost;
            ApplyBone(ref upper, space, bodyLost);
            ApplyBone(ref lower, space, bodyLost);
            ApplyArmIK(space, bodyLost); // 손은 월드 회전 목표라 IK로 바뀐 아래팔 위에서도 FK가 정한 회전이 유지된다(명세 02 m33)

            // 손목 점이 안 보이면 팔이 멈춰 있으므로 손도 함께 멈춘다(이슈 #2)
            bool handVisible = track.Visible && !bodyLost && body.bodyVisible[wrist];
            float handWeight = body.FadeWeight(ref handFade, handVisible);
            Quaternion handDelta = HandDelta(handVisible);

            ApplyHand(handVisible, handDelta, space, handWeight);
            ApplyFingers(handVisible, handDelta, space, handWeight);
        }

        // 명세 02 m36a·m36b
        private bool DeskLost(bool bodyLost)
        {
            MotionProfile profile = body.motion;
            if (!profile || profile.DeskDrop <= 0f)
                return deskDown = false;
            if (bodyLost) // 놓친 동안은 상태를 유지해 다시 잡힐 때 두 기준선 판정을 이어 간다
                return deskDown;

            int shoulderPart = upper.From;
            int elbowPart = lower.From;
            if (!body.bodyVisible[shoulderPart])
                return deskDown;

            Vector3 shoulderPos = body.bodyPos[shoulderPart];
            if (body.bodyVisible[wrist])
            {
                float drop = (body.bodyFrontInv * (shoulderPos - body.bodyPos[wrist])).y / profile.PersonArmLength;
                deskDown = drop > (deskDown ? profile.DeskRecover : profile.DeskDrop);
                return deskDown;
            }

            return deskDown || (body.bodyVisible[elbowPart] && (body.bodyFrontInv * (body.bodyPos[elbowPart] - shoulderPos)).y < 0f);
        }

        private void ApplyBone(ref ArmBone arm, Quaternion space, bool bodyLost)
        {
            if (!arm.Bone.Transform)
                return;

            bool hasTarget = false;
            Quaternion target = Quaternion.identity;
            bool tracked = !bodyLost && body.bodyVisible[arm.From] && body.bodyVisible[arm.To]; // 보이지 않는 점은 추측값이라 쓰지 않음
            if (tracked)
            {
                Vector3 dir = body.bodyFrontInv * (body.bodyPos[arm.To] - body.bodyPos[arm.From]); // 캐릭터 기준 좌표
                if (dir.sqrMagnitude >= 1e-8f)
                {
                    // 기본 자세 방향을 트래킹 방향으로 돌리는 최소 회전. 뼈 축 비틀림(roll)은 반영되지 않는다.
                    target = space * (Quaternion.FromToRotation(arm.RestDir, dir) * arm.Bone.RestRot);
                    hasTarget = true;
                }
            }

            float weight = body.FadeWeight(ref arm.Fade, tracked);
            arm.Weight = weight;
            body.Blend(ref arm.Bone, hasTarget, target, weight);
        }

        // 명세 02 m28∼m34: FK로 놓은 팔을 화면 평면 위치 기준 투본 IK로 다시 맞춘다. 깊이 데이터는 쓰지 않는다
        private void ApplyArmIK(Quaternion space, bool bodyLost)
        {
            if (TryApplyArmIK(space, bodyLost))
            {
                ikHold = default;
                return;
            }
            if (HoldArmIK())
                return;
            upper.IkValid = false;
            lower.IkValid = false;
        }

        // 명세 02 m35a: IK를 못 하는 동안 마지막 IK 결과를 유지하다가 m5와 같은 시간에 걸쳐 FK로
        private bool HoldArmIK()
        {
            MotionProfile profile = body.motion;
            if (!profile || !profile.ArmIK || !upper.IkValid || !lower.IkValid || !upper.Bone.Transform || !lower.Bone.Transform)
                return false;
            ikHold.Update(false, profile.ArmDownDelay, profile.ArmDownDuration);
            float keep = 1f - ikHold.Return;
            if (keep <= 0f)
                return false;
            Transform up = upper.Bone.Transform;
            Transform low = lower.Bone.Transform;
            up.localRotation = Quaternion.Slerp(up.localRotation, upper.IkLocal, upper.Weight * keep);
            low.localRotation = Quaternion.Slerp(low.localRotation, lower.IkLocal, lower.Weight * keep);
            return true;
        }

        private bool TryApplyArmIK(Quaternion space, bool bodyLost)
        {
            MotionProfile profile = body.motion;
            if (!profile || !profile.ArmIK || bodyLost || !wristBone || !upper.Bone.Transform || !lower.Bone.Transform)
                return false;
            int shoulderPart = upper.From;
            int elbowPart = lower.From;
            if (!body.bodyVisible[shoulderPart] || !body.bodyVisible[wrist] || profile.PersonArmLength <= 0f) // m29
                return false;
            if (upper.Weight <= 0f && lower.Weight <= 0f)
                return false;

            Transform up = upper.Bone.Transform;
            Transform low = lower.Bone.Transform;
            Vector3 s = up.position;
            Vector3 e = low.position; // FK가 놓은 팔꿈치 = 폴(m32)
            float l1 = (e - s).magnitude;
            float l2 = (wristBone.position - e).magnitude;
            float len = l1 + l2;
            if (l1 < 1e-4f || l2 < 1e-4f)
                return false;

            Vector3 person = body.bodyFrontInv * (body.bodyPos[wrist] - body.bodyPos[shoulderPart]);
            Vector3 offset = profile.ArmIKTarget == MotionProfile.EArmIKTarget.direction3D
                ? space * Direction3DTarget(person, shoulderPart, elbowPart, len)
                : space * PlanarTarget(person, shoulderPart, elbowPart, len, l1, l2);
            if (body.bodyShape)
                offset = body.bodyShape.Push(s + offset) - s; // m37b: m31 길이 제한 전
            float maxLen = len * 0.98f; // m31
            if (offset.sqrMagnitude > maxLen * maxLen)
                offset = offset.normalized * maxLen;
            Vector3 target = s + offset;

            if (!SolveElbow(s, e, l1, l2, offset, space * Vector3.down, out Vector3 elbow))
                return false;
            if (body.bodyShape && profile.ElbowSwivelMax > 0f)
                elbow = SwivelElbow(s, elbow, target, profile.ElbowSwivelMax);

            // m34·m35: IK 결과를 poseLerp로 따라간 뒤 뼈별 트래킹 가중치만큼 반영
            Quaternion fkUp = up.localRotation;
            up.rotation = Quaternion.FromToRotation(e - s, elbow - s) * up.rotation;
            up.localRotation = Quaternion.Slerp(fkUp, SmoothIk(ref upper, fkUp, up.localRotation), upper.Weight);

            Vector3 e2 = low.position;
            Quaternion fkLow = low.localRotation;
            low.rotation = Quaternion.FromToRotation(wristBone.position - e2, target - e2) * low.rotation;
            low.localRotation = Quaternion.Slerp(fkLow, SmoothIk(ref lower, fkLow, low.localRotation), lower.Weight);
            return true;
        }

        // 명세 02 m37d: 손목은 두고 팔꿈치를 어깨-손목 축 둘레로 돌려 몸 밖으로 뺀다
        private Vector3 SwivelElbow(Vector3 s, Vector3 elbow, Vector3 target, float maxAngle)
        {
            const float Step = 10f;
            float bestDepth = ArmDepth(elbow, target);
            if (bestDepth <= 0f)
                return elbow;

            Vector3 best = elbow;
            Vector3 axis = target - s;
            int steps = Mathf.CeilToInt(maxAngle / Step);
            for (int i = 1; i <= steps; i++)
            {
                float angle = Mathf.Min(i * Step, maxAngle);
                for (int sign = -1; sign <= 1; sign += 2)
                {
                    Vector3 candidate = s + Quaternion.AngleAxis(angle * sign, axis) * (elbow - s);
                    float depth = ArmDepth(candidate, target);
                    if (depth >= bestDepth)
                        continue;
                    best = candidate;
                    bestDepth = depth;
                }
                if (bestDepth <= 0f)
                    break;
            }
            return best;
        }

        // 팔꿈치와 아래팔 중간 중 더 깊이 파묻힌 쪽
        private float ArmDepth(Vector3 elbow, Vector3 target) =>
            Mathf.Max(body.bodyShape.Depth(elbow), body.bodyShape.Depth((elbow + target) * 0.5f));

        // 명세 02 m30g: 사람 어깨→손목 3D 방향 × 뻗은 비율 × 캐릭터 팔 길이(캐릭터 기준 좌표)
        private Vector3 Direction3DTarget(Vector3 person, int shoulderPart, int elbowPart, float len)
        {
            float span = body.motion.PersonArmLength;
            if (body.bodyVisible[elbowPart])
            {
                float dataSpan = (body.bodyPos[elbowPart] - body.bodyPos[shoulderPart]).magnitude
                    + (body.bodyPos[wrist] - body.bodyPos[elbowPart]).magnitude;
                if (dataSpan > 1e-4f)
                    span = dataSpan;
            }
            float reach = person.magnitude;
            if (reach < 1e-6f)
                return Vector3.zero;
            return person / reach * (Mathf.Clamp01(reach / span) * len);
        }

        // 명세 02 m29∼m30e·m37: 화면 평면 위치 + 팔꿈치 각도로 앞뒤를 정한 목표(캐릭터 기준 좌표)
        private Vector3 PlanarTarget(Vector3 person, int shoulderPart, int elbowPart, float len, float l1, float l2)
        {
            MotionProfile profile = body.motion;
            // m29: 사람 어깨→손목의 x·y를 캐릭터 팔 길이로 옮긴 화면 평면 위치
            float scale = len / profile.PersonArmLength;
            float rx = person.x * scale;
            float ry = person.y * scale;
            float r = Mathf.Sqrt(rx * rx + ry * ry);

            // m30·m30a: 어깨와 가까우면 기본 각도, 멀수록 데이터 팔꿈치 각도
            // m37·m37a: 손목이 어깨선 위로 올라갈수록 기본 각도를 highElbowAngle로
            float high = Mathf.InverseLerp(0f, profile.HighReach, ry / len);
            float angle = Mathf.SmoothStep(profile.DefaultElbowAngle, profile.HighElbowAngle, high);
            if (body.bodyVisible[elbowPart])
            {
                float outward = Mathf.Max(shoulderPart == (int)EBodyParts.right_shoulder ? rx : -rx, 0f); // m30c
                float reach = Mathf.Sqrt(outward * outward + ry * ry);
                float u = Mathf.InverseLerp(profile.NearReach, profile.FarReach, reach / len);
                float t = Mathf.Max(Mathf.SmoothStep(0f, 1f, u), profile.NearDataWeight); // m30e
                float dataAngle = Vector3.Angle(body.bodyPos[elbowPart] - body.bodyPos[shoulderPart], body.bodyPos[wrist] - body.bodyPos[elbowPart]);
                angle = Mathf.Lerp(angle, dataAngle, t);
            }

            // m30b: 코사인 법칙으로 어깨→손목 거리 d, 앞뒤 = √(d² − r²)
            float d2 = l1 * l1 + l2 * l2 + 2f * l1 * l2 * Mathf.Cos(angle * Mathf.Deg2Rad);
            float forward = d2 > r * r ? Mathf.Sqrt(d2 - r * r) : 0f;
            return new Vector3(rx, ry, forward);
        }

        private Quaternion SmoothIk(ref ArmBone arm, Quaternion fkLocal, Quaternion ikLocal)
        {
            if (!arm.IkValid)
            {
                arm.IkLocal = fkLocal;
                arm.IkValid = true;
            }
            float lerp = body.owner.PoseLerp;
            arm.IkLocal = lerp >= 1f ? ikLocal : Quaternion.Slerp(arm.IkLocal, ikLocal, lerp);
            return arm.IkLocal;
        }

        // 손 회전(기본 자세 → 트래킹). 안 보이거나 손 뼈가 없으면 identity
        private Quaternion HandDelta(bool visible)
        {
            if (!visible || !hand.Transform)
                return Quaternion.identity;
            Vector3[] p = track.Pos; // 손목 원점, 캐릭터 기준
            Vector3 forward = body.bodyFrontInv * (p[(int)EHandParts.middle_finger_mcp] - p[(int)EHandParts.wrist]);
            Vector3 side = body.bodyFrontInv * (p[(int)EHandParts.index_finger_mcp] - p[(int)EHandParts.pinky_mcp]);
            return HandFrame(forward, side) * handRestFrameInv;
        }

        // 안 보이는 동안의 트래킹 자세는 부모 기준으로 두므로 팔이 움직여도 손이 아래팔에 붙어 간다.
        private void ApplyHand(bool visible, Quaternion handDelta, Quaternion space, float weight)
        {
            if (!hand.Transform || !body.motion.ApplyHands)
                return;
            Quaternion target = space * (handDelta * hand.RestRot);
            body.Blend(ref hand, visible, target, weight);
        }

        // 지금 손 회전(Animator·트래킹·섞인 자세 모두)에서 기본 자세 대비 아래팔 축 비틀림만 떼어 ratio만큼 트위스트본에 넣는다.
        // Animator는 트위스트본을 쓰지 않으므로 매 프레임 기본 자세 위에 덮어쓴다.
        public void ApplyTwist(float ratio)
        {
            if (!twist)
                return;

            // 부모(아래팔) 기준의 기본 자세 → 지금 손 회전
            Quaternion q = Quaternion.Inverse(twist.parent.rotation) * twistHand.rotation * handRestInParentInv;
            if (q.w < 0f) // 같은 회전의 두 표현 중 w ≥ 0 쪽을 써서 각을 −180°∼180°로 둔다
            {
                q.x = -q.x; q.y = -q.y; q.z = -q.z; q.w = -q.w;
            }
            // swing-twist: twist 각 = 2·atan2(벡터부의 축 성분, w). 축 방향(아래팔 → 손)이 부호를 정한다
            float along = q.x * twistAxis.x + q.y * twistAxis.y + q.z * twistAxis.z;
            float angle = 2f * Mathf.Atan2(along, q.w) * Mathf.Rad2Deg;
            twist.localRotation = Quaternion.AngleAxis(angle * ratio, twistAxis) * twistRestLocal;
        }

        // 명세 02 m38: 짧아진 마디의 z만 늘린 사본. 뿌리부터 이어 붙여 앞 마디에서 늘어난 z가 뒤 마디 위치에 전해진다. 끄면 원본
        private Vector3[] FingerPoints()
        {
            MotionProfile profile = body.motion;
            if (!profile || (profile.FingerMinSeg <= 0f && profile.FingerTipMinSeg <= 0f))
                return track.Pos;

            Vector3[] p = track.Pos;
            float hand = (p[(int)EHandParts.middle_finger_mcp] - p[(int)EHandParts.wrist]).magnitude;
            if (hand < 1e-5f)
                return p;

            // 원래 z가 0이면 손바닥 앞쪽. 손바닥 법선(HandFrame의 up과 같은 방향)의 z 부호를 쓴다
            Vector3 normal = Vector3.Cross(
                p[(int)EHandParts.middle_finger_mcp] - p[(int)EHandParts.wrist],
                p[(int)EHandParts.index_finger_mcp] - p[(int)EHandParts.pinky_mcp]);
            float palmSign = normal.z >= 0f ? 1f : -1f;

            System.Array.Copy(p, fingerPoints, p.Length);
            for (int f = 0; f < 5; f++)
            {
                int first = FingerPointBase(f);
                for (int s = 0; s < 3; s++)
                {
                    Vector3 d = p[first + s + 1] - p[first + s];
                    float min = (s < 2 ? profile.FingerMinSeg : profile.FingerTipMinSeg) * hand;
                    float planar = d.x * d.x + d.y * d.y;
                    if (min > 0f && planar + d.z * d.z < min * min && planar < min * min)
                    {
                        float z = Mathf.Sqrt(min * min - planar);
                        d.z = d.z > 0f ? z : d.z < 0f ? -z : palmSign * z;
                    }
                    fingerPoints[first + s + 1] = fingerPoints[first + s] + d;
                }
            }
            return fingerPoints;
        }

        // 명세 02 m39b∼m39g. measure = 배율을 안 건 앞 마디 회전(굽힘 측정 기준, 이 마디 것으로 갱신해 돌려줌),
        // applied = 배율을 건 앞 마디 회전(뿌리는 손). 반환값 = 이 마디의 적용 회전. dir = 목표 방향(캐릭터 기준)
        private static Quaternion HingeDelta(int segment, ref FingerBone finger, MotionProfile profile, ref Quaternion measure, Quaternion applied, Vector3 dir)
        {
            bool root = segment == 0;
            Quaternion prev = measure;
            Vector3 d = Quaternion.Inverse(prev) * dir.normalized; // 기본 자세 좌표
            float dk = Mathf.Clamp(Vector3.Dot(d, finger.K), -1f, 1f);
            float bend;
            if (1f - dk * dk < 0.04f) // 축에 수직인 면으로의 투영 길이 < 0.2
                bend = finger.LastBend;
            else
            {
                float total;
                if (root)
                    total = Mathf.Atan2(Vector3.Dot(d, finger.N), Vector3.Dot(d, finger.RestDir.normalized)) * Mathf.Rad2Deg;
                else
                    total = Vector3.SignedAngle(Vector3.ProjectOnPlane(finger.RestDir, finger.K), Vector3.ProjectOnPlane(d, finger.K), finger.K) + finger.RestBend;
                if (total < -90f)
                    total += 360f;
                bend = root
                    ? Mathf.Clamp(total, -profile.FingerRootBack, profile.FingerRootMaxBend)
                    : Mathf.Clamp(total, 0f, segment == 1 ? profile.FingerMidMaxBend : profile.FingerTipMaxBend);
            }
            finger.LastBend = bend;

            if (!root)
            {
                measure = prev * Quaternion.AngleAxis(bend - finger.RestBend, finger.K);
                float max = segment == 1 ? profile.FingerMidMaxBend : profile.FingerTipMaxBend;
                float gain = segment == 1 ? profile.FingerMidBendGain : profile.FingerTipBendGain;
                return applied * Quaternion.AngleAxis(Mathf.Min(bend * gain, max) - finger.RestBend, finger.K);
            }

            float spread = Mathf.Clamp(Mathf.Asin(dk) * Mathf.Rad2Deg, -profile.FingerSpread, profile.FingerSpread)
                * Mathf.Max(0f, Mathf.Cos(bend * Mathf.Deg2Rad));
            measure = applied * Quaternion.AngleAxis(bend, finger.K) * Quaternion.AngleAxis(-spread, finger.N);
            return measure;
        }

        // 뿌리 → 끝 순서로 적용한다. 각 마디에 절대 회전을 넣으므로 부모 마디의 영향은 덮어써진다.
        private void ApplyFingers(bool visible, Quaternion handDelta, Quaternion space, float weight)
        {
            if (!body.motion.ApplyFingers)
                return;

            Vector3[] p = visible ? FingerPoints() : track.Pos;
            Quaternion delta = handDelta; // 기본 자세 → 트래킹 회전. 손에서 시작해 마디마다 이어 간다
            Quaternion measure = handDelta; // 배율을 걸지 않은 회전(명세 02 m39g)
            MotionProfile profile = body.motion;
            bool hinge = profile && profile.FingerHinge;
            for (int i = 0; i < fingers.Length; i++)
            {
                if (i % 3 == 0)
                    delta = measure = handDelta;
                ref FingerBone finger = ref fingers[i];
                if (!finger.Bone.Transform)
                    continue;
                bool hasTarget = false;
                Quaternion target = Quaternion.identity;
                if (visible)
                {
                    Vector3 dir = body.bodyFrontInv * (p[finger.To] - p[finger.From]);
                    if (dir.sqrMagnitude >= 1e-10f)
                    {
                        // 앞 마디(뿌리는 손) 회전에서 출발해 남은 방향 차이만 더한다(명세 02 m21).
                        // 손에서 바로 돌리면 굽힘 합이 180°에 가까울 때 최단 회전의 축이 흔들려 마디 메시가 꼬인다.
                        if (hinge && finger.Hinge)
                            delta = HingeDelta(i % 3, ref finger, profile, ref measure, delta, dir);
                        else
                            delta = Quaternion.FromToRotation(delta * finger.RestDir, dir) * delta;
                        target = space * (delta * finger.Bone.RestRot);
                        hasTarget = true;
                    }
                }
                body.Blend(ref finger.Bone, hasTarget, target, weight);
            }
        }
    }
}
