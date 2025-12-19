using UnityEngine;

public class InventoryResource : MonoBehaviour
{
    public enum ResourceType
    {
        None = -1,
        Log = 0,
        Iron = 1,
        Berry = 2,
        Gold = 3
    }
    
    [SerializeField]
    public ResourceType resourceType = ResourceType.None;
}
