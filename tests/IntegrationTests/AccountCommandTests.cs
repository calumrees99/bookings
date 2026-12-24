using Domain;
using Infrastructure;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Web;
using Xunit;
using static IntegrationTests.ScriptedTerminal;

namespace IntegrationTests;

/// <summary>The create-account and replace-account commands that make the one account (issue 97).</summary>
public sealed class AccountCommandTests(RunningApp app) : IAsyncLifetime
{
    private const string Email = "owner@example.com";

    // Passphrases with spaces, which are invented and are not secrets.
    private const string Passphrase = "plum kettle rainy harbour";
    private const string OtherPassphrase = "gravel lantern quiet otter";
    private const string AlreadyExists = "An account already exists, so nothing was changed. To replace it, run replace-account.";
    private const string NotSaved = "No account was saved.";

    private static readonly DateTimeOffset Now = new(2027, 1, 7, 10, 0, 15, TimeSpan.Zero);

    private readonly AppDbContext _database = app.OpenDatabase("AccountCommandTests");
    private readonly PasswordHasher<EmailAddress> _hasher = new();

    public async ValueTask InitializeAsync()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await _database.Database.MigrateAsync(cancellationToken);
        await _database.RecoveryCodes.ExecuteDeleteAsync(cancellationToken);
        await _database.Accounts.ExecuteDeleteAsync(cancellationToken);
    }

    public ValueTask DisposeAsync() => _database.DisposeAsync();

    // I97.2
    [Fact]
    public async Task CreateAccount_WithARightCode_SavesExactlyOneAccount_ThatCannotBeRead()
    {
        ScriptedTerminal terminal = Answers(Email, Passphrase, Passphrase, CodeAt(Now));
        await using WebApplicationFactory<Program> factory = CreateFactory(terminal);

        Assert.Equal(0, await RunAsync(factory, AccountCommand.Create));

        StoredAccount account = await _database.Accounts.Include(stored => stored.RecoveryCodes).SingleAsync(TestContext.Current.CancellationToken);
        Assert.Equal(StoredAccount.OnlyId, account.Id);
        Assert.Equal(Email, account.Email);
        Assert.Equal(Now, account.CreatedAt);
        Assert.Contains("The account is saved.", terminal.Output, StringComparison.Ordinal);
        Assert.Equal([Passphrase, Passphrase], terminal.Secrets);

        string[] typedOrShown = [Passphrase, terminal.Key.Text, .. terminal.RecoveryCodes];
        string[] stored = [account.PasswordHash, account.ProtectedAuthenticatorKey, .. account.RecoveryCodes.Select(code => code.Hash)];
        Assert.All(stored, column => Assert.DoesNotContain(typedOrShown, column.Contains));

        EmailAddress email = EmailAddress.FromText(Email)!;
        Assert.Equal(PasswordVerificationResult.Success, _hasher.VerifyHashedPassword(email, account.PasswordHash, Passphrase));
        Assert.Equal(RecoveryCodes.Count, terminal.RecoveryCodes.Count);
        Assert.Equal(RecoveryCodes.Count, account.RecoveryCodes.Count);
        Assert.All(terminal.RecoveryCodes, code => Assert.Single(
            account.RecoveryCodes, saved => _hasher.VerifyHashedPassword(email, saved.Hash, code) == PasswordVerificationResult.Success));
        IDataProtector protector = factory.Services.GetRequiredService<IDataProtectionProvider>().CreateProtector(AccountCommand.KeyPurpose);
        Assert.Equal(terminal.Key.Text, protector.Unprotect(account.ProtectedAuthenticatorKey));
    }

    // I97.2: the otpauth address carries the same key and the business name.
    [Fact]
    public async Task CreateAccount_ShowsTheOtpauthAddressOfTheKey()
    {
        ScriptedTerminal terminal = Answers(Email, Passphrase, Passphrase, CodeAt(Now));
        await using WebApplicationFactory<Program> factory = CreateFactory(terminal);

        await RunAsync(factory, AccountCommand.Create);

        Assert.Contains(terminal.Key.AddressFor("Example Electrical", Email) + "\n", terminal.Output, StringComparison.Ordinal);
    }

    // I97.3
    [Fact]
    public async Task CreateAccount_WithOnlyWrongCodes_SavesNothing()
    {
        ScriptedTerminal terminal = Answers(Email, Passphrase, Passphrase, CodeAt(Now.AddMinutes(-5)), Type("000000"), CodeAt(Now.AddMinutes(5)));
        await using WebApplicationFactory<Program> factory = CreateFactory(terminal);

        Assert.Equal(1, await RunAsync(factory, AccountCommand.Create));

        Assert.Contains("That code is not right.", terminal.Output, StringComparison.Ordinal);
        Assert.EndsWith(NotSaved + "\n", terminal.Output, StringComparison.Ordinal);
        await AssertNoAccountAsync();
    }

    // I97.3
    [Fact]
    public async Task CreateAccount_WithTwoDifferentPasswords_SavesNothing()
    {
        ScriptedTerminal terminal = Answers(Email, Passphrase, OtherPassphrase, Passphrase, OtherPassphrase, Passphrase, OtherPassphrase, CodeAt(Now));
        await using WebApplicationFactory<Program> factory = CreateFactory(terminal);

        Assert.Equal(1, await RunAsync(factory, AccountCommand.Create));

        Assert.Contains("The two passwords are different.", terminal.Output, StringComparison.Ordinal);
        Assert.DoesNotContain("authenticator app", terminal.Output, StringComparison.Ordinal);
        await AssertNoAccountAsync();
    }

    // I97.3: when the input ends early, as when the person presses Ctrl+D.
    [Fact]
    public async Task CreateAccount_StoppedBeforeTheCode_SavesNothing()
    {
        ScriptedTerminal terminal = Answers(Email, Passphrase, Passphrase);
        await using WebApplicationFactory<Program> factory = CreateFactory(terminal);

        Assert.Equal(1, await RunAsync(factory, AccountCommand.Create));

        await AssertNoAccountAsync();
    }

    // I97.3: a mistake is asked again, and the next right answer is enough.
    [Fact]
    public async Task CreateAccount_AfterAWrongEmailAndCode_SavesWithTheRightOnes()
    {
        ScriptedTerminal terminal = Answers("owner", Email, Passphrase, Passphrase, Type("000000"), CodeAt(Now.AddSeconds(30)));
        await using WebApplicationFactory<Program> factory = CreateFactory(terminal);

        Assert.Equal(0, await RunAsync(factory, AccountCommand.Create));

        Assert.Contains("That is not one email address.", terminal.Output, StringComparison.Ordinal);
        Assert.Equal(Email, (await _database.Accounts.SingleAsync(TestContext.Current.CancellationToken)).Email);
    }

    // I97.4
    [Fact]
    public async Task CreateAccount_WhenOneExists_ChangesNothing_AndSaysSo()
    {
        await using (WebApplicationFactory<Program> first = CreateFactory(Answers(Email, Passphrase, Passphrase, CodeAt(Now))))
        {
            await RunAsync(first, AccountCommand.Create);
        }

        StoredAccount before = await ReadAccountAsync();
        ScriptedTerminal terminal = Answers("other@example.com", OtherPassphrase, OtherPassphrase, CodeAt(Now));
        await using WebApplicationFactory<Program> second = CreateFactory(terminal);

        Assert.Equal(1, await RunAsync(second, AccountCommand.Create));

        Assert.Equal(AlreadyExists + "\n", terminal.Output);
        Assert.Empty(terminal.Lines);
        StoredAccount after = await ReadAccountAsync();
        Assert.Equivalent(Describe(before), Describe(after), strict: true);
    }

    // I97.4: two people saving at the same moment cannot make a second account.
    [Fact]
    public async Task Add_WhenOneWasSavedAMomentAgo_ReturnsFalse()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        StoredAccounts accounts = new(_database);
        Assert.True(await accounts.AddAsync(Account("first@example.com"), cancellationToken));

        await using AppDbContext other = app.OpenDatabase("AccountCommandTests");
        Assert.False(await new StoredAccounts(other).AddAsync(Account("second@example.com"), cancellationToken));

        Assert.Equal("first@example.com", (await other.Accounts.SingleAsync(cancellationToken)).Email);
    }

    // I97.5
    [Fact]
    public async Task Commands_WithKnownValues_LogNoneOfThem()
    {
        using LogRecorder logs = new();
        ScriptedTerminal create = Answers(Email, "Password1234", "tiny quokka", Passphrase, Passphrase, CodeAt(Now.AddMinutes(-5)), CodeAt(Now));
        ScriptedTerminal replace = Answers("replace", "new.owner@example.com", OtherPassphrase, OtherPassphrase, CodeAt(Now));
        await using (WebApplicationFactory<Program> factory = CreateFactory(create, logs))
        {
            await RunAsync(factory, AccountCommand.Create);
        }

        await using (WebApplicationFactory<Program> factory = CreateFactory(replace, logs))
        {
            await RunAsync(factory, AccountCommand.Replace);
        }

        string[] values =
        [
            .. create.Lines, .. create.Secrets, .. replace.Lines.Skip(1), .. replace.Secrets,
            create.Key.Text, replace.Key.Text, .. create.RecoveryCodes, .. replace.RecoveryCodes,
        ];
        Assert.Equal(3 + 4 + 2 + 2 + 2 + 20, values.Length);
        Assert.Contains(logs.Lines, line => line.Contains("Account saved", StringComparison.Ordinal));
        Assert.All(values, value => Assert.DoesNotContain(logs.Lines, line => line.Contains(value, StringComparison.OrdinalIgnoreCase)));
    }

    // I97.6
    [Theory]
    [InlineData("eleven char", "That password is shorter than 12 characters.")]
    [InlineData("Password1234", "That password is on a list of common passwords, which are the first ones guessed.")]
    public async Task CreateAccount_ARefusedPassword_IsRefusedWithTheReason_AndAskedAgain(string password, string reason)
    {
        Assert.Equal(11, "eleven char".Length);
        ScriptedTerminal terminal = Answers(Email, password, Passphrase, Passphrase, CodeAt(Now));
        await using WebApplicationFactory<Program> factory = CreateFactory(terminal);

        Assert.Equal(0, await RunAsync(factory, AccountCommand.Create));

        Assert.Contains(reason + "\n", terminal.Output, StringComparison.Ordinal);
        Assert.Equal([password, Passphrase, Passphrase], terminal.Secrets);
    }

    // I97.6
    [Fact]
    public async Task CreateAccount_ATooLongPassword_IsRefusedWithTheReason()
    {
        ScriptedTerminal terminal = Answers(Email, new string('k', 129));
        await using WebApplicationFactory<Program> factory = CreateFactory(terminal);

        Assert.Equal(1, await RunAsync(factory, AccountCommand.Create));

        Assert.Contains("That password is longer than 128 characters.\n", terminal.Output, StringComparison.Ordinal);
        await AssertNoAccountAsync();
    }

    [Fact]
    public async Task ReplaceAccount_AfterTypingReplace_SavesTheNewAccountInstead()
    {
        await using (WebApplicationFactory<Program> first = CreateFactory(Answers(Email, Passphrase, Passphrase, CodeAt(Now))))
        {
            await RunAsync(first, AccountCommand.Create);
        }

        ScriptedTerminal terminal = Answers(" replace ", "new.owner@example.com", OtherPassphrase, OtherPassphrase, CodeAt(Now));
        await using WebApplicationFactory<Program> second = CreateFactory(terminal);

        Assert.Equal(0, await RunAsync(second, AccountCommand.Replace));

        StoredAccount account = await _database.Accounts.Include(stored => stored.RecoveryCodes).SingleAsync(TestContext.Current.CancellationToken);
        Assert.Equal("new.owner@example.com", account.Email);
        Assert.Equal(
            PasswordVerificationResult.Success, _hasher.VerifyHashedPassword(EmailAddress.FromText(account.Email)!, account.PasswordHash, OtherPassphrase));
        Assert.Equal(RecoveryCodes.Count, await _database.RecoveryCodes.CountAsync(TestContext.Current.CancellationToken));
    }

    [Theory]
    [InlineData("yes")]
    [InlineData("Replace")]
    [InlineData(null)]
    public async Task ReplaceAccount_WithoutTypingReplace_ChangesNothing(string? confirmation)
    {
        await using (WebApplicationFactory<Program> first = CreateFactory(Answers(Email, Passphrase, Passphrase, CodeAt(Now))))
        {
            await RunAsync(first, AccountCommand.Create);
        }

        StoredAccount before = await ReadAccountAsync();
        ScriptedTerminal terminal = Answers(Type(confirmation), "other@example.com", OtherPassphrase, OtherPassphrase, CodeAt(Now));
        await using WebApplicationFactory<Program> second = CreateFactory(terminal);

        Assert.Equal(1, await RunAsync(second, AccountCommand.Replace));

        Assert.EndsWith("Nothing was changed.\n", terminal.Output, StringComparison.Ordinal);
        Assert.Equivalent(Describe(before), Describe(await ReadAccountAsync()), strict: true);
    }

    [Theory]
    [InlineData(new[] { "migrate", "example-data" }, null)]
    [InlineData(new[] { "create-account" }, AccountCommand.Create)]
    [InlineData(new[] { "migrate", "replace-account" }, AccountCommand.Replace)]
    public void Find_IsTheAccountCommandAmongTheArguments(string[] args, string? expected) =>
        Assert.Equal(expected, AccountCommand.Find(args));

    private static ScriptedTerminal Answers(params object?[] answers) =>
        new([.. answers.Select(answer => answer as Func<ScriptedTerminal, string?> ?? Type((string?)answer))]);

    private static async Task<int> RunAsync(WebApplicationFactory<Program> factory, string command)
    {
        await using AsyncServiceScope scope = factory.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<AccountCommand>().RunAsync(command, TestContext.Current.CancellationToken);
    }

    private static StoredAccount Account(string email) => new()
    {
        Email = email,
        PasswordHash = "not a real hash",
        ProtectedAuthenticatorKey = "not a real key",
        CreatedAt = Now,
    };

    private static object Describe(StoredAccount account) => new
    {
        account.Email,
        account.PasswordHash,
        account.ProtectedAuthenticatorKey,
        account.CreatedAt,
        Codes = account.RecoveryCodes.Select(code => code.Hash).Order(StringComparer.Ordinal).ToArray(),
    };

    private async Task<StoredAccount> ReadAccountAsync() =>
        await _database.Accounts.AsNoTracking().Include(stored => stored.RecoveryCodes).SingleAsync(TestContext.Current.CancellationToken);

    private async Task AssertNoAccountAsync()
    {
        Assert.Empty(await _database.Accounts.ToListAsync(TestContext.Current.CancellationToken));
        Assert.Empty(await _database.RecoveryCodes.ToListAsync(TestContext.Current.CancellationToken));
    }

    private WebApplicationFactory<Program> CreateFactory(ScriptedTerminal terminal, LogRecorder? logs = null) =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(host =>
        {
            host.UseSetting("ConnectionStrings:Bookings", _database.Database.GetConnectionString());
            host.ConfigureServices(services =>
            {
                services.AddSingleton<TimeProvider>(new FixedTime(Now));
                services.AddSingleton<IAccountTerminal>(terminal);
                if (logs is not null)
                {
                    services.AddLogging(logging => logging.AddProvider(logs));
                }
            });
        });
}
