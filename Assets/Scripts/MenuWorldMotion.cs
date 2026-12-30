using UnityEngine;

public sealed class MenuWorldMotion : MonoBehaviour
{
    [SerializeField, Min(0f)] private float speed = 0.16f;
    private Renderer targetRenderer;
    private Material scrollingMaterial;
    private Vector2 textureOffset;

    private void Awake()
    {
        targetRenderer = GetComponent<Renderer>();
        if (targetRenderer != null)
        {
            scrollingMaterial = targetRenderer.material;
            textureOffset = scrollingMaterial.GetTextureOffset("_BaseMap");
        }
    }

    private void Update()
    {
        if (scrollingMaterial == null)
        {
            return;
        }

        textureOffset.y = Mathf.Repeat(textureOffset.y - speed * Time.deltaTime, 1f);
        scrollingMaterial.SetTextureOffset("_BaseMap", textureOffset);
    }

    private void OnDestroy()
    {
        if (scrollingMaterial != null)
        {
            Destroy(scrollingMaterial);
        }
    }
}
