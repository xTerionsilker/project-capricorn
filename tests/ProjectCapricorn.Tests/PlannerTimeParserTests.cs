using ProjectCapricorn.Models;
using ProjectCapricorn.Services;
using Xunit;

namespace ProjectCapricorn.Tests;

public class PlannerTimeParserTests
{
    private static readonly DateTime Now = new(2026, 5, 4, 10, 0, 0); // понедельник

    [Theory]
    [InlineData("через 10 минут позвонить", "позвонить", "2026-05-04 10:10")]
    [InlineData("через десять минут позвонить", "позвонить", "2026-05-04 10:10")]
    [InlineData("через двадцать пять минут позвонить", "позвонить", "2026-05-04 10:25")]
    [InlineData("через полчаса позвонить", "позвонить", "2026-05-04 10:30")]
    [InlineData("через час позвонить", "позвонить", "2026-05-04 11:00")]
    [InlineData("через 2 часа позвонить", "позвонить", "2026-05-04 12:00")]
    [InlineData("через два дня позвонить", "позвонить", "2026-05-06 10:00")]
    [InlineData("завтра в 9 утра купить молоко", "купить молоко", "2026-05-05 09:00")]
    [InlineData("завтра купить молоко", "купить молоко", "2026-05-05 09:00")]
    [InlineData("сегодня в 18:30 созвон", "созвон", "2026-05-04 18:30")]
    [InlineData("в 18:30 созвон", "созвон", "2026-05-04 18:30")]
    [InlineData("в 9 вечера созвон", "созвон", "2026-05-04 21:00")]
    [InlineData("в пятницу в 10 совещание", "совещание", "2026-05-08 10:00")]
    [InlineData("5 мая в 12 документы", "документы", "2026-05-05 12:00")]
    [InlineData("12 декабря в 9 документы", "документы", "2026-12-12 09:00")]
    [InlineData("послезавтра в 7 пробежка", "пробежка", "2026-05-06 07:00")]
    public void TryExtractSchedule_ParsesRelativeAndAbsoluteForms(string input, string expectedTitle, string expectedDue)
    {
        bool result = PlannerTimeParser.TryExtractSchedule(input, Now, out DateTime dueAt, out string remaining);

        Assert.True(result);
        Assert.Equal(DateTime.ParseExact(expectedDue, "yyyy-MM-dd HH:mm", null), dueAt);
        Assert.Equal(expectedTitle, remaining);
    }

    [Fact]
    public void TryExtractSchedule_TimeOnlyInPast_RollsToTomorrow()
    {
        Assert.True(PlannerTimeParser.TryExtractSchedule("в 9 созвон", Now, out DateTime dueAt, out _));
        Assert.Equal(new DateTime(2026, 5, 5, 9, 0, 0), dueAt);
    }

    [Fact]
    public void TryExtractSchedule_PastDayMonth_RollsToNextYear()
    {
        Assert.True(PlannerTimeParser.TryExtractSchedule("1 мая в 12 документы", Now, out DateTime dueAt, out _));
        Assert.Equal(new DateTime(2027, 5, 1, 12, 0, 0), dueAt);
    }

    [Theory]
    [InlineData("позвонить маме")]
    [InlineData("")]
    [InlineData("купить 2 литра молока")]
    public void TryExtractSchedule_WithoutSchedule_ReturnsFalse(string input)
    {
        Assert.False(PlannerTimeParser.TryExtractSchedule(input, Now, out _, out _));
    }

    [Theory]
    [InlineData("каждый день в 8 пробежка", CalendarRecurrence.Daily, "в 8 пробежка")]
    [InlineData("каждую неделю в среду совещание", CalendarRecurrence.Weekly, "в среду совещание")]
    [InlineData("каждую неделю совещание", CalendarRecurrence.Weekly, "совещание")]
    [InlineData("ежемесячно отчёт", CalendarRecurrence.Monthly, "отчёт")]
    [InlineData("обычное событие", CalendarRecurrence.None, "обычное событие")]
    public void TryExtractRecurrence_ExtractsKnownPhrases(string input, CalendarRecurrence expected, string expectedRemaining)
    {
        bool found = PlannerTimeParser.TryExtractRecurrence(input, out string remaining, out CalendarRecurrence recurrence);

        Assert.Equal(expected == CalendarRecurrence.None ? false : found, expected != CalendarRecurrence.None);
        Assert.Equal(expected, recurrence);
        Assert.Equal(expectedRemaining, remaining);
    }

    [Theory]
    [InlineData("совещание на час", 60)]
    [InlineData("совещание на полчаса", 30)]
    [InlineData("совещание на 2 часа", 120)]
    [InlineData("совещание на 90 минут", 90)]
    public void TryExtractDuration_ExtractsTrailingDuration(string input, int expectedMinutes)
    {
        Assert.True(PlannerTimeParser.TryExtractDuration(input, out string remaining, out TimeSpan? duration));
        Assert.Equal(TimeSpan.FromMinutes(expectedMinutes), duration);
        Assert.Equal("совещание", remaining);
    }

    [Fact]
    public void TryParseDurationText_ParsesBareDurations()
    {
        Assert.True(PlannerTimeParser.TryParseDurationText("10 минут", out TimeSpan ten));
        Assert.Equal(TimeSpan.FromMinutes(10), ten);
        Assert.True(PlannerTimeParser.TryParseDurationText("час", out TimeSpan hour));
        Assert.Equal(TimeSpan.FromHours(1), hour);
        Assert.False(PlannerTimeParser.TryParseDurationText("скоро", out _));
    }
}
