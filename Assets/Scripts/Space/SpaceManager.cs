using System;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.Rendering;

// 컨트롤러 키 space·space_pose로 공간(배경)을 켜고 끄고, 캐릭터 위치를 공간 기준점에 맞춘다. 명세 09 s5∼s9·s5a·s11·s15·s16·f10·f12a·o1∼o11·i6∼i10, 01 §3.6r·3.6u.
// 배치: 씬에 하나. 방송 화면에 아무것도 띄우지 않는다(안전 규칙 1).
public class SpaceManager : SingletonMonoBehaviour<SpaceManager>
{
    private struct Pose
    {
        public float x, y, z, yaw;

        public JObject ToJson() => new JObject { ["x"] = x, ["y"] = y, ["z"] = z, ["yaw"] = yaw };
    }

    // 명세 09 s17a: 공간 조명을 쓰기 직전의 씬 값
    private struct SceneLighting
    {
        public Light sun;
        public Color color;
        public float intensity;
        public Quaternion rotation;
        public AmbientMode ambientMode;
        public Color ambientLight;
        public SphericalHarmonicsL2 ambientProbe;

        public static SceneLighting Read(Light sun)
        {
            return new SceneLighting
            {
                sun = sun,
                color = sun ? sun.color : default,
                intensity = sun ? sun.intensity : 0f,
                rotation = sun ? sun.transform.rotation : Quaternion.identity,
                ambientMode = RenderSettings.ambientMode,
                ambientLight = RenderSettings.ambientLight,
                ambientProbe = RenderSettings.ambientProbe,
            };
        }

        public void Apply()
        {
            if (sun)
            {
                sun.color = color;
                sun.intensity = intensity;
                sun.transform.rotation = rotation;
            }
            RenderSettings.ambientMode = ambientMode;
            RenderSettings.ambientLight = ambientLight;
            // Flat로 바꾸면 스카이박스에서 구운 환경광이 덮이므로 따로 되돌린다
            RenderSettings.ambientProbe = ambientProbe;
        }
    }

    [Tooltip("공간과 배치 오브젝트 목록 에셋. id가 비거나 겹치는 항목, 프리팹이 빈 오브젝트는 목록에서 빠진다")]
    [SerializeField] private SpaceCatalog catalog;
    [Tooltip("처음 켤 공간 id. 저장된 마지막 공간이 있으면 그것이 먼저. 비면 목록 첫 항목")]
    [SerializeField] private string startSpace;
    [Tooltip("공간 루트에 SpaceRoot·characterPoint가 없을 때 쓰는 캐릭터 기준점(SpaceManager/CharacterPoint)")]
    [SerializeField] private Transform defaultCharacterPoint;

    [Tooltip("공간 하나에 배치할 수 있는 오브젝트 수의 상한")]
    [SerializeField] private int maxObjectsPerSpace = 32;

    [Tooltip("화면 전면부 오브젝트 수의 상한(명세 14 v6)")]
    [SerializeField] private int maxFrontObjects = 16;
    [Tooltip("전면부 오브젝트를 두는 카메라 앞 거리(m). 카메라 near보다 0.1m 넘게 크게 둔다(명세 14 v7)")]
    [SerializeField] private float frontDistance = 0.5f;

    [Tooltip("컨트롤러로 캐릭터 위치·회전을 조정할 때 따라가는 시간(초). 크면 부드럽고 늦다. 0이면 바로 옮긴다")]
    [SerializeField] [Min(0f)] private float poseSmoothTime = 0.15f;

    private SpaceCatalog.Entry[] presets = new SpaceCatalog.Entry[0];
    private SpaceCatalog.Entry[] objectPresets = new SpaceCatalog.Entry[0];
    private bool initialized;
    private int current = -1;
    private Pose currentPose; // 저장·답에 쓰는 목표 값
    private Pose shownPose;   // 화면에 적용한 값(s8b)
    private Vector3 poseVelocity;
    private float yawVelocity;
    private bool poseMoving;
    private int spaceKeyFrame = -1;
    private GameObject currentInstance;
    private SpaceFaceSet faces;
    private SpaceObjectSet objects;
    private FrontObjectSet frontObjects;
    private ISpaceInteraction activeInteraction;
    private SceneLighting sceneLighting;
    private bool lightingApplied;

