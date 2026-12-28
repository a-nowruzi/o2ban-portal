using System.Text.Json;
namespace O2BAN.Portal.Services;
public sealed class QuestionCatalog(IWebHostEnvironment env)
{
    private readonly Lazy<JsonElement[]> _questions = new(() =>
    {
        var path = Path.Combine(env.ContentRootPath, "Data", "questions.json");
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        return doc.RootElement.EnumerateArray().Select(x => x.Clone()).ToArray();
    });
    public IReadOnlyList<JsonElement> All => _questions.Value;
    public JsonElement? Find(string id) => All.FirstOrDefault(q => q.GetProperty("id").GetString() == id);
}