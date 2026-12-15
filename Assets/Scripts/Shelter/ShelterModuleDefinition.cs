using ProjectMayham.Localization;
using System.Collections.Generic;
using System.Linq;
using ProjectMayham.Core;
using ProjectMayham.Items;
using ProjectMayham.Trade;
using ProjectMayham.UI;
using UnityEngine;

namespace ProjectMayham.Shelter
{
    /// <summary>
    /// An additional module of the shelter (a paper press now; a workbench, a coffee corner later): data plus a
    /// prefab that appears on a free <see cref="ShelterModuleSlot"/> once it is built. Building needs the module's
    /// blueprint (<see cref="Blueprints"/>) and takes its cost out of the backpack and the stash. The assets live in
    /// Resources/Modules, where <see cref="ModuleCatalog"/> finds them.
    /// </summary>
    [CreateAssetMenu(menuName = "Mayham/Shelter Module", fileName = "NewModule")]
    public class ShelterModuleDefinition : ScriptableObject
    {
        [SerializeField] private string displayName = "Модуль";
        [TextArea] [SerializeField] private string description;
        [Tooltip("Spawned on the slot when the module is built. Put its own interaction on it (for example a ModuleConverter).")]
        [SerializeField] private GameObject prefab;
        [Tooltip("What building it takes, out of the backpack and the stash.")]
        [SerializeField] private List<ItemAmount> cost = new List<ItemAmount>();
        [Tooltip("The item that teaches the blueprint when it is brought home from a raid; raids hide one in a container " +
                 "now and then. Empty: the blueprint is only given for quests.")]
        [SerializeField] private ItemDefinition blueprintItem;

        public string Id => name;
        public string DisplayName => GameText.Translate(displayName);
        public string Description => GameText.Translate(description);
        public GameObject Prefab => prefab;
        public IReadOnlyList<ItemAmount> Cost => cost;
        public ItemDefinition BlueprintItem => blueprintItem;
    }
}
