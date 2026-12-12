using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Malco.Launcher;

internal static class FeedReader
{
    public static Feed Verify(byte[] envelopeBytes, byte[] publicKeySpki)
    {
        try
        {
            var envelope = JsonSerializer.Deserialize(envelopeBytes, LauncherJson.Default.SignedEnvelope);
            var signed = Convert.FromBase64String(envelope?.Signed ?? "");
            var signature = Convert.FromBase64String(envelope?.Signature ?? "");
            using (var key = ECDsa.Create())
            {
                key.ImportSubjectPublicKeyInfo(publicKeySpki, out _);
                if (!key.VerifyData(signed, signature, HashAlgorithmName.SHA256,
                        DSASignatureFormat.IeeeP1363FixedFieldConcatenation))
                {
                    throw new UpdateException(FailureKind.Verification, "feed signature does not match");
                }
            }
            return JsonSerializer.Deserialize(signed, LauncherJson.Default.Feed)
                ?? throw new UpdateException(FailureKind.Verification, "feed is empty");
        }
        catch (Exception exception) when (exception is JsonException or FormatException or CryptographicException)
        {
            throw new UpdateException(FailureKind.Verification, "feed is malformed: " + exception.Message);
        }
    }

    public static List<ReleaseNote> NotesBetween(Feed feed, long afterSequence, long throughSequence) =>
        feed.Notes
            .Where(note => note.Sequence > afterSequence && note.Sequence <= throughSequence)
            .OrderByDescending(note => note.Sequence)
            .ToList();

    public static string FormatNotes(IEnumerable<ReleaseNote> notes, bool korean)
    {
        var text = new StringBuilder();
        foreach (var note in notes)
        {
            if (text.Length > 0) text.Append("\r\n");
            text.Append("Malco ").Append(note.Version);
            if (note.Date.Length > 0) text.Append("  (").Append(note.Date).Append(')');
            text.Append("\r\n");
            foreach (var line in korean ? note.Ko : note.En)
            {
                text.Append(line.Replace("\r\n", "\n").Replace("\n", "\r\n")).Append("\r\n");
            }
        }
        return text.ToString();
    }
}
