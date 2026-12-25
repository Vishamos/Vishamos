using System;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using UnityEngine;

// 채팅 chzzk.chat(101 → 11) 수신. 명세 14 §1. 지난 채팅은 보관하지 않는다.
// 닉네임·내용·이모티콘 코드·주소는 로그와 컨트롤러에 내보내지 않는다(h7).
public static class ChatReceiveManager
{
    private const int ServerSignature = 101;
    private static readonly Dictionary<string, string> NoEmojis = new Dictionary<string, string>();

    public static event Action<string, string, IReadOnlyDictionary<string, string>> Received; // 닉네임, 내용(정리 전), 이모티콘 코드 → 주소

    public static void Publish(string nickname, string content, IReadOnlyDictionary<string, string> emojis = null) =>
        Received?.Invoke(nickname, content, emojis ?? NoEmojis);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Register()
    {
        Received = null;
        SocketManager.RegisterMessageHandler("chzzk.chat", ServerSignature, Receive);
    }

    private static bool Receive(JObject data)
    {
        string nickname = SocketManager.AsString(data?["nickname"]);
        string content = SocketManager.AsString(data?["content"]);
        if (nickname == null || content == null)
            return false;
        Publish(nickname, content, ReadEmojis(data["emojis"]));
        return true;
    }

    private static Dictionary<string, string> ReadEmojis(JToken token)
    {
        if (!(token is JObject source) || source.Count == 0)
            return null;
        var emojis = new Dictionary<string, string>();
        foreach (KeyValuePair<string, JToken> pair in source)
        {
            if (SocketManager.AsString(pair.Value) is string url)
                emojis[pair.Key] = url;
        }
        return emojis;
    }
}