    protected override void OnStart()
    {
        Init();
    }

    // 시작 공간만 만든다(s5). 캐릭터 생성이 먼저 와도 쓸 수 있게 처음 부를 때 한 번만 한다
    private void Init()
    {
        if (initialized)
            return;
        initialized = true;

        if (!catalog)
        {
            Debug.LogWarning("[공간] 목록 에셋이 없어 공간·오브젝트 없이 동작합니다. SpaceManager 인스펙터 catalog에 SpaceCatalog를 넣으세요.");
            return;
        }
        presets = catalog.Spaces;
        objectPresets = catalog.Objects;

        var skipped = new List<string>();
        for (int i = 0; i < presets.Length; i++)
            if (!IsValid(i))
                skipped.Add(presets[i].Id);
        if (skipped.Count > 0)
            Debug.LogWarning($"[공간] id가 비었거나 겹친 항목을 목록에서 뺍니다: {string.Join(", ", skipped.ConvertAll(s => string.IsNullOrEmpty(s) ? "(빈 id)" : s))}. SpaceCatalog의 spaces를 고치세요.");

        var skippedObjects = new List<string>();
        for (int i = 0; i < objectPresets.Length; i++)
            if (!IsObjectValid(i))
                skippedObjects.Add(objectPresets[i].Id);
        if (skippedObjects.Count > 0)
            Debug.LogWarning($"[공간] 프리팹·id가 비었거나 겹친 오브젝트를 목록에서 뺍니다: {string.Join(", ", skippedObjects.ConvertAll(s => string.IsNullOrEmpty(s) ? "(빈 id)" : s))}. SpaceCatalog의 objects를 고치세요.");
        for (int i = 0; i < objectPresets.Length; i++)
            if (IsObjectValid(i))
            {
                SpaceInteractions.Collect(objectPresets[i].Prefab, out bool interactionSkipped);
                if (interactionSkipped)
                    Debug.LogWarning($"[공간] 오브젝트 {objectPresets[i].Id}: id가 비었거나 겹친 상호작용을 뺍니다. 프리팹의 상호작용 컴포넌트를 고치세요.");
            }

        // 전면부는 공간이 하나도 없어도 쓴다(명세 14 v2)
        if (Camera.main)
            frontObjects = new FrontObjectSet(Camera.main, FindObjectPreset, maxFrontObjects, frontDistance);
        else
            Debug.LogWarning("[전면부] MainCamera가 없어 전면부 오브젝트 없이 동작합니다.");

        int index = -1;
        string saved = FileIOManager.LastSpace;
        if (!string.IsNullOrEmpty(saved))
        {
            index = IndexOf(saved);
            if (index < 0)
                Debug.LogWarning($"[공간] 저장된 공간 {saved}가 목록에 없음");
        }
        if (index < 0 && !string.IsNullOrEmpty(startSpace))
        {
            index = IndexOf(startSpace);
            if (index < 0)
                Debug.LogWarning("[공간] startSpace가 목록에 없어 첫 항목을 씁니다.");
        }
        if (index < 0)
            index = FirstValid();
        if (index < 0)
        {
            Debug.LogWarning("[공간] 사용할 수 있는 공간이 목록에 없습니다. SpaceCatalog의 spaces에 공간을 넣으세요.");
            return;
        }
        Activate(index);
    }

    private void Update()
    {
        if (poseMoving)
            MovePose();
    }

    private void LateUpdate()
    {
        frontObjects?.Refresh();
    }

