using UnityEngine;

// 명세 01 §3.6i: SocketManager가 캐릭터 구체 타입 없이 보정 키를 처리하기 위한 연결점.
// 실패 문장은 구현 쪽이 SocketManager.Report로 보낸다(3.6j)
public interface ICalibration
{
    bool RootLocked { get; set; }
    EUpperMode UpperMode { get; set; } // 명세 01 §3.6o
    bool Away { get; set; } // 수동 자리비움. 명세 01 §3.6o, 06 a15
    StanceKey[] StanceKeys { get; set; } // 명세 01 §3.6p, 06 a22. 통째로 바꾸면 자세는 0
    void Recenter();
    void RecenterHead();
    void RecenterBody();
}

// 명세 06 a5. 이름이 컨트롤러 키 upper_mode의 값이다
public enum EUpperMode
{
    tracking,
    animation,
}

// 명세 06 a22. 이름이 stance_keys 항목 input의 값이다
public enum EStanceInput
{
    key,
    mouse,
}

// 자세 키 대응 항목(명세 06 a22). 범위는 key 0∼255, mouse 1∼5, stance 0 이상(명세 01 3.6p)
[System.Serializable]
public struct StanceKey
{
    [SerializeField] private EStanceInput input;
    [SerializeField] private int code;
    [SerializeField] private int stance;

    public EStanceInput Input => input;
    public int Code => code;
    public int Stance => stance;

    public StanceKey(EStanceInput input, int code, int stance)
    {
        this.input = input;
        this.code = code;
        this.stance = stance;
    }

    public bool InRange =>
        stance >= 0 && (input == EStanceInput.key ? code >= 0 && code <= 255 : code >= 1 && code <= 5);
}
