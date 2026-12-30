using NullByte.Presentation.Content;
using NullByte.Presentation.Interfaces.Enhanced.ViewModels.Activities;

namespace NullByte.Presentation.Tests.Activities;

public sealed class DecryptionStreamTests
{
    private const string Noise = "#$%&@!?;:^~01xZq7Kf9";

    [Fact]
    public void Render_ZeroElapsed_ReplacesNonWhitespaceWithNoiseAndKeepsLength()
    {
        const string text = "abc deg";
        var rendered = DecryptionStream.Render(text, TimeSpan.Zero);

        Assert.Equal(text.Length, rendered.Length);
        for (var index = 0; index < text.Length; index++)
        {
            if (char.IsWhiteSpace(text[index]))
                Assert.Equal(text[index], rendered[index]);
            else
                Assert.Contains(rendered[index], Noise);
        }
    }

    [Fact]
    public void Render_NegativeElapsed_ClampsToZero()
    {
        Assert.Equal(
            DecryptionStream.Render("hello world", TimeSpan.Zero),
            DecryptionStream.Render("hello world", TimeSpan.FromSeconds(-5)));
    }

    [Fact]
    public void Render_VeryLongElapsed_ShowsAllTextWithoutOverflow()
    {
        const string text = "A long lecture with many characters.";
        var rendered = DecryptionStream.Render(text, TimeSpan.FromDays(365 * 100));

        Assert.Equal(text, rendered);
    }

    [Fact]
    public void Render_SameInput_IsDeterministic()
    {
        var elapsed = TimeSpan.FromMilliseconds(1750);
        Assert.Equal(
            DecryptionStream.Render("deterministic text", elapsed),
            DecryptionStream.Render("deterministic text", elapsed));
    }

    [Fact]
    public void RenderCourse_RevealsHoldsAndWrapsLectures()
    {
        var lectures = new[]
        {
            new LectureDefinition("A", ["A"]),
            new LectureDefinition("B", ["B"])
        };

        Assert.Equal("A\nA", DecryptionStream.RenderCourse(lectures, TimeSpan.FromSeconds(3), charsPerSecond: 1));
        Assert.Equal("B\nB", DecryptionStream.RenderCourse(lectures, TimeSpan.FromSeconds(11), charsPerSecond: 1));
        var wrapped = DecryptionStream.RenderCourse(lectures, TimeSpan.FromSeconds(17.5), charsPerSecond: 1);
        Assert.Equal(DecryptionStream.Render("A\nA", TimeSpan.FromSeconds(1.5), charsPerSecond: 1), wrapped);
    }

    [Fact]
    public void RenderCourse_WithoutLectures_UsesGenericEncryptedStreamLine()
    {
        var rendered = DecryptionStream.RenderCourse(null, TimeSpan.FromSeconds(60));
        Assert.Equal("encrypted stream", rendered);
    }

    [Fact]
    public void LoadEmbeddedLectures_ContainsValidContentCourseKeysAndLines()
    {
        var lectures = DecryptionStream.LoadEmbeddedLectures();
        var content = new ContentLoader().LoadDefault().Content;
        var courseIds = content.Courses.Select(course => course.Id).ToHashSet(StringComparer.OrdinalIgnoreCase);

        Assert.NotEmpty(lectures);
        foreach (var (courseId, entries) in lectures)
        {
            Assert.Contains(courseId, courseIds);
            Assert.NotEmpty(entries);
            foreach (var entry in entries)
            {
                Assert.False(string.IsNullOrWhiteSpace(entry.Title));
                Assert.InRange(entry.Lines.Count, 4, 6);
            }
        }
    }
}
