using System.Text.Json;
using Microsoft.EntityFrameworkCore;

namespace O2BanSurvey;

public sealed class SurveyResponse
{
    public long Id { get; set; }
    public string OrganizationCode { get; set; } = "";
    public DateTime CreatedAtUtc { get; set; }
    public Dictionary<string, JsonElement> Answers { get; set; } = new();
}

public sealed class SurveyDbContext(DbContextOptions<SurveyDbContext> options) : DbContext(options)
{
    public DbSet<SurveyResponse> Responses => Set<SurveyResponse>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        var entity = modelBuilder.Entity<SurveyResponse>();
        entity.ToTable("survey_responses");
        entity.HasKey(x => x.Id);
        entity.Property(x => x.Id).HasColumnName("id");
        entity.Property(x => x.OrganizationCode).HasColumnName("organization_code").HasMaxLength(80).IsRequired();
        entity.Property(x => x.CreatedAtUtc).HasColumnName("created_at_utc").HasColumnType("datetime(6)");
        entity.Property(x => x.Answers).HasColumnName("answers_json").HasColumnType("json")
            .HasConversion(v => JsonSerializer.Serialize(v, (JsonSerializerOptions?)null), v => JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(v, (JsonSerializerOptions?)null) ?? new());
        entity.HasIndex(x => x.CreatedAtUtc);
        entity.HasIndex(x => x.OrganizationCode);
    }
}

public sealed record SubmitResponse(string? OrganizationCode, Dictionary<string, JsonElement>? Answers);
