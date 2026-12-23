using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(Image))]
public sealed class VictoryBoardLoop : MonoBehaviour
{
    // The last two cells in the 6 by 5 sheet are empty.
    const int FrameCount = 28;
    static readonly int Frame = Shader.PropertyToID("_Frame");
    [SerializeField, Min(1)] float framesPerSecond = 12;
    Material animationMaterial;
    float playhead;
    int lastFrame;

    void Awake()
    {
        var image = GetComponent<Image>();
        animationMaterial = new Material(image.material);
        image.material = animationMaterial;
    }

    void OnEnable()
    {
        playhead = 0;
        lastFrame = 0;
        animationMaterial.SetFloat(Frame, 0);
    }

    void Update()
    {
        playhead = Mathf.Repeat(playhead + Time.unscaledDeltaTime * framesPerSecond, FrameCount);
        int frame = (int)playhead;
        if (frame == lastFrame) return;
        animationMaterial.SetFloat(Frame, frame);
        lastFrame = frame;
    }

    void OnDestroy()
    {
        if (animationMaterial) Destroy(animationMaterial);
    }
}