    // 명세 09 s8b
    private void MovePose()
    {
        var target = new Vector3(currentPose.x, currentPose.y, currentPose.z);
        Vector3 position = Vector3.SmoothDamp(new Vector3(shownPose.x, shownPose.y, shownPose.z), target, ref poseVelocity, poseSmoothTime);
        float yaw = Mathf.SmoothDampAngle(shownPose.yaw, currentPose.yaw, ref yawVelocity, poseSmoothTime);
        if ((position - target).sqrMagnitude < 1e-8f && Mathf.Abs(Mathf.DeltaAngle(yaw, currentPose.yaw)) < 0.01f
            && poseVelocity.sqrMagnitude < 1e-6f && Mathf.Abs(yawVelocity) < 0.1f)
            SnapPose();
        else
            shownPose = new Pose { x = position.x, y = position.y, z = position.z, yaw = yaw };
        CharacterManager.PlaceCurrent();
    }

    private void SnapPose()
    {
        shownPose = currentPose;
        poseVelocity = Vector3.zero;
        yawVelocity = 0f;
        poseMoving = false;
    }

    // 방송 카메라가 SpaceManager의 LateUpdate 뒤에 화각을 바꿨을 때(17 k14b)
    public static void RefreshFrontObjects()
    {
        if (Instance)
            Instance.frontObjects?.Refresh();
    }

    private bool IsValid(int i)
    {
        SpaceCatalog.Entry e = presets[i];
        if (string.IsNullOrEmpty(e.Id))
            return false;
        for (int k = 0; k < i; k++)
            if (presets[k].Id == e.Id)
                return false;
        return true;
    }

    private bool IsObjectValid(int i)
    {
        SpaceCatalog.Entry e = objectPresets[i];
        if (!e.Prefab || string.IsNullOrEmpty(e.Id))
            return false;
        for (int k = 0; k < i; k++)
            if (objectPresets[k].Id == e.Id)
                return false;
        return true;
    }

    private SpaceCatalog.Entry FindObjectPreset(string id)
    {
        for (int i = 0; i < objectPresets.Length; i++)
            if (IsObjectValid(i) && objectPresets[i].Id == id)
                return objectPresets[i];
        return null;
    }

    private int IndexOf(string id)
    {
        for (int i = 0; i < presets.Length; i++)
            if (IsValid(i) && presets[i].Id == id)
                return i;
        return -1;
    }

    private int FirstValid()
    {
        for (int i = 0; i < presets.Length; i++)
            if (IsValid(i))
                return i;
        return -1;
    }

    // 명세 09 s6: 지금 공간을 끄고 없앤 뒤 새 프리팹을 자식으로 만든다(Destroy는 프레임 끝이라 먼저 끈다)
    private void Activate(int index)
    {
        Release("공간이 바뀌어");
        faces?.Dispose();
        faces = null;
        objects?.Dispose();
        objects = null;
        if (currentInstance)
        {
            currentInstance.SetActive(false);
            Destroy(currentInstance);
            currentInstance = null;
        }
        current = index;
        SpaceCatalog.Entry preset = presets[current];
        if (preset.Prefab)
        {
            SpaceRoot sr = preset.Prefab.GetComponent<SpaceRoot>();
            if (sr)
            {
                sr.WarnFaces(preset.Id);
                sr.WarnInteractables(preset.Id);
            }
            currentInstance = Instantiate(preset.Prefab, transform, false);
            SpaceRoot instanceRoot = currentInstance.GetComponent<SpaceRoot>();
            if (instanceRoot && instanceRoot.UsableFaces().Count > 0)
                faces = new SpaceFaceSet(preset.Id, instanceRoot);
            objects = new SpaceObjectSet(preset.Id, currentInstance.transform, FindObjectPreset, maxObjectsPerSpace, OnObjectHiding);
        }
        ApplyLighting(preset.Id);
        currentPose = LoadPose(preset.Id);
        SnapPose();
    }

