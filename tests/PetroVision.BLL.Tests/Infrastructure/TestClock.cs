using Microsoft.Extensions.Time.Testing;

namespace PetroVision.BLL.Tests.Infrastructure;

public static class TestClock
{
    public static readonly DateTimeOffset Start = new(2026, 12, 1, 8, 0, 0, TimeSpan.Zero);

    public static FakeTimeProvider Create() => new(Start);

    public static DateTime UtcNow(this FakeTimeProvider time) => time.GetUtcNow().UtcDateTime;
}
