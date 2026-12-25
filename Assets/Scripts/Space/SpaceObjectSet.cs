using System;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using UnityEngine;

// 지금 공간에 배치한 오브젝트 목록과 `space_object_add`·`space_objects` 처리, 저장(명세 09 o2∼o11)
public class SpaceObjectSet
{
    private const float OffsetLimit = 100f;
    private const float RotationLimit = 1e6f;
    private const float MinSize = 0.1f;
    private const float MaxSize = 200f;

    private class Item
    {
        public string uid;
        public string preset;
        public GameObject go;
        public SpaceObjectImage img;
        public bool on = true;
        public string image;
        public Vector3 pos;
        public Vector3 rot;
        public float size = 1f;
    }

    private struct Values
    {
        public bool hasOn, hasImage, hasX, hasY, hasZ, hasRx, hasRy, hasRz, hasSize;
        public bool on;
        public string image;
        public float x, y, z, rx, ry, rz, size;
    }

    private readonly string spaceId;
    private readonly Transform root;
    private readonly Func<string, SpaceCatalog.Entry> findPreset;
    private readonly int max;
    private readonly Action<GameObject> onHiding; // 배치를 끄거나 지우기 직전(명세 09 i14)
    private readonly List<Item> items = new List<Item>();
    private int nextUid = 1;

    public SpaceObjectSet(string spaceId, Transform root, Func<string, SpaceCatalog.Entry> findPreset, int max, Action<GameObject> onHiding)
    {
        this.spaceId = spaceId;
        this.root = root;
        this.findPreset = findPreset;
        this.max = max;
        this.onHiding = onHiding;

        if (FileIOManager.GetSpaceObjects(spaceId) is not JObject stored)
            return;
        foreach (JProperty p in stored.Properties())
        {
            if (items.Count >= max || !TryLoad(p.Name, p.Value))
                Debug.LogWarning($"[공간] {spaceId} 저장된 배치 {p.Name}을 읽지 못함");
        }
    }

    public bool IsLoading => items.Exists(it => it.on && it.img && it.img.IsLoading);

    public static bool CanImage(GameObject prefab)
    {
        SpaceObjectImage img = prefab ? prefab.GetComponentInChildren<SpaceObjectImage>(true) : null;
        return img && img.IsValid;
    }

    private bool TryLoad(string uid, JToken token)
    {
        if (token is not JObject o || o["preset"] is not JValue { Type: JTokenType.String } pv || FindItem(uid) != null)
            return false;
        SpaceCatalog.Entry preset = findPreset((string)pv);
        if (preset == null || !TryParse(o, out Values v))
            return false;
        if (v.hasImage && v.image != null && !CanImage(preset.Prefab))
            return false;
        Item it = Create(uid, preset);
        Apply(it, v, true);
        return true;
    }

