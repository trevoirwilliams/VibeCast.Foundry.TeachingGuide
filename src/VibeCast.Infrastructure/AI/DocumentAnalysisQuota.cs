namespace VibeCast.Infrastructure.AI;

/// <summary>Applies the local sample's per-owner daily analysis quota.</summary>
public sealed class DocumentAnalysisQuota
{
    private const int MaximumDailyAttempts = 10;

    private readonly Lock gate = new();
    private readonly Dictionary<string, int> attemptsByOwner = new(StringComparer.Ordinal);
    private DateOnly currentDay;

    public void ReserveAttempt(string ownerId)
    {
        lock (gate)
        {
            DateOnly today = DateOnly.FromDateTime(DateTime.UtcNow);
            if (today != currentDay)
            {
                attemptsByOwner.Clear();
                currentDay = today;
            }

            int attempts = attemptsByOwner.GetValueOrDefault(ownerId);
            if (attempts >= MaximumDailyAttempts)
            {
                throw new InvalidOperationException(
                    $"You can submit up to {MaximumDailyAttempts} document analyses per UTC day.");
            }

            attemptsByOwner[ownerId] = attempts + 1;
        }
    }
}
