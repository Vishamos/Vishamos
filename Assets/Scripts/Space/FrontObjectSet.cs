using System;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.Rendering;

// 화면 전면부 오브젝트 목록과 `front_objects_set`·`front_object_add`·`front_objects` 처리, 저장(명세 14 §4).
// 검사·uid·그림 규칙은 SpaceObjectSet(09 §1b)과 같고, 카메라의 자식으로 두어 공간과 관계없이 남는다
public class FrontObjectSet
{
    private const float OffsetLimit = 2f;
    private const float RotationLimit = 1e6f;
    private const float MinSize = 0.01f;
    private const float MaxSize = 5f;
    private const float DefaultSize = 0.3f;
    private const int MaxOrder = 99;
    private const float OrderStep = 0.001f; // order 1마다 카메라 쪽으로 당기는 거리(m)
    private const float NearMargin = 0.01f;

    private class Item
    {
        public string uid;
        public string preset;
        public GameObject go;
        public SortingGroup sorting;
        public SpaceObjectImage img;
        public bool on = true;
        public string image;
        public float x, y, rz;
        public float size = DefaultSize;
        public int order;
    }

    private struct Values
    {
        public bool hasOn, hasImage, hasX, hasY, hasRz, hasSize, hasOrder;
        public bool on;
        public string image;
        public float x, y, rz, size;
        public int order;
    }

    private readonly Camera view;
    private readonly Func<string, SpaceCatalog.Entry> findPreset;
    private readonly int max;
    private readonly float distance;
    private readonly List<Item> items = new List<Item>();
    private int nextUid = 1;
    private float projection;

    public FrontObjectSet(Camera view, Func<string, SpaceCatalog.Entry> findPreset, int max, float distance)
    {
        this.view = view;
        this.findPreset = findPreset;
        this.max = max;
        this.distance = distance;
        projection = view.projectionMatrix.m11;

        if (FileIOManager.FrontObjects is not JObject stored)
            return;
        foreach (JProperty p in stored.Properties())
        {
            if (items.Count >= max || !TryLoad(p.Name, p.Value))
                Debug.LogWarning($"[전면부] 저장된 배치 {p.Name}을 읽지 못함");
        }
    }

    // 화각이 바뀌면 화면에서의 위치·크기가 같도록 다시 놓는다
    public void Refresh()
    {
        if (!view || view.projectionMatrix.m11 == projection)
            return;
        projection = view.projectionMatrix.m11;
        foreach (Item it in items)
            Layout(it);
    }

    private bool TryLoad(string uid, JToken token)
    {
        if (token is not JObject o || o["preset"] is not JValue { Type: JTokenType.String } pv || FindItem(uid) != null)
            return false;
        SpaceCatalog.Entry preset = findPreset((string)pv);
        if (preset == null || !TryParse(o, out Values v))
            return false;
        if (v.hasImage && v.image != null && !SpaceObjectSet.CanImage(preset.Prefab))
            return false;
        Apply(Create(uid, preset), v, true);
        return true;
    }

    private Item Create(string uid, SpaceCatalog.Entry preset)
    {
        var it = new Item { uid = uid, preset = preset.Id };
        it.go = UnityEngine.Object.Instantiate(preset.Prefab, view.transform, false);
        // 반투명 렌더러는 거리 대신 이 순서로 겹친다(화면 가장자리에서도 order가 뒤집히지 않음)
        if (!it.go.TryGetComponent(out it.sorting))
            it.sorting = it.go.AddComponent<SortingGroup>();
        foreach (Renderer r in it.go.GetComponentsInChildren<Renderer>(true))
            r.shadowCastingMode = ShadowCastingMode.Off; // 카메라 바로 앞의 것이 캐릭터에 그림자를 드리우지 않게
        SpaceObjectImage img = it.go.GetComponentInChildren<SpaceObjectImage>(true);
        if (img && img.IsValid)
        {
            it.img = img;
            img.Init(uid, OnImageReverted);
        }
        items.Add(it);
        return it;
    }

    private Item FindItem(string uid)
    {
        foreach (Item it in items)
            if (it.uid == uid)
                return it;
        return null;
    }

