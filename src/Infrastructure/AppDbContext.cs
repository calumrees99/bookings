using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace Infrastructure;

public sealed class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options), IDataProtectionKeyContext
{
    public DbSet<BusinessSettings> BusinessSettings => Set<BusinessSettings>();

    public DbSet<CaseStudy> CaseStudies => Set<CaseStudy>();

    public DbSet<CaseStudyPhoto> CaseStudyPhotos => Set<CaseStudyPhoto>();

    public DbSet<PostcodeLocation> Postcodes => Set<PostcodeLocation>();

    /// <summary>The keys that sign form tokens and cookies, kept here so that they survive a restart and every copy shares them.</summary>
    public DbSet<DataProtectionKey> DataProtectionKeys => Set<DataProtectionKey>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);
        modelBuilder.Entity<BusinessSettings>().HasData(new BusinessSettings { Id = 1, BusinessName = "Example Electrical", Phone = "07700 900000", BasePostcode = "ZZ1 1AA" });
        modelBuilder.Entity<CaseStudyPhoto>().ToTable(
            table => table.HasCheckConstraint("CK_CaseStudyPhotos_Description", "TRIM([Description]) <> ''"));
    }
}
