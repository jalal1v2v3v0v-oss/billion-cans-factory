using BillionCansFactory.Cans;
using UnityEngine;

namespace BillionCansFactory.Player
{
    /// <summary>
    /// Drop button (guide sections 7, 10): on DropPressed, one carried
    /// can returns to the world pile in front of the player. The global
    /// inventory equation is preserved — CanWorldSpawner returns the can
    /// to Remaining via CanCounterService. Assigned by GameplayBootstrap.
    /// </summary>
    public class PlayerDropHandler : MonoBehaviour
    {
        [SerializeField] private CanWorldSpawner pile;
        [SerializeField] private float dropDistance = 1.2f;

        private PlayerInputReader _input;
        private PlayerInventory _inventory;

        private void Awake()
        {
            _input = GetComponent<PlayerInputReader>();
            _inventory = GetComponent<PlayerInventory>();
        }

        public void SetPile(CanWorldSpawner spawner) => pile = spawner;

        private void Update()
        {
            if (_input == null || _inventory == null || pile == null) return;
            if (!_input.DropPressed) return;
            if (_inventory.CarriedCount <= 0) return;
            Vector3 dropPos = transform.position + transform.forward * dropDistance;
            dropPos.y = Mathf.Max(0.3f, transform.position.y - 1f);
            pile.DropOneAt(_inventory, dropPos);
        }
    }
}
