using UnityEngine;

public sealed class MenuTreeMotion : MonoBehaviour
{
    [SerializeField, Min(0.1f)] private float speed = 8f;
    [SerializeField] private float recycleZ = -18f;
    [SerializeField] private float startZ = 90f;

    public void SetSpeed(float movementSpeed)
    {
        speed = Mathf.Max(0.1f, movementSpeed);
    }

    private void Update()
    {
        transform.position += Vector3.back * (speed * Time.deltaTime);
        if (transform.position.z > recycleZ)
        {
            return;
        }

        var position = transform.position;
        position.z = startZ;
        transform.position = position;
    }
}
