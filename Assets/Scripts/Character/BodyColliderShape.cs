using UnityEngine;

// 팔 IK의 손목·팔꿈치·아래팔이 몸에 파묻히지 않게 하는 몸 모양(명세 02 m37b·m37d). 캐릭터 프리팹에 붙인다. 없으면 기능이 꺼진다.
// Unity 물리 Collider가 아니라 계산만 하며, Scene 뷰 Gizmo로만 보인다(Game 뷰·방송 화면에 안 나옴).
public class BodyColliderShape : MonoBehaviour
{
    [System.Serializable]
    private struct Sphere
    {
        public HumanBodyBones bone;
        public Vector3 offset; // 뼈 로컬 좌표
        public float radius;   // 뼈 월드 스케일 곱해서 씀
    }

    [System.Serializable]
    private struct Capsule
    {
        public HumanBodyBones bone;
        public Vector3 offsetA; // 뼈 로컬 좌표
        public Vector3 offsetB;
        public float radius;
    }

    [SerializeField] private Sphere head = new() { bone = HumanBodyBones.Head, offset = new Vector3(0f, 0.1f, 0f), radius = 0.12f };
    [SerializeField] private Capsule chest = new() { bone = HumanBodyBones.Chest, offsetA = new Vector3(0f, -0.05f, 0f), offsetB = new Vector3(0f, 0.1f, 0f), radius = 0.12f };
    [SerializeField] private Capsule belly = new() { bone = HumanBodyBones.Spine, offsetA = new Vector3(0f, -0.1f, 0f), offsetB = new Vector3(0f, 0.05f, 0f), radius = 0.12f };

    private Animator animator;

    public void Init(Animator animator)
    {
        this.animator = animator;
    }

    // point가 모양 안이면 가장 가까운 표면 밖으로 민 위치를 돌려준다
    public Vector3 Push(Vector3 point)
    {
        if (!animator)
            return point;
        Vector3 forward = animator.transform.forward;
        if (TryGetSphere(head, out Vector3 c, out float r))
            point = PushOut(point, c, c, r, forward);
        if (TryGetCapsule(chest, out Vector3 a, out Vector3 b, out r))
            point = PushOut(point, a, b, r, forward);
        if (TryGetCapsule(belly, out a, out b, out r))
            point = PushOut(point, a, b, r, forward);
        return point;
    }

    // point가 모양 안으로 파묻힌 깊이(월드 단위). 밖이면 0
    public float Depth(Vector3 point)
    {
        if (!animator)
            return 0f;
        float depth = 0f;
        if (TryGetSphere(head, out Vector3 c, out float r))
            depth = Mathf.Max(depth, r - Vector3.Distance(point, c));
        if (TryGetCapsule(chest, out Vector3 a, out Vector3 b, out r))
            depth = Mathf.Max(depth, r - Vector3.Distance(point, Closest(point, a, b)));
        if (TryGetCapsule(belly, out a, out b, out r))
            depth = Mathf.Max(depth, r - Vector3.Distance(point, Closest(point, a, b)));
        return depth;
    }

    private static Vector3 Closest(Vector3 p, Vector3 a, Vector3 b)
    {
        Vector3 ab = b - a;
        float len2 = ab.sqrMagnitude;
        float k = len2 > 1e-10f ? Mathf.Clamp01(Vector3.Dot(p - a, ab) / len2) : 0f;
        return a + ab * k;
    }

    private static Vector3 PushOut(Vector3 p, Vector3 a, Vector3 b, float radius, Vector3 forward)
    {
        Vector3 closest = Closest(p, a, b);
        Vector3 d = p - closest;
        float dist = d.magnitude;
        if (dist >= radius)
            return p;
        if (dist < 1e-6f)
            d = forward; // 축 위에 정확히 있으면 캐릭터 앞쪽으로
        else
            d /= dist;
        return closest + d * radius;
    }

    private bool TryGetSphere(Sphere s, out Vector3 center, out float radius)
    {
        center = default;
        radius = 0f;
        Transform t = animator.GetBoneTransform(s.bone);
        if (!t || s.radius <= 0f)
            return false;
        center = t.TransformPoint(s.offset);
        radius = s.radius * t.lossyScale.x;
        return true;
    }

    private bool TryGetCapsule(Capsule c, out Vector3 a, out Vector3 b, out float radius)
    {
        a = b = default;
        radius = 0f;
        Transform t = animator.GetBoneTransform(c.bone);
        if (!t || c.radius <= 0f)
            return false;
        a = t.TransformPoint(c.offsetA);
        b = t.TransformPoint(c.offsetB);
        radius = c.radius * t.lossyScale.x;
        return true;
    }

#if UNITY_EDITOR
    private void OnDrawGizmos()
    {
        Camera cam = Camera.current;
        if (!cam || cam.cameraType != CameraType.SceneView)
            return;
        Animator anim = animator ? animator : GetComponentInParent<Animator>();
        if (!anim)
            anim = GetComponentInChildren<Animator>();
        if (!anim)
            return;

        Animator previous = animator;
        animator = anim;
        Gizmos.color = new Color(1f, 0.5f, 0f, 1f);
        if (TryGetSphere(head, out Vector3 c, out float r))
            Gizmos.DrawWireSphere(c, r);
        if (TryGetCapsule(chest, out Vector3 a, out Vector3 b, out r))
            DrawCapsule(a, b, r);
        if (TryGetCapsule(belly, out a, out b, out r))
            DrawCapsule(a, b, r);
        animator = previous;
    }

    private static void DrawCapsule(Vector3 a, Vector3 b, float r)
    {
        Gizmos.DrawWireSphere(a, r);
        Gizmos.DrawWireSphere(b, r);
        Vector3 axis = (b - a).normalized;
        if (axis.sqrMagnitude < 0.5f)
            return;
        Vector3 u = Vector3.Cross(axis, Vector3.up);
        if (u.sqrMagnitude < 1e-4f)
            u = Vector3.Cross(axis, Vector3.right);
        u = u.normalized * r;
        Vector3 v = Vector3.Cross(axis, u);
        Gizmos.DrawLine(a + u, b + u);
        Gizmos.DrawLine(a - u, b - u);
        Gizmos.DrawLine(a + v, b + v);
        Gizmos.DrawLine(a - v, b - v);
    }
#endif
}
