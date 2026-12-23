using Domain;
using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace Infrastructure;

public sealed class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options), IDataProtectionKeyContext
{
    public DbSet<BusinessSettings> BusinessSettings => Set<BusinessSettings>();

    public DbSet<CaseStudy> CaseStudies => Set<CaseStudy>();

    public DbSet<CaseStudyPhoto> CaseStudyPhotos => Set<CaseStudyPhoto>();

    public DbSet<Enquiry> Enquiries => Set<Enquiry>();

    public DbSet<PostcodeLocation> Postcodes => Set<PostcodeLocation>();

    public DbSet<StoredPriceList> PriceLists => Set<StoredPriceList>();

    public DbSet<StoredPricedJob> PricedJobs => Set<StoredPricedJob>();

    /// <summary>The keys that sign form tokens and cookies, kept here so that they survive a restart and every copy shares them.</summary>
    public DbSet<DataProtectionKey> DataProtectionKeys => Set<DataProtectionKey>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);
        modelBuilder.Entity<BusinessSettings>().HasData(new BusinessSettings { Id = 1, BusinessName = "Example Electrical", Phone = "07700 900000", BasePostcode = "ZZ1 1AA" });
        modelBuilder.Entity<StoredPriceList>().HasMany(list => list.Jobs).WithOne().HasForeignKey(job => job.Version);

        // Version 1 comes from the one copy of the starting values, in Domain.
        modelBuilder.Entity<StoredPriceList>().HasData(StoredPriceList.From(1, PriceList.Starting));
        modelBuilder.Entity<StoredPricedJob>().HasData(StoredPricedJob.From(1, PriceList.Starting));
        modelBuilder.Entity<Enquiry>().Property(enquiry => enquiry.State).HasConversion<string>().HasMaxLength(20);
        modelBuilder.Entity<Enquiry>().Property(enquiry => enquiry.PropertyAge).HasConversion<string>().HasMaxLength(20);
        modelBuilder.Entity<CaseStudyPhoto>().ToTable(
            table => table.HasCheckConstraint("CK_CaseStudyPhotos_Description", "TRIM([Description]) <> ''"));
    }
}
