using System;
using System.Collections.Generic;

namespace Luma.Taskboard
{
    /// <summary>
    /// Runtime snapshot of a catalog. The future player/session owner creates and retains this log.
    /// No persistence, networking or automatic reward payment is performed here.
    /// </summary>
    public sealed class QuestLog
    {
        private readonly Dictionary<QuestDefinition, QuestProgress> byDefinition = new();
        public IReadOnlyList<QuestProgress> Quests { get; }

        public event Action<QuestProgress> ProgressChanged;
        public event Action<QuestProgress> QuestCompleted;

        public QuestLog(QuestCatalog catalog)
        {
            if (catalog == null) throw new ArgumentNullException(nameof(catalog));
            var entries = new List<QuestProgress>();
            foreach (var definition in catalog.Quests)
            {
                if (definition == null || byDefinition.ContainsKey(definition)) continue;
                var progress = new QuestProgress(definition);
                byDefinition.Add(definition, progress);
                entries.Add(progress);
                progress.ProgressChanged += OnProgressChanged;
                progress.Completed += OnCompleted;
            }
            Quests = entries.AsReadOnly();
        }

        public bool TryGetProgress(QuestDefinition quest, out QuestProgress progress)
        {
            progress = null;
            return quest != null && byDefinition.TryGetValue(quest, out progress);
        }

        /// <summary>Returns false for an unknown quest, zero update, or completed quest.</summary>
        public bool AddProgress(QuestDefinition quest, int amount = 1)
        {
            if (amount < 0) throw new ArgumentOutOfRangeException(nameof(amount));
            return TryGetProgress(quest, out var progress) && progress.AddProgress(amount);
        }

        public bool SetProgress(QuestDefinition quest, int amount)
        {
            if (amount < 0) throw new ArgumentOutOfRangeException(nameof(amount));
            return TryGetProgress(quest, out var progress) && progress.SetProgress(amount);
        }

        private void OnProgressChanged(QuestProgress progress) => ProgressChanged?.Invoke(progress);
        private void OnCompleted(QuestProgress progress) => QuestCompleted?.Invoke(progress);
    }
}
