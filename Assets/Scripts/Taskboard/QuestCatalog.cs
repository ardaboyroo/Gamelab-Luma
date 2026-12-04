using System.Collections.Generic;
using UnityEngine;

namespace Luma.Taskboard
{
    [CreateAssetMenu(fileName = "QuestCatalog", menuName = "Luma/Taskboard/Quest Catalog")]
    public sealed class QuestCatalog : ScriptableObject
    {
        [SerializeField, Tooltip("Display order for the future taskboard menu.")]
        private List<QuestDefinition> quests = new();

        public IReadOnlyList<QuestDefinition> Quests => quests.AsReadOnly();

        /// <summary>Creates independent progress for each unique quest in catalog order.</summary>
        public QuestLog CreateLog() => new QuestLog(this);

        private void OnValidate()
        {
            var seen = new HashSet<QuestDefinition>();
            foreach (var quest in quests)
            {
                if (quest == null) Debug.LogWarning("Quest catalog contains an empty entry.", this);
                else if (!seen.Add(quest)) Debug.LogWarning($"Quest catalog repeats {quest.name}.", this);
            }
        }
    }
}
