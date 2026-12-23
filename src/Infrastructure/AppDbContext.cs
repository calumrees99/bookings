using Microsoft.EntityFrameworkCore;

namespace Infrastructure;

public sealed class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<BusinessSettings> BusinessSettings => Set<BusinessSettings>();

    public DbSet<CaseStudy> CaseStudies => Set<CaseStudy>();

    public DbSet<CaseStudyPhoto> CaseStudyPhotos => Set<CaseStudyPhoto>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);
        modelBuilder.Entity<BusinessSettings>().HasData(new BusinessSettings { Id = 1, BusinessName = "Example Electrical", Phone = "07700 900000" });
        modelBuilder.Entity<CaseStudyPhoto>().ToTable(
            table => table.HasCheckConstraint("CK_CaseStudyPhotos_Description", "TRIM([Description]) <> ''"));
    }
}
