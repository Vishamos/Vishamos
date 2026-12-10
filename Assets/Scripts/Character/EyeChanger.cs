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
        eyeMat = eyeMesh.materials[0];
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
