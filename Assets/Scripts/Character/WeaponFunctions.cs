using UnityEngine;

// 새 무기 기능은 이 클래스를 상속한 스크립트로 만들어 무기 프리팹에 붙이고 WeaponFunctions의 칸에 연결한다. 명세 10 w41a
public abstract class WeaponFunction : MonoBehaviour
{
    // 입력을 누를 때 불린다. 계속 켤지, 뒤집을지, 한 번만 할지는 이 스크립트가 정한다
    public abstract void Enter();

    // 입력을 뗄 때 불린다. 누른 채 입력 목록이 바뀌어도 불린다. 무기를 바꿔 오브젝트가 없어질 때는 불리지 않으므로 그때의 정리는 OnDestroy에 둔다
    public virtual void Exit() { }
}

// 무기 기능1∼3: 칸마다 켜고 끌 오브젝트와 실행할 WeaponFunction을 둔다. 명세 10 w35∼w41a. 배치: 무기 프리팹 루트
// 방송 화면: 누르는 동안 그 오브젝트가 나온다. 기본은 목록이 비어 아무것도 나오지 않는다(w48)
public class WeaponFunctions : MonoBehaviour
{
    public const int FuncCount = 3;

    [System.Serializable]
    private class FuncSlot
    {
        [Tooltip("누르는 동안만 켤 오브젝트")]
        public GameObject[] objects = new GameObject[0];
        [Tooltip("누르고 뗄 때 부를 스크립트(WeaponFunction 상속). 켜고 끄기·한 번 실행 같은 방식은 스크립트가 정한다")]
        public WeaponFunction[] functions = new WeaponFunction[0];
    }

    [Header("기능1")]
    [SerializeField] private FuncSlot func1 = new FuncSlot();
    [Header("기능2")]
    [SerializeField] private FuncSlot func2 = new FuncSlot();
    [Header("기능3")]
    [SerializeField] private FuncSlot func3 = new FuncSlot();

    private readonly bool[] entered = new bool[FuncCount];

    private void Awake()
    {
        for (int f = 1; f <= FuncCount; f++) // 붙일 때 모두 끈다(w41)
            SetObjects(Slot(f).objects, false);
    }

    private FuncSlot Slot(int func) => func switch { 1 => func1, 2 => func2, _ => func3 };

    // func는 1∼FuncCount. 같은 기능에 입력이 여럿이어도 Enter와 Exit는 번갈아 한 번씩만 부른다(w40)
    public void SetPressed(int func, bool pressed)
    {
        if (entered[func - 1] == pressed)
            return;
        entered[func - 1] = pressed;
        FuncSlot slot = Slot(func);
        SetObjects(slot.objects, pressed);
        for (int i = 0; i < slot.functions.Length; i++)
            if (slot.functions[i])
                Run(slot.functions[i], pressed);
    }

    public void ExitAll()
    {
        for (int f = 1; f <= FuncCount; f++)
            SetPressed(f, false);
    }

    private static void SetObjects(GameObject[] objects, bool value)
    {
        for (int i = 0; i < objects.Length; i++)
            if (objects[i])
                objects[i].SetActive(value);
    }

    // 기능 스크립트의 오류가 트래킹·입력 처리를 멈추지 않게 막는다
    private static void Run(WeaponFunction function, bool pressed)
    {
        try
        {
            if (pressed)
                function.Enter();
            else
                function.Exit();
        }
        catch (System.Exception e)
        {
            Debug.LogError($"[무기] 기능 {function.GetType().Name} 오류: {e.GetType().Name} {e.Message}", function);
        }
    }
}
