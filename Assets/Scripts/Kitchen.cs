using Unity.Netcode;
using UnityEngine;

public class Kitchen : Interactable
{
    public static Kitchen Instance;
    [SerializeField] protected CanvasGroup canvasQ;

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


    public override void ShowCanvas(bool hasItem = true)
    {
        if (active)
        {
            if (toTurnOff[0].activeSelf)
            {
                canvas.SetActive(true);
                canvasQ.gameObject.SetActive(false);
            }
            else
            {
                canvas.SetActive(false);
                canvasQ.gameObject.SetActive(true);
                if (hasItem)
                {
                    canvasQ.alpha = 1f;
                }
                else
                {
                    canvasQ.alpha = 0.2f;
                }
            }
        }
    }

    public override void Hide()
    {
        canvas.SetActive(false);
        canvasQ.gameObject.SetActive(false);
    }

    public override void Hit(bool playerToTheRight, bool forceDestroy = false)
    {
        if (active)
        {
            if (NetworkManager.Singleton != null)
            {
                HitServerRpc(playerToTheRight);
            }
            else
            { 
                anim.SetTrigger("hit");

                if (toTurnOff.Count > 0)
                {
                    toTurnOff[0].SetActive(false);
                }
            }
        }
    }

    [ServerRpc(RequireOwnership = false)]
    protected override void HitServerRpc(bool playerToTheRight, bool forceDestroy = false)
    {
        if (!active)
            return;

        if (!forceDestroy)
        {
            if (toTurnOff.Count > 0)
            {
                toTurnOff[0].SetActive(false);
                toTurnOff.RemoveAt(0);
            }
        }
        else
        {
            for (int i = 0; i < toTurnOff.Count; i++)
            {
                toTurnOff[i].SetActive(false);
            }

            toTurnOff.Clear();
        }

        //anim.SetTrigger("hit");
    }

    public override void Add()
    {
        if (active)
        {
            if (NetworkManager.Singleton != null)
            {
                AddServerRpc();
            }
            else
            {
                //anim.SetTrigger("hit");

                if (toTurnOff.Count > 0)
                {
                    toTurnOff[0].SetActive(true);
                }
            }
        }
    }

    [ServerRpc(RequireOwnership = false)]
    protected override void AddServerRpc()
    {
        if (active)
        {
            //anim.SetTrigger("hit");

            if (toTurnOff.Count > 0)
            {
                toTurnOff[0].SetActive(true);
            }
        }
    }
}
