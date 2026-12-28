using Microsoft.EntityFrameworkCore;
using O2BAN.Portal.Models;
namespace O2BAN.Portal.Data;
public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<SurveySubmission> SurveySubmissions => Set<SurveySubmission>();
    protected override void OnModelCreating(ModelBuilder b)
    {
        b.Entity<SurveySubmission>(e =>
        {
            e.ToTable("survey_submissions");
            e.HasKey(x => x.Id);
            e.Property(x => x.ResponseCode).HasMaxLength(40).IsRequired();
            e.HasIndex(x => x.ResponseCode).IsUnique();
            e.Property(x => x.OrganizationCode).HasMaxLength(80);
            e.Property(x => x.AnswersJson).HasColumnType("longtext").IsRequired();
            e.Property(x => x.CreatedAtUtc).HasColumnType("datetime(6)");
            e.Property(x => x.ConsentToInterview).HasColumnType("tinyint(1)");
        });
    }
}