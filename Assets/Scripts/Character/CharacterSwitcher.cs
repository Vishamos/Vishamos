using System;
using Newtonsoft.Json.Linq;
using UnityEngine;

// 컨트롤러 키 character로 화면의 캐릭터를 다른 프리팹으로 바꾼다. 명세 08 c1∼c5·c7, 01 §3.6n.
// 배치: 씬에 하나. 방송 화면에 아무것도 띄우지 않는다(안전 규칙 1).
public class CharacterSwitcher : MonoBehaviour
{
    [Serializable]
    public struct Entry
    {
        public string id;
        public GameObject prefab;
    }

    [SerializeField] private Entry[] characters = new Entry[0];
    [SerializeField] private string startCharacter; // 비면 목록 첫 항목
    [SerializeField] private GameObject sceneCharacter; // 씬에 미리 놓은 시작 캐릭터. 비면 startCharacter 프리팹을 이 오브젝트 아래에 만든다

    private static CharacterSwitcher instance;

    private GameObject currentObject;
    private string currentId;

    private void Awake()
    {
        instance = this;
    }

    private void OnDestroy()
    {
        if (instance == this)
            instance = null;
    }

    private void Start()
    {
        if (characters.Length == 0)
        {
            Debug.LogWarning("[캐릭터] 캐릭터 목록이 비어 있습니다.");
            return;
        }

        int index = string.IsNullOrEmpty(startCharacter) ? 0 : IndexOf(startCharacter);
        if (index < 0)
        {
            Debug.LogWarning("[캐릭터] startCharacter가 목록에 없어 첫 항목을 씁니다.");
            index = 0;
        }
        currentId = characters[index].id;
        currentObject = sceneCharacter ? sceneCharacter : Instantiate(characters[index].prefab, transform);
    }

    private int IndexOf(string id)
    {
        for (int i = 0; i < characters.Length; i++)
            if (characters[i].id == id && characters[i].prefab)
                return i;
        return -1;
    }

    // 지금 캐릭터를 없애고 새 프리팹을 같은 부모·위치·회전에 만든다(c3). 같은 id면 아무것도 하지 않는다
    private bool TrySwitch(string id)
    {
        int index = IndexOf(id);
        if (index < 0)
            return false;
        if (id == currentId)
            return true;

        Transform parent = transform;
        Vector3 position = transform.position;
        Quaternion rotation = transform.rotation;
        if (currentObject)
        {
            parent = currentObject.transform.parent;
            position = currentObject.transform.position;
            rotation = currentObject.transform.rotation;
            // 비활성화로 OnDisable(Current 해제)을 지금 일으킨 뒤 없앤다. Destroy는 프레임 끝이라 새 캐릭터와 겹치지 않게 한다
            currentObject.SetActive(false);
            Destroy(currentObject);
        }

        string oldId = currentId;
        currentObject = Instantiate(characters[index].prefab, position, rotation, parent);
        currentId = id;
        Debug.Log($"[캐릭터] {oldId} → {id}");
        return true;
    }

    // 명세 01 §3.6n·3.6r. 저장하지 않는다(3.6l). 같은 config.set 안에서 먼저 처리한다(08 c5)
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void RegisterConfigKeys()
    {
        SocketManager.RegisterConfigKey("character", value =>
        {
            string id = SocketManager.AsString(value);
            if (id == null || !instance || !instance.TrySwitch(id))
                return SocketManager.EConfigResult.Invalid;
            return SocketManager.EConfigResult.Handled;
        }, () => instance && instance.currentId != null ? (JToken)instance.currentId : null, first: true);
    }
}
