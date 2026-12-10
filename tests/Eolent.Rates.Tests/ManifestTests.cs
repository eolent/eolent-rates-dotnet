using System;
using System.Collections.Generic;
using System.Linq;
using Eolent.Kernel.Jobs;
using Eolent.Kernel.Manifests;
using Eolent.Kernel.Modules;
using Eolent.Rates.Api;
using Eolent.Rates.Infrastructure;
using Microsoft.Extensions.DependencyInjection;

namespace Eolent.Rates.Tests;

/// <summary>The jobs of the manifest, as the scheduler reads them (PRD L1, L2, L5), and the calendar the module registers.</summary>
public sealed class ManifestTests
{
    [Theory]
    [Trait("requirement", "L1,L2,L5")]
    [InlineData(CnbLoadJob.Name, "0 15 * * 1-5", "Europe/Prague", "workingDays:CZ")]
    [InlineData(EcbLoadJob.Name, "30 16 * * 1-5", "Europe/Berlin", "targetDays")]
    public async System.Threading.Tasks.Task The_load_jobs_are_declared_per_tenant_with_their_schedule_and_retries(string name, string cron, string zone, string calendar)
    {
        await using var host = new RatesHost();
        var catalog = new JobCatalog(host.Services.GetRequiredService<IModuleCatalog>(), host.Services.GetServices<JobRegistration>(), host.Services.GetServices<CalendarRegistration>());

        var job = catalog.Jobs.Single(j => j.Name == name);

        Assert.Equal(JobTenancy.PerTenant, job.Tenancy);
        Assert.Equal((cron, zone, calendar), (job.Manifest.Schedule!.Cron, job.Manifest.Schedule.TimeZone, job.Calendar));
        Assert.Equal((8, "PT15M", "Rates.Jobs.Run"), (job.MaxAttempts, job.Manifest.Retry!.Backoff, job.Manifest.RunPermission));
        Assert.NotNull(catalog.Calendar(calendar));
    }

    [Fact]
    [Trait("requirement", "L2")]
    public void The_scheduled_ECB_load_skips_the_TARGET_closing_days()
    {
        var schedule = JobSchedule.Parse("30 16 * * 1-5", "Europe/Berlin");
        var calendar = new TargetDaysCalendar();
        var occurrences = schedule.Between(new DateTimeOffset(2026, 12, 23, 0, 0, 0, TimeSpan.Zero), new DateTimeOffset(2027, 1, 5, 0, 0, 0, TimeSpan.Zero))
            .Select(schedule.LocalDate).Where(calendar.IsWorkingDay);

        Assert.Equal([new DateOnly(2026, 12, 23), new(2026, 12, 24), new(2026, 12, 28), new(2026, 12, 29), new(2026, 12, 30), new(2026, 12, 31), new(2027, 1, 4)], occurrences);
    }

    [Theory]
    [Trait("requirement", "L2")]
    [InlineData(2026, "2026-01-01,2026-04-03,2026-04-06,2026-05-01,2026-12-25")]
    [InlineData(2027, "2027-01-01,2027-03-26,2027-03-29")]
    [InlineData(2028, "2028-04-14,2028-04-17,2028-05-01,2028-12-25,2028-12-26")]
    public void The_TARGET_closing_days_of_a_year_are_the_weekdays_that_are_not_working_days(int year, string closed)
    {
        var calendar = new TargetDaysCalendar();
        var weekdays = new List<DateOnly>();
        for (var day = new DateOnly(year, 1, 1); day.Year == year; day = day.AddDays(1))
        {
            if (day.DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday) && !calendar.IsWorkingDay(day))
            {
                weekdays.Add(day);
            }
        }

        Assert.Equal(closed, string.Join(",", weekdays.Select(static d => d.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture))));
    }
}
