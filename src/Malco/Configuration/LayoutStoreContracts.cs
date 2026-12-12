namespace Malco.Configuration
{
    internal enum LayoutLoadStatus
    {
        Missing,
        Loaded,
        ResetToDefaults
    }

    internal sealed class LayoutLoadResult
    {
        public LayoutLoadResult(
            LayoutLoadStatus status,
            HudLayoutConfig layout,
            string message)
        {
            Status = status;
            Layout = layout ?? HudLayoutConfig.CreateDefault();
            Message = message ?? string.Empty;
        }

        public LayoutLoadStatus Status { get; }
        public HudLayoutConfig Layout { get; }
        public string Message { get; }
    }

    internal enum LayoutSaveStatus
    {
        Saved,
        Failed
    }

    internal readonly struct LayoutSaveResult
    {
        public LayoutSaveResult(LayoutSaveStatus status, string message)
        {
            Status = status;
            Message = message ?? string.Empty;
        }

        public LayoutSaveStatus Status { get; }
        public string Message { get; }
        public bool Succeeded => Status == LayoutSaveStatus.Saved;
    }
}
