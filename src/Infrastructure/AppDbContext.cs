using Microsoft.EntityFrameworkCore;

namespace Infrastructure;

public sealed class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<BusinessSettings> BusinessSettings => Set<BusinessSettings>();

    public DbSet<CaseStudy> CaseStudies => Set<CaseStudy>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);
        modelBuilder.Entity<BusinessSettings>().HasData(new BusinessSettings { Id = 1, BusinessName = "Example Electrical" });
    }
}
