using UnityEngine;

public sealed class MainMenuTankMotion : MonoBehaviour
{
    [SerializeField, Min(0.1f)] private float speed = 2.2f;
    [SerializeField] private float startZ = 20f;
    [SerializeField] private float endZ = -15f;
    [SerializeField] private float groundY = -0.75f;

    public float Speed => speed;
    public float StartZ => startZ;
    public float EndZ => endZ;
    public float GroundY => groundY;

    public void Configure(float movementSpeed, float resetZ, float destinationZ, float surfaceY)
    {
        speed = Mathf.Max(0.1f, movementSpeed);
        startZ = resetZ;
        endZ = destinationZ;
        groundY = surfaceY;
    }

    private void Start()
    {
        var position = transform.position;
        position.z = startZ;
        transform.position = position;
    }

    private void Update()
    {
        transform.position += Vector3.back * (speed * Time.deltaTime);
        if (transform.position.z > endZ)
        {
            return;
        }

        var position = transform.position;
        position.z = startZ;
        position.y = groundY;
        transform.position = position;
    }
}
