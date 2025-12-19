using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using static InventoryResource;

public class Interactable : NetworkBehaviour
{
    [SerializeField] ResourceType resourceType;
    public enum InteractableType
    {
        Boulder,
        Rock,
        Tree,
        Blockage,
        Bush,
        Pond,
        Quest,
        TrainDamage,
        Kitchen
    }

    [SerializeField]
    protected Animator anim;

    [SerializeField]
    public InteractableType interactableType = InteractableType.Boulder;

    [SerializeField]
    protected GameObject canvas;

    [SerializeField]
    protected bool shouldDestroy;

    [SerializeField]
    protected List<GameObject> drops;

    [SerializeField]
    protected List<GameObject> toTurnOff;

    [SerializeField]
    protected Transform spawnLocation;

    protected bool active = true;
    protected bool broken = false;

    public virtual void ShowCanvas(bool hasItem = true)
    {
        if (active)
        {
            canvas.SetActive(true);
        }
    }

    public virtual void Hide()
    {
        canvas.SetActive(false);
    }

    public virtual void Hit(bool playerToTheRight, bool forceDestroy = false)
    {
        if (drops.Count == 0)
            return;

        broken = forceDestroy;

        if (NetworkManager.Singleton != null)
        {
            HitServerRpc(playerToTheRight, forceDestroy);
        }
        else
        {
            ExecuteHit(playerToTheRight, forceDestroy, isNetworked: false);
        }
    }

    public bool CanAdd()
    {
        return !toTurnOff[0].activeSelf;
    }

    public virtual void Add()
    {
        if (active)
        {
            if (NetworkManager.Singleton != null)
            {
                AddServerRpc();
            }
            else
            {
                if (interactableType == InteractableType.Kitchen)
                {
                    //anim.SetTrigger("hit");

                    if (toTurnOff.Count > 0)
                    {
                        toTurnOff[0].SetActive(true);
                    }
                }
                else
                {

                    drops.Remove(drops[0]);
                    anim.SetTrigger("hit");

                    if (toTurnOff.Count > 0)
                    {
                        toTurnOff[0].SetActive(false);
                        toTurnOff.Remove(toTurnOff[0]);
                    }
                }
            }
        }
    }

    [ServerRpc(RequireOwnership = false)]
    protected virtual void HitServerRpc(bool playerToTheRight, bool forceDestroy = false)
    {
        ExecuteHit(playerToTheRight, forceDestroy, isNetworked: true);
    }

    protected void ExecuteHit(
    bool playerToTheRight,
    bool forceDestroy,
    bool isNetworked
)
    {
        if (drops.Count == 0)
            return;

        int dropCount = forceDestroy ? drops.Count : 1;

        for (int i = 0; i < dropCount; i++)
        {
            GameObject dropPrefab = drops[i];
            GameObject instantiated;

            if (isNetworked)
            {
                instantiated = NetworkObjectSpawner.SpawnNewNetworkObject(dropPrefab);
            }
            else
            {
                instantiated = Instantiate(dropPrefab);
            }

            instantiated.transform.position = spawnLocation.position;

            if (interactableType != InteractableType.Kitchen)
            {
                Rigidbody2D rb = instantiated.GetComponent<Rigidbody2D>();
                if (rb != null)
                {
                    float range = Random.Range(2f, 4f);

                    if (playerToTheRight)
                    {
                        rb.velocity = Vector2.left * Random.Range(0.5f, 4f) + Vector2.up * range;
                    }
                    else
                    {
                        rb.velocity = Vector2.one * range;
                    }
                }

                anim.SetTrigger("hit");
            }

            if (toTurnOff.Count > i)
            {
                toTurnOff[i].SetActive(false);
            }
        }

        // Cleanup state
        if (forceDestroy)
        {
            drops.Clear();
            toTurnOff.Clear();
        }
        else
        {
            drops.RemoveAt(0);

            if (toTurnOff.Count > 0)
                toTurnOff.RemoveAt(0);
        }
    }


    [ServerRpc(RequireOwnership = false)]
    protected virtual void AddServerRpc()
    {
        if (active)
        {
            if (interactableType != InteractableType.Kitchen)
            {
                //anim.SetTrigger("hit");

                if (toTurnOff.Count > 0)
                {
                    toTurnOff[0].SetActive(true);
                }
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

    public void FinishHit()
    {
        if (drops.Count <= 0)
        {
            if (shouldDestroy)
            {
                if (NetworkManager.Singleton != null)
                {
                    NetworkObjectDespawner.DespawnNetworkObject(NetworkObject);
                }
                else
                {
                    Destroy(gameObject);
                }
            }
        }
    }

    public ResourceType WhatType()
    {
        return resourceType;
    }
    private void OnTriggerEnter2D(Collider2D collision)
    {
        if (interactableType != InteractableType.Kitchen)
        {
            if (collision.tag.Equals("train"))
            {
                active = false;
            }
        }
    }

    private void OnTriggerStay2D(Collider2D collision)
    {
        if (!active)
        {
            if (interactableType != InteractableType.Kitchen)
            {
                if (collision.tag.Equals("train"))
                {
                    active = false;
                }
            }
        }
    }

    private void OnTriggerExit2D(Collider2D collision)
    {
        if (interactableType != InteractableType.Kitchen)
        {
            if (collision.tag.Equals("train"))
            {
                active = true;
            }
        }
    }

    public bool isBroken()
    {
        return broken;
    }
}
