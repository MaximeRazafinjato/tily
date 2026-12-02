namespace Tily.Core.Settings;

public static class AgentLimit
{
    public const int Default = 3;
    public const int Min = 1;
    public const int Max = 10;

    public static int Clamp(int? value) => value is { } limit ? Math.Clamp(limit, Min, Max) : Default;
}
