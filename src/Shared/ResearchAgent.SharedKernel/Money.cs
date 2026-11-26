using System.Globalization;

namespace ResearchAgent.SharedKernel;

/// <summary>An amount in US dollars, kept to six decimal places (a millionth of a dollar).</summary>
public readonly record struct Money : IComparable<Money>
{
    private const int Scale = 6;

    public Money(decimal usd) => Usd = decimal.Round(usd, Scale, MidpointRounding.AwayFromZero);

    public decimal Usd { get; }

    public static Money Zero => new(0m);
    public static Money FromUsd(decimal usd) => new(usd);

    public bool IsNegative => Usd < 0m;
    public bool IsPositive => Usd > 0m;

    public static Money operator +(Money a, Money b) => new(a.Usd + b.Usd);
    public static Money operator -(Money a, Money b) => new(a.Usd - b.Usd);
    public static Money operator *(Money a, decimal factor) => new(a.Usd * factor);
    public static Money operator /(Money a, int divisor) => new(decimal.Floor(a.Usd / divisor * 1_000_000m) / 1_000_000m);
    public static bool operator >(Money a, Money b) => a.Usd > b.Usd;
    public static bool operator <(Money a, Money b) => a.Usd < b.Usd;
    public static bool operator >=(Money a, Money b) => a.Usd >= b.Usd;
    public static bool operator <=(Money a, Money b) => a.Usd <= b.Usd;

    public static Money Max(Money a, Money b) => a >= b ? a : b;
    public static Money Min(Money a, Money b) => a <= b ? a : b;

    public int CompareTo(Money other) => Usd.CompareTo(other.Usd);

    public override string ToString() => "$" + Usd.ToString("0.000000", CultureInfo.InvariantCulture);
}