    // 명세 09 s17·s17a
    private void ApplyLighting(string spaceId)
    {
        SpaceRoot root = currentInstance ? currentInstance.GetComponent<SpaceRoot>() : null;
        if (!root || !root.SpaceLighting.Enabled)
        {
            RestoreLighting();
            return;
        }

        if (!lightingApplied)
        {
            sceneLighting = SceneLighting.Read(RenderSettings.sun);
            lightingApplied = true;
        }

        SpaceRoot.Lighting lighting = root.SpaceLighting;
        if (sceneLighting.sun)
        {
            sceneLighting.sun.color = lighting.Color;
            sceneLighting.sun.intensity = lighting.Intensity;
            sceneLighting.sun.transform.rotation = lighting.Rotation;
        }
        else
            Debug.LogWarning($"[공간] {spaceId}: 씬의 메인 조명을 찾지 못해 환경광만 바꿉니다. Lighting 창 Environment의 Sun Source에 Directional Light를 넣으세요.");
        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = lighting.AmbientColor;
    }

    private void RestoreLighting()
    {
        if (!lightingApplied)
            return;
        lightingApplied = false;
        sceneLighting.Apply();
    }

    // 명세 16 ph14: 공간 조명을 쓰기 전 조명으로 그리고 바로 되돌린다
    public static void RenderWithSceneLighting(Camera camera)
    {
        if (!Instance || !Instance.lightingApplied)
        {
            camera.Render();
            return;
        }
        SceneLighting spaceLighting = SceneLighting.Read(Instance.sceneLighting.sun);
        try
        {
            Instance.sceneLighting.Apply();
            camera.Render();
        }
        finally
        {
            spaceLighting.Apply();
        }
    }

    // 저장값이 없으면 0, 형식이 틀리면 그 공간 값만 버리고 warn(s15)
    private Pose LoadPose(string id)
    {
        JToken saved = FileIOManager.GetSpacePose(id);
        if (saved == null)
            return default;
        if (TryParsePose(saved, out Pose pose))
            return pose;
        Debug.LogWarning($"[공간] {id} 저장된 위치를 읽지 못함");
        return default;
    }

    private static bool TryParsePose(JToken value, out Pose pose)
    {
        pose = default;
        if (value is not JObject o)
            return false;
        if (!TryNumber(o["x"], out pose.x) || !TryNumber(o["y"], out pose.y)
            || !TryNumber(o["z"], out pose.z) || !TryNumber(o["yaw"], out pose.yaw))
            return false;
        pose.yaw = Mathf.DeltaAngle(0f, pose.yaw);
        return true;
    }

    private static bool TryNumber(JToken t, out float v)
    {
        v = 0f;
        if (t == null || t.Type != JTokenType.Integer && t.Type != JTokenType.Float)
            return false;
        v = (float)t;
        return !float.IsNaN(v) && !float.IsInfinity(v);
    }

    // 지금 공간의 캐릭터 기준점. 없으면 null(호출하는 쪽이 옛 spawnPoint를 쓴다)
    private Transform CurrentPoint()
    {
        if (currentInstance)
        {
            SpaceRoot sr = currentInstance.GetComponent<SpaceRoot>();
            if (sr && sr.CharacterPoint)
                return sr.CharacterPoint;
        }
        return defaultCharacterPoint;
    }

    // 명세 09 s7: 기준점 위치 + 조정 위치(기준점 로컬), 회전 = 기준점 회전 × Y축 조정 각도
    public static bool TryGetCharacterPose(out Vector3 position, out Quaternion rotation)
    {
        position = default;
        rotation = Quaternion.identity;
        if (!Instance)
            return false;
        Instance.Init();
        Transform point = Instance.CurrentPoint();
        if (!point)
            return false;
        Pose p = Instance.shownPose;
        position = point.position + point.rotation * new Vector3(p.x, p.y, p.z);
        rotation = point.rotation * Quaternion.Euler(0f, p.yaw, 0f);
        return true;
    }

    public static GameObject CurrentObject => Instance ? Instance.currentInstance : null;

