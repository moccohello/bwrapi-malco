using System.Text;
using Xunit;

namespace Malco.Launcher.Tests;

public sealed class FeedTests
{
    private static readonly byte[] Archive = Zip.Create(("Malco.exe", "x"));

    [Fact]
    public void Signed_feed_is_read_and_unknown_keys_are_ignored()
    {
        using var signer = new FeedSigner();
        var feed = FeedReader.Verify(
            signer.Sign(FeedSigner.Feed(14, "1.0.12", 13, "https://example.test/p.zip", Archive)),
            signer.PublicKey);

        Assert.Equal(14, feed.Sequence);
        Assert.Equal("1.0.12", feed.Version);
        Assert.Equal(13, feed.RequiredSequence);
        Assert.Equal(Archive.Length, feed.Archive.Length);
    }

    [Fact]
    public void Changed_signed_bytes_are_rejected()
    {
        using var signer = new FeedSigner();
        var envelope = Encoding.UTF8.GetString(
            signer.Sign(FeedSigner.Feed(14, "1.0.12", 0, "https://example.test/p.zip", Archive)));
        var signed = Encoding.UTF8.GetString(Convert.FromBase64String(
            System.Text.Json.JsonDocument.Parse(envelope).RootElement.GetProperty("signed").GetString()!));
        var forged = signed.Replace("\"required_sequence\":0", "\"required_sequence\":1");
        var tampered = envelope.Replace(
            Convert.ToBase64String(Encoding.UTF8.GetBytes(signed)),
            Convert.ToBase64String(Encoding.UTF8.GetBytes(forged)));

        var error = Assert.Throws<UpdateException>(() => FeedReader.Verify(Encoding.UTF8.GetBytes(tampered), signer.PublicKey));
        Assert.Equal(FailureKind.Verification, error.Kind);
    }

    [Fact]
    public void Feed_signed_by_another_key_is_rejected()
    {
        using var signer = new FeedSigner();
        using var other = new FeedSigner();
        var envelope = other.Sign(FeedSigner.Feed(14, "1.0.12", 0, "https://example.test/p.zip", Archive));

        Assert.Throws<UpdateException>(() => FeedReader.Verify(envelope, signer.PublicKey));
    }

    [Theory]
    [InlineData("""{"sequence":14,"version":"1.0.12","archive":null}""")]
    [InlineData("""{"sequence":14,"version":"1.0.12"}""")]
    [InlineData("""{"sequence":14,"version":null,"archive":{"url":"https://example.test/p.zip","length":1,"sha256":"00"}}""")]
    [InlineData("""{"sequence":"14","version":"1.0.12","archive":{"url":"https://example.test/p.zip","length":1,"sha256":"00"}}""")]
    [InlineData("""{"sequence":14,"version":"1.0.12","archive":{"url":"https://example.test/p.zip","length":1,"sha256":"00"},"notes":null}""")]
    [InlineData("[]")]
    public void Signed_feed_with_missing_or_mistyped_fields_is_rejected_as_invalid(string signed)
    {
        using var signer = new FeedSigner();

        var error = Assert.Throws<UpdateException>(() =>
            FeedReader.Verify(signer.Sign(Encoding.UTF8.GetBytes(signed)), signer.PublicKey));

        Assert.Equal(FailureKind.Verification, error.Kind);
    }

    [Fact]
    public void Feed_below_the_accepted_sequence_is_ignored()
    {
        using var signer = new FeedSigner();
        var state = new InstallState { FeedSequence = 15 };
        var older = FeedReader.Verify(
            signer.Sign(FeedSigner.Feed(14, "1.0.12", 14, "https://example.test/p.zip", Archive)), signer.PublicKey);

        Assert.Null(UpdatePolicy.Accept(state, older));
        Assert.Equal(15, state.FeedSequence);
        Assert.Equal(0, state.RequiredSequence);
    }

    [Fact]
    public void Notes_collect_every_skipped_release_newest_first()
    {
        using var signer = new FeedSigner();
        var feed = FeedReader.Verify(signer.Sign(FeedSigner.Feed(15, "1.0.14", 0, "https://example.test/p.zip", Archive,
            FeedSigner.Note(15, "1.0.14"), FeedSigner.Note(12, "1.0.11"), FeedSigner.Note(14, "1.0.13"),
            FeedSigner.Note(13, "1.0.12"))), signer.PublicKey);

        var notes = FeedReader.NotesBetween(feed, 12, feed.Sequence);
        var text = FeedReader.FormatNotes(notes, korean: true);

        Assert.Equal(["1.0.14", "1.0.13", "1.0.12"], notes.Select(note => note.Version));
        Assert.Contains("• 변경 1.0.13", text);
        Assert.DoesNotContain("1.0.11", text);
    }
}
