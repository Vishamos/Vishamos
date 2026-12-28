using System;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.Rendering;

// 함께 바뀌는 묶음. 묶음마다 연출을 따로 한다(명세 15 x9a·x11)
public enum ETransitionPart { space, character, placed, front, leftHand, rightHand }

// 연출을 고르는 종류(명세 15 x7∼x10)
public enum ETransitionKind { space, character, @object, weapon }

// 공간·캐릭터·오브젝트·무기가 바뀔 때 보이는 모습을 이어 준다(명세 15). 상태는 바꾸는 쪽이 바로 바꾸고 여기서는 화면만 다룬다(x2).
// 바꾸는 쪽은 바꾸기 직전에 Begin, 직후에 End를 부른다. 이 컴포넌트가 없으면 아무 일도 하지 않는다(x22d).
// 배치: MainManager 프리팹의 자식 오브젝트. 방송 화면에는 바뀌는 동안만 보이고, 끄려면 transition 키나 인스펙터에서 none을 고른다(x23d)
[DefaultExecutionOrder(1000)] // 자세·빔·전면부 위치를 정하는 모든 LateUpdate보다 뒤
public class TransitionManager : SingletonMonoBehaviour<TransitionManager>
{
    private const float MaxStep = 1f / 30f; // x22b
    private const float MoveEpsilon = 1e-4f;
    private const float TurnEpsilon = 0.05f;

    [Serializable]
    private class Style
    {
        [Tooltip("공용 none·fade·dissolve 또는 그 종류의 전용(space iris, character scan, object pop, weapon flash). 저장된 transition 값이 있으면 그것이 먼저")]
        public ETransitionEffect effect;
        [Tooltip("시간(초)")]
        [Min(0.05f)] public float duration;
        [Tooltip("연출이 그리는 빛의 색")]
        [ColorUsage(false, true)] public Color glowColor = new Color(3f, 0.8f, 0.3f);

        public Style(ETransitionEffect effect, float duration)
        {
            this.effect = effect;
            this.duration = duration;
        }
    }

    [Tooltip("Assets/Shaders/Transition.shader. 비면 연출 없이 바로 바뀐다")]
    [SerializeField] private Shader shader;
    [SerializeField] private Style space = new Style(ETransitionEffect.fade, 0.8f);
    [SerializeField] private Style character = new Style(ETransitionEffect.scan, 0.7f);
    [SerializeField] private Style objects = new Style(ETransitionEffect.pop, 0.35f);
    [SerializeField] private Style weapon = new Style(ETransitionEffect.flash, 0.35f);
    [Tooltip("켠 뒤 이 시간(초) 안에 바뀐 것은 연출하지 않는다")]
    [SerializeField, Min(0f)] private float startQuiet = 1f;
    [Tooltip("새 그림을 읽는 동안 옛 모습으로 기다리는 최대 시간(초)")]
    [SerializeField, Min(0f)] private float maxWait = 1f;

    private class Part
    {
        public TransitionLayer layer;
        public ETransitionKind kind;
        public int depth; // Begin이 겹친 수. 가장 바깥 것만 쓴다
        public bool armed; // Begin에서 옛 모습을 잡아 두었고 End를 기다림
        public readonly List<GameObject> before = new List<GameObject>();
        public Vector3 beforePosition;
        public Quaternion beforeRotation;
        public Vector3 oldPosition; // 옛 그림을 찍은 자리

        public bool running;
        public bool began; // 옛 그림을 한 프레임이라도 그렸다
        public float time;
        public float waited;
        public Func<bool> loading;
        public Matrix4x4 view;
        public Matrix4x4 projection;
        public int width;
        public int height;

        public GameObject held; // 손 묶음: 지금 든 무기와 마지막으로 화면에 나온 자세
        public Vector3 heldPosition;
        public Quaternion heldRotation;

        public bool ShowsNew => running && time > 0f;
    }

    private struct Hidden
    {
        public Renderer renderer;
        public ShadowCastingMode shadow;
    }

    private static readonly int KindCount = Enum.GetValues(typeof(ETransitionKind)).Length;

    private readonly ETransitionEffect[] effects = new ETransitionEffect[KindCount];
    private readonly List<Hidden> hidden = new List<Hidden>();
    private readonly List<GameObject> single = new List<GameObject>(1);
    private Part[] parts;
    private Mesh mesh;
    private Camera view;
    private float alive;
    private bool warned;