    private bool TrySwitch(string id, out bool changed)
    {
        changed = false;
        Init();
        int index = IndexOf(id);
        if (index < 0)
            return false;
        if (index == current)
            return true;
        TransitionManager.Begin(ETransitionPart.space, currentInstance);
        TransitionManager.Begin(ETransitionPart.character, CharacterManager.CurrentObject);
        Activate(index);
        FileIOManager.SetLastSpace(id);
        CharacterManager.PlaceCurrent();
        TransitionManager.EndMove(ETransitionPart.character, CharacterManager.CurrentObject);
        TransitionManager.End(ETransitionPart.space, currentInstance, () => faces != null && faces.IsLoading || objects != null && objects.IsLoading);
        changed = true;
        return true;
    }

    private void OnDestroy()
    {
        faces?.Dispose();
        faces = null;
        objects?.Dispose();
        objects = null;
    }

    private bool TrySetPose(JToken value)
    {
        Init();
        if (current < 0 || !TryParsePose(value, out Pose pose))
            return false;
        currentPose = pose;
        FileIOManager.SetSpacePose(presets[current].Id, pose.ToJson());
        // 공간 프리셋 적용은 space와 space_pose가 한 config.set에 온다(공간이 그대로여도 바로 옮긴다)
        if (poseSmoothTime > 0f && spaceKeyFrame != Time.frameCount)
        {
            poseMoving = true;
            return true;
        }
        SnapPose();
        CharacterManager.PlaceCurrent();
        return true;
    }

    // 명세 09 i9·i10: 거부하면 지금 상태를 그대로 둔다
    private bool TryInteract(JToken value)
    {
        Init();
        if (value.Type == JTokenType.Null)
        {
            Release(null);
            return true;
        }
        if (value is not JObject o)
            return false;
        string uid = SocketManager.AsString(o["uid"]);
        string action = SocketManager.AsString(o["action"]);
        HumanoidCharacter character = HumanoidCharacter.Current;
        if (string.IsNullOrEmpty(uid) || action == null || !character)
            return false;

        ISpaceInteraction target = SpaceInteractions.Find(FindInteractionObject(uid), action);
        if (target is not Behaviour { isActiveAndEnabled: true } || !target.Trigger(character))
            return false;
        if (activeInteraction != target)
            Release(null);
        activeInteraction = target.IsActive ? target : null;
        return true;
    }

    private GameObject FindInteractionObject(string uid)
    {
        if (uid[0] != '@')
            return objects?.FindObject(uid);
        SpaceRoot sr = currentInstance ? currentInstance.GetComponent<SpaceRoot>() : null;
        return sr ? sr.FindInteractable(uid.Substring(1)) : null;
    }

    // 명세 09 i14: 자동 해제면 reason을 로그로 남긴다
    private void Release(string reason)
    {
        ISpaceInteraction target = activeInteraction;
        activeInteraction = null;
        if (target is not Component component || !component)
            return;
        if (reason != null && target.IsActive)
            Debug.Log($"[공간] {reason} 상호작용 {target.Id}를 해제했습니다.");
        target.Release();
    }

    public static void ReleaseInteraction(string reason)
    {
        if (Instance)
            Instance.Release(reason);
    }

    private void OnObjectHiding(GameObject go)
    {
        if (activeInteraction is Component component && component && component.transform.IsChildOf(go.transform))
            Release("오브젝트가 꺼지거나 지워져");
    }

    // 명세 09 s11: 만들지 않은 공간도 프리팹 에셋의 SpaceRoot에서 면 id를 읽는다
    private JObject BuildSpaceList()
    {
        var list = new JArray();
        for (int i = 0; i < presets.Length; i++)
        {
            if (!IsValid(i))
                continue;
            var faces = new JArray();
            GameObject prefab = presets[i].Prefab;
            SpaceRoot sr = prefab ? prefab.GetComponent<SpaceRoot>() : null;
            if (sr)
                foreach (SpaceRoot.Face face in sr.UsableFaces())
                    faces.Add(face.Id);
            var interactables = new JArray();
            if (sr)
                foreach (SpaceRoot.Interactable item in sr.UsableInteractables(out _))
                    interactables.Add(new JObject { ["uid"] = "@" + item.Id, ["interactions"] = SpaceInteractions.ToJson(item.Target) });
            list.Add(new JObject { ["id"] = presets[i].Id, ["faces"] = faces, ["interactables"] = interactables });
        }
        return new JObject { ["spaces"] = list };
    }

