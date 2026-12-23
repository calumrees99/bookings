using Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace Infrastructure;

/// <summary>
/// Turns a live hold into a requested booking (story S5). The checks and the save are one step in the database, under
/// the diary lock that <see cref="StoredDiary"/> describes, and save the booking, its customer, address and first
/// history entry together or not at all. The limits on requests made online are checked in the same step, so requests
/// sent together cannot all pass them. The emails N12 and N2 are saved in the same step (story S9), so that neither the
/// booking nor its messages exist without the other.
/// </summary>
public sealed class StoredBookings(AppDbContext database, StoredDiary diary, StoredHolds holds, TimeProvider time)
{
    public const string RequestedChange = "Requested";

    /// <summary>
    /// Books the time that <paramref name="holdId"/> keeps for the estimate, and uses the hold up. When the estimate
    /// already made a booking, that one is given again and nothing changes or counts towards a limit.
    /// </summary>
    public async Task<BookingResult> RequestAsync(StoredEstimate estimate, Guid? holdId, BookingDetails details, BookingSender sender, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(estimate);
        ArgumentNullException.ThrowIfNull(details);
        ArgumentNullException.ThrowIfNull(sender);
        await using IDbContextTransaction transaction = await database.Database.BeginTransactionAsync(cancellationToken);
        await diary.LockAsync(cancellationToken);
        if (await FindForEstimateAsync(estimate.Id, cancellationToken) is { } earlier)
        {
            return new BookingResult(BookingOutcome.AlreadyRequested, earlier);
        }

        StoredHold? hold = holdId is { } id ? await holds.FindLiveAsync(id, estimate.Id, cancellationToken) : null;
        if (hold is null)
        {
            return new BookingResult(BookingOutcome.HoldEnded, null);
        }

        if (await IsAtLimitAsync(details.Email, sender, cancellationToken))
        {
            return new BookingResult(BookingOutcome.Limited, null);
        }

        if (!await diary.IsFreeForRequestAsync(estimate, hold.StartsAt, cancellationToken))
        {
            return new BookingResult(BookingOutcome.TimeGone, null);
        }

        DateTimeOffset now = time.GetUtcNow();
        bool earlyStart = EarlyStart.IsNeeded(hold.StartsAt, now);
        if (earlyStart && !details.EarlyStartTicked)
        {
            return new BookingResult(BookingOutcome.EarlyStartNeeded, null);
        }

        StoredBooking booking = await AddAsync(estimate, hold, details, now, earlyStart, cancellationToken);
        await AddMessagesAsync(booking, estimate, details, now, cancellationToken);
        await database.Holds.Where(row => row.Id == hold.Id).ExecuteDeleteAsync(cancellationToken);
        database.Senders.Add(new StoredSender { Id = Guid.NewGuid(), InternetAddress = sender.InternetAddress, SentAt = booking.RequestedAt });
        await database.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new BookingResult(BookingOutcome.Requested, booking);
    }

    /// <summary>The booking with this ID. Only for an ID that the caller has shown it owns.</summary>
    public async Task<StoredBooking?> FindAsync(Guid id, CancellationToken cancellationToken) =>
        await database.Bookings.AsNoTracking().SingleOrDefaultAsync(booking => booking.Id == id, cancellationToken);

    /// <summary>
    /// Whether the email address already has as many upcoming bookings as it may, or the internet address has sent as
    /// many requests in the last 24 hours as it may. Upcoming means Requested before its answer deadline, the same test
    /// as <see cref="AnswerDeadline.IsOpen"/>. Confirmed bookings must count here until their visit starts, once story
    /// S8 adds them.
    /// </summary>
    private async Task<bool> IsAtLimitAsync(EmailAddress email, BookingSender sender, CancellationToken cancellationToken)
    {
        DateTimeOffset now = time.GetUtcNow();
        string key = email.Key;
        int upcoming = await database.Bookings
            .Join(database.Customers.Where(customer => customer.EmailKey == key), booking => booking.CustomerId, customer => customer.Id, (booking, _) => booking)
            .CountAsync(booking => booking.State == BookingState.Requested && now < booking.AnswerBy, cancellationToken);
        if (upcoming >= sender.Limits.PerEmail)
        {
            return true;
        }

        DateTimeOffset after = SenderWindow.CountsAfter(now);
        int sent = await database.Senders.CountAsync(row => row.InternetAddress == sender.InternetAddress && row.SentAt > after, cancellationToken);
        return sent >= sender.Limits.PerInternetAddress;
    }

