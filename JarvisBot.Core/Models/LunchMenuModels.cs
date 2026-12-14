namespace JarvisBot.Core.Models
{
    public sealed class LunchMenuComplex
    {
        public int Number { get; init; }
        public string Title { get; init; } = string.Empty;
        public string OriginalPrice { get; init; } = string.Empty;
        public string DiscountPrice { get; init; } = string.Empty;
        public IReadOnlyList<string> Dishes { get; init; } = Array.Empty<string>();
    }

    public sealed class LunchMenuDay
    {
        public DateOnly Date { get; init; }
        public bool Found { get; init; }
        public bool OrdersAccepted { get; init; }
        public IReadOnlyList<DateOnly> AvailableDates { get; init; } = Array.Empty<DateOnly>();
        public IReadOnlyList<LunchMenuComplex> Complexes { get; init; } = Array.Empty<LunchMenuComplex>();
    }

    public sealed class LunchMenuWeek
    {
        public IReadOnlyList<DateOnly> AvailableDates { get; init; } = Array.Empty<DateOnly>();
        public IReadOnlyDictionary<DateOnly, LunchMenuDay> Days { get; init; } = new Dictionary<DateOnly, LunchMenuDay>();
    }

    public sealed class LunchOrderResult
    {
        public bool Success { get; init; }
        public DateOnly Date { get; init; }
        public int ComplexNumber { get; init; }
        public string ComplexTitle { get; init; } = string.Empty;
        public string OriginalPrice { get; init; } = string.Empty;
        public string DiscountPrice { get; init; } = string.Empty;
        public IReadOnlyList<string> Dishes { get; init; } = Array.Empty<string>();
        public string ErrorMessage { get; init; } = string.Empty;
    }
}
