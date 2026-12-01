// 명세 01 §3.6i: SocketManager가 캐릭터 구체 타입 없이 보정 키를 처리하기 위한 연결점.
// 실패 문장은 구현 쪽이 SocketManager.Report로 보낸다(3.6j)
public interface ICalibration
{
    bool RootLocked { get; set; }
    EUpperMode UpperMode { get; set; } // 명세 01 §3.6o
    bool Away { get; set; } // 수동 자리비움. 명세 01 §3.6o, 06 a15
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
