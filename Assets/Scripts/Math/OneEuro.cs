using System;
using UnityEngine;


// One Euro Filter (1€ Filter)
// 알고리즘: Casiez, Roussel, Vogel, "1€ Filter: A Simple Speed-based Low-pass Filter
//           for Noisy Input in Interactive Systems", CHI 2012.
// 구현: Claude Code(Anthropic)가 논문 수식으로 작성한 뼈대를 바탕으로 작성. 외부 구현 코드는 복사하지 않음.
// 라이선스: 이 프로젝트(MIT)를 따른다.

namespace MyMath
{
    [Serializable]
    public class OneEuro
    {
        //[SerializeField] [Range(0.0f, 10f)] private float beta = 0f;
        [SerializeField] private float dCutoff = 1f;
        float prevX, prevDx;
        bool init;

        static float Alpha(float cutoff, float dt)
        {
            float tau = 1f / (2f * Mathf.PI * cutoff);
            return 1f / (1f + tau / dt);
        }

        public float Filter(float x, float dt, float minCutoff, float beta)
        {
            if (!init)
            {
                prevX = x;
                init = true;
                return x;
            }

            if (dt <= 0f) return prevX;

            float dx = (x - prevX) / dt;
            prevDx = Mathf.Lerp(prevDx, dx, Alpha(dCutoff, dt)); // 1. 속도 스무딩
            float cutoff = minCutoff + beta * Mathf.Abs(prevDx); // 2. 속도 →    cutoff
            prevX = Mathf.Lerp(prevX, x, Alpha(cutoff, dt)); // 3∼4
            return prevX;
        }

        public void Reset() => init = false;
    }


    public class EuroVector3
    {
        private OneEuro x = new();
        private OneEuro y = new();
        private OneEuro z = new();

        public Vector3 FilterVector(float _x, float _y, float _z, float dt, float minCutoff, float beta)
        {
            return new Vector3(x.Filter(_x, dt, minCutoff, beta), y.Filter(_y, dt, minCutoff, beta), z.Filter(_z, dt, minCutoff, beta));
        }

        public Vector3 FilterVector(Vector3 pos, float dt, float minCutoff, float beta)
        {
            return FilterVector(pos.x, pos.y, pos.z, dt, minCutoff, beta);
        }

        public void Reset()
        {
            x.Reset();
            y.Reset();
            z.Reset();
        }
    }


    // 같은 시각에 들어오는 점 묶음의 필터. dt는 timestamp(ms) 차이.
    // 꺼져 있으면 받은 값을 그대로 내보내고, 다시 켜지면 이전 상태 없이 새로 시작한다(이슈 #4).
    public class EuroPoints
    {
        private readonly EuroVector3[] filter;
        private uint prevTimestamp;
        private bool needReset = true;

        public EuroPoints(int count)
        {
            filter = new EuroVector3[count];
            for (int i = 0; i < count; i++)
                filter[i] = new EuroVector3();
        }

        public void Reset() => needReset = true;

        public void Filter(Vector3[] raw, Vector3[] output, uint timestamp, bool enabled, float minCutoff, float beta)
        {
            if (!enabled)
            {
                Array.Copy(raw, output, filter.Length);
                needReset = true;
                return;
            }

            float dt = NextDt(timestamp);
            for (int i = 0; i < filter.Length; i++)
                output[i] = filter[i].FilterVector(raw[i], dt, minCutoff, beta);
        }

        public Vector3 Filter(Vector3 raw, uint timestamp, bool enabled, float minCutoff, float beta)
        {
            if (!enabled)
            {
                needReset = true;
                return raw;
            }

            return filter[0].FilterVector(raw, NextDt(timestamp), minCutoff, beta);
        }

        private float NextDt(uint timestamp)
        {
            float dt = 0f;
            if (needReset)
            {
                foreach (EuroVector3 f in filter) f.Reset();
                needReset = false;
            }
            else
                dt = (timestamp - prevTimestamp) / 1000f;
            prevTimestamp = timestamp;
            return dt;
        }
    }
}
