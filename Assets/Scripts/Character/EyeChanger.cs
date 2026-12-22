using System;
using UnityEngine;

//사용자 제작.
//건드리지 마세요.
public class EyeChanger : MonoBehaviour
{
    [SerializeField] private Texture[] eyes;
    [SerializeField] private SkinnedMeshRenderer eyeMesh;
    private int eyeIndex;
    private Material eyeMat;

    private bool isBlinked;


    private void Awake()
    {
        if (eyeMesh)
        {
            eyeMat = eyeMesh.materials[0];
            return;
        }

        EyeGazeUvDriver driver = GetComponentInParent<EyeGazeUvDriver>(true);
        if (!driver || !driver.TargetRenderer)
        {
            Debug.LogWarning("[EyeChanger] 체형에서 눈 메시를 찾지 못했습니다. 체형 프리팹의 EyeGazeUvDriver를 확인하세요.");
            enabled = false;
            return;
        }
        eyeMat = driver.TargetRenderer.materials[driver.MaterialIndex];
    }

    private void Update()
    {
        float shape = FaceReceiveManager.Instance.Frame.BlendShapes[(int)EFaceBlendShape.eyeBlinkLeft];
        if (!isBlinked && shape > 0.9f)
        {
            isBlinked = true;
            eyeMat.mainTexture = eyes[eyeIndex];
            eyeIndex = (eyeIndex + 1) % eyes.Length;
        }
        else if (isBlinked && shape < 0.5f)
        {
            isBlinked = false;
        }
    }
}
