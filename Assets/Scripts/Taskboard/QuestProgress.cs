using System;

namespace Luma.Taskboard
{
    /// <summary>Progress for one quest in one runtime log; never writes to the definition asset.</summary>
    public sealed class QuestProgress
    {
        public QuestDefinition Definition { get; }
        public int TargetAmount { get; }
        public int CurrentAmount { get; private set; }
        public float NormalizedProgress => (float)CurrentAmount / TargetAmount;
        public bool IsCompleted => CurrentAmount >= TargetAmount;

        public event Action<QuestProgress> ProgressChanged;
        public event Action<QuestProgress> Completed;

        public QuestProgress(QuestDefinition definition)
        {
            if (definition == null) throw new ArgumentNullException(nameof(definition));
            Definition = definition;
            TargetAmount = definition.TargetAmount;
        }

        /// <summary>Add positive progress units. Returns false if already complete or unchanged.</summary>
        public bool AddProgress(int amount = 1)
        {
            if (amount < 0) throw new ArgumentOutOfRangeException(nameof(amount));
            // Clamp before adding to avoid integer overflow for very large updates.
            return SetProgress(CurrentAmount + Math.Min(amount, TargetAmount - CurrentAmount));
        }

        /// <summary>Set an absolute count, clamped to the target. Completed quests stay completed.</summary>
        public bool SetProgress(int amount)
        {
            if (amount < 0) throw new ArgumentOutOfRangeException(nameof(amount));
            if (IsCompleted) return false;
            int next = Math.Min(amount, TargetAmount);
            if (next == CurrentAmount) return false;
            CurrentAmount = next;
            bool justCompleted = IsCompleted;
            // Completion is committed before callbacks, so reentrant updates cannot complete twice.
            try { ProgressChanged?.Invoke(this); }
            finally { if (justCompleted) Completed?.Invoke(this); }
            return true;
        }
    }
}
