using System.Text.Json.Serialization;

namespace Malco.Launcher;

internal enum FailureKind
{
    Network,
    Storage,
    Verification
}

internal sealed class UpdateException(FailureKind kind, string message, Exception? inner = null)
    : Exception(message, inner)
{
    public FailureKind Kind { get; } = kind;
}

internal sealed class SignedEnvelope
{
    public string? Signed { get; set; }
    public string? Signature { get; set; }
}

internal sealed class Feed
{
    [JsonRequired] public long Sequence { get; set; }
    [JsonRequired] public string Version { get; set; } = "";
    public long RequiredSequence { get; set; }
    [JsonRequired] public FeedArchive Archive { get; set; } = new();
    public List<ReleaseNote> Notes { get; set; } = [];
}

internal sealed class FeedArchive
{
    [JsonRequired] public Uri Url { get; set; } = new("about:blank");
    [JsonRequired] public long Length { get; set; }
    [JsonRequired] public string Sha256 { get; set; } = "";
}

internal sealed class ReleaseNote
{
    public long Sequence { get; set; }
    public string Version { get; set; } = "";
    public string Date { get; set; } = "";
    public List<string> Ko { get; set; } = [];
    public List<string> En { get; set; } = [];
}

internal sealed class InstallState
{
    public InstalledRelease? Current { get; set; }
    public InstalledRelease? Previous { get; set; }
    public long FeedSequence { get; set; }
    public long RequiredSequence { get; set; }
    public long FailedSequence { get; set; }
    public int FailedAttempts { get; set; }
    public bool StartPending { get; set; }
}

internal sealed class InstalledRelease
{
    public string Version { get; set; } = "";
    public long Sequence { get; set; }
    public string Path { get; set; } = "";
}

internal sealed class ReleaseMarker
{
    public string Version { get; set; } = "";
    public long Sequence { get; set; }
}

[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.SnakeCaseLower,
    WriteIndented = true,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    RespectNullableAnnotations = true)]
[JsonSerializable(typeof(SignedEnvelope))]
[JsonSerializable(typeof(Feed))]
[JsonSerializable(typeof(InstallState))]
[JsonSerializable(typeof(ReleaseMarker))]
internal sealed partial class LauncherJson : JsonSerializerContext;
