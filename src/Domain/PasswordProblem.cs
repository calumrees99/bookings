namespace Domain;

/// <summary>Why <see cref="AccountPassword"/> refuses a password.</summary>
public enum PasswordProblem
{
    TooShort,
    TooLong,
    Common,
}
