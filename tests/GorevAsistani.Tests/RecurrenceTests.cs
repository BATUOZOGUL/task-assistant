using Xunit;

namespace GorevAsistani.Tests;

public class RecurrenceTests
{
    // Dates far in the future, because past occurrences are skipped.
    private static readonly DateTime Friday = new(2040, 6, 1, 9, 0, 0);

    [Theory]
    [InlineData(RepeatKind.Daily, 1)]
    [InlineData(RepeatKind.Weekdays, 3)]
    [InlineData(RepeatKind.Weekly, 7)]
    [InlineData(RepeatKind.BiWeekly, 14)]
    [InlineData(RepeatKind.Monthly, 30)]
    [InlineData(RepeatKind.Yearly, 365)]
    [InlineData(RepeatKind.EveryNDays, 5)]
    public void Moves_to_the_next_date(RepeatKind repeat, int days)
    {
        var task = new TaskItem { Repeat = repeat, RepeatN = 5 };
        Assert.Equal(Friday.AddDays(days), task.NextOccurrence(Friday));
    }

    [Fact]
    public void Skips_dates_that_passed_while_the_computer_was_off()
    {
        var task = new TaskItem { Repeat = RepeatKind.Daily };
        var next = task.NextOccurrence(DateTime.Now.AddDays(-10));
        Assert.InRange(next, DateTime.Now, DateTime.Now.AddDays(1));
    }

    [Fact]
    public void Completing_a_repeating_task_keeps_it_open_for_the_next_date()
    {
        var task = new TaskItem { Repeat = RepeatKind.Weekly, Due = Friday };
        TaskOps.Complete(task);
        Assert.False(task.Done);
        Assert.Equal(Friday.AddDays(7), task.Due);
        Assert.Single(task.History);
    }

    [Fact]
    public void Completing_a_single_task_closes_it()
    {
        var task = new TaskItem { Due = Friday, SnoozeUntil = Friday };
        TaskOps.Complete(task);
        Assert.True(task.Done);
        Assert.Null(task.SnoozeUntil);
    }

    [Fact]
    public void Snooze_is_never_longer_than_one_hour()
    {
        var task = new TaskItem();
        TaskOps.Snooze(task, 600);
        Assert.InRange(task.SnoozeUntil!.Value, DateTime.Now.AddMinutes(59), DateTime.Now.AddMinutes(61));
    }

    [Fact]
    public void Settings_from_older_versions_are_repaired()
    {
        var settings = new AppSettings { SnoozeOptions = [180, 30, 30, 0], DefaultSnoozeMinutes = 180, Categories = [] };
        settings.Normalize();
        Assert.Equal([30], settings.SnoozeOptions);
        Assert.Equal(30, settings.DefaultSnoozeMinutes);
        Assert.NotEmpty(settings.Categories);
    }
}
