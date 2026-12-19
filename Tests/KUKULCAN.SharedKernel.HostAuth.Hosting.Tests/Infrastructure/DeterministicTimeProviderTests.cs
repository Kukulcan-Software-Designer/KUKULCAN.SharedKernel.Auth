namespace KUKULCAN.SharedKernel.HostAuth.Hosting.Tests.Infrastructure;

[TestFixture]
public sealed class DeterministicTimeProviderTests
{
    [Test]
    public void GetUtcNow_returns_the_configured_instant_without_reading_the_system_clock()
    {
        var expected = new DateTimeOffset(2030, 4, 5, 6, 7, 8, TimeSpan.Zero);
        var timeProvider = new ManualTimeProvider(expected);

        timeProvider.GetUtcNow().Should().Be(expected);
    }

    [Test]
    public void Advance_moves_the_clock_by_the_exact_requested_duration()
    {
        var initial = new DateTimeOffset(2030, 4, 5, 6, 7, 8, TimeSpan.Zero);
        var timeProvider = new ManualTimeProvider(initial);

        timeProvider.Advance(TimeSpan.FromMinutes(15));

        timeProvider.GetUtcNow().Should().Be(initial.AddMinutes(15));
    }
}
