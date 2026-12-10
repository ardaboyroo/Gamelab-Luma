using System;
using UnityEngine;

namespace Luma.Taskboard
{
    /// <summary>Authoring data only. Create a QuestLog to track runtime progress.</summary>
    [CreateAssetMenu(fileName = "Quest", menuName = "Luma/Taskboard/Quest")]
    public sealed class QuestDefinition : ScriptableObject
    {
        [SerializeField] private string questName;
        [SerializeField, TextArea] private string goal;
        [SerializeField, Min(1), Tooltip("Number of progress units needed to complete this quest.")]
        private int targetAmount = 1;
        [SerializeField] private QuestRewards rewards;

        public string QuestName => questName;
        public string Goal => goal;
        public int TargetAmount => Mathf.Max(1, targetAmount);
        public QuestRewards Rewards => rewards;

        private void OnValidate() => targetAmount = Mathf.Max(1, targetAmount);
    }

    [Serializable]
    public struct QuestRewards
    {
        [SerializeField, Min(0)] private int gold;
        [SerializeField, Min(0)] private int xp;

        public int Gold => Mathf.Max(0, gold);
        public int XP => Mathf.Max(0, xp);
    }
}
