using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using UnityEngine;

// 지금 공간의 면 목록과 `space_faces`·`space_face_fit` 처리, 저장(명세 09 f10∼f12a). 면이 없는 공간은 만들지 않는다
public class SpaceFaceSet
{
    private static readonly string[] ValueKeys = { "on", "image", "x", "y", "z", "size", "repeat_x", "repeat_y" };
    private const float PlaneExtent = 500f;
    private const float ClipEpsilon = 1e-4f;
    private const float MinVisibleExtent = 1e-3f;

    private readonly string spaceId;
    private readonly Transform root;
    private readonly List<SpaceFace> faces = new List<SpaceFace>();
    private readonly JObject saved = new JObject();

    public SpaceFaceSet(string spaceId, SpaceRoot spaceRoot)
    {
        this.spaceId = spaceId;
        root = spaceRoot.transform;
        if (FileIOManager.GetSpaceFaces(spaceId) is JObject stored)
            saved = (JObject)stored.DeepClone();

        foreach (SpaceRoot.Face def in spaceRoot.UsableFaces())
        {
            SpaceFace.Values values = default;
            if (saved[def.Id] != null && !SpaceFace.TryParse(saved[def.Id], out values))
            {
                Debug.LogWarning($"[공간] {spaceId} {def.Id} 저장된 면 값을 읽지 못함");
                saved.Remove(def.Id);
                values = default;
            }
            faces.Add(new SpaceFace(root, def, values, OnImageReverted));
        }
    }

    public bool IsLoading => faces.Exists(face => face.IsLoading);

    private SpaceFace Find(string faceId)
    {
        foreach (SpaceFace face in faces)
            if (face.Id == faceId)
                return face;
        return null;
    }

    public JObject ToJson()
    {
        var o = new JObject();
        foreach (SpaceFace face in faces)
            o[face.Id] = face.ToJson();
        return o;
    }

    // 하나라도 틀리면 아무것도 바꾸지 않는다(명세 09 f10)
    public bool TryApply(JToken value)
    {
        if (value is not JObject o)
            return false;
        var parsed = new List<(SpaceFace face, SpaceFace.Values values, JObject sent)>();
        foreach (JProperty p in o.Properties())
        {
            SpaceFace face = Find(p.Name);
            if (face == null)
                return false;
            SpaceFace.Values values = default;
            if (p.Value.Type != JTokenType.Null && !SpaceFace.TryParse(p.Value, out values))
                return false;
            parsed.Add((face, values, p.Value as JObject));
        }
        foreach (var item in parsed)
        {
            if (item.sent == null)
            {
                item.face.ResetToDefault();
                saved.Remove(item.face.Id);
                continue;
            }
            item.face.Apply(item.values);
            JObject entry = Entry(item.face.Id);
            foreach (string key in ValueKeys)
                if (item.sent[key] != null)
                    entry[key] = item.sent[key].DeepClone();
        }
        Persist();
        return true;
    }

    private JObject Entry(string faceId)
    {
        if (saved[faceId] is not JObject entry)
            saved[faceId] = entry = new JObject();
        return entry;
    }

    private void Persist() => FileIOManager.SetSpaceFaces(spaceId, saved);

    // 읽기에 실패해 그림이 되돌아갔을 때(명세 09 f13a). 요청 처리 밖이라 직접 저장하고 config.get을 다시 보낸다
    private void OnImageReverted(SpaceFace face)
    {
        Entry(face.Id)["image"] = face.Image == null ? JValue.CreateNull() : new JValue(face.Image);
        Persist();
        FileIOManager.SaveConfig();
        SocketManager.SendConfigToController();
    }

