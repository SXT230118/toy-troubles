using UnityEngine;

public class SlowCameraSway : MonoBehaviour
{
    public float amount = 0.15f;
    public float speed = 0.3f;
    Vector3 start;

    void Start() { start = transform.position; }

    void Update()
    {
        float x = Mathf.Sin(Time.time * speed) * amount;
        transform.position = start + new Vector3(x, 0f, 0f);
    }
}