using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;

public class FixControls : MonoBehaviour
{
    public static FixControls Instance;
    public List<GameObject> healthBar;
    [SerializeField] CanvasGroup content;

    private void Awake()
    {
        if (Instance == null) Instance = this;
        else
        {
            Destroy(gameObject);
            return;
        }
    }
    public void TryTakeDamage()
    {
        if (NetworkManager.Singleton != null)
        {
            TakeDamageServerRpc();
        }
        else
        {
            TakeDamage();
        }
    }

    [ServerRpc(RequireOwnership = true)]
    private void TakeDamageServerRpc()
    {
        TakeDamageClientRpc();
    }

    [ClientRpc]
    private void TakeDamageClientRpc()
    {
        TakeDamage();
    }

    private void TakeDamage()
    {
        for (int i = healthBar.Count - 1; i >= 0; i--)
        {
            if (healthBar[i].activeSelf)
            {
                healthBar[i].SetActive(false);
                break;
            }
        }

        if (GetTotalHealth() <= 0)
        {
            SceneManager.LoadScene(SceneManager.GetActiveScene().name);
        }
    }

    public void TryFixTrain()
    {
        if (NetworkManager.Singleton != null)
        {
            FixTrainServerRpc();
        }
        else
        {
            FixTrain();
        }

    }

    [ServerRpc(RequireOwnership = true)]
    private void FixTrainServerRpc()
    {
        FixTrainClientRpc();
    }

    [ClientRpc]
    private void FixTrainClientRpc()
    {
        FixTrain();
    }

    private void FixTrain()
    {
        for (int i = 0; i < healthBar.Count; i++)
        {
            if (!healthBar[i].activeSelf)
            {
                healthBar[i].SetActive(true);
                break;
            }
        }
    }

    public int GetTotalHealth()
    {
        int count = 0;

        foreach (var hp in healthBar)
        {
            if (hp.activeSelf)
                count++;
        }

        return count;
    }

    public bool HasFullHealth()
    {
        return GetTotalHealth() == healthBar.Count;
    }

    public void Show(bool hasIron)
    {
        content.gameObject.SetActive(true);
        content.alpha = (hasIron && !HasFullHealth()) ? 1f : 0.2f;
    }

    public void Hide()
    {
        content.gameObject.SetActive(false);
    }
}
