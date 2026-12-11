using Tily.Core.Appearance;

namespace Tily.Core.Sync.Content;

internal static class SyncAmbianceConverter
{
    public static SyncAmbianceModel ToPayload(AmbianceSettingsModel ambiance) => new()
    {
        Enabled = ambiance.Enabled,
        Gradient = GradientPayloadOf(ambiance.Gradient),
        Background = new SyncBackgroundPayloadModel
        {
            Enabled = ambiance.Background.Enabled,
            SolidColor = ambiance.Background.SolidColor,
            Opacity = ambiance.Background.Opacity,
            Fit = SyncEnums.Name(ambiance.Background.Fit)
        },
        InterfaceVeil = ambiance.InterfaceVeil,
        AnimatedAccent = ambiance.AnimatedAccent,
        Terminal = new SyncTerminalPayloadModel
        {
            Enabled = ambiance.Terminal.Enabled,
            Veil = ambiance.Terminal.Veil,
            PresetColors = ambiance.Terminal.PresetColors,
            FontFamily = ambiance.Terminal.FontFamily
        },
        Done = AlertPayloadOf(ambiance.Done),
        Waiting = AlertPayloadOf(ambiance.Waiting),
        Performance = new SyncPerformancePayloadModel
        {
            ShaderTint = ambiance.Performance.ShaderTint,
            ShaderQuality = ambiance.Performance.ShaderQuality,
            FpsLimit = ambiance.Performance.FpsLimit,
            PauseInactive = ambiance.Performance.PauseInactive
        },
        Companions = new SyncCompanionsPayloadModel
        {
            Enabled = ambiance.Companions.Enabled,
            Size = ambiance.Companions.Size,
            Speed = ambiance.Companions.Speed,
            Gore = ambiance.Companions.Gore
        },
        Season = new SyncSeasonPayloadModel
        {
            Enabled = ambiance.Season.Enabled,
            Snow = SyncEnums.Name(ambiance.Season.Snow),
            JingleSound = ambiance.Season.JingleSound,
            Garland = ambiance.Season.Garland,
            WinterCompanions = ambiance.Season.WinterCompanions
        },
        Presets = ambiance.Presets.Select(preset => new SyncPresetPayloadModel { Name = preset.Name, Gradient = GradientPayloadOf(preset.Gradient) }).ToList()
    };

    public static AmbianceSettingsModel? ToLocal(SyncAmbianceModel received, AmbianceBackgroundModel localBackground)
    {
        var gradient = GradientOf(received.Gradient);
        var presets = received.Presets.Select(preset => GradientOf(preset.Gradient) is { } presetGradient ? new AmbiancePresetModel(preset.Name, presetGradient) : null).ToList();
        var done = AlertOf(received.Done);
        var waiting = AlertOf(received.Waiting);
        if (gradient is null
            || presets.Any(preset => preset is null)
            || done is null
            || waiting is null
            || !SyncEnums.TryParse<AmbianceFit>(received.Background.Fit, out var fit)
            || !SyncEnums.TryParse<SnowIntensity>(received.Season.Snow, out var snow))
        {
            return null;
        }

        return new AmbianceSettingsModel
        {
            Enabled = received.Enabled,
            Gradient = gradient,
            Background = localBackground with
            {
                Enabled = received.Background.Enabled,
                SolidColor = received.Background.SolidColor,
                Opacity = received.Background.Opacity,
                Fit = fit
            },
            InterfaceVeil = received.InterfaceVeil,
            AnimatedAccent = received.AnimatedAccent,
            Terminal = new AmbianceTerminalModel(received.Terminal.Enabled, received.Terminal.Veil, received.Terminal.PresetColors, received.Terminal.FontFamily),
            Done = done,
            Waiting = waiting,
            Performance = new AmbiancePerformanceModel(received.Performance.ShaderTint, received.Performance.ShaderQuality, received.Performance.FpsLimit, received.Performance.PauseInactive),
            Companions = new AmbianceCompanionsModel(received.Companions.Enabled, received.Companions.Size, received.Companions.Speed, received.Companions.Gore),
            Season = new AmbianceSeasonModel(received.Season.Enabled, snow, received.Season.JingleSound, received.Season.Garland, received.Season.WinterCompanions),
            Presets = presets.OfType<AmbiancePresetModel>().ToList()
        };
    }

    private static SyncGradientPayloadModel GradientPayloadOf(AmbianceGradientModel gradient) => new()
    {
        Colors = gradient.Colors.ToList(),
        Type = SyncEnums.Name(gradient.Type),
        Angle = gradient.Angle,
        Band = gradient.Band,
        Duration = gradient.Duration,
        Reverse = gradient.Reverse
    };

    private static AmbianceGradientModel? GradientOf(SyncGradientPayloadModel received) =>
        SyncEnums.TryParse<AmbianceGradientType>(received.Type, out var type)
            ? new AmbianceGradientModel(received.Colors.ToList(), type, received.Angle, received.Band, received.Duration, received.Reverse)
            : null;

    private static SyncAlertPayloadModel AlertPayloadOf(AmbianceAlertModel alert) => new()
    {
        Enabled = alert.Enabled,
        Effect = SyncEnums.Name(alert.Effect),
        Color = alert.Color
    };

    private static AmbianceAlertModel? AlertOf(SyncAlertPayloadModel received) =>
        SyncEnums.TryParse<AmbianceAlertEffect>(received.Effect, out var effect)
            ? new AmbianceAlertModel(received.Enabled, effect, received.Color)
            : null;
}
