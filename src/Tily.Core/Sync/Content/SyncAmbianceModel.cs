namespace Tily.Core.Sync.Content;

public sealed record SyncAmbianceModel
{
    public required bool Enabled { get; init; }
    public required SyncGradientPayloadModel Gradient { get; init; }
    public required SyncBackgroundPayloadModel Background { get; init; }
    public required int InterfaceVeil { get; init; }
    public required bool AnimatedAccent { get; init; }
    public required SyncTerminalPayloadModel Terminal { get; init; }
    public required SyncAlertPayloadModel Done { get; init; }
    public required SyncAlertPayloadModel Waiting { get; init; }
    public required SyncPerformancePayloadModel Performance { get; init; }
    public required SyncCompanionsPayloadModel Companions { get; init; }
    public required SyncSeasonPayloadModel Season { get; init; }
    public required IReadOnlyList<SyncPresetPayloadModel> Presets { get; init; }
}

public sealed record SyncGradientPayloadModel
{
    public required IReadOnlyList<string> Colors { get; init; }
    public required string Type { get; init; }
    public required int Angle { get; init; }
    public required int Band { get; init; }
    public required double Duration { get; init; }
    public required bool Reverse { get; init; }
}

public sealed record SyncBackgroundPayloadModel
{
    public required bool Enabled { get; init; }
    public required string SolidColor { get; init; }
    public required int Opacity { get; init; }
    public required string Fit { get; init; }
}

public sealed record SyncTerminalPayloadModel
{
    public required bool Enabled { get; init; }
    public required int Veil { get; init; }
    public required bool PresetColors { get; init; }
    public required string? FontFamily { get; init; }
}

public sealed record SyncAlertPayloadModel
{
    public required bool Enabled { get; init; }
    public required string Effect { get; init; }
    public required string Color { get; init; }
}

public sealed record SyncPerformancePayloadModel
{
    public required bool ShaderTint { get; init; }
    public required int ShaderQuality { get; init; }
    public required int FpsLimit { get; init; }
    public required bool PauseInactive { get; init; }
}

public sealed record SyncCompanionsPayloadModel
{
    public required bool Enabled { get; init; }
    public required int Size { get; init; }
    public required int Speed { get; init; }
    public required bool Gore { get; init; }
}

public sealed record SyncSeasonPayloadModel
{
    public required bool Enabled { get; init; }
    public required string Snow { get; init; }
    public required bool JingleSound { get; init; }
    public required bool Garland { get; init; }
    public required bool WinterCompanions { get; init; }
}

public sealed record SyncPresetPayloadModel
{
    public required string Name { get; init; }
    public required SyncGradientPayloadModel Gradient { get; init; }
}
