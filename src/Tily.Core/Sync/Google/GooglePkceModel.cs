namespace Tily.Core.Sync.Google;

public sealed record GooglePkceModel(string Verifier, string Challenge, string State)
{
    public override string ToString() => nameof(GooglePkceModel);
}
