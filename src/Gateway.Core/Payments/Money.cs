namespace Gateway.Core.Payments;

public sealed record Money
{
    public long MinorUnits { get; }
    public string Currency { get; }

    public Money(long minorUnits, string currency)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(minorUnits);

        if (currency is not { Length: 3 } || !currency.All(char.IsAsciiLetterUpper))
            throw new ArgumentException("Use a three-letter code such as USD.", nameof(currency));

        MinorUnits = minorUnits;
        Currency = currency;
    }
}