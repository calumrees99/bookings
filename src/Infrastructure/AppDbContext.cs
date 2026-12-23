using Domain;
using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace Infrastructure;

public sealed class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options), IDataProtectionKeyContext
{
    public DbSet<BusinessSettings> BusinessSettings => Set<BusinessSettings>();

    public DbSet<BlockedTime> BlockedTimes => Set<BlockedTime>();

    public DbSet<StoredBooking> Bookings => Set<StoredBooking>();

    public DbSet<StoredBookingChange> BookingChanges => Set<StoredBookingChange>();

    public DbSet<StoredAddress> Addresses => Set<StoredAddress>();

    public DbSet<CaseStudy> CaseStudies => Set<CaseStudy>();

    public DbSet<CaseStudyPhoto> CaseStudyPhotos => Set<CaseStudyPhoto>();

    public DbSet<StoredCustomer> Customers => Set<StoredCustomer>();

    public DbSet<Enquiry> Enquiries => Set<Enquiry>();

    public DbSet<StoredEstimate> Estimates => Set<StoredEstimate>();

    public DbSet<StoredHold> Holds => Set<StoredHold>();

    public DbSet<PostcodeLocation> Postcodes => Set<PostcodeLocation>();

    public DbSet<StoredPriceList> PriceLists => Set<StoredPriceList>();

    public DbSet<StoredPricedJob> PricedJobs => Set<StoredPricedJob>();

    public DbSet<StoredSender> Senders => Set<StoredSender>();

    public DbSet<StoredMessage> Messages => Set<StoredMessage>();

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
        modelBuilder.Entity<StoredEstimate>().Property(estimate => estimate.PropertyAge).HasConversion<string>().HasMaxLength(20);
        modelBuilder.Entity<BlockedTime>().HasIndex(block => block.StartsAt);
        modelBuilder.Entity<BlockedTime>().ToTable(
            table => table.HasCheckConstraint("CK_BlockedTimes_EndsAfterStart", "[EndsAt] > [StartsAt]"));
        modelBuilder.Entity<StoredHold>().HasOne<StoredEstimate>().WithMany().HasForeignKey(hold => hold.EstimateId);
        modelBuilder.Entity<StoredHold>().HasIndex(hold => hold.StartsAt);
        modelBuilder.Entity<StoredHold>().ToTable(
            table => table.HasCheckConstraint("CK_Holds_EndsAfterStart", "[EndsAt] > [StartsAt]"));
        OnBookingsCreating(modelBuilder);
        modelBuilder.Entity<CaseStudyPhoto>().ToTable(
            table => table.HasCheckConstraint("CK_CaseStudyPhotos_Description", "TRIM([Description]) <> ''"));
    }

    private static void OnBookingsCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<StoredCustomer>().HasIndex(customer => customer.EmailKey).IsUnique();
        modelBuilder.Entity<StoredAddress>().HasOne<StoredCustomer>().WithMany().HasForeignKey(address => address.CustomerId).OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<StoredBooking>().Property(booking => booking.State).HasConversion<string>().HasMaxLength(20);
        modelBuilder.Entity<StoredBooking>().HasIndex(booking => booking.Reference).IsUnique();

        // One estimate makes at most one booking.
        modelBuilder.Entity<StoredBooking>().HasIndex(booking => booking.EstimateId).IsUnique();
        modelBuilder.Entity<StoredBooking>().HasIndex(booking => booking.StartsAt);
        modelBuilder.Entity<StoredBooking>().HasOne<StoredEstimate>().WithMany().HasForeignKey(booking => booking.EstimateId).OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<StoredBooking>().HasOne<StoredCustomer>().WithMany().HasForeignKey(booking => booking.CustomerId).OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<StoredBooking>().HasOne<StoredAddress>().WithMany().HasForeignKey(booking => booking.AddressId).OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<StoredBooking>().ToTable(
            table =>
            {
                table.HasCheckConstraint("CK_Bookings_EndsAfterStart", "[EndsAt] > [StartsAt]");
                table.HasCheckConstraint(
                    "CK_Bookings_EarlyStart", "([EarlyStartAgreedAt] IS NULL AND [EarlyStartWording] IS NULL) OR ([EarlyStartAgreedAt] IS NOT NULL AND [EarlyStartWording] IS NOT NULL)");
            });
        modelBuilder.Entity<StoredSender>().HasIndex(sender => new { sender.InternetAddress, sender.SentAt });
        modelBuilder.Entity<StoredSender>().HasIndex(sender => sender.SentAt);
        OnMessagesCreating(modelBuilder);
        modelBuilder.Entity<StoredBookingChange>().HasOne<StoredBooking>().WithMany().HasForeignKey(change => change.BookingId).OnDelete(DeleteBehavior.Restrict);
    }

    private static void OnMessagesCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<StoredMessage>().Property(message => message.Code).HasConversion<string>().HasMaxLength(10);
        modelBuilder.Entity<StoredMessage>().Property(message => message.State).HasConversion<string>().HasMaxLength(20);

        // A booking has one message of each kind, so a repeated request cannot send a second set.
        modelBuilder.Entity<StoredMessage>().HasIndex(message => new { message.BookingId, message.Code }).IsUnique();
        modelBuilder.Entity<StoredMessage>().HasIndex(message => new { message.State, message.CreatedAt });
        modelBuilder.Entity<StoredMessage>().HasOne<StoredBooking>().WithMany().HasForeignKey(message => message.BookingId).OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<StoredMessage>().ToTable(
            table => table.HasCheckConstraint(
                "CK_Messages_TextOnlyUntilSent",
                "([State] = 'Waiting' AND [SentAt] IS NULL AND [To] IS NOT NULL AND [Subject] IS NOT NULL AND [Text] IS NOT NULL AND [Html] IS NOT NULL) OR " +
                "([State] = 'Sent' AND [SentAt] IS NOT NULL AND [To] IS NULL AND [Subject] IS NULL AND [Text] IS NULL AND [Html] IS NULL)"));
    }

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        RefuseEstimateChanges();
        RefuseHistoryChanges();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        RefuseEstimateChanges();
        RefuseHistoryChanges();
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    /// <summary>A customer must always see the estimate they were shown, so a saved one is never changed.</summary>
    private void RefuseEstimateChanges()
    {
        if (ChangeTracker.Entries<StoredEstimate>().Any(entry => entry.State == EntityState.Modified))
        {
            throw new InvalidOperationException("A saved estimate is never changed. Make a new one instead.");
        }
    }

    /// <summary>A booking's history is a true record, so an entry is never changed or deleted.</summary>
    private void RefuseHistoryChanges()
    {
        if (ChangeTracker.Entries<StoredBookingChange>().Any(entry => entry.State is EntityState.Modified or EntityState.Deleted))
        {
            throw new InvalidOperationException("A booking's history is never changed. Add a new entry instead.");
        }
    }
}