    private Item Create(string uid, SpaceCatalog.Entry preset)
    {
        var it = new Item { uid = uid, preset = preset.Id };
        it.go = UnityEngine.Object.Instantiate(preset.Prefab, root, false);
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
                case "z":
                    if (!SpaceFace.TryRange(t, -OffsetLimit, OffsetLimit, out v.z))
                        return false;
                    v.hasZ = true;
                    break;
                case "rx":
                    if (!SpaceFace.TryRange(t, -RotationLimit, RotationLimit, out v.rx))
                        return false;
                    v.hasRx = true;
                    break;
                case "ry":
                    if (!SpaceFace.TryRange(t, -RotationLimit, RotationLimit, out v.ry))
                        return false;
                    v.hasRy = true;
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
            }
        }
        return true;
    }

    private void Apply(Item it, Values v, bool startup = false)
    {
        if (v.hasOn) it.on = v.on;
        if (v.hasX) it.pos.x = v.x;
        if (v.hasY) it.pos.y = v.y;
        if (v.hasZ) it.pos.z = v.z;
        if (v.hasRx) it.rot.x = Mathf.DeltaAngle(0f, v.rx);
        if (v.hasRy) it.rot.y = Mathf.DeltaAngle(0f, v.ry);
        if (v.hasRz) it.rot.z = Mathf.DeltaAngle(0f, v.rz);
        if (v.hasSize) it.size = v.size;
        if (v.hasImage)
        {
            it.image = v.image;
            it.img?.SetImage(v.image, startup);
        }
        Transform t = it.go.transform;
        t.localPosition = it.pos;
        t.localRotation = Quaternion.Euler(it.rot);
        t.localScale = Vector3.one * it.size;
        if (!it.on)
            onHiding(it.go);
        it.go.SetActive(it.on);
    }

    private static JObject ToJson(Item it, bool withPreset)
    {
        var o = new JObject();
        if (withPreset)
            o["preset"] = it.preset;
        o["on"] = it.on;
        o["image"] = it.image == null ? JValue.CreateNull() : new JValue(it.image);
        o["x"] = it.pos.x;
        o["y"] = it.pos.y;
        o["z"] = it.pos.z;
        o["rx"] = it.rot.x;
        o["ry"] = it.rot.y;
        o["rz"] = it.rot.z;
        o["size"] = it.size;
        return o;
    }

    public JObject ToJson()
    {
        var o = new JObject();
        foreach (Item it in items)
            o[it.uid] = ToJson(it, true);
        return o;
    }

    private void Persist()
    {
        FileIOManager.SetSpaceObjects(spaceId, ToJson());
    }

    // 명세 09 o6: 공간 루트 위치(좌표·회전 0, size 1, on, image null)에 만든다
    public bool TryAdd(string presetId)
    {
        SpaceCatalog.Entry preset = findPreset(presetId);
        if (preset == null || items.Count >= max)
            return false;
        string uid;
        do
            uid = "o" + nextUid++;
        while (FindItem(uid) != null);
        var after = new List<GameObject>();
        TransitionManager.Begin(ETransitionPart.placed, after);
        after.Add(Create(uid, preset).go);
        Apply(items[items.Count - 1], default);
        TransitionManager.End(ETransitionPart.placed, after);
        Persist();
        return true;
    }

    public GameObject FindObject(string uid) => FindItem(uid)?.go;

    public static bool IsValidUid(string uid)
    {
        if (string.IsNullOrEmpty(uid) || uid.Length > 32)
            return false;
        foreach (char c in uid)
            if (!(c >= 'a' && c <= 'z' || c >= 'A' && c <= 'Z' || c >= '0' && c <= '9' || c == '_' || c == '-'))
                return false;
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

    // 명세 09 o13·o13a: 전체를 검사한 뒤 바꾼다. uid·preset이 같은 배치는 다시 만들지 않는다
    public bool TrySet(JToken value)
    {
        if (value is not JObject o || o.Count > max)
            return false;
        var parsed = new List<(string uid, SpaceCatalog.Entry preset, Values values)>();
        foreach (JProperty p in o.Properties())
        {
            if (!IsValidUid(p.Name) || p.Value is not JObject entry
                || entry["preset"] is not JValue { Type: JTokenType.String } pv)
                return false;
            SpaceCatalog.Entry preset = findPreset((string)pv);
            if (preset == null || !TryParse(entry, out Values v))
                return false;
            if (!(v.hasOn && v.hasImage && v.hasX && v.hasY && v.hasZ && v.hasRx && v.hasRy && v.hasRz && v.hasSize))
                return false;
            if (v.image != null && !CanImage(preset.Prefab))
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
        TransitionManager.Begin(ETransitionPart.placed, before);

        for (int i = items.Count - 1; i >= 0; i--)
        {
            Item old = items[i];
            bool keep = false;
            foreach (var e in parsed)
                if (e.uid == old.uid && e.preset.Id == old.preset)
                {
                    keep = true;
                    break;
                }
            if (!keep)
            {
                items.RemoveAt(i);
                onHiding(old.go);
                UnityEngine.Object.Destroy(old.go);
            }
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
        TransitionManager.End(ETransitionPart.placed, after, SpaceObjectImage.LoadingOf(after));
        Persist();
        return true;
    }

    // 하나라도 틀리면 아무것도 바꾸지 않는다(명세 09 o7)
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
        foreach (var item in parsed)
        {
            if (!item.delete)
                AddChange(item.item, item.values, before, after);
            else if (item.item.on)
                before.Add(item.item.go);
        }
        TransitionManager.Begin(ETransitionPart.placed, before);
        foreach (var item in parsed)
        {
            if (item.delete)
            {
                items.Remove(item.item);
                onHiding(item.item.go);
                UnityEngine.Object.Destroy(item.item.go);
                continue;
            }
            Apply(item.item, item.values);
        }
        TransitionManager.End(ETransitionPart.placed, after, SpaceObjectImage.LoadingOf(after));
        Persist();
        return true;
    }

    // 읽기에 실패해 그림이 되돌아갔을 때(명세 09 f13a). 요청 처리 밖이라 직접 저장하고 config.get을 다시 보낸다
    private void OnImageReverted(SpaceObjectImage img)
    {
        Item item = items.Find(it => it.img == img);
        if (item == null) // 지웠거나 공간이 바뀐 뒤(items가 비어 있음)에 저장하면 그 공간의 저장된 배치가 지워진다
            return;
        item.image = img.Image;
        Persist();
        FileIOManager.SaveConfig();
        SocketManager.SendConfigToController();
    }

    public void Dispose()
    {
        items.Clear();
    }
}
