using System.Collections.Generic;
using UnityEngine;

public class LeverPlate : MonoBehaviour
{
    [SerializeField] private List<GameObject> levers = new List<GameObject>();
    [SerializeField] private int currentLever = 0;

    // Update is called once per frame
    void Update()
    {
        if (Input.GetKeyDown(KeyCode.W))
        {
            levers[currentLever].SetActive(false);
            currentLever++;
            if (currentLever >= levers.Count)
            {
                currentLever = levers.Count-1;
            }
            levers[currentLever].SetActive(true);
        }
        else if (Input.GetKeyDown(KeyCode.S))
        {
            levers[currentLever].SetActive(false);
            currentLever--;
            if (currentLever < 0)
            {
                currentLever = 0;
            }
            levers[currentLever].SetActive(true);
        }
    }
}
