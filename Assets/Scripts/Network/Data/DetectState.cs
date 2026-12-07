using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using UnityEngine;

// 화면 감지 결과 detect.state(41 → 11) 수신·보관. 명세 01 §3.6s, 06 a42-2.
// 씬 오브젝트 없이 정적으로 둔다. 값은 SocketManager.Update에서 갱신되므로 읽는 쪽은 LateUpdate에서 읽는다.
// 묶음 이름·값은 로그에 내보내지 않는다.
public static class DetectState
{
    public struct Change
    {
        public string Group;
        public string Previous;
        public string Value;
    }

    private const int MaxPendingChanges = 256; // 읽는 쪽이 없을 때 쌓이지 않게 하는 상한

    private static readonly Dictionary<string, string> values = new Dictionary<string, string>();
    private static readonly Queue<Change> changes = new Queue<Change>();

    // 묶음의 마지막 값. 받은 적 없거나 끊긴 뒤면 null
    public static string GetValue(string group)
    {
        return group != null && values.TryGetValue(group, out string value) ? value : null;
    }

    // 받은 순서대로 변화를 하나씩 꺼낸다. 꺼낸 변화는 다시 나오지 않는다
    public static bool TryDequeueChange(out Change change)
    {
        if (changes.Count > 0)
        {
            change = changes.Dequeue();
            return true;
        }
        change = default;
        return false;
    }

    // 06 a42-2: 새 캐릭터는 모든 묶음이 null에서 시작한다. 보관 값도 비워야 전환 뒤 다시 온 같은 값이 변화로 잡힌다
    public static void Clear()
    {
        values.Clear();
        changes.Clear();
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Register()
    {
        Clear();
        SocketManager.RegisterMessageHandler("detect.state", 41, Receive);
    }

    // 3.6s: 형식 검사. 틀리면 false(SocketManager가 처음 한 번만 경고)
    private static bool Receive(JObject data)
    {
        if (data == null)
            return false;
        string group = SocketManager.AsString(data["group"]);
        JToken valueToken = data["value"];
        if (string.IsNullOrEmpty(group) || valueToken == null)
            return false;
        string value;
        if (valueToken.Type == JTokenType.Null)
            value = null;
        else if (valueToken.Type == JTokenType.String)
            value = (string)valueToken;
        else
            return false;

        Set(group, value);
        return true;
    }

    // 06 a42-2: 연결이 끊기면 모든 묶음을 null로 바꾸고 그 변화도 전달한다
    public static void OnDisconnected()
    {
        List<string> groups = null;
        foreach (KeyValuePair<string, string> pair in values)
        {
            if (pair.Value != null)
                (groups ??= new List<string>()).Add(pair.Key);
        }
        if (groups == null)
            return;
        foreach (string group in groups)
            Set(group, null);
    }

    private static void Set(string group, string value)
    {
        values.TryGetValue(group, out string previous);
        if (previous == value)
            return;
        values[group] = value;
        if (changes.Count >= MaxPendingChanges)
            changes.Dequeue();
        changes.Enqueue(new Change { Group = group, Previous = previous, Value = value });
    }
}
