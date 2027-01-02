using UnityEngine;

[RequireComponent(typeof(Rigidbody))]
public class DragonFlightController : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private Rigidbody body;
    [SerializeField] private DragonAnimatorController dragonAnimator;
    [SerializeField] private Transform leftWingForcePoint;
    [SerializeField] private Transform rightWingForcePoint;
    [SerializeField] private Transform tailForcePoint;

    [Header("Flight")]
    [SerializeField] private float liftCoefficient = 0.040f;
    [SerializeField] private float maxLiftAcceleration = 14f;
    [SerializeField] private float stallSpeed = 5f;
    [SerializeField] private float fullLiftSpeed = 15f;
    [SerializeField] private float airDrag = 0.006f;
    [SerializeField] private float maxSpeed = 28f;
    [SerializeField] private float diveLiftMultiplier = 0.32f;
    [SerializeField] private float diveAcceleration = 2.2f;
    [SerializeField] private float flapFrequency = 0.75f;
    [SerializeField] private float flapLiftAcceleration = 5.5f;
    [SerializeField] private float flapForwardAcceleration = 2.0f;

    [Header("Control Surface Strength")]
    [SerializeField] private float wingBankStrength = 0.62f;
    [SerializeField] private float tailPitchStrength = 0.0028f;
    [SerializeField] private float tailYawStrength = 0.0022f;
    [SerializeField] private float inputResponse = 9f;

    [Header("Wing Strokes")]
    [SerializeField] private float maxChargeTime = 1.1f;
    [SerializeField] private float minimumChargeTime = 0.12f;
    [SerializeField] private float takeoffForwardImpulse = 24f;
    [SerializeField] private float takeoffUpImpulse = 58f;
    [SerializeField] private float powerForwardImpulse = 15f;
    [SerializeField] private float powerUpImpulse = 13f;
    [SerializeField] private float cruiseAfterPowerStroke = 1.5f;

    [Header("Flight Assist")]
    [SerializeField] private float rollLevelStrength = 0.65f;
    [SerializeField] private float rollLevelDamping = 0.65f;
    [SerializeField] private float angularDamping = 0.10f;

    [Header("Ground Detection")]
    [SerializeField] private LayerMask groundMask = ~0;
    [SerializeField] private Vector3 groundCheckOffset = new Vector3(0f, -0.25f, 0f);
    [SerializeField] private float groundCheckRadius = 0.18f;
    [SerializeField] private float groundedDistance = 0.85f;
    [SerializeField] private float landingStartDistance = 2.1f;

    private bool grounded;
    private bool airborne;
    private bool landingStarted;
    private bool chargingSpace;
    private bool chargeStartedOnGround;
    private bool takeoffPending;
    private bool powerStrokePending;

    private float chargeTime;
    private float pendingCharge;
    private float lastPowerStrokeTime;

    private float bankInput;
    private float tailPitchInput;
    private float tailYawInput;

    private int flightMode;
    private float lastGroundContactTime;
    private float ignoreGroundUntil;

    private void Reset()
    {
        body = GetComponent<Rigidbody>();
        body.mass = 8f;
        body.useGravity = true;
        body.interpolation = RigidbodyInterpolation.Interpolate;
        body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        body.linearDamping = 0.05f;
        body.angularDamping = 0.25f;
    }

    private void Awake()
    {
        if (body == null)
            body = GetComponent<Rigidbody>();

        if (dragonAnimator == null)
            dragonAnimator = GetComponent<DragonAnimatorController>();

        if (body == null)
        {
            Debug.LogError("DragonFlightController needs a Rigidbody on the dragon root.", this);
            enabled = false;
            return;
        }

        body.useGravity = true;
        body.interpolation = RigidbodyInterpolation.Interpolate;
        body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        body.maxAngularVelocity = 5f;

        FindRigPoints();
    }

    private void Start()
    {
        bool foundGround = CheckGround(out RaycastHit groundHit);
        grounded = foundGround && groundHit.distance <= groundedDistance + 0.2f;
        airborne = !grounded;
        if (grounded)
            lastGroundContactTime = Time.time;

        if (GetComponent<Collider>() == null)
            Debug.LogWarning("Add a CapsuleCollider to the dragon root and fit it around the torso.", this);

        if (body.isKinematic)
            Debug.LogError("The dragon Rigidbody must not be Kinematic.", this);
        if (dragonAnimator != null)
        {
            dragonAnimator.SetGrounded(grounded);
            dragonAnimator.SetFlightMode(0);
            dragonAnimator.SetMoveSpeed(0f);
        }
    }

    private void Update()
    {
        ReadInput();
        UpdateFlightMode();

        if (dragonAnimator != null)
        {
            dragonAnimator.SetGrounded(grounded);
            dragonAnimator.SetMoveSpeed(body.linearVelocity.magnitude);
            dragonAnimator.SetFlightMode(flightMode);
        }
    }

    private void FixedUpdate()
    {
        // Apply the launch first so the ground check doesn't cancel takeoff on the same frame.
        ApplyPendingWingStroke();
        UpdateGroundState();

        if (!airborne || grounded)
            return;

        ApplyWingLiftAndDrag();
        ApplyTailControls();
        ApplyRollAssist();
    }

    private void ReadInput()
    {
        float wantedBank = 0f;
        if (Input.GetKey(KeyCode.Q)) wantedBank -= 1f;
        if (Input.GetKey(KeyCode.E)) wantedBank += 1f;
        bankInput = Mathf.MoveTowards(bankInput, wantedBank, inputResponse * Time.deltaTime);

        float wantedPitch = 0f;
        if (Input.GetKey(KeyCode.W)) wantedPitch += 1f;
        if (Input.GetKey(KeyCode.S)) wantedPitch -= 1f;
        tailPitchInput = Mathf.MoveTowards(tailPitchInput, wantedPitch, inputResponse * Time.deltaTime);

        float wantedYaw = 0f;
        if (Input.GetKey(KeyCode.A)) wantedYaw -= 1f;
        if (Input.GetKey(KeyCode.D)) wantedYaw += 1f;
        tailYawInput = Mathf.MoveTowards(tailYawInput, wantedYaw, inputResponse * Time.deltaTime);

        if (Input.GetKeyDown(KeyCode.Q) && airborne && dragonAnimator != null)
            dragonAnimator.PlayBankLeft();
        if (Input.GetKeyDown(KeyCode.E) && airborne && dragonAnimator != null)
            dragonAnimator.PlayBankRight();

        if (Input.GetKeyDown(KeyCode.W) && airborne && dragonAnimator != null)
            dragonAnimator.PlayTailPitchUp();
        if (Input.GetKeyDown(KeyCode.S) && airborne && dragonAnimator != null)
            dragonAnimator.PlayTailPitchDown();
        if (Input.GetKeyDown(KeyCode.A) && airborne && dragonAnimator != null)
            dragonAnimator.PlayTailYawLeft();
        if (Input.GetKeyDown(KeyCode.D) && airborne && dragonAnimator != null)
            dragonAnimator.PlayTailYawRight();

        if (Input.GetKeyDown(KeyCode.Space))
        {
            chargingSpace = true;
            chargeStartedOnGround = grounded;
            chargeTime = 0f;

            if (chargeStartedOnGround && dragonAnimator != null)
                dragonAnimator.PlayTakeoff();

            if (airborne)
                SetFlightMode(0);
        }

        if (chargingSpace && Input.GetKey(KeyCode.Space))
            chargeTime = Mathf.Min(chargeTime + Time.deltaTime, maxChargeTime);

        if (Input.GetKeyUp(KeyCode.Space) && chargingSpace)
        {
            chargingSpace = false;
            pendingCharge = Mathf.Clamp01(Mathf.Max(chargeTime, minimumChargeTime) / maxChargeTime);

            if (chargeStartedOnGround)
            {
                takeoffPending = true;
                grounded = false;
                airborne = true;
                landingStarted = false;
                lastPowerStrokeTime = Time.time;
                ignoreGroundUntil = Time.time + 0.45f;
                lastGroundContactTime = Time.time;
                SetFlightMode(0);
            }
            else if (airborne)
            {
                powerStrokePending = true;
                lastPowerStrokeTime = Time.time;
                SetFlightMode(0);
                if (dragonAnimator != null)
                    dragonAnimator.PlayPowerStroke();
            }
        }

        if (Input.GetKeyDown(KeyCode.LeftShift) || Input.GetKeyDown(KeyCode.RightShift))
            SetFlightMode(2);
    }

    private void ApplyPendingWingStroke()
    {
        if (takeoffPending)
        {
            float strength = Mathf.Lerp(0.7f, 1.25f, pendingCharge);
            body.AddForce(transform.forward * takeoffForwardImpulse * strength, ForceMode.Impulse);
            body.AddForce(transform.up * takeoffUpImpulse * strength, ForceMode.Impulse);
            takeoffPending = false;
        }

        if (powerStrokePending)
        {
            float strength = Mathf.Lerp(0.65f, 1.25f, pendingCharge);
            body.AddForce(transform.forward * powerForwardImpulse * strength, ForceMode.Impulse);
            body.AddForce(transform.up * powerUpImpulse * strength, ForceMode.Impulse);
            powerStrokePending = false;
        }
    }

    private void ApplyWingLiftAndDrag()
    {
        Vector3 velocity = body.linearVelocity;
        float speed = velocity.magnitude;
        float forwardSpeed = Mathf.Max(0f, Vector3.Dot(velocity, transform.forward));

        float liftBuildUp = Mathf.InverseLerp(stallSpeed, fullLiftSpeed, forwardSpeed);
        float lift = Mathf.Min(forwardSpeed * forwardSpeed * liftCoefficient * liftBuildUp, maxLiftAcceleration);

        // Powered flight gets a small lift pulse to match the downstroke animation.
        float flapPulse = 0f;
        if (flightMode == 0)
        {
            flapPulse = Mathf.Max(0f, Mathf.Sin(Time.time * flapFrequency * Mathf.PI * 2f));
            lift += flapPulse * flapLiftAcceleration;
            body.AddForce(transform.forward * flapPulse * flapForwardAcceleration, ForceMode.Acceleration);
        }

        lift = Mathf.Min(lift, maxLiftAcceleration);

        if (flightMode == 2)
            lift *= diveLiftMultiplier;

        float leftFactor = 1f - bankInput * wingBankStrength;
        float rightFactor = 1f + bankInput * wingBankStrength;

        Vector3 leftPoint = leftWingForcePoint != null
            ? leftWingForcePoint.position
            : transform.position - transform.right * 0.65f;
        Vector3 rightPoint = rightWingForcePoint != null
            ? rightWingForcePoint.position
            : transform.position + transform.right * 0.65f;

        body.AddForceAtPosition(transform.up * lift * 0.5f * leftFactor, leftPoint, ForceMode.Acceleration);
        body.AddForceAtPosition(transform.up * lift * 0.5f * rightFactor, rightPoint, ForceMode.Acceleration);

        if (speed > 0.1f)
        {
            float drag = speed * speed * airDrag;
            if (speed > maxSpeed)
                drag += (speed - maxSpeed) * 1.4f;

            body.AddForce(-velocity.normalized * drag, ForceMode.Acceleration);
        }

        if (flightMode == 2)
            body.AddForce(-transform.up * diveAcceleration, ForceMode.Acceleration);
    }

    private void ApplyTailControls()
    {
        if (tailForcePoint == null)
            return;

        float forwardSpeed = Mathf.Max(0f, Vector3.Dot(body.linearVelocity, transform.forward));
        float airPower = forwardSpeed * forwardSpeed;

        // The tail pushes against the airflow to pitch and yaw the dragon.
        Vector3 pitchForce = transform.up * (tailPitchInput * airPower * tailPitchStrength);
        Vector3 yawForce = transform.right * (tailYawInput * airPower * tailYawStrength);

        body.AddForceAtPosition(pitchForce + yawForce, tailForcePoint.position, ForceMode.Acceleration);
    }

    private void ApplyRollAssist()
    {
        Vector3 desiredUp = Vector3.ProjectOnPlane(Vector3.up, transform.forward);
        Vector3 currentUp = Vector3.ProjectOnPlane(transform.up, transform.forward);

        if (desiredUp.sqrMagnitude < 0.001f || currentUp.sqrMagnitude < 0.001f)
            return;

        desiredUp.Normalize();
        currentUp.Normalize();

        float rollError = Vector3.SignedAngle(currentUp, desiredUp, transform.forward) * Mathf.Deg2Rad;
        float rollSpeed = Vector3.Dot(body.angularVelocity, transform.forward);
        float levelAmount = 1f - Mathf.Abs(bankInput);
        float assist = rollError * rollLevelStrength * levelAmount - rollSpeed * rollLevelDamping;

        // This is only a gentle roll assist. Steering still comes from wing and tail forces.
        body.AddTorque(transform.forward * assist, ForceMode.Acceleration);
        body.AddTorque(-body.angularVelocity * angularDamping, ForceMode.Acceleration);
    }

    private void UpdateGroundState()
    {
        if (airborne && Time.time < ignoreGroundUntil)
            return;

        bool hasGround = CheckGround(out RaycastHit hit);
        float verticalSpeed = Vector3.Dot(body.linearVelocity, Vector3.up);

        if (!grounded && airborne && hasGround && hit.distance <= landingStartDistance && verticalSpeed < -0.5f && !landingStarted)
        {
            landingStarted = true;
            if (dragonAnimator != null)
                dragonAnimator.PlayLanding();
        }

        if (hasGround && hit.distance <= groundedDistance && verticalSpeed < 2.0f)
        {
            grounded = true;
            airborne = false;
            landingStarted = false;
            lastGroundContactTime = Time.time;
            SetFlightMode(0);
        }
        else if (grounded && Time.time - lastGroundContactTime > 0.18f)
        {
            grounded = false;
            airborne = true;
        }
        else if (airborne)
        {
            grounded = false;
        }
    }

    private bool CheckGround(out RaycastHit hit)
    {
        Vector3 origin = transform.TransformPoint(groundCheckOffset);
        bool found = Physics.SphereCast(origin, groundCheckRadius, Vector3.down, out hit,
            landingStartDistance + 0.25f, groundMask, QueryTriggerInteraction.Ignore);

        if (!found || hit.transform == transform || hit.transform.IsChildOf(transform))
            return false;

        return true;
    }

    private void OnCollisionStay(Collision collision)
    {
        if ((groundMask.value & (1 << collision.gameObject.layer)) == 0)
            return;

        for (int i = 0; i < collision.contactCount; i++)
        {
            ContactPoint contact = collision.GetContact(i);
            if (Vector3.Dot(contact.normal, Vector3.up) > 0.55f && Vector3.Dot(body.linearVelocity, Vector3.up) < 2f)
            {
                if (airborne && !landingStarted && dragonAnimator != null)
                    dragonAnimator.PlayLanding();

                grounded = true;
                airborne = false;
                landingStarted = false;
                lastGroundContactTime = Time.time;
                SetFlightMode(0);
                return;
            }
        }
    }

    private void UpdateFlightMode()
    {
        if (!airborne || grounded)
        {
            SetFlightMode(0);
            return;
        }

        bool diving = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
        if (diving)
        {
            SetFlightMode(2);
            return;
        }

        if (chargingSpace || Time.time - lastPowerStrokeTime < cruiseAfterPowerStroke)
            SetFlightMode(0);
        else
            SetFlightMode(1);
    }

    private void SetFlightMode(int mode)
    {
        if (flightMode == mode)
            return;

        flightMode = mode;
        if (dragonAnimator != null)
            dragonAnimator.SetFlightMode(flightMode);
    }

    private void FindRigPoints()
    {
        if (leftWingForcePoint == null)
            leftWingForcePoint = FindDeepChild(transform, "wing_wrist.L");
        if (rightWingForcePoint == null)
            rightWingForcePoint = FindDeepChild(transform, "wing_wrist.R");
        if (tailForcePoint == null)
            tailForcePoint = FindDeepChild(transform, "tail_03");

        if (leftWingForcePoint == null || rightWingForcePoint == null)
            Debug.LogWarning("Wing force points were not found. Assign wing_wrist.L and wing_wrist.R in the Inspector.", this);
        if (tailForcePoint == null)
            Debug.LogWarning("Tail force point was not found. Assign tail_03 in the Inspector.", this);
    }

    private Transform FindDeepChild(Transform parent, string wantedName)
    {
        foreach (Transform child in parent)
        {
            if (child.name == wantedName)
                return child;

            Transform found = FindDeepChild(child, wantedName);
            if (found != null)
                return found;
        }

        return null;
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.cyan;
        Gizmos.DrawWireSphere(transform.TransformPoint(groundCheckOffset), groundCheckRadius);

        if (leftWingForcePoint != null)
        {
            Gizmos.color = Color.yellow;
            Gizmos.DrawSphere(leftWingForcePoint.position, 0.06f);
        }

        if (rightWingForcePoint != null)
        {
            Gizmos.color = Color.yellow;
            Gizmos.DrawSphere(rightWingForcePoint.position, 0.06f);
        }

        if (tailForcePoint != null)
        {
            Gizmos.color = Color.magenta;
            Gizmos.DrawSphere(tailForcePoint.position, 0.06f);
        }
    }
}
