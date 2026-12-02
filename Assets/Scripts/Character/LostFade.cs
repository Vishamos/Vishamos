using UnityEngine;

// 놓침 복귀 계산(명세 02 m25): 놓친 시간을 세다가 hold 뒤 duration에 걸쳐 0→1, 다시 잡히면 1→0.
// Return은 SmoothStep을 거친 값(0 = 트래킹 자세, 1 = Animator 자세·기본값). default는 0이므로 시작 자세가 Animator면 new(1f)로 만든다(명세 06 a8).
public struct LostFade
{
    private float lostTime;
    private float returnWeight;

    public LostFade(float initial)
    {
        lostTime = 0f;
        returnWeight = initial;
    }

    public float Return => Mathf.SmoothStep(0f, 1f, returnWeight);

    public void Update(bool tracked, float hold, float duration)
    {
        float dt = Time.deltaTime;
        if (tracked)
        {
            lostTime = 0f;
            returnWeight = Mathf.MoveTowards(returnWeight, 0f, dt / duration);
        }
        else
        {
            lostTime += dt;
            if (lostTime > hold)
                returnWeight = Mathf.MoveTowards(returnWeight, 1f, dt / duration);
        }
    }
}
