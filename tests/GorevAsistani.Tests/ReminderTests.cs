using Xunit;

namespace GorevAsistani.Tests;

public class ReminderTests
{
    private static readonly DateTime Due = new(2030, 5, 15, 14, 0, 0);

    [Fact]
    public void Fires_at_the_due_time_and_not_before()
    {
        var task = new TaskItem { Due = Due };
        Assert.False(Reminders.ShouldFire(task, Due.AddMinutes(-1)));
        Assert.True(Reminders.ShouldFire(task, Due));
    }

    [Fact]
    public void Stays_silent_after_the_reminder_was_shown()
    {
        var task = new TaskItem { Due = Due, LastNotified = Due };
        Assert.False(Reminders.ShouldFire(task, Due.AddMinutes(1)));
    }

    [Fact]
    public void Early_warning_is_followed_by_one_at_the_due_time()
    {
        var task = new TaskItem { Due = Due, LeadMinutes = 60 };
        Assert.True(Reminders.ShouldFire(task, Due.AddMinutes(-60)));

        task.LastNotified = Due.AddMinutes(-60);
        Assert.False(Reminders.ShouldFire(task, Due.AddMinutes(-30)));
        Assert.True(Reminders.ShouldFire(task, Due));
    }

    [Fact]
    public void Snoozed_task_returns_when_the_time_is_over()
    {
        var task = new TaskItem { Due = Due, LastNotified = Due, SnoozeUntil = Due.AddMinutes(15) };
        Assert.False(Reminders.ShouldFire(task, Due.AddMinutes(14)));
        Assert.True(Reminders.ShouldFire(task, Due.AddMinutes(15)));
    }

    [Fact]
    public void Long_task_is_repeated_until_it_is_done()
    {
        var task = new TaskItem { Due = Due, Nag = true, NagHours = 24, LastNotified = Due };
        Assert.False(Reminders.ShouldFire(task, Due.AddHours(23)));
        Assert.True(Reminders.ShouldFire(task, Due.AddHours(24)));

        task.Done = true;
        Assert.False(Reminders.ShouldFire(task, Due.AddHours(48)));
    }
}
