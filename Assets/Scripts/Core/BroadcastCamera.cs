using System;
using Newtonsoft.Json.Linq;
using Unity.Cinemachine;
using UnityEngine;

// 컨트롤러 키 camera_frame·camera_adjust로 방송 카메라의 구도를 바꾸고 조정한다. 명세 17 k1∼k14b, k16∼k22.
// 배치: MainScene의 Main Camera에 붙인다. 방송 화면에 아무것도 띄우지 않는다(안전 규칙 1).
[RequireComponent(typeof(Camera), typeof(CinemachineBrain))]
[DefaultExecutionOrder(40)] // 캐릭터·공간의 LateUpdate(0)보다 뒤, ChatBoard(50)보다 앞(k14b)
public class BroadcastCamera : MonoBehaviour
{
    private enum EFraming { full, bust, face }

    // k5
    [Serializable]
    private struct CloseShot
    {
        [Tooltip("머리 뼈 높이에서 위(+)·아래(−)로 옮긴 보는 점(m)")]
        public float heightOffset;
        [Tooltip("화면 세로에 담기는 높이(m)")]
        public float viewHeight;
        [Tooltip("세로 화각(도)")]
        public float fov;
    }

    // k8
    private struct Adjust
    {
        public float x, y, z, yaw, pitch, zoom;

        public static Adjust Default => new Adjust { zoom = 1f };

        public bool IsDefault => x == 0f && y == 0f && z == 0f && yaw == 0f && pitch == 0f && zoom == 1f;

        public JObject ToJson() => new JObject { ["x"] = x, ["y"] = y, ["z"] = z, ["yaw"] = yaw, ["pitch"] = pitch, ["zoom"] = zoom };
    }

    private struct View
    {
        public Vector3 position;
        public Quaternion rotation;
        public float fov;
    }

    private const float OffsetLimit = 100f;
    private const float PitchLimit = 89f;
    private const float MinZoom = 0.1f;
    private const float MaxZoom = 10f;
    private const int FramingCount = 3;

    [Tooltip("구도를 바꿀 때 걸리는 시간(초). 0이면 바로 바뀝니다")]
    [SerializeField] private float moveTime = 0.5f;
    [Tooltip("조정값이 바뀔 때 따라가는 시간(초)")]
    [SerializeField] private float adjustTime = 0.15f;
    [SerializeField] private CloseShot bust = new CloseShot { heightOffset = -0.15f, viewHeight = 0.9f, fov = 20f };
    [SerializeField] private CloseShot face = new CloseShot { heightOffset = 0.05f, viewHeight = 0.45f, fov = 20f };

    private static BroadcastCamera instance;

    private readonly Adjust[] adjusts = { Adjust.Default, Adjust.Default, Adjust.Default };
    private readonly CinemachineCamera[] shots = new CinemachineCamera[FramingCount];
    private Camera view;
    private CinemachineBrain brain;
    private GameObject rig;

    // 씬에 놓인 값. full 구도의 기준(k4)
    private Vector3 sceneLocalPosition;
    private Quaternion sceneLocalRotation;
    private View scene;

    private EFraming framing; // 고른 구도
    private EFraming live;    // 켜 둔 CinemachineCamera
    private bool primed;      // Brain이 한 번이라도 갱신됨. 아니면 첫 구도 변경이 컷이 된다
    private bool blending;
    private bool snapRequested;
    private bool adjustRequested;
    private View followFrom, followTo;
    private float followElapsed = -1f; // 음수면 따라가는 중이 아님(k10)
    private bool warnedNoHead;

    private void Awake()
    {
        view = GetComponent<Camera>();
        brain = GetComponent<CinemachineBrain>();
        brain.UpdateMethod = CinemachineBrain.UpdateMethods.ManualUpdate;
        brain.BlendUpdateMethod = CinemachineBrain.BrainUpdateMethods.LateUpdate;
        brain.CustomBlends = null;
        brain.ShowDebugText = false;

        sceneLocalPosition = transform.localPosition;
        sceneLocalRotation = transform.localRotation;
        scene = new View { position = transform.position, rotation = transform.rotation, fov = view.fieldOfView };

        rig = new GameObject("BroadcastCameraRig");
        LensSettings lens = LensSettings.FromCamera(view);
        for (int i = 0; i < FramingCount; i++)
        {
            var go = new GameObject($"CinemachineCamera_{(EFraming)i}");
            go.SetActive(false);
            go.transform.SetParent(rig.transform, false);
            go.transform.SetPositionAndRotation(scene.position, scene.rotation);
            shots[i] = go.AddComponent<CinemachineCamera>();
            shots[i].Lens = lens;
        }
        shots[(int)live].gameObject.SetActive(true);
    }

    private void OnEnable() => instance = this;

    private void OnDisable()
    {
        if (instance == this)
            instance = null;
    }

    private void OnDestroy()
    {
        if (rig)
            Destroy(rig);
    }

    private void Start()
    {
        for (int i = 0; i < FramingCount; i++)
            adjusts[i] = LoadAdjust((EFraming)i);
        snapRequested = !adjusts[(int)EFraming.full].IsDefault;
    }

