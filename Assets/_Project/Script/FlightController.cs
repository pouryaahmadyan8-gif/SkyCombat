
using UnityEngine;

public class FlightController : MonoBehaviour
{
    [Header("Movement")]

    public float speed = 40f;

    public float minSpeed = 20f;

    public float maxSpeed = 100f;

    public float acceleration = 15f;

    public float deceleration = 20f;


    [Header("Turning")]

    public float maxTurnRate = 90f;

    [Range(0f, 1f)]
    public float minTurnMultiplier = 0.35f;

    public float maxBankAngle = 65f;

    public float rollSmoothness = 5f;


    [Header("Pitch")]

    public float maxPitch = 30f;

    public float pitchSmoothness = 5f;


    [Header("Mobile Input")]

    public MobileFlightInput flightInput;


    private float currentYaw;

    private float currentPitch;

    private float currentRoll;

    private float smoothHorizontal;

    private float currentSpeed;

    private float throttleInput;


    public float CurrentSpeed
    {
        get
        {
            return currentSpeed;
        }
    }


    private void Start()
    {
        currentYaw = transform.eulerAngles.y;

        currentPitch = 0f;

        currentRoll = 0f;

        smoothHorizontal = 0f;

        currentSpeed = Mathf.Clamp(
            speed,
            minSpeed,
            maxSpeed
        );

        throttleInput = 0f;
    }


    private void Update()
    {
        ReadInput();

        UpdateSpeed();

        MoveAircraft();
    }


    // دریافت ورودی گاز
    public void SetThrottle(float value)
    {
        throttleInput = Mathf.Clamp(value, -1f, 1f);
    }


    private void UpdateSpeed()
    {
        float targetSpeed = currentSpeed;

        if (throttleInput > 0f)
        {
            targetSpeed = maxSpeed;
        }
        else if (throttleInput < 0f)
        {
            targetSpeed = minSpeed;
        }

        float rate = throttleInput > 0f
            ? acceleration
            : deceleration;

        currentSpeed = Mathf.MoveTowards(
            currentSpeed,
            targetSpeed,
            rate * Mathf.Abs(throttleInput) * Time.deltaTime
        );

        currentSpeed = Mathf.Clamp(
            currentSpeed,
            minSpeed,
            maxSpeed
        );
    }


    private void ReadInput()
    {
        float horizontal = 0f;

        float vertical = 0f;

        if (flightInput != null)
        {
            horizontal = flightInput.Horizontal;

            vertical = flightInput.Vertical;
        }


        // Smooth Horizontal Input

        smoothHorizontal = Mathf.Lerp(
            smoothHorizontal,
            horizontal,
            8f * Time.deltaTime
        );


        // Speed-based Turning

        float speedFactor = Mathf.InverseLerp(
            minSpeed,
            maxSpeed,
            currentSpeed
        );

        float turnMultiplier = Mathf.Lerp(
            minTurnMultiplier,
            1f,
            speedFactor
        );


        // Yaw

        currentYaw +=
            smoothHorizontal *
            maxTurnRate *
            turnMultiplier *
            Time.deltaTime;


        // Pitch

        float targetPitch = -vertical * maxPitch;

        currentPitch = Mathf.Lerp(
            currentPitch,
            targetPitch,
            pitchSmoothness * Time.deltaTime
        );


        // Bank Angle

        float targetRoll = -smoothHorizontal * maxBankAngle;

        targetRoll = Mathf.Clamp(
            targetRoll,
            -maxBankAngle,
            maxBankAngle
        );

        currentRoll = Mathf.Lerp(
            currentRoll,
            targetRoll,
            rollSmoothness * Time.deltaTime
        );
    }


    private void MoveAircraft()
    {
        transform.rotation = Quaternion.Euler(
            currentPitch,
            currentYaw,
            currentRoll
        );


        transform.position +=
            transform.forward *
            currentSpeed *
            Time.deltaTime;
    }
}