    // 명세 09 f12a. 실패하면 아무것도 바꾸지 않는다
    public bool TryFit(string faceId)
    {
        SpaceFace face = Find(faceId);
        Camera cam = FindBroadcastCamera();
        if (face == null || !face.CanFit || !cam)
            return false;

        Quaternion rot = face.Rotation;
        Vector3 right = rot * Vector3.right;
        Vector3 up = rot * Vector3.up;
        Vector3 origin = face.BasePosition + face.Offset;

        var poly = new List<Vector3>
        {
            origin - right * PlaneExtent - up * PlaneExtent,
            origin + right * PlaneExtent - up * PlaneExtent,
            origin + right * PlaneExtent + up * PlaneExtent,
            origin - right * PlaneExtent + up * PlaneExtent,
        };

        Vector3 interior = root.InverseTransformPoint(cam.transform.position + cam.transform.forward * (cam.nearClipPlane + cam.farClipPlane) * 0.5f);
        foreach (Plane plane in FrustumPlanes(cam, interior))
            poly = Clip(poly, plane);

        SpaceFace back = Find("back");
        if (back != null)
            poly = Clip(poly, new Plane(Vector3.forward, new Vector3(0f, 0f, back.BasePosition.z + back.Offset.z - ClipEpsilon)));

        if (poly.Count < 3)
            return false;
        float minU = float.MaxValue, maxU = float.MinValue, minV = float.MaxValue, maxV = float.MinValue;
        foreach (Vector3 v in poly)
        {
            float u = Vector3.Dot(v - origin, right);
            float w = Vector3.Dot(v - origin, up);
            minU = Mathf.Min(minU, u);
            maxU = Mathf.Max(maxU, u);
            minV = Mathf.Min(minV, w);
            maxV = Mathf.Max(maxV, w);
        }
        float width = maxU - minU;
        float height = maxV - minV;
        if (!(width > MinVisibleExtent) || !(height > MinVisibleExtent))
            return false;

        float newSize = Mathf.Max(width / face.RepeatX, height * face.Aspect / face.RepeatY);
        Vector3 center = origin + right * (minU + maxU) * 0.5f + up * (minV + maxV) * 0.5f;
        Vector3 newOffset = center - face.BasePosition;
        if (float.IsNaN(newSize) || float.IsInfinity(newSize) || !SpaceFace.InRange(newOffset, newSize))
            return false;

        face.ApplyFit(newOffset, newSize);
        JObject entry = Entry(face.Id);
        entry["x"] = newOffset.x;
        entry["y"] = newOffset.y;
        entry["z"] = newOffset.z;
        entry["size"] = newSize;
        Persist();
        return true;
    }

    // 방송을 그리는 카메라: 렌더 텍스처가 아닌 활성 카메라 중 메인, 없으면 depth가 가장 큰 것
    private static Camera FindBroadcastCamera()
    {
        Camera main = Camera.main;
        if (main && main.isActiveAndEnabled && !main.targetTexture)
            return main;
        Camera best = null;
        foreach (Camera c in Camera.allCameras)
            if (c.isActiveAndEnabled && !c.targetTexture && (!best || c.depth > best.depth))
                best = c;
        return best;
    }

    // 카메라 시야의 안쪽을 향하는 평면(위·아래·왼·오른쪽 + 앞쪽 자르기 + 먼 자르기), 공간 루트 로컬
    private IEnumerable<Plane> FrustumPlanes(Camera cam, Vector3 interior)
    {
        var rays = new[]
        {
            cam.ViewportPointToRay(new Vector3(0f, 0f, 0f)),
            cam.ViewportPointToRay(new Vector3(1f, 0f, 0f)),
            cam.ViewportPointToRay(new Vector3(1f, 1f, 0f)),
            cam.ViewportPointToRay(new Vector3(0f, 1f, 0f)),
        };
        for (int i = 0; i < 4; i++)
        {
            Ray a = rays[i];
            Ray b = rays[(i + 1) % 4];
            yield return Oriented(root.InverseTransformPoint(a.origin), root.InverseTransformPoint(a.origin + a.direction),
                root.InverseTransformPoint(b.origin + b.direction), interior);
        }
        Transform ct = cam.transform;
        foreach (float distance in new[] { cam.nearClipPlane, cam.farClipPlane })
        {
            Vector3 p = ct.position + ct.forward * distance;
            yield return Oriented(root.InverseTransformPoint(p), root.InverseTransformPoint(p + ct.right), root.InverseTransformPoint(p + ct.up), interior);
        }
    }

    private static Plane Oriented(Vector3 a, Vector3 b, Vector3 c, Vector3 interior)
    {
        var plane = new Plane(a, b, c);
        return plane.GetSide(interior) ? plane : plane.flipped;
    }

    // 평면 안쪽만 남긴다
    private static List<Vector3> Clip(List<Vector3> poly, Plane plane)
    {
        var result = new List<Vector3>(poly.Count + 2);
        for (int i = 0; i < poly.Count; i++)
        {
            Vector3 cur = poly[i];
            Vector3 next = poly[(i + 1) % poly.Count];
            float dc = plane.GetDistanceToPoint(cur);
            float dn = plane.GetDistanceToPoint(next);
            if (dc >= 0f)
                result.Add(cur);
            if ((dc >= 0f) != (dn >= 0f))
                result.Add(cur + (next - cur) * (dc / (dc - dn)));
        }
        return result;
    }

    public void Dispose()
    {
        foreach (SpaceFace face in faces)
            face.Dispose();
        faces.Clear();
    }
}
