namespace Domain;

/// <summary>An amount in whole pence, so rounding errors cannot build up.</summary>
public readonly record struct Money(long Pence)
{
    public static Money operator +(Money left, Money right) => Add(left, right);

    public static Money operator *(Money left, int right) => Multiply(left, right);

    public static Money Add(Money left, Money right) => new(checked(left.Pence + right.Pence));

    public static Money Multiply(Money left, int right) => new(checked(left.Pence * right));

    public static Money FromPounds(long pounds) => new(checked(pounds * 100));

    public static Money Max(Money left, Money right) => left.Pence >= right.Pence ? left : right;

    /// <summary>Multiplies, then drops any part of a penny.</summary>
    public Money MultiplyRoundingDown(decimal factor) => new((long)decimal.Floor(Pence * factor));

    /// <summary>Multiplies, then rounds any part of a penny up to a whole penny.</summary>
    public Money MultiplyRoundingUp(decimal factor) => new((long)decimal.Ceiling(Pence * factor));

    public Money RoundDownTo(Money step) => new((long)decimal.Floor((decimal)Pence / step.Pence) * step.Pence);

    public Money RoundUpTo(Money step) => new((long)decimal.Ceiling((decimal)Pence / step.Pence) * step.Pence);
}