    // k21: 움직일 것이 없으면 Brain을 갱신하지 않고 카메라를 건드리지 않는다
    private void LateUpdate()
    {
        bool dirty = false;
        if (framing != live)
        {
            SwitchShot();
            dirty = true;
        }
        else if (snapRequested)
        {
            Snap(live);
            dirty = true;
        }
        else if (adjustRequested)
            StartFollow();
        snapRequested = false;
        adjustRequested = false;

        if (followElapsed >= 0f)
        {
            Follow();
            dirty = true;
        }
        if (!dirty && !blending)
            return;

        brain.ManualUpdate();
        primed = true;
        blending = brain.IsBlending;
        // 조정 없는 full로 돌아오면 씬에 놓인 값 그대로 둔다(부동소수 오차 제거)
        if (!blending && followElapsed < 0f && live == EFraming.full && adjusts[(int)live].IsDefault)
            RestoreScene();
        SpaceManager.RefreshFrontObjects(); // 14 v7: 화각이 바뀐 프레임에 바로 다시 놓는다
    }

    private void SwitchShot()
    {
        if (!primed)
        {
            brain.ManualUpdate();
            primed = true;
        }
        Snap(framing);
        brain.DefaultBlend = new CinemachineBlendDefinition(CinemachineBlendDefinition.Styles.EaseInOut, Mathf.Max(0f, moveTime));
        shots[(int)framing].gameObject.SetActive(true);
        shots[(int)live].gameObject.SetActive(false);
        live = framing;
    }

    private void Snap(EFraming target)
    {
        followElapsed = -1f;
        Place(target, Target(target));
    }

    private void StartFollow()
    {
        CinemachineCamera shot = shots[(int)live];
        followFrom = new View { position = shot.transform.position, rotation = shot.transform.rotation, fov = shot.Lens.FieldOfView };
        followTo = Target(live);
        followElapsed = 0f;
    }

    private void Follow()
    {
        followElapsed += Time.deltaTime;
        float t = adjustTime > 0f ? Mathf.Clamp01(followElapsed / adjustTime) : 1f;
        Place(live, new View
        {
            position = Vector3.Lerp(followFrom.position, followTo.position, t),
            rotation = Quaternion.Slerp(followFrom.rotation, followTo.rotation, t),
            fov = Mathf.Lerp(followFrom.fov, followTo.fov, t),
        });
        if (t >= 1f)
            followElapsed = -1f;
    }

    private void Place(EFraming target, View value)
    {
        CinemachineCamera shot = shots[(int)target];
        shot.transform.SetPositionAndRotation(value.position, value.rotation);
        shot.Lens.FieldOfView = value.fov;
    }

    // 구도의 기준 + 조정값
    private View Target(EFraming target)
    {
        View result = Reference(target);
        Adjust a = adjusts[(int)target];
        if (a.IsDefault)
            return result;
        result.position += result.rotation * new Vector3(a.x, a.y, a.z);
        result.rotation = Quaternion.AngleAxis(a.yaw, Vector3.up) * result.rotation * Quaternion.Euler(-a.pitch, 0f, 0f);
        if (a.zoom != 1f)
            result.fov = Mathf.Clamp(2f * Mathf.Rad2Deg * Mathf.Atan(Mathf.Tan(result.fov * Mathf.Deg2Rad * 0.5f) / a.zoom), 1f, 120f);
        return result;
    }

    // k4·k5
    private View Reference(EFraming target)
    {
        if (target == EFraming.full)
            return scene;

        GameObject character = CharacterManager.CurrentObject;
        if (!character || CharacterManager.HeadHeight is not float headHeight)
        {
            if (!warnedNoHead)
                Debug.LogWarning("[카메라] 캐릭터의 머리 뼈 높이를 알 수 없어 bust·face를 씬 카메라 위치에서 보여 줍니다. 캐릭터가 Humanoid인지 확인하세요.");
            warnedNoHead = true;
            return scene;
        }
        if (!SpaceManager.TryGetCharacterPose(out Vector3 spot, out _))
            spot = character.transform.position;

        CloseShot shot = target == EFraming.bust ? bust : face;
        Vector3 forward = Vector3.ProjectOnPlane(scene.rotation * Vector3.forward, Vector3.up).normalized;
        Vector3 look = spot + Vector3.up * (headHeight + shot.heightOffset);
        float distance = shot.viewHeight * 0.5f / Mathf.Tan(shot.fov * Mathf.Deg2Rad * 0.5f);
        return new View { position = look - forward * distance, rotation = Quaternion.LookRotation(forward, Vector3.up), fov = shot.fov };
    }

    private void RestoreScene()
    {
        transform.localPosition = sceneLocalPosition;
        transform.localRotation = sceneLocalRotation;
        view.fieldOfView = scene.fov;
    }

    // 캐릭터를 새로 만들거나 자리를 옮겼을 때(k7)
    public static void OnCharacterPlaced()
    {
        if (instance && instance.framing != EFraming.full)
            instance.snapRequested = true;
    }