    // 명세 09 o5: image = 그림을 받는 오브젝트인지
    private JObject BuildObjectList()
    {
        var list = new JArray();
        for (int i = 0; i < objectPresets.Length; i++)
            if (IsObjectValid(i))
                list.Add(new JObject
                {
                    ["id"] = objectPresets[i].Id,
                    ["image"] = SpaceObjectSet.CanImage(objectPresets[i].Prefab),
                    ["interactions"] = SpaceInteractions.ToJson(objectPresets[i].Prefab),
                });
        return new JObject { ["objects"] = list };
    }

    // 명세 09 f9: 요청마다 폴더를 다시 읽는다
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void RegisterImageListHandler()
    {
        SocketManager.RegisterMessageHandler("space_images.get", 41, _ =>
        {
            if (Instance)
                SocketManager.SendToController("space_images.get", new JObject { ["images"] = new JArray(SpaceImageStore.ListImages()) });
            return true;
        });
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void RegisterObjectListHandler()
    {
        SocketManager.RegisterMessageHandler("space_objects.get", 41, _ =>
        {
            if (Instance)
            {
                Instance.Init();
                SocketManager.SendToController("space_objects.get", Instance.BuildObjectList());
            }
            return true;
        });
    }

    // 명세 01 §3.6u: 41의 spaces.get에만 같은 type으로 답한다
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void RegisterMessageHandlers()
    {
        SocketManager.RegisterMessageHandler("spaces.get", 41, _ =>
        {
            if (Instance)
            {
                Instance.Init();
                SocketManager.SendToController("spaces.get", Instance.BuildSpaceList());
            }
            return true;
        });
    }

    // 명세 09 s9: character → game → 목록 → space → space_pose 순서(SocketManager 처리 순서 번호)
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void RegisterConfigKeys()
    {
        SocketManager.RegisterConfigKey("space", value =>
        {
            if (!Instance)
                return CharacterManager.NoManager(nameof(SpaceManager), "space");
            Instance.spaceKeyFrame = Time.frameCount;
            string id = SocketManager.AsString(value);
            if (id == null || !Instance.TrySwitch(id, out bool changed))
                return SocketManager.EConfigResult.Invalid;
            return changed ? SocketManager.EConfigResult.Applied : SocketManager.EConfigResult.Handled;
        }, () =>
        {
            if (!Instance)
                return null;
            Instance.Init();
            return Instance.current >= 0 ? (JToken)Instance.presets[Instance.current].Id : null;
        }, order: SocketManager.SpaceConfigOrder);
        SocketManager.RegisterConfigKey("space_faces", value =>
        {
            if (!Instance)
                return CharacterManager.NoManager(nameof(SpaceManager), "space_faces");
            Instance.Init();
            return Instance.faces != null && Instance.faces.TryApply(value) ? SocketManager.EConfigResult.Applied : SocketManager.EConfigResult.Invalid;
        }, () =>
        {
            if (!Instance)
                return null;
            Instance.Init();
            return Instance.faces?.ToJson();
        }, order: SocketManager.SpaceFacesConfigOrder);
        SocketManager.RegisterConfigKey("space_face_fit", value =>
        {
            if (!Instance)
                return CharacterManager.NoManager(nameof(SpaceManager), "space_face_fit");
            Instance.Init();
            string faceId = SocketManager.AsString(value);
            return faceId != null && Instance.faces != null && BroadcastCamera.RunInFullView(() => Instance.faces.TryFit(faceId)) ? SocketManager.EConfigResult.Applied : SocketManager.EConfigResult.Invalid;
        }, order: SocketManager.SpaceFaceFitConfigOrder);
        SocketManager.RegisterConfigKey("space_objects_set", value =>
        {
            if (!Instance)
                return CharacterManager.NoManager(nameof(SpaceManager), "space_objects_set");
            Instance.Init();
            return Instance.objects != null && Instance.objects.TrySet(value) ? SocketManager.EConfigResult.Applied : SocketManager.EConfigResult.Invalid;
        }, order: SocketManager.SpaceObjectsSetConfigOrder);
        SocketManager.RegisterConfigKey("space_object_add", value =>
        {
            if (!Instance)
                return CharacterManager.NoManager(nameof(SpaceManager), "space_object_add");
            Instance.Init();
            string presetId = SocketManager.AsString(value);
            return presetId != null && Instance.objects != null && Instance.objects.TryAdd(presetId) ? SocketManager.EConfigResult.Applied : SocketManager.EConfigResult.Invalid;
        }, order: SocketManager.SpaceObjectAddConfigOrder);
        SocketManager.RegisterConfigKey("space_objects", value =>
        {
            if (!Instance)
                return CharacterManager.NoManager(nameof(SpaceManager), "space_objects");
            Instance.Init();
            return Instance.objects != null && Instance.objects.TryApply(value) ? SocketManager.EConfigResult.Applied : SocketManager.EConfigResult.Invalid;
        }, () =>
        {
            if (!Instance)
                return null;
            Instance.Init();
            return Instance.objects?.ToJson();
        }, order: SocketManager.SpaceObjectsConfigOrder);
        SocketManager.RegisterConfigKey("front_objects_set", value =>
        {
            if (!Instance)
                return CharacterManager.NoManager(nameof(SpaceManager), "front_objects_set");
            Instance.Init();
            return Instance.frontObjects != null && Instance.frontObjects.TrySet(value) ? SocketManager.EConfigResult.Applied : SocketManager.EConfigResult.Invalid;
        }, order: SocketManager.FrontObjectsSetConfigOrder);
        SocketManager.RegisterConfigKey("front_object_add", value =>
        {
            if (!Instance)
                return CharacterManager.NoManager(nameof(SpaceManager), "front_object_add");
            Instance.Init();
            string presetId = SocketManager.AsString(value);
            return presetId != null && Instance.frontObjects != null && Instance.frontObjects.TryAdd(presetId) ? SocketManager.EConfigResult.Applied : SocketManager.EConfigResult.Invalid;
        }, order: SocketManager.FrontObjectAddConfigOrder);
        SocketManager.RegisterConfigKey("front_objects", value =>
        {
            if (!Instance)
                return CharacterManager.NoManager(nameof(SpaceManager), "front_objects");
            Instance.Init();
            return Instance.frontObjects != null && Instance.frontObjects.TryApply(value) ? SocketManager.EConfigResult.Applied : SocketManager.EConfigResult.Invalid;
        }, () =>
        {
            if (!Instance)
                return null;
            Instance.Init();
            return Instance.frontObjects?.ToJson();
        }, order: SocketManager.FrontObjectsConfigOrder);
        SocketManager.RegisterConfigKey("space_pose", value =>
        {
            if (!Instance)
                return CharacterManager.NoManager(nameof(SpaceManager), "space_pose");
            if (!Instance.TrySetPose(value))
                return SocketManager.EConfigResult.Invalid;
            return SocketManager.EConfigResult.Applied;
        }, () =>
        {
            if (!Instance)
                return null;
            Instance.Init();
            return Instance.current >= 0 ? Instance.currentPose.ToJson() : null;
        }, order: SocketManager.SpacePoseConfigOrder);
        SocketManager.RegisterConfigKey("space_interact", value =>
        {
            if (!Instance)
                return CharacterManager.NoManager(nameof(SpaceManager), "space_interact");
            return Instance.TryInteract(value) ? SocketManager.EConfigResult.Handled : SocketManager.EConfigResult.Invalid;
        }, order: SocketManager.SpaceInteractConfigOrder);
    }
}
