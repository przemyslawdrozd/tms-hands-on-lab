using Tms.Core.Models;

namespace Tms.UnitTests.Domain;

public class ReservationOverlapAndMoneyTests
{
    private static readonly DateTime Day = new(2026, 12, 10, 0, 0, 0, DateTimeKind.Utc);

    private static DateTime H(int hours) => Day.AddHours(hours);

    [Theory]
    [Trait("Rule", "NO_OVERLAPPING_RESERVATIONS")]
    [InlineData(0, 10, 5, 15, true)]   // partial overlap
    [InlineData(5, 15, 0, 10, true)]   // partial overlap (reversed)
    [InlineData(0, 10, 2, 8, true)]    // containment
    [InlineData(0, 10, 0, 10, true)]   // identical
    [InlineData(0, 10, 10, 20, false)] // touching: end == start
    [InlineData(10, 20, 0, 10, false)] // touching: start == end
    [InlineData(0, 10, 11, 20, false)] // disjoint
    public void Overlaps_UsesHalfOpenIntervals(int startA, int endA, int startB, int endB, bool expected)
    {
        Assert.Equal(expected, VehicleReservation.Overlaps(H(startA), H(endA), H(startB), H(endB)));
    }

    [Theory]
    [InlineData("12.065", "12.07")]
    [InlineData("10.005", "10.01")]
    [InlineData("5.125", "5.13")]
    [InlineData("2.5", "2.50")]
    [InlineData("-1.005", "-1.01")]
    [InlineData("1.004", "1.00")]
    public void RoundMoney_RoundsToTwoDecimalsAwayFromZero(string value, string expected)
    {
        Assert.Equal(decimal.Parse(expected, System.Globalization.CultureInfo.InvariantCulture),
            Settlement.RoundMoney(decimal.Parse(value, System.Globalization.CultureInfo.InvariantCulture)));
    }
}
