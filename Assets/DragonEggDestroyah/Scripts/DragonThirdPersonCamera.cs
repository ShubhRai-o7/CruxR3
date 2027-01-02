using UnityEngine;

public class DragonThirdPersonCamera : MonoBehaviour
{
    [Header("Target")]
    [SerializeField] private Transform target;
    [SerializeField] private Vector3 lookOffset = new Vector3(0f, 1.0f, 0f);

    [Header("Camera Position")]
    [SerializeField] private float distance = 7.5f;
    [SerializeField] private float minDistance = 3.5f;
    [SerializeField] private float maxDistance = 12f;
    [SerializeField] private float pitch = 16f;
    [SerializeField] private float minPitch = -5f;
    [SerializeField] private float maxPitch = 55f;

    [Header("Mouse Orbit - Old Input Manager")]
    [SerializeField] private float mouseSensitivity = 3f;
    [SerializeField] private float zoomSpeed = 3f;
    [SerializeField] private float recenterSpeed = 3f;

    [Header("Smoothing and Collision")]
    [SerializeField] private float positionSmoothTime = 0.12f;
    [SerializeField] private float rotationSpeed = 12f;
    [SerializeField] private float collisionRadius = 0.22f;
    [SerializeField] private float collisionPadding = 0.15f;
    [SerializeField] private LayerMask obstacleMask = ~0;

    private float yaw;
    private float yawVelocity;
    private Vector3 positionVelocity;

    private void Start()
    {
        if (target == null)
        {
            Debug.LogError("DragonThirdPersonCamera: assign the dragon root as Target.", this);
            enabled = false;
            return;
        }

        yaw = target.eulerAngles.y;
        Vector3 focus = GetFocusPoint();
        Quaternion rotation = Quaternion.Euler(pitch, yaw, 0f);
        transform.position = focus - rotation * Vector3.forward * distance;
        transform.rotation = Quaternion.LookRotation(focus - transform.position, Vector3.up);
    }

    private void LateUpdate()
    {
        if (target == null)
            return;

        if (Input.GetMouseButton(1))
        {
            yaw += Input.GetAxisRaw("Mouse X") * mouseSensitivity;
            pitch -= Input.GetAxisRaw("Mouse Y") * mouseSensitivity;
        }
        else
        {
            // When orbit is released, ease back behind the dragon.
            yaw = Mathf.SmoothDampAngle(yaw, target.eulerAngles.y, ref yawVelocity, 1f / Mathf.Max(0.1f, recenterSpeed));
        }

        pitch = Mathf.Clamp(pitch, minPitch, maxPitch);
        distance -= Input.GetAxis("Mouse ScrollWheel") * zoomSpeed;
        distance = Mathf.Clamp(distance, minDistance, maxDistance);

        Vector3 focus = GetFocusPoint();
        Quaternion cameraRotation = Quaternion.Euler(pitch, yaw, 0f);
        Vector3 direction = -(cameraRotation * Vector3.forward);
        Vector3 wantedPosition = focus + direction * distance;
        wantedPosition = CheckCameraCollision(focus, wantedPosition);

        transform.position = Vector3.SmoothDamp(transform.position, wantedPosition, ref positionVelocity, positionSmoothTime);

        Vector3 lookDirection = focus - transform.position;
        if (lookDirection.sqrMagnitude > 0.001f)
        {
            Quaternion wantedRotation = Quaternion.LookRotation(lookDirection, Vector3.up);
            transform.rotation = Quaternion.Slerp(transform.rotation, wantedRotation, rotationSpeed * Time.deltaTime);
        }
    }

    private Vector3 GetFocusPoint()
    {
        return target.position + lookOffset;
    }

    private Vector3 CheckCameraCollision(Vector3 focus, Vector3 wantedPosition)
    {
        Vector3 toCamera = wantedPosition - focus;
        float wantedDistance = toCamera.magnitude;
        if (wantedDistance <= 0.01f)
            return wantedPosition;

        Vector3 direction = toCamera / wantedDistance;
        RaycastHit[] hits = Physics.SphereCastAll(focus, collisionRadius, direction,
            wantedDistance, obstacleMask, QueryTriggerInteraction.Ignore);

        float closestDistance = wantedDistance;
        foreach (RaycastHit hit in hits)
        {
            if (hit.transform == target || hit.transform.IsChildOf(target))
                continue;

            if (hit.distance < closestDistance)
                closestDistance = hit.distance;
        }

        float finalDistance = Mathf.Max(0.5f, closestDistance - collisionPadding);
        return focus + direction * finalDistance;
    }
}