    // k13, 명세 16 ph15: 카메라를 full 구도에 둔 채로 계산하고 같은 프레임에 되돌린다(그리는 중이 아니라 화면에는 안 보인다)
    public static T RunInFullView<T>(Func<T> action)
    {
        if (!instance)
            return action();
        Transform t = instance.transform;
        Vector3 position = t.localPosition;
        Quaternion rotation = t.localRotation;
        float fov = instance.view.fieldOfView;
        try
        {
            if (instance.adjusts[(int)EFraming.full].IsDefault)
                instance.RestoreScene();
            else
            {
                View full = instance.Target(EFraming.full);
                t.SetPositionAndRotation(full.position, full.rotation);
                instance.view.fieldOfView = full.fov;
            }
            return action();
        }
        finally
        {
            t.localPosition = position;
            t.localRotation = rotation;
            instance.view.fieldOfView = fov;
        }
    }

    // k19
    private static Adjust LoadAdjust(EFraming target)
    {
        JToken saved = FileIOManager.GetCameraAdjust(target.ToString());
        if (saved == null)
            return Adjust.Default;
        Adjust result = Adjust.Default;
        if (saved is JObject o && o["x"] != null && o["y"] != null && o["z"] != null && o["yaw"] != null && o["pitch"] != null && o["zoom"] != null
            && TryMerge(o, ref result))
            return result;
        Debug.LogWarning($"[카메라] {target} 저장된 조정을 읽지 못해 기본값으로 시작합니다.");
        return Adjust.Default;
    }

    // k11a·k17: 보낸 값만 바꾼다. 하나라도 틀리면 false(result는 쓰지 않는다). 모르는 키는 무시
    private static bool TryMerge(JObject o, ref Adjust result)
    {
        foreach (JProperty p in o.Properties())
        {
            bool ok;
            switch (p.Name)
            {
                case "x": ok = SpaceFace.TryRange(p.Value, -OffsetLimit, OffsetLimit, out result.x); break;
                case "y": ok = SpaceFace.TryRange(p.Value, -OffsetLimit, OffsetLimit, out result.y); break;
                case "z": ok = SpaceFace.TryRange(p.Value, -OffsetLimit, OffsetLimit, out result.z); break;
                case "yaw":
                    ok = SpaceFace.TryRange(p.Value, float.MinValue, float.MaxValue, out result.yaw);
                    result.yaw = Mathf.DeltaAngle(0f, result.yaw);
                    break;
                case "pitch": ok = SpaceFace.TryRange(p.Value, -PitchLimit, PitchLimit, out result.pitch); break;
                case "zoom": ok = SpaceFace.TryRange(p.Value, MinZoom, MaxZoom, out result.zoom); break;
                default: continue;
            }
            if (!ok)
                return false;
        }
        return true;
    }

    private bool TrySetFraming(string id)
    {
        for (int i = 0; i < FramingCount; i++)
            if (((EFraming)i).ToString() == id)
            {
                framing = (EFraming)i;
                return true;
            }
        return false;
    }

    private SocketManager.EConfigResult SetAdjust(JToken value)
    {
        Adjust next = adjusts[(int)framing];
        if (value.Type == JTokenType.Null)
            next = Adjust.Default;
        else if (value is not JObject o || !TryMerge(o, ref next))
            return SocketManager.EConfigResult.Invalid;
        adjusts[(int)framing] = next;
        adjustRequested = true;
        FileIOManager.SetCameraAdjust(framing.ToString(), next.ToJson());
        return SocketManager.EConfigResult.Applied;
    }

    private static SocketManager.EConfigResult Missing(string key)
    {
        Debug.LogWarning($"[설정] Main Camera에 BroadcastCamera가 없어 {key}를 처리하지 못합니다. MainScene의 Main Camera에 BroadcastCamera를 붙이세요.");
        return SocketManager.EConfigResult.Invalid;
    }

    // k16∼k18·k20
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void RegisterConfigKeys()
    {
        SocketManager.RegisterConfigKey("camera_frame", value =>
        {
            if (!instance)
                return Missing("camera_frame");
            return instance.TrySetFraming(SocketManager.AsString(value)) ? SocketManager.EConfigResult.Handled : SocketManager.EConfigResult.Invalid;
        }, () => instance ? (JToken)instance.framing.ToString() : null, order: SocketManager.CameraFrameConfigOrder);
        SocketManager.RegisterConfigKey("camera_adjust",
            value => instance ? instance.SetAdjust(value) : Missing("camera_adjust"),
            () => instance ? instance.adjusts[(int)instance.framing].ToJson() : null,
            order: SocketManager.CameraAdjustConfigOrder);
    }

    // k22
    [ContextMenu("구도: 전신")]
    private void TestFull() => Test(EFraming.full);

    [ContextMenu("구도: 상반신")]
    private void TestBust() => Test(EFraming.bust);

    [ContextMenu("구도: 얼굴")]
    private void TestFace() => Test(EFraming.face);

    private void Test(EFraming target)
    {
        if (Application.isPlaying)
            framing = target;
    }
}
