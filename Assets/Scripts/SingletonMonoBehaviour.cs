using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class SingletonMonoBehaviour<T> : MonoBehaviour where T : SingletonMonoBehaviour<T>
{
    static public T Instance { get; private set; }
    private void Awake()
    {
        if (Instance == null)
        {
            Instance = (T)this;
            OnAwake();
        }
        else if (Instance != this)
        {
            // 오브젝트째 지우면 같은 오브젝트의 다른 컴포넌트(예: 캐릭터 모델)까지 사라진다
            Debug.LogWarning($"[{typeof(T).Name}] 이미 있어 {name}의 것은 지웁니다. 씬에 하나만 두세요.");
            Destroy(this);
        }
    }

    private void Start()
    {
        if(Instance == (T)this)
        {
            OnStart();
        }
    }

    private void Update()
    {
        
    }

    virtual protected void OnAwake()
    {
    }
    virtual protected void OnStart()
    {
    }
}
