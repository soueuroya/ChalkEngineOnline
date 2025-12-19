using UnityEngine;
using static InventoryResource;

public class FireControls : MonoBehaviour
{
    public static FireControls Instance;

    [SerializeField] float minAngle;
    [SerializeField] float maxAngle;
    [SerializeField] float curAngle;
    [SerializeField] float range;
    [SerializeField] float steps;
    [SerializeField] float angleStep;
    [SerializeField] CanvasGroup content;
    [SerializeField] float burnRate;
    [SerializeField] Transform mask;    // THIS is your mask (Transform, not RectTransform)

    [Header("Fuel Bar")]
    [SerializeField] Transform fuelMask;  // mask over the horizontal bar
    private Vector3 fuelMaskInitialScale; // scale when tank = empty

    private void Awake()
    {
        if (Instance == null) Instance = this;
        else
        {
            Destroy(gameObject);
            return;
        }

        // store initial scale (full mask covering the bar)
        if (fuelMask != null)
            fuelMaskInitialScale = fuelMask.localScale;
    }

    private void OnValidate()
    {
        range = maxAngle - minAngle;
        angleStep = range / steps;
    }

    void Update()
    {
        if (TrainControls.Instance.IsOn())
        {
            curAngle += burnRate * TrainEngine.Instance.targetSpeed * Time.deltaTime;

            if (curAngle >= maxAngle)
            {
                curAngle = maxAngle;
                TrainEngine.Instance.TurnTrainOff();
                FurnaceScript.Instance.StopAnimation();
            }

            transform.rotation = Quaternion.AngleAxis(curAngle, Vector3.forward);
            UpdateFuelBar();
        }
    }

    public void Increase()
    {
        if ((LogStack.Instance.HasLogs() || Inventory.Instance.HasItem(ResourceType.Log)) && ((curAngle - angleStep) >= minAngle))
        {
            if (LogStack.Instance.HasLogs())
            {
                LogStack.Instance.Burn();
            }
            else
            {
                Inventory.Instance.UseItem(ResourceType.Log);
            }
            curAngle -= angleStep;

            TrainEngine.Instance.TryTurnTrainOn();
            FurnaceScript.Instance.StartAnimation();

            if (curAngle <= minAngle)
                curAngle = minAngle;

            transform.rotation = Quaternion.AngleAxis(curAngle, Vector3.forward);

            UpdateFuelBar();

            content.alpha = (LogStack.Instance.HasLogs() || Inventory.Instance.HasItem(ResourceType.Log)) && ((curAngle - angleStep) >= minAngle) ? 1f : 0.2f;
        }
    }

    // ----------------------------------------------------
    // Fuel bar update using ONLY transform scale
    // ----------------------------------------------------
    private void UpdateFuelBar()
    {
        if (fuelMask == null)
            return;

        // fuelPercent = 1 when full, 0 when empty
        float fuelPercent = Mathf.InverseLerp(maxAngle, minAngle, curAngle);

        // Move the mask to keep the right edge anchored
        Vector3 pos = fuelMask.localPosition;
        pos.x = fuelPercent;
        fuelMask.localPosition = pos;
    }
    // ----------------------------------------------------

    public void Show()
    {
        content.gameObject.SetActive(true);
        content.alpha = (LogStack.Instance.HasLogs() || Inventory.Instance.HasItem(ResourceType.Log)) && ((curAngle - angleStep) >= minAngle) ? 1f : 0.2f;
    } 

    public void Hide()
    {
        content.gameObject.SetActive(false);
    }

    public bool IsOn()
    {
        return curAngle < maxAngle;
    }
}
