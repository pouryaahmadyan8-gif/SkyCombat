using UnityEngine;
using UnityEngine.EventSystems;

public class MobileFlightInput :
    MonoBehaviour,
    IPointerDownHandler,
    IDragHandler,
    IPointerUpHandler
{
    [Header("Control")]
    public float sensitivity = 0.008f;

    public float maxInput = 1f;

    public float returnSpeed = 5f;

    public float Horizontal { get; private set; }

    public float Vertical { get; private set; }

    private Vector2 startPosition;

    private bool isTouching;

    public GameObject joiStick;
    public GameObject Knob;

    

    public void OnPointerDown(
        PointerEventData eventData
    )
    {
        startPosition =
            eventData.position;

        joiStick.SetActive(true);
        joiStick.transform.position = startPosition;
        
        
        Knob.transform.localPosition = new Vector3(0, 0, 0);

        isTouching = true;
    }

    public void OnDrag(
        PointerEventData eventData
    )
    {
        if (!isTouching)
        {
            return;
        }

        Vector2 difference =
            eventData.position -
            startPosition;

        Horizontal =
            difference.x *
            sensitivity;

        Vertical =
            difference.y *
            sensitivity;

        Horizontal =
            Mathf.Clamp(
                Horizontal,
                -maxInput,
                maxInput
            );

        Vertical =
            Mathf.Clamp(
                Vertical,
                -maxInput,
                maxInput
            );

        Knob.transform.position = eventData.position;
        Vector3 pos = Knob.transform.localPosition;

        Vector2 input = new Vector2(pos.x, pos.y);

        input = Vector2.ClampMagnitude(input, 105);

        pos.x = input.x;
        pos.y = input.y;

        Knob.transform.localPosition = pos;
    }

    public void OnPointerUp(
        PointerEventData eventData
    )
    {
        isTouching = false;
        joiStick.SetActive( false );

    }

    private void Update()
    {
        if (!isTouching)
        {
            Horizontal =
                Mathf.MoveTowards(
                    Horizontal,
                    0f,
                    returnSpeed *
                    Time.deltaTime
                );

            Vertical =
                Mathf.MoveTowards(
                    Vertical,
                    0f,
                    returnSpeed *
                    Time.deltaTime
                );
        }
    }
}