using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class LogStack : MonoBehaviour
{
    public static LogStack Instance;
    [SerializeField] List<GameObject> logs = new List<GameObject>();
    [SerializeField] int maxLogQuantity;
    [SerializeField] int curLogQuantity;
    [SerializeField] CanvasGroup content;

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

    private void OnValidate()
    {
        maxLogQuantity = logs.Count;
        //curLogQuantity = maxLogQuantity;
    }

    public bool CanAddLogs()
    {
        return curLogQuantity < maxLogQuantity;
    }

    public bool HasLogs()
    {
        return curLogQuantity > 0;
    }

    public void Burn(bool hasLogs)
    {
        curLogQuantity--;
        logs[curLogQuantity].SetActive(false);

        if (hasLogs)
        {
            content.alpha = 1f;
        }
    }

    public void Add(bool hasLogs)
    {
        logs[curLogQuantity].SetActive(true);
        curLogQuantity++;

        if (!hasLogs || !CanAddLogs())
        {
            content.alpha = 0.2f;
        }
    }

    public void Show(bool hasLogs)
    {
        content.gameObject.SetActive(true);
        if (hasLogs && CanAddLogs())
        {
            content.alpha = 1;
        }
        else
        {
            content.alpha = 0.2f;
        }
    }

    public void Hide()
    {
        content.gameObject.SetActive(false);
    }
}