using UnityEngine;

namespace ChalkEngine.Online
{
    /// <summary>Leads from a network object, through its manager, back to the game it belongs to.</summary>
    internal sealed class CoopAnchor : MonoBehaviour
    {
        public CoopSession Session;
    }
}