    protected override void OnAwake()
    {
        for (int i = 0; i < KindCount; i++)
        {
            var kind = (ETransitionKind)i;
            effects[i] = StyleOf(kind).effect;
            if (!IsAllowed(kind, effects[i]))
            {
                Debug.LogWarning($"[전환] {kind}에는 {effects[i]}를 쓸 수 없어 연출하지 않습니다. TransitionManager 인스펙터의 effect를 고치세요.");
                effects[i] = ETransitionEffect.none;
            }
        }
    }

    protected override void OnStart() => LoadSaved();

    private void OnEnable()
    {
        RenderPipelineManager.beginContextRendering += OnBeginRendering;
        RenderPipelineManager.endContextRendering += OnEndRendering;
    }

    private void OnDisable()
    {
        RenderPipelineManager.beginContextRendering -= OnBeginRendering;
        RenderPipelineManager.endContextRendering -= OnEndRendering;
        FinishAll();
    }

    private void OnDestroy()
    {
        if (parts != null)
            foreach (Part p in parts)
                p.layer.Dispose();
        if (mesh)
            Destroy(mesh);
    }

    private Style StyleOf(ETransitionKind kind) => kind switch
    {
        ETransitionKind.space => space,
        ETransitionKind.character => character,
        ETransitionKind.@object => objects,
        _ => weapon,
    };

    private static ETransitionKind KindOf(ETransitionPart part) => part switch
    {
        ETransitionPart.space => ETransitionKind.space,
        ETransitionPart.character => ETransitionKind.character,
        ETransitionPart.placed => ETransitionKind.@object,
        ETransitionPart.front => ETransitionKind.@object,
        _ => ETransitionKind.weapon,
    };

    // 명세 15 x14∼x20
    private static bool IsAllowed(ETransitionKind kind, ETransitionEffect effect) => effect switch
    {
        ETransitionEffect.iris => kind == ETransitionKind.space,
        ETransitionEffect.scan => kind == ETransitionKind.character,
        ETransitionEffect.pop => kind == ETransitionKind.@object,
        ETransitionEffect.flash => kind == ETransitionKind.weapon,
        _ => true,
    };

    // 바꾸기 직전에 부른다. 겹쳐 불러도 되고, 부른 만큼 End나 EndMove를 부른다
    public static void Begin(ETransitionPart part, GameObject target) => Begin(part, target, KindOf(part));

    // 주무기의 Controller가 바뀔 때처럼 캐릭터 전체에 다른 종류의 연출을 쓴다(x10)
    public static void Begin(ETransitionPart part, GameObject target, ETransitionKind kind)
    {
        if (!Instance)
            return;
        Instance.single.Clear();
        if (target)
            Instance.single.Add(target);
        Instance.BeginPart(part, Instance.single, kind);
    }

    public static void Begin(ETransitionPart part, List<GameObject> targets)
    {
        if (Instance)
            Instance.BeginPart(part, targets, KindOf(part));
    }

    // 바꾼 직후에 부른다. loading이 true인 동안은 옛 모습으로 기다린다(x22a)
    public static void End(ETransitionPart part, GameObject target, Func<bool> loading = null)
    {
        if (!Instance)
            return;
        Instance.single.Clear();
        if (target)
            Instance.single.Add(target);
        Instance.EndPart(part, Instance.single, loading);
    }

    public static void End(ETransitionPart part, List<GameObject> targets, Func<bool> loading = null)
    {
        if (Instance)
            Instance.EndPart(part, targets, loading);
    }

    // 자리나 방향만 바꾸는 쪽이 End 대신 부른다. 그대로면 연출하지 않는다(x8a)
    public static void EndMove(ETransitionPart part, GameObject target)
    {
        if (!Instance)
            return;
        if (!Instance.TryDropUnmoved(part, target))
            End(part, target);
    }

    private void BeginPart(ETransitionPart part, List<GameObject> targets, ETransitionKind kind)
    {
        RestoreHidden();
        if (!Prepare())
            return;
        Part p = parts[(int)part];
        if (++p.depth > 1)
            return;
        p.armed = false;
        p.before.Clear();
        if (alive < startQuiet || effects[(int)kind] == ETransitionEffect.none || IsCovered(part))
            return;
        try
        {
            // 새 모습이 아직 화면에 나오지 않았으면 보이던 것은 옛 그림 그대로다
            bool keep = p.running && !p.ShowsNew && (IsWhole(part) || targets.TrueForAll(p.layer.Targets.Contains));
            if (!keep)
            {
                Finish(p);
                p.kind = kind;
                CaptureOld(p, targets);
                if (targets.Count == 1)
                    p.oldPosition = targets[0].transform.position;
            }
            p.before.AddRange(targets);
            if (targets.Count == 1)
                targets[0].transform.GetPositionAndRotation(out p.beforePosition, out p.beforeRotation);
            p.armed = true;
        }
        catch (Exception e)
        {
            Fail(e);
        }
    }

