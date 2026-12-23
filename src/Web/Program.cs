using Domain;
using Infrastructure;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Web;
using Web.Components;

WebApplicationBuilder builder = WebApplication.CreateBuilder(args);
// Docker Compose puts the generated connection string here. Elsewhere it is an ordinary setting.
builder.Configuration.AddKeyPerFile("/run/settings", optional: true);
builder.Services.AddDbContext<AppDbContext>(options => options.UseSqlServer(builder.Configuration.GetConnectionString("Bookings")));
// Form tokens must outlive a restart and work on every copy of the website. The name keeps the keys the same wherever it runs.
builder.Services.AddDataProtection().SetApplicationName("Bookings").PersistKeysToDbContext<AppDbContext>();
builder.Services.AddRazorComponents();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddOptions<HoldOptions>().BindConfiguration(HoldOptions.Section).ValidateDataAnnotations().ValidateOnStart();
builder.Services.AddOptions<BookingLimitOptions>().BindConfiguration(BookingLimitOptions.Section).ValidateDataAnnotations().ValidateOnStart();
builder.Services.AddSingleton<FormLimit>();
builder.Services.AddScoped<IDriveTimes, PostcodeDriveTimes>();
builder.Services.AddScoped<StoredPriceLists>();
builder.Services.AddScoped<QuoteEstimates>();
builder.Services.AddScoped<StoredDiary>();
builder.Services.AddScoped<QuoteTimes>();
builder.Services.AddScoped<StoredHolds>();
builder.Services.AddScoped<QuoteHolds>();
builder.Services.AddScoped<StoredBookings>();
builder.Services.AddScoped<QuoteBookings>();
builder.Services.AddScoped<StoredSenders>();
builder.Services.AddHostedService<SenderCleanup>();
builder.Services.AddOptions<EmailOptions>().BindConfiguration(EmailOptions.Section).ValidateDataAnnotations().ValidateOnStart();
builder.Services.AddSingleton(services => services.GetRequiredService<IOptions<EmailOptions>>().Value.ToSmtpSettings());
builder.Services.AddSingleton<IEmailSender, SmtpEmailSender>();
builder.Services.AddScoped<StoredMessages>();
builder.Services.AddHostedService<MessageSender>();
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme).AddCookie();
builder.Services.AddAuthorizationBuilder()
    .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());

WebApplication app = builder.Build();
if (args.Contains("migrate"))
{
    await using AsyncServiceScope scope = app.Services.CreateAsyncScope();
    AppDbContext database = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    await database.Database.MigrateAsync();
    if (args.Contains("example-data"))
    {
        await ExampleData.AddCaseStudiesAsync(database, app.Services.GetRequiredService<TimeProvider>(), CancellationToken.None);
        await ExampleData.AddPostcodesAsync(database, CancellationToken.None);
    }

    return;
}

app.UseSiteFiles();
app.UseNotFoundPage();
app.UseAuthentication();
app.UseAuthorization();
app.Use(QuoteStepGate.RefuseUntilSafeAsync);
app.UseAntiforgery();
app.MapRazorComponents<App>();
app.MapGet("/health", () => Results.Ok()).AllowAnonymous();
app.MapGet("/case-studies/{slug}/photos/{position:int}", CaseStudyPhotos.GetAsync).AllowAnonymous();
app.MapGet("/api/bookings/{id:guid}", (Guid id, ILogger<Program> logger) =>
{
    Log.BookingViewed(logger, id);
    return Results.NotFound();
});

await app.RunAsync();
