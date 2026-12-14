namespace JarvisBot.Engine.Lunch
{
    public sealed class CafeLunchSettings
    {
        public const string SectionName = "CafeLunch";

        public string CafeUrl { get; set; } = string.Empty;
        public string WeekMenuUrl { get; set; } = string.Empty;
        public string CartUrl { get; set; } = string.Empty;
        public string Login { get; set; } = string.Empty;
        public string Password { get; set; } = string.Empty;
    }
}
