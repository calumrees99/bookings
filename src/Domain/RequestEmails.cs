namespace Domain;

/// <summary>
/// The first two emails about a booking request (story S9): N12 to the customer and N2 to the electrician. Both say
/// that the visit is not confirmed yet. Their subjects hold only the reference and times.
/// </summary>
public static class RequestEmails
{
    /// <summary>N12: what the customer asked for, and that the visit is not confirmed yet.</summary>
    public static Email ForCustomer(VisitRequest request, EmailAddress to)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(to);
        EmailWriter writer = new();
        writer.Paragraph("Thank you for your booking request.");
        writer.Paragraph($"This visit is not confirmed yet. The electrician will answer by {Wording.When(request.AnswerBy)}, UK time.");
        writer.Detail("Reference", request.Reference);
        writer.Detail("Job", request.Job);
        writer.Detail("Time", $"{Wording.When(request.StartsAt)}, UK time");
        writer.Detail("Estimate", Wording.PriceRange(request.Low, request.High, request.VatIncluded));
        writer.Paragraph("Keep your reference to talk to us about this request.");
        writer.Paragraph($"{request.BusinessName}, {request.BusinessPhone}");
        return writer.Finish(to, $"Your visit request {request.Reference} is not confirmed yet");
    }

    /// <summary>N2: everything the electrician needs to answer the request.</summary>
    public static Email ForElectrician(VisitRequest request, EmailAddress to)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(to);
        string answerBy = Wording.When(request.AnswerBy);
        EmailWriter writer = new();
        writer.Paragraph($"A customer has asked for a visit. It is not confirmed yet. Answer by {answerBy}, UK time.");
        writer.Detail("Reference", request.Reference);
        writer.Detail("Time", $"{Wording.When(request.StartsAt)}, UK time");
        writer.Detail("Job", request.Job);
        writer.Detail("Estimate", Wording.PriceRange(request.Low, request.High, request.VatIncluded));
        writer.Detail("Name", request.Name.Value);
        writer.Detail("Phone", request.Phone.Value);
        writer.Detail("Address", string.Join('\n', request.Address));
        writer.Detail("Access notes", request.AccessNotes?.Value ?? "None");
        writer.Detail("Answer by", $"{answerBy}, UK time");
        return writer.Finish(to, $"New visit request {request.Reference}: answer by {answerBy}");
    }
}
