using System;
using Eolent.Kernel.Jobs;

namespace Eolent.Rates.Infrastructure;

/// <summary>
/// The days of TARGET, on which the ECB publishes (PRD decision IQ2): weekdays except 1 January, Good Friday, Easter Monday, 1 May, 25 and 26 December. The module registers it as the application
/// calendar <c>targetDays</c>.
/// </summary>
public sealed class TargetDaysCalendar : IWorkingDayCalendar
{
    /// <summary>The name the manifest uses.</summary>
    public const string Name = "targetDays";

    /// <inheritdoc />
    public bool IsWorkingDay(DateOnly day)
    {
        if (day.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday)
        {
            return false;
        }

        if ((day.Month == 1 && day.Day == 1) || (day.Month == 5 && day.Day == 1) || (day.Month == 12 && day.Day is 25 or 26))
        {
            return false;
        }

        var easter = EasterSunday(day.Year);
        return day != easter.AddDays(-2) && day != easter.AddDays(1);
    }

    // The anonymous Gregorian computus.
    private static DateOnly EasterSunday(int year)
    {
        var a = year % 19;
        var (b, c) = (year / 100, year % 100);
        var (d, e) = (b / 4, b % 4);
        var g = ((8 * b) + 13) / 25;
        var h = ((19 * a) + b - d - g + 15) % 30;
        var (i, k) = (c / 4, c % 4);
        var l = (32 + (2 * e) + (2 * i) - h - k) % 7;
        var m = (a + (11 * h) + (19 * l)) / 433;
        var month = (h + l - (7 * m) + 90) / 25;
        return new DateOnly(year, month, (h + l - (7 * m) + (33 * month) + 19) % 32);
    }
}
