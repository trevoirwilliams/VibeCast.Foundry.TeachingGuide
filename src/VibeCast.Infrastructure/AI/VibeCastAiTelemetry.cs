using System.Diagnostics;

namespace VibeCast.Infrastructure.AI;

public static class VibeCastAiTelemetry
{
    public const string SourceName = "VibeCast.AI";
    public static readonly ActivitySource Source = new(SourceName);
}