    // 명세 07 4.5k의 입력으로 바꾸면 트래킹을 덮기 전 자세라, 손의 무기는 마지막으로 화면에 나온 자세로 찍는다
    private void CaptureOld(Part p, List<GameObject> targets)
    {
        p.view = view.worldToCameraMatrix;
        p.projection = view.projectionMatrix;
        p.width = view.pixelWidth;
        p.height = view.pixelHeight;
        if (targets.Count != 1 || !p.held || targets[0] != p.held)
        {
            p.layer.CaptureOld(view, targets);
            return;
        }
        Transform t = p.held.transform;
        t.GetPositionAndRotation(out Vector3 position, out Quaternion rotation);
        t.SetPositionAndRotation(p.heldPosition, p.heldRotation);
        try
        {
            p.layer.CaptureOld(view, targets);
        }
        finally
        {
            t.SetPositionAndRotation(position, rotation);
        }
    }

    private void EndPart(ETransitionPart part, List<GameObject> targets, Func<bool> loading)
    {
        if (parts == null)
            return;
        Part p = parts[(int)part];
        if (IsHand(part))
        {
            p.held = targets.Count > 0 ? targets[0] : null;
            if (p.held)
                p.held.transform.GetPositionAndRotation(out p.heldPosition, out p.heldRotation);
        }
        if (p.depth == 0 || --p.depth > 0)
            return;
        if (part == ETransitionPart.space)
            Finish(parts[(int)ETransitionPart.placed]);
        if (!p.armed)
            return;
        p.armed = false;
        if (part == ETransitionPart.character)
        {
            Finish(parts[(int)ETransitionPart.leftHand]);
            Finish(parts[(int)ETransitionPart.rightHand]);
        }

        List<GameObject> shown = p.layer.Targets;
        foreach (GameObject go in p.before)
            shown.Remove(go);
        if (IsWhole(part))
            shown.Clear();
        shown.AddRange(targets);
        p.layer.Split = part == ETransitionPart.character && targets.Count == 1
            && (targets[0].transform.position - p.oldPosition).sqrMagnitude > MoveEpsilon * MoveEpsilon;
        Func<bool> previous = p.running && !IsWhole(part) ? p.loading : null;
        p.loading = previous == null ? loading : loading == null ? previous : () => previous() || loading();
        if (!p.layer.HasOld && !p.layer.ScanNew(view) && p.loading == null) // x12
        {
            Finish(p);
            return;
        }
        if (p.running)
            return;
        p.running = true;
        p.began = false;
        p.time = 0f;
        p.waited = 0f;
        if (part == ETransitionPart.space)
            p.layer.Center = CharacterCenter();
    }

    private bool TryDropUnmoved(ETransitionPart part, GameObject target)
    {
        if (parts == null)
            return true;
        Part p = parts[(int)part];
        if (p.depth != 1 || !p.armed || !target || p.before.Count != 1 || p.before[0] != target)
            return false;
        target.transform.GetPositionAndRotation(out Vector3 position, out Quaternion rotation);
        if ((position - p.beforePosition).sqrMagnitude > MoveEpsilon * MoveEpsilon || Quaternion.Angle(rotation, p.beforeRotation) > TurnEpsilon)
            return false;
        p.depth = 0;
        p.armed = false;
        if (!p.running)
            Finish(p);
        return true;
    }

    private static bool IsHand(ETransitionPart part) => part == ETransitionPart.leftHand || part == ETransitionPart.rightHand;

    // 한 번에 통째로 바뀌는 묶음. 나머지(오브젝트)는 목록의 일부만 바뀔 수 있다
    private static bool IsWhole(ETransitionPart part) => part != ETransitionPart.placed && part != ETransitionPart.front;

    // 명세 15 x11: 더 큰 것이 바뀌는 중이면 그 새 모습에 이미 들어 있다
    private bool IsCovered(ETransitionPart part)
    {
        if (IsHand(part))
            return IsChanging(ETransitionPart.character);
        return part == ETransitionPart.placed && IsChanging(ETransitionPart.space);
    }

