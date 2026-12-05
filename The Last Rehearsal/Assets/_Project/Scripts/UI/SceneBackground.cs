using UnityEngine;

/// <summary>
/// Fits a real scene sprite to the orthographic game camera in both edit and play mode.
/// The renderer stays visible and selectable in Scene view without running the game.
/// </summary>
[ExecuteAlways]
[DisallowMultipleComponent]
[RequireComponent(typeof(SpriteRenderer))]
public sealed class SceneBackground : MonoBehaviour
{
    [SerializeField] private Camera targetCamera;
    [SerializeField] private bool autoFit = true;
    [SerializeField] private SpriteRenderer foreground;
    [SerializeField] private Sprite[] loopFrames;
    [SerializeField, Min(1f)] private float framingZoom = 1f;
    [SerializeField] private Vector2 framingOffset;

    private SpriteRenderer backgroundRenderer;

    public void ShowLoopFrame(int index)
    {
        if (loopFrames == null || index < 0 || index >= loopFrames.Length || loopFrames[index] == null) return;
        // Each Loop frame already includes its close-up crop.
        framingZoom = 1f;
        framingOffset = Vector2.zero;
        ShowFittedSprite(loopFrames[index]);
    }

    public void ShowFittedSprite(Sprite sprite)
    {
        if (foreground != null) foreground.enabled = false;
        if (backgroundRenderer == null) backgroundRenderer = GetComponent<SpriteRenderer>();
        backgroundRenderer.sprite = sprite;
        autoFit = true;
        FitToCamera();
    }

    private void OnEnable()
    {
#if UNITY_EDITOR
        RestoreMirrorBackdropInPlayMode();
#endif
        if (autoFit)
            FitToCamera();
    }

#if UNITY_EDITOR
    private void RestoreMirrorBackdropInPlayMode()
    {
        if (!Application.isPlaying || gameObject.scene.name != "SCN_02_Mirror" || name != "BG_Background") return;
        var backdrop = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Sprites/镜子背景图.png");
        if (backdrop == null) return;

        backgroundRenderer = GetComponent<SpriteRenderer>();
        if (foreground == null)
        {
            var furniture = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Sprites/镜子.png");
            if (furniture == null) return;
            var layer = new GameObject("MirrorFurniture (Play Mode)");
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(layer, gameObject.scene);
            layer.transform.SetPositionAndRotation(transform.position, transform.rotation);
            layer.transform.localScale = new Vector3(0.6f, 0.6f, 1f);
            foreground = layer.AddComponent<SpriteRenderer>();
            foreground.sprite = furniture;
            foreground.sharedMaterial = backgroundRenderer.sharedMaterial;
            foreground.sortingLayerID = backgroundRenderer.sortingLayerID;
            foreground.sortingOrder = backgroundRenderer.sortingOrder + 1;
        }
        backgroundRenderer.enabled = true;
        backgroundRenderer.sprite = backdrop;
        autoFit = true;
    }
#endif

    private void Update()
    {
        if (autoFit)
            FitToCamera();
    }

    [ContextMenu("Fit Background To Camera")]
    private void FitToCamera()
    {
        if (backgroundRenderer == null)
            backgroundRenderer = GetComponent<SpriteRenderer>();

        if (targetCamera == null)
            targetCamera = Camera.main;

        if (targetCamera == null || !targetCamera.orthographic || backgroundRenderer.sprite == null)
            return;

        var bounds = backgroundRenderer.sprite.bounds;
        var height = targetCamera.orthographicSize * 2f;
        if (bounds.size.x <= 0f || bounds.size.y <= 0f || height <= 0f || targetCamera.aspect <= 0f)
            return;

        // Cover the camera view, preserving the original image ratio (crop, never stretch).
        // Backgrounds are scene-root objects, so local scale is also their world scale.
        var scale = Mathf.Max(height * targetCamera.aspect / bounds.size.x, height / bounds.size.y)
            * Mathf.Max(1f, framingZoom);
        var desiredScale = new Vector3(scale, scale, 1f);
        var cameraPosition = targetCamera.transform.position;
        var desiredPosition = new Vector3(
            cameraPosition.x - bounds.center.x * scale + framingOffset.x * height,
            cameraPosition.y - bounds.center.y * scale + framingOffset.y * height,
            transform.position.z);

        // Avoid needless scene edits when the camera and sprite have not changed.
        if (transform.localScale != desiredScale)
            transform.localScale = desiredScale;
        if (transform.position != desiredPosition)
            transform.position = desiredPosition;
    }
}
