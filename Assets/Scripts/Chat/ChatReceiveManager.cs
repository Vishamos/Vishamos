using System;
using Newtonsoft.Json.Linq;
using UnityEngine;

// 채팅 chzzk.chat(101 → 11) 수신. 명세 14 §1. 지난 채팅은 보관하지 않는다.
// 닉네임·내용은 로그와 컨트롤러에 내보내지 않는다(h7).
public static class ChatReceiveManager
{
    private const int ServerSignature = 101;

    public static event Action<string, string> Received; // 닉네임, 내용(정리 전)

    public static void Publish(string nickname, string content) => Received?.Invoke(nickname, content);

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
        Publish(nickname, content);
        return true;
    }
}