    private bool IsChanging(ETransitionPart part) => parts[(int)part].depth > 0 || parts[(int)part].running;

    private static Vector2 CharacterCenter()
    {
        var center = new Vector2(0.5f, 0.5f);
        GameObject character = CharacterManager.CurrentObject;
        Animator animator = character ? character.GetComponent<Animator>() : null;
        Transform hips = animator && animator.isHuman ? animator.GetBoneTransform(HumanBodyBones.Hips) : null;
        if (!hips)
            return center;
        Vector3 p = Instance.view.WorldToViewportPoint(hips.position);
        return p.z > 0f ? new Vector2(Mathf.Clamp01(p.x), Mathf.Clamp01(p.y)) : center;
    }

    // 셰이더·카메라가 없으면 false. 연출 없이 바로 바뀐다(x22d)
    private bool Prepare()
    {
        if (!isActiveAndEnabled)
            return false;
        if (!view)
            view = Camera.main;
        if (!shader || !shader.isSupported || !view)
        {
            Warn(!shader ? "shader 칸이 비어" : !view ? "MainCamera가 없어" : "셰이더를 쓸 수 없어");
            return false;
        }
        if (parts != null)
            return true;

        mesh = new Mesh { name = "TransitionQuad" };
        mesh.vertices = new[] { new Vector3(-0.5f, -0.5f, 0f), new Vector3(0.5f, -0.5f, 0f), new Vector3(-0.5f, 0.5f, 0f), new Vector3(0.5f, 0.5f, 0f) };
        mesh.uv = new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f) };
        mesh.triangles = new[] { 0, 2, 1, 2, 3, 1 };
        var capture = new TransitionCapture(transform);
        var created = new Part[Enum.GetValues(typeof(ETransitionPart)).Length];
        for (int i = 0; i < created.Length; i++)
            created[i] = new Part { layer = new TransitionLayer((ETransitionPart)i, capture, shader, mesh, transform) };
        parts = created;
        return true;
    }

    private void Warn(string reason)
    {
        if (warned)
            return;
        warned = true;
        Debug.LogWarning($"[전환] {reason} 연출 없이 바로 바뀝니다. MainManager 프리팹의 TransitionManager를 확인하세요.");
    }

    private void Fail(Exception e)
    {
        FinishAll();
        Warn($"오류({e.GetType().Name}: {e.Message})가 나서");
    }

    private void Finish(Part p)
    {
        p.running = false;
        p.armed = false;
        p.loading = null;
        p.time = 0f;
        p.layer.Clear();
    }

    private void FinishAll()
    {
        RestoreHidden();
        if (parts == null)
            return;
        foreach (Part p in parts)
            Finish(p);
    }

    private void LateUpdate()
    {
        RestoreHidden();
        if (alive < startQuiet)
            alive += Mathf.Min(Time.unscaledDeltaTime, MaxStep);
        if (parts == null)
            return;
        foreach (Part p in parts)
        {
            p.depth = 0; // 바꾸다가 예외가 나 End를 부르지 못한 것
            if (p.armed)
                Finish(p);
            if (p.held)
                p.held.transform.GetPositionAndRotation(out p.heldPosition, out p.heldRotation);
            if (!p.running)
                continue;
            try
            {
                Step(p);
            }
            catch (Exception e)
            {
                Fail(e);
            }
        }
    }

    private void Step(Part p)
    {
        if (IsStale(p))
        {
            Finish(p);
            return;
        }
        if (p.loading != null && p.waited < maxWait && p.loading())
            p.waited += Time.unscaledDeltaTime;
        else
        {
            p.loading = null;
            if (p.began)
                p.time += Mathf.Min(Time.unscaledDeltaTime, MaxStep);
        }
        p.began = true;

        Style style = StyleOf(p.kind);
        float progress = p.time / Mathf.Max(style.duration, 0.05f);
        if (progress >= 1f)
        {
            Finish(p);
            return;
        }
        if (p.layer.ScanNew(view) && progress > 0f)
            p.layer.CaptureNew(view);
        p.layer.Draw(view, effects[(int)p.kind], progress, style.glowColor);
    }

    // 명세 15 x22c
    private bool IsStale(Part p)
    {
        if (!view || !view.isActiveAndEnabled || view.pixelWidth != p.width || view.pixelHeight != p.height
            || view.worldToCameraMatrix != p.view || view.projectionMatrix != p.projection || p.layer.AnchorLost)
            return true;
        List<GameObject> targets = p.layer.Targets;
        if (targets.Count == 0)
            return false;
        for (int i = targets.Count - 1; i >= 0; i--)
            if (!targets[i])
                targets.RemoveAt(i);
        return targets.Count == 0;
    }

    // 새것의 실제 렌더러는 방송 카메라가 그리는 동안만 숨기고, 그때만 연출 그림을 켠다. 그림자는 남긴다(x5)
    private void OnBeginRendering(ScriptableRenderContext context, List<Camera> cameras)
    {
        if (parts == null || !view || !cameras.Contains(view))
            return;
        RestoreHidden();
        foreach (Part p in parts)
        {
            if (!p.running || !p.layer.IsDrawn)
                continue;
            foreach (Renderer r in p.layer.Renderers)
            {
                if (!r)
                    continue;
                hidden.Add(new Hidden { renderer = r, shadow = r.shadowCastingMode });
                if (r.shadowCastingMode == ShadowCastingMode.Off)
                    r.forceRenderingOff = true;
                else
                    r.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
            }
            p.layer.Surface.enabled = true;
        }
    }

    private void OnEndRendering(ScriptableRenderContext context, List<Camera> cameras)
    {
        if (view && cameras.Contains(view))
            RestoreHidden();
    }

    private void RestoreHidden()
    {
        foreach (Hidden h in hidden)
            if (h.renderer)
            {
                h.renderer.forceRenderingOff = false;
                h.renderer.shadowCastingMode = h.shadow;
            }
        hidden.Clear();
        if (parts != null)
            foreach (Part p in parts)
                if (p.layer.Surface)
                    p.layer.Surface.enabled = false;
    }

    private static bool TryParse(ETransitionKind kind, JToken value, out ETransitionEffect effect)
    {
        effect = ETransitionEffect.none;
        string id = SocketManager.AsString(value);
        for (var e = ETransitionEffect.none; e <= ETransitionEffect.flash; e++)
            if (e.ToString() == id)
            {
                effect = e;
                return IsAllowed(kind, e);
            }
        return false;
    }

    // 명세 15 x23b: 없는 종류는 인스펙터 기본값
    private void LoadSaved()
    {
        JToken saved = FileIOManager.Transition;
        if (saved == null)
            return;
        bool valid = saved is JObject;
        if (saved is JObject o)
            foreach (JProperty p in o.Properties())
            {
                if (TryParseKind(p.Name, out ETransitionKind kind) && TryParse(kind, p.Value, out ETransitionEffect effect))
                    effects[(int)kind] = effect;
                else
                    valid = false;
            }
        if (!valid)
            Debug.LogWarning("[전환] 저장된 transition에 틀린 값이 있어 그 종류는 인스펙터 기본값을 씁니다.");
    }

    private static bool TryParseKind(string name, out ETransitionKind kind)
    {
        for (kind = 0; (int)kind < KindCount; kind++)
            if (kind.ToString() == name)
                return true;
        return false;
    }

    // 명세 15 x23: 하나라도 틀리면 아무것도 바꾸지 않는다
    private bool TryApply(JToken value)
    {
        if (value is not JObject o)
            return false;
        var parsed = new List<(ETransitionKind kind, ETransitionEffect effect)>();
        foreach (JProperty p in o.Properties())
        {
            if (!TryParseKind(p.Name, out ETransitionKind kind) || !TryParse(kind, p.Value, out ETransitionEffect effect))
                return false;
            parsed.Add((kind, effect));
        }
        JObject saved = FileIOManager.Transition as JObject ?? new JObject();
        foreach (var (kind, effect) in parsed)
        {
            effects[(int)kind] = effect;
            saved[kind.ToString()] = effect.ToString();
        }
        FileIOManager.Transition = saved;
        return true;
    }

    private JObject ToJson()
    {
        var o = new JObject();
        for (int i = 0; i < KindCount; i++)
            o[((ETransitionKind)i).ToString()] = effects[i].ToString();
        return o;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void RegisterConfigKeys()
    {
        SocketManager.RegisterConfigKey("transition", value =>
        {
            if (!Instance)
                return CharacterManager.NoManager(nameof(TransitionManager), "transition");
            return Instance.TryApply(value) ? SocketManager.EConfigResult.Applied : SocketManager.EConfigResult.Invalid;
        }, () => Instance ? Instance.ToJson() : null, order: SocketManager.TransitionConfigOrder);
    }
}
