using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class TrainControls : MonoBehaviour
{
    public static TrainControls Instance;
    [SerializeField] float minAngle;
    [SerializeField] float maxAngle;
    [SerializeField] float curAngle;
    [SerializeField] float range;
    [SerializeField] float steps;
    [SerializeField] float angleStep;
    [SerializeField] CanvasGroup canvasE;
    [SerializeField] CanvasGroup canvasQ;

    public bool isLocked = false;
    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
        }
        else
        {
            Destroy(gameObject);
            return;
        }
    }

    private void Start()
    {
        TurnOff();
    }

    private void OnValidate()
    {
        range = maxAngle - minAngle;
        angleStep = range / steps;
    }

    public void Decrease()
    {
        curAngle += angleStep;
        
        UpdateSpeedAndAngle();
    }

    public void Increase()
    {
        curAngle -= angleStep;
        
        UpdateSpeedAndAngle();
    }

    private void UpdateSpeedAndAngle()
    {
        if (curAngle >= maxAngle)
        {
            canvasQ.alpha = 0.2f;
            curAngle = maxAngle;
        }
        else
        {
            canvasQ.alpha = 1f;
        }

        if (curAngle <= minAngle)
        {
            canvasE.alpha = 0.2f;
            curAngle = minAngle;
        }
        else
        {
            canvasE.alpha = 1f;
        }

        transform.rotation = Quaternion.AngleAxis(curAngle, Vector3.forward);
        TrainEngine.Instance.SetTargetSpeed((int)(((maxAngle - curAngle) / maxAngle) * 2));
    }

    public void Show()
    {
        canvasE.gameObject.SetActive(true);
        canvasQ.gameObject.SetActive(true);
    }

    public void Hide()
    {
        canvasE.gameObject.SetActive(false);
        canvasQ.gameObject.SetActive(false);
    }

    public bool IsOn()
    {
        return curAngle < maxAngle;
    }

    public void TurnOff()
    {
        curAngle = maxAngle;
        UpdateSpeedAndAngle();
    }

    public void Lock()
    {
        isLocked = true;
    }

    public void Unlock()
    {
        isLocked = false;
    }
}
