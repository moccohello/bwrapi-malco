namespace Malco.Data
{
    internal static class WorkerResourceSemantics
    {
        public static bool IsLiveMineralField(FrameUnit unit) =>
            unit.UnitType is UnitIds.MineralFieldA or UnitIds.MineralFieldB or UnitIds.MineralFieldC &&
            unit.HitPoints > 0 &&
            unit.Resources > 0;
    }
}
