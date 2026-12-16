using UnityEngine;

// 새 무기 기능은 이 클래스를 상속한 스크립트로 만들어 무기 프리팹에 붙이고 WeaponFunctions의 칸에 연결한다. 명세 10 w41a
public abstract class WeaponFunction : MonoBehaviour
{
    // hold·once는 누를 때마다, toggle은 켜질 때 불린다. once로 켜져 있는 동안 다시 눌러도 불린다(연사)
    public abstract void On();

    // 켜진 기능이 꺼질 때 한 번 불린다. 무기를 바꿔 오브젝트가 없어질 때는 불리지 않으므로 그때의 정리는 OnDestroy에 둔다
    public virtual void Off() { }
}

// 무기 기능1∼3: 칸마다 켜고 끌 오브젝트와 실행할 WeaponFunction을 둔다. 명세 10 w35∼w41a. 배치: 무기 프리팹 루트
// 방송 화면: 기능이 켜진 동안 그 오브젝트가 나온다. 기본은 목록이 비어 아무것도 나오지 않는다(w48)
public class WeaponFunctions : MonoBehaviour
{
    public const int FuncCount = 3;

    public enum EType { hold, toggle, once }

    [System.Serializable]
    private class FuncSlot
    {
        [Tooltip("기능이 켜지면 켜고 꺼지면 끌 오브젝트")]
        public GameObject[] objects = new GameObject[0];
        [Tooltip("기능이 켜지고 꺼질 때 부를 스크립트(WeaponFunction 상속). 위 목록과 함께 비면 이 기능은 없는 것으로 본다")]
        public WeaponFunction[] functions = new WeaponFunction[0];
        [Tooltip("once 방식으로 켰을 때 꺼지기까지의 시간(초). 0이면 켜자마자 끈다")]
        [Min(0f)] public float onceSeconds = 0.5f;
    }

    [Header("기능1")]
    [SerializeField] private FuncSlot func1 = new FuncSlot();
    [Header("기능2")]
    [SerializeField] private FuncSlot func2 = new FuncSlot();
    [Header("기능3")]
    [SerializeField] private FuncSlot func3 = new FuncSlot();

    private readonly bool[] on = new bool[FuncCount];
    private readonly float[] remain = new float[FuncCount]; // once로 켠 뒤 꺼질 때까지 남은 시간. 0이면 없음

    private void Awake()
    {
        for (int f = 1; f <= FuncCount; f++) // 붙일 때 모두 끈다(w41)
            SetObjects(Slot(f).objects, false);
    }

    private FuncSlot Slot(int func) => func switch { 1 => func1, 2 => func2, _ => func3 };

    // func는 1∼FuncCount. 오브젝트나 스크립트가 하나라도 있어야 쓸 수 있다(w41)
    public bool HasFunc(int func)
    {
        if (func < 1 || func > FuncCount)
            return false;
        FuncSlot slot = Slot(func);
        for (int i = 0; i < slot.objects.Length; i++)
            if (slot.objects[i])
                return true;
        for (int i = 0; i < slot.functions.Length; i++)
            if (slot.functions[i])
                return true;
        return false;
    }

    public void Press(int func, EType type)
    {
        if (!HasFunc(func))
            return;
        switch (type)
        {
            case EType.hold: SetOn(func, true); break;
            case EType.toggle: SetOn(func, !on[func - 1]); break;
            case EType.once:
                SetOn(func, true);
                float seconds = Slot(func).onceSeconds;
                if (seconds > 0f)
                    remain[func - 1] = seconds; // 켜져 있을 때 다시 누르면 처음부터 센다
                else
                    SetOn(func, false);
                break;
        }
    }

    public void Release(int func, EType type)
    {
        if (type == EType.hold && HasFunc(func))
            SetOn(func, false);
    }

    public void AllOff()
    {
        for (int f = 1; f <= FuncCount; f++)
            SetOn(f, false);
    }

    private void SetOn(int func, bool value)
    {
        remain[func - 1] = 0f;
        if (!value && !on[func - 1])
            return;
        on[func - 1] = value;
        FuncSlot slot = Slot(func);
        SetObjects(slot.objects, value);
        for (int i = 0; i < slot.functions.Length; i++)
            if (slot.functions[i])
                Run(slot.functions[i], value);
    }

    private static void SetObjects(GameObject[] objects, bool value)
    {
        for (int i = 0; i < objects.Length; i++)
            if (objects[i])
                objects[i].SetActive(value);
    }

    // 기능 스크립트의 오류가 트래킹·입력 처리를 멈추지 않게 막는다
    private static void Run(WeaponFunction function, bool value)
    {
        try
        {
            if (value)
                function.On();
            else
                function.Off();
        }
        catch (System.Exception e)
        {
            Debug.LogError($"[무기] 기능 {function.GetType().Name} 오류: {e.GetType().Name} {e.Message}", function);
        }
    }

    private void Update()
    {
        for (int i = 0; i < FuncCount; i++)
        {
            if (remain[i] <= 0f)
                continue;
            remain[i] -= Time.deltaTime;
            if (remain[i] <= 0f)
                SetOn(i + 1, false);
        }
    }
}