    private static bool TryParse(JObject o, out Values v)
    {
        v = default;
        foreach (JProperty p in o.Properties())
        {
            JToken t = p.Value;
            switch (p.Name)
            {
                case "on":
                    if (t.Type != JTokenType.Boolean)
                        return false;
                    v.hasOn = true;
                    v.on = (bool)t;
                    break;
                case "image":
                    if (t.Type == JTokenType.Null)
                        v.image = null;
                    else if (!SpaceImageStore.IsValidName(v.image = SocketManager.AsString(t)))
                        return false;
                    v.hasImage = true;
                    break;
                case "x":
                    if (!SpaceFace.TryRange(t, -OffsetLimit, OffsetLimit, out v.x))
                        return false;
                    v.hasX = true;
                    break;
                case "y":
                    if (!SpaceFace.TryRange(t, -OffsetLimit, OffsetLimit, out v.y))
                        return false;
                    v.hasY = true;
                    break;
                case "rz":
                    if (!SpaceFace.TryRange(t, -RotationLimit, RotationLimit, out v.rz))
                        return false;
                    v.hasRz = true;
                    break;
                case "size":
                    if (!SpaceFace.TryRange(t, MinSize, MaxSize, out v.size))
                        return false;
                    v.hasSize = true;
                    break;
                case "order":
                    if (!SpaceFace.TryRange(t, 0f, MaxOrder, out float order) || order % 1f != 0f)
                        return false;
                    v.order = (int)order;
                    v.hasOrder = true;
                    break;
            }
        }
        return true;
    }

    private void Apply(Item it, Values v, bool startup = false)
    {
        if (v.hasOn) it.on = v.on;
        if (v.hasX) it.x = v.x;
        if (v.hasY) it.y = v.y;
        if (v.hasRz) it.rz = Mathf.DeltaAngle(0f, v.rz);
        if (v.hasSize) it.size = v.size;
        if (v.hasOrder) it.order = v.order;
        if (v.hasImage)
        {
            it.image = v.image;
            it.img?.SetImage(v.image, startup);
        }
        Layout(it);
        it.go.SetActive(it.on);
    }

    // 명세 14 v4·v7: 화면 높이 = 1인 값을 카메라 앞 거리에서의 실제 길이로 바꾼다
    private void Layout(Item it)
    {
        float depth = Mathf.Max(distance - it.order * OrderStep, view.nearClipPlane + NearMargin);
        float height = 2f * depth / view.projectionMatrix.m11;
        Transform t = it.go.transform;
        t.localPosition = new Vector3(it.x * height, it.y * height, depth);
        t.localRotation = Quaternion.Euler(0f, 0f, it.rz) * Quaternion.Euler(0f, 180f, 0f); // 오브젝트의 앞(+Z)이 카메라를 본다
        t.localScale = Vector3.one * (it.size * height);
        it.sorting.sortingOrder = it.order + 1; // 0인 씬의 반투명보다 항상 앞
    }

    private static JObject ToJson(Item it)
    {
        return new JObject
        {
            ["preset"] = it.preset,
            ["on"] = it.on,
            ["image"] = it.image == null ? JValue.CreateNull() : new JValue(it.image),
            ["x"] = it.x,
            ["y"] = it.y,
            ["rz"] = it.rz,
            ["size"] = it.size,
            ["order"] = it.order,
        };
    }

    public JObject ToJson()
    {
        var o = new JObject();
        foreach (Item it in items)
            o[it.uid] = ToJson(it);
        return o;
    }

    private void Persist()
    {
        FileIOManager.FrontObjects = ToJson();
    }

    private void Remove(Item it)
    {
        items.Remove(it);
        it.go.SetActive(false);
        UnityEngine.Object.Destroy(it.go);
    }

    public bool TryAdd(string presetId)
    {
        SpaceCatalog.Entry preset = findPreset(presetId);
        if (preset == null || items.Count >= max)
            return false;
        string uid;
        do
            uid = "f" + nextUid++;
        while (FindItem(uid) != null);
        var after = new List<GameObject>();
        TransitionManager.Begin(ETransitionPart.front, after);
        Item it = Create(uid, preset);
        Apply(it, default);
        after.Add(it.go);
        TransitionManager.End(ETransitionPart.front, after);
        Persist();
        return true;
    }

