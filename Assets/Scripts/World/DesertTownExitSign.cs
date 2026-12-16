using UnityEngine;

// Attach only to the final Town portal of the DesertBossArena.
// Keep the arena's placement, combat phases and transfer logic unchanged.
[DisallowMultipleComponent]
[RequireComponent(typeof(ScenePortal))]
public sealed class DesertTownExitSign : MonoBehaviour
{
    [SerializeField] private ExitSign sign = new ExitSign();
    [SerializeField] private string signText = "To Town";

    private void OnEnable()
    {
        if (sign == null || sign.prefab == null)
        {
            Debug.LogWarning("[Desert exit sign] Missing FloatingText prefab.", this);
            return;
        }
        // Reuse the sign if the arena temporarily deactivates the portal.
        if (transform.Find("ExitSign_" + signText) != null) return;
        sign.Place(transform, signText);
    }
}
