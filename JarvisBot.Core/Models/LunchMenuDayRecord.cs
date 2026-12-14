namespace JarvisBot.Core.Models
{
    public sealed class LunchMenuDayRecord
    {
        public DateOnly Date { get; set; }
        public bool OrdersAccepted { get; set; }
        public string ComplexesJson { get; set; } = "[]";
        public string ContentHash { get; set; } = string.Empty;
        public DateTime UpdatedAt { get; set; }
        public DateTime LastCheckedAt { get; set; }
    }
}