    private async Task<StoredBooking?> FindForEstimateAsync(Guid estimateId, CancellationToken cancellationToken) =>
        await database.Bookings.AsNoTracking().SingleOrDefaultAsync(booking => booking.EstimateId == estimateId, cancellationToken);

    /// <summary>
    /// Adds the booking and what it needs to the database context, without saving. The early-start tick is stored only
    /// when <paramref name="earlyStart"/> says the box was needed, whatever the browser sent.
    /// </summary>
    private async Task<StoredBooking> AddAsync(
        StoredEstimate estimate, StoredHold hold, BookingDetails details, DateTimeOffset now, bool earlyStart, CancellationToken cancellationToken)
    {
        StoredCustomer customer = await FindOrAddCustomerAsync(details, now, cancellationToken);
        StoredAddress address = new()
        {
            Id = Guid.NewGuid(),
            CustomerId = customer.Id,
            Line1 = details.Line1.Value,
            Line2 = details.Line2?.Value,
            Town = details.Town.Value,
            Postcode = estimate.Postcode,
        };
        StoredBooking booking = new()
        {
            Id = Guid.NewGuid(),
            Reference = BookingReference.New(),
            State = BookingState.Requested,
            EstimateId = estimate.Id,
            CustomerId = customer.Id,
            AddressId = address.Id,
            StartsAt = hold.StartsAt,
            EndsAt = hold.EndsAt,
            Name = details.Name.Value,
            Phone = details.Phone.Value,
            AccessNotes = details.AccessNotes?.Value,
            RequestedAt = now,
            AnswerBy = AnswerDeadline.For(now),
            EarlyStartAgreedAt = earlyStart ? now : null,
            EarlyStartWording = earlyStart ? EarlyStart.Wording : null,
        };
        database.Addresses.Add(address);
        database.Bookings.Add(booking);
        database.BookingChanges.Add(new StoredBookingChange
        {
            Id = Guid.NewGuid(),
            BookingId = booking.Id,
            Change = RequestedChange,
            ChangedBy = StoredBookingChange.ByCustomer,
            ChangedAt = now,
        });
        return booking;
    }

    /// <summary>N12 to the email typed for this booking and N2 to the electrician, to be sent by the website in the background.</summary>
    private async Task AddMessagesAsync(StoredBooking booking, StoredEstimate estimate, BookingDetails details, DateTimeOffset now, CancellationToken cancellationToken)
    {
        BusinessSettings settings = await database.BusinessSettings.AsNoTracking().SingleAsync(cancellationToken);
        EmailAddress electrician = EmailAddress.FromText(settings.ElectricianEmail)
            ?? throw new InvalidOperationException("The electrician's email address in the business settings is not valid.");
        VisitRequest request = new()
        {
            Reference = booking.Reference,
            StartsAt = booking.StartsAt,
            AnswerBy = booking.AnswerBy,
            Job = estimate.UnitName is null ? estimate.JobDescription : $"{estimate.JobDescription} ({estimate.Units} {estimate.UnitName})",
            Low = estimate.Low,
            High = estimate.High,
            VatIncluded = estimate.VatIncluded,
            Name = details.Name,
            Phone = details.Phone,
            Address = [details.Line1.Value, .. details.Line2 is { } line2 ? [line2.Value] : Array.Empty<string>(), details.Town.Value, estimate.Postcode],
            AccessNotes = details.AccessNotes,
            BusinessName = settings.BusinessName,
            BusinessPhone = settings.Phone,
        };
        database.Messages.Add(StoredMessage.Waiting(MessageCode.N12, booking.Id, RequestEmails.ForCustomer(request, details.Email), now));
        database.Messages.Add(StoredMessage.Waiting(MessageCode.N2, booking.Id, RequestEmails.ForElectrician(request, electrician), now));
    }

    /// <summary>A known email joins its customer, whose name and phone stay as they were.</summary>
    private async Task<StoredCustomer> FindOrAddCustomerAsync(BookingDetails details, DateTimeOffset now, CancellationToken cancellationToken)
    {
        string key = details.Email.Key;
        if (await database.Customers.SingleOrDefaultAsync(customer => customer.EmailKey == key, cancellationToken) is { } known)
        {
            return known;
        }

        StoredCustomer added = new()
        {
            Id = Guid.NewGuid(),
            Name = details.Name.Value,
            Email = details.Email.Value,
            EmailKey = key,
            Phone = details.Phone.Value,
            CreatedAt = now,
        };
        database.Customers.Add(added);
        return added;
    }
}
