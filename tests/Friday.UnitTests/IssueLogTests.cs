using Friday.Core;

namespace Friday.UnitTests;

/// <summary>Sorunlu turların yerel kaydı: şikâyet sözleri tanınır, kayıt 500 ile sınırlıdır ve geri okunur.</summary>
public class IssueLogTests
{
    [Theory]
    [InlineData("olmadı", true)]
    [InlineData("Yanlış anladın", true)]
    [InlineData("kronometre durmadı", false)]
    [InlineData("durmadı", true)]
    [InlineData("çalışmadı", true)]
    [InlineData("Friday, bu yanlış", true)]
    [InlineData("olmadık şeyler oldu bugün", false)]
    [InlineData("yarın hava nasıl", false)]
    public void RecognizesComplaints(string text, bool complaint) => Assert.Equal(complaint, IssueLog.IsComplaint(text));

    [Fact]
    public void KeepsTheLatestIssues()
    {
        var folder = Path.Combine(AppContext.BaseDirectory, "friday-issues-" + Guid.NewGuid().ToString("N"));
        try
        {
            var log = new IssueLog(Path.Combine(folder, "issues.jsonl"));
            for (var index = 0; index < 505; index++)
            {
                log.Record(new Issue(new DateTime(2026, 11, 28, 12, 0, 0), $"soru {index}", new string('x', 1000), "ekrana_bak", 61.2, "yavaş"));
            }

            var all = log.All();
            Assert.Equal(500, all.Count);
            Assert.Equal("soru 5", all[0].Question);
            Assert.True(all[^1].Answer.Length <= 401);
        }
        finally
        {
            if (Directory.Exists(folder))
            {
                Directory.Delete(folder, true);
            }
        }
    }
}
