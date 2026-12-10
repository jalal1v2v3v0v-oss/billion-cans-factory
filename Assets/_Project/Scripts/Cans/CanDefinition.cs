using UnityEngine;

namespace BillionCansFactory.Cans
{
    /// <summary>
    /// Static definition of one can type, authored as a ScriptableObject
    /// (Assets/_Project/ScriptableObjects/Cans/). One definition per type:
    /// PlasticBottle, AluminumCan, GlassBottle, MixedContainer.
    /// </summary>
    [CreateAssetMenu(fileName = "CanDefinition", menuName = "Billion Cans/Can Definition")]
    public class CanDefinition : ScriptableObject
    {
        [Header("Identity")]
        public string displayName = "Aluminum Can";
        public CanMaterial material = CanMaterial.Aluminum;

        [Header("Physical")]
        [Tooltip("Mass in kilograms.")]
        public float massKg = 0.015f;
        [Range(0f, 1f)] public float contamination = 0.5f;

        [Header("Economy")]
        [Tooltip("Base sell value in game currency for one accepted unit.")]
        public long baseSellValue = 1;

        [Header("Processing")]
        public bool canBeCrushed = true;
        public bool canBePacked = true;

        [Header("Presentation")]
        public Color tint = Color.gray;
        public GameObject viewPrefab; // visual only; never the source of truth for counts
    }
}
