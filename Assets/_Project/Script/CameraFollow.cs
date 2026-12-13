using UnityEngine;

public class CameraFollow : MonoBehaviour
{
    public Transform target;

    public Vector3 offset = new Vector3(0f, 4f, -10f);

    public float positionSmoothSpeed = 5f;
    public float rotationSmoothSpeed = 5f;
    public float ertefa = 5;

    private void Start()
    {
        transform.position = target.TransformPoint(offset);
        transform.rotation = Quaternion.LookRotation(target.position - transform.position);
    }
    void LateUpdate()
    {
        if (target == null)
        {
            return;
        }

        Vector3 desiredPosition =
            target.TransformPoint(offset);

        transform.position = Vector3.Lerp(
            transform.position,
            desiredPosition+ new Vector3(0,ertefa,0),
            positionSmoothSpeed * Time.deltaTime
        );

        Quaternion desiredRotation =
            Quaternion.LookRotation(
                target.position - transform.position + new Vector3(0,ertefa,0)
            );

        transform.rotation = Quaternion.Slerp(
            transform.rotation,
            desiredRotation,
            rotationSmoothSpeed * Time.deltaTime
        );
    }
}