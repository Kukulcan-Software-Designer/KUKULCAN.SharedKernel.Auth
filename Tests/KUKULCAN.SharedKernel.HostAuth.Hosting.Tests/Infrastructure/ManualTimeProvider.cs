namespace KUKULCAN.SharedKernel.HostAuth.Hosting.Tests.Infrastructure;

/// <summary>A manually advanced UTC clock for deterministic tests.</summary>
public sealed class ManualTimeProvider : TimeProvider
{
    private long _utcTicks;

    public ManualTimeProvider(DateTimeOffset initialUtcNow)
    {
        if (initialUtcNow.Offset != TimeSpan.Zero)
        {
            throw new ArgumentException("The initial instant must be UTC.", nameof(initialUtcNow));
        }

        _utcTicks = initialUtcNow.UtcTicks;
    }

    public override DateTimeOffset GetUtcNow() =>
        new(Interlocked.Read(ref _utcTicks), TimeSpan.Zero);

    public void Advance(TimeSpan amount)
    {
        if (amount < TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(amount), "The test clock cannot move backwards.");
        }

        Interlocked.Add(ref _utcTicks, amount.Ticks);
    }
}
