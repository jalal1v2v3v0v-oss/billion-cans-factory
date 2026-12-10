using BillionCansFactory.Core;
using UnityEngine;

namespace BillionCansFactory.Player
{
    /// <summary>
    /// Anything the player can interact with (cans, sell points, machines).
    /// Kept separate from MonoBehaviour so non-Unity interactables can
    /// exist in tests. Interaction uses a raycast from the camera centre.
    /// </summary>
    public interface IInteractable
    {
        string InteractionLabel { get; }
        bool CanInteract(PlayerInventory inventory);
        void Interact(PlayerInventory inventory);
    }

    /// <summary>
    /// Raycasts from the camera centre within a configurable range and
    /// shows a contextual prompt (guide section 7). The large on-screen
    /// touch Interact button triggers Interact on the current target.
    /// </summary>
    public class PlayerInteractor : MonoBehaviour
    {
        [Header("Interaction")]
        [SerializeField] private Camera playerCamera;
        [SerializeField] private float interactRange = 3f;
        [SerializeField] private LayerMask interactLayers = ~0;

        private PlayerInputReader _input;
        private PlayerInventory _inventory;
        private IInteractable _currentTarget;

        /// <summary>The interactable currently under the camera centre (null if none).</summary>
        public IInteractable CurrentTarget => _currentTarget;

        private void Awake()
        {
            _input = GetComponent<PlayerInputReader>();
            _inventory = GetComponent<PlayerInventory>();
            if (playerCamera == null) playerCamera = GetComponentInChildren<Camera>();
        }

        private void Update()
        {
            UpdateTarget();
            if (_input != null && _input.InteractPressed && _currentTarget != null)
                _currentTarget.Interact(_inventory);
        }

        private void UpdateTarget()
        {
            _currentTarget = null;
            if (playerCamera == null) return;

            Ray ray = new Ray(playerCamera.transform.position, playerCamera.transform.forward);
            if (!Physics.Raycast(ray, out RaycastHit hit, interactRange, interactLayers)) return;

            var target = hit.collider.GetComponentInParent<IInteractable>();
            if (target == null || !target.CanInteract(_inventory)) return;

            _currentTarget = target;
            GameEvents.RaiseInteractionPrompt(target.InteractionLabel);
        }

        private void LateUpdate()
        {
            if (_currentTarget == null)
                GameEvents.RaiseInteractionPrompt(null);
        }
    }
}
