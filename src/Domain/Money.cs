namespace Domain;

/// <summary>An amount in whole pence, so rounding errors cannot build up.</summary>
public readonly record struct Money(long Pence)
{
    public static Money operator +(Money left, Money right) => Add(left, right);

    public static Money Add(Money left, Money right) => new(checked(left.Pence + right.Pence));
}
