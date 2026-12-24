using Domain;
using Infrastructure;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Web;

/// <summary>
/// The create-account and replace-account commands, which make the one account that can sign in (issue 97). They are run
/// once by whoever hosts the product, through <c>docker compose run --rm migrate create-account</c>. Nothing is saved until a
/// code from the authenticator app is right, and no value typed or shown here reaches a log.
/// </summary>
public sealed class AccountCommand(
    AppDbContext database,
    StoredAccounts accounts,
    IAccountTerminal terminal,
    IPasswordHasher<EmailAddress> hasher,
    IDataProtectionProvider protection,
    TimeProvider time,
    ILogger<AccountCommand> logger)
{
    public const string Create = "create-account";

    public const string Replace = "replace-account";

    /// <summary>The data protection purpose that encrypts the authenticator key. Changing it would make saved keys unreadable.</summary>
    public const string KeyPurpose = "Bookings.Account.AuthenticatorKey";

    private const int Tries = 3;

    private const string AlreadyExists = "An account already exists, so nothing was changed. To replace it, run replace-account.";

    private const string NotSaved = "No account was saved.";

    /// <summary>The account command among the program's arguments, or null when there is none.</summary>
    public static string? Find(IEnumerable<string> args) => args.FirstOrDefault(arg => arg is Create or Replace);

    /// <summary>Returns the program's exit code: 0 once the account is saved, and 1 when nothing was changed.</summary>
    public async Task<int> RunAsync(string command, CancellationToken cancellationToken)
    {
        bool replacing = command == Replace;
        if (!replacing && await accounts.ExistsAsync(cancellationToken))
        {
            return Refuse();
        }

        if (replacing && !ConfirmReplace())
        {
            terminal.WriteLine("Nothing was changed.");
            return 1;
        }

        StoredAccount? account = await AskAsync(cancellationToken);
        if (account is null)
        {
            terminal.WriteLine(NotSaved);
            return 1;
        }

        if (replacing)
        {
            await accounts.ReplaceAsync(account, cancellationToken);
        }
        else if (!await accounts.AddAsync(account, cancellationToken))
        {
            return Refuse();
        }

        Log.AccountSaved(logger);
        terminal.WriteLine("The account is saved.");
        return 0;
    }

    private int Refuse()
    {
        Log.AccountExists(logger);
        terminal.WriteLine(AlreadyExists);
        return 1;
    }

    private bool ConfirmReplace()
    {
        terminal.Write("This replaces the account, with its password, authenticator key and recovery codes. Type replace to go on: ");
        return string.Equals(terminal.ReadLine()?.Trim(), "replace", StringComparison.Ordinal);
    }

    /// <summary>The account to save, or null when an answer was refused too often or input ran out.</summary>
    private async Task<StoredAccount?> AskAsync(CancellationToken cancellationToken)
    {
        if (Ask(AskEmail) is not { } email || Ask(AskPassword) is not { } password)
        {
            return null;
        }

        AuthenticatorKey key = AuthenticatorKey.New();
        IReadOnlyList<string> codes = RecoveryCodes.New();
        string issuer = await database.BusinessSettings.Select(settings => settings.BusinessName).FirstAsync(cancellationToken);
        Show(key, key.AddressFor(issuer, email.Value), codes);
        if (Ask(() => AskCode(key)) is null)
        {
            return null;
        }

        return new StoredAccount
        {
            Email = email.Value,
            PasswordHash = hasher.HashPassword(email, password),
            ProtectedAuthenticatorKey = protection.CreateProtector(KeyPurpose).Protect(key.Text),
            CreatedAt = time.GetUtcNow(),
            RecoveryCodes = [.. codes.Select(code => new StoredRecoveryCode { Hash = hasher.HashPassword(email, code) })],
        };
    }

    private static T? Ask<T>(Func<T?> attempt)
        where T : class
    {
        for (int tries = 0; tries < Tries; tries++)
        {
            if (attempt() is { } answer)
            {
                return answer;
            }
        }

        return null;
    }

    private EmailAddress? AskEmail()
    {
        terminal.Write("Email address: ");
        EmailAddress? email = EmailAddress.FromText(terminal.ReadLine());
        if (email is null)
        {
            terminal.WriteLine("That is not one email address.");
        }

        return email;
    }

    private string? AskPassword()
    {
        terminal.Write($"Password, of {AccountPassword.FewestCharacters} to {AccountPassword.MostCharacters} characters: ");
        string? password = terminal.ReadSecret();
        if (password is null)
        {
            return null;
        }

        if (AccountPassword.Check(password) is { } problem)
        {
            terminal.WriteLine(Reason(problem));
            return null;
        }

        terminal.Write("The same password again: ");
        if (!string.Equals(terminal.ReadSecret(), password, StringComparison.Ordinal))
        {
            terminal.WriteLine("The two passwords are different.");
            return null;
        }

        return password;
    }

    private void Show(AuthenticatorKey key, string address, IReadOnlyList<string> codes)
    {
        terminal.WriteLine("");
        terminal.WriteLine("Add the account to an authenticator app by typing in this key:");
        terminal.WriteLine(string.Join(' ', key.Text.Chunk(4).Select(letters => new string(letters))));
        terminal.WriteLine("Or open this address on the phone, or make a QR code of it:");
        terminal.WriteLine(address);
        terminal.WriteLine("");
        terminal.WriteLine($"Keep these {codes.Count} recovery codes somewhere safe, away from the phone. They are shown only once.");
        foreach (string code in codes)
        {
            terminal.WriteLine(code);
        }

        terminal.WriteLine("");
    }

    private string? AskCode(AuthenticatorKey key)
    {
        terminal.Write("The code the app shows now: ");
        string? code = terminal.ReadLine();
        if (AuthenticatorCode.Matches(key.Value, code, time.GetUtcNow()))
        {
            return code;
        }

        terminal.WriteLine("That code is not right. Check that the phone's clock is right, then try the newest code.");
        return null;
    }

    private static string Reason(PasswordProblem problem) => problem switch
    {
        PasswordProblem.TooShort => $"That password is shorter than {AccountPassword.FewestCharacters} characters.",
        PasswordProblem.TooLong => $"That password is longer than {AccountPassword.MostCharacters} characters.",
        PasswordProblem.Common => "That password is on a list of common passwords, which are the first ones guessed.",
    };
}
