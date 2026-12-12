namespace Malco.Models
{
    internal sealed class UpgradeState
    {
        public TechTreeItemKind Kind { get; set; }

        public int Id { get; set; }

        public int Level { get; set; }

        public int MaxLevel { get; set; }

        public double ProgressPercent { get; set; }

        public int SecondsRemaining { get; set; }

        public double SecondsRemainingPrecise { get; set; }

        public bool IsComplete { get; set; }

        public bool IsInProgress { get; set; }

        public bool IsAvailable { get; set; }

        public bool IsBlocked { get; set; }

        public int Code => CodeOf(Kind, Id);

        public bool ShowsLevel => Kind == TechTreeItemKind.Upgrade && Level > 0 && MaxLevel > 1;

        public static int CodeOf(TechTreeItemKind kind, int id) => ((int)kind << 16) | (id & 0xFFFF);
    }
}