    // 명세 15 x9: 나타나거나 사라지거나 그림이 바뀌는 것만 연출한다
    private static void AddChange(Item it, Values v, List<GameObject> before, List<GameObject> after)
    {
        bool on = v.hasOn ? v.on : it.on;
        if (on == it.on && !(on && v.hasImage && v.image != it.image))
            return;
        if (it.on)
            before.Add(it.go);
        if (on)
            after.Add(it.go);
    }

    // 전체를 검사한 뒤 바꾼다. uid·preset이 같은 배치는 다시 만들지 않는다
    public bool TrySet(JToken value)
    {
        if (value is not JObject o || o.Count > max)
            return false;
        var parsed = new List<(string uid, SpaceCatalog.Entry preset, Values values)>();
        foreach (JProperty p in o.Properties())
        {
            if (!SpaceObjectSet.IsValidUid(p.Name) || p.Value is not JObject entry
                || entry["preset"] is not JValue { Type: JTokenType.String } pv)
                return false;
            SpaceCatalog.Entry preset = findPreset((string)pv);
            if (preset == null || !TryParse(entry, out Values v))
                return false;
            if (!(v.hasOn && v.hasImage && v.hasX && v.hasY && v.hasRz && v.hasSize && v.hasOrder))
                return false;
            if (v.image != null && !SpaceObjectSet.CanImage(preset.Prefab))
                return false;
            parsed.Add((p.Name, preset, v));
        }

        var before = new List<GameObject>();
        var after = new List<GameObject>();
        foreach (Item it in items)
        {
            int index = parsed.FindIndex(e => e.uid == it.uid && e.preset.Id == it.preset);
            if (index >= 0)
                AddChange(it, parsed[index].values, before, after);
            else if (it.on)
                before.Add(it.go);
        }
        TransitionManager.Begin(ETransitionPart.front, before);

        for (int i = items.Count - 1; i >= 0; i--)
        {
            Item old = items[i];
            if (!parsed.Exists(e => e.uid == old.uid && e.preset.Id == old.preset))
                Remove(old);
        }
        foreach (var e in parsed)
        {
            Item it = FindItem(e.uid);
            if (it == null)
            {
                it = Create(e.uid, e.preset);
                if (e.values.on)
                    after.Add(it.go);
            }
            Apply(it, e.values);
        }
        TransitionManager.End(ETransitionPart.front, after, SpaceObjectImage.LoadingOf(after));
        Persist();
        return true;
    }

    // 하나라도 틀리면 아무것도 바꾸지 않는다
    public bool TryApply(JToken value)
    {
        if (value is not JObject o)
            return false;
        var parsed = new List<(Item item, Values values, bool delete)>();
        foreach (JProperty p in o.Properties())
        {
            Item it = FindItem(p.Name);
            if (it == null)
                return false;
            if (p.Value.Type == JTokenType.Null)
            {
                parsed.Add((it, default, true));
                continue;
            }
            if (p.Value is not JObject entry || !TryParse(entry, out Values v) || v.hasImage && it.img == null)
                return false;
            parsed.Add((it, v, false));
        }
        var before = new List<GameObject>();
        var after = new List<GameObject>();
        foreach (var e in parsed)
        {
            if (!e.delete)
                AddChange(e.item, e.values, before, after);
            else if (e.item.on)
                before.Add(e.item.go);
        }
        TransitionManager.Begin(ETransitionPart.front, before);
        foreach (var e in parsed)
        {
            if (e.delete)
                Remove(e.item);
            else
                Apply(e.item, e.values);
        }
        TransitionManager.End(ETransitionPart.front, after, SpaceObjectImage.LoadingOf(after));
        Persist();
        return true;
    }

    // 읽기에 실패해 그림이 되돌아갔을 때(09 f13a)
    private void OnImageReverted(SpaceObjectImage img)
    {
        Item item = items.Find(it => it.img == img);
        if (item == null)
            return;
        item.image = img.Image;
        Persist();
        FileIOManager.SaveConfig();
        SocketManager.SendConfigToController();
    }
}
