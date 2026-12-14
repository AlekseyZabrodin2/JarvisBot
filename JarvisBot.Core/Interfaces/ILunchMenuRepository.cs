using JarvisBot.Core.Models;

namespace JarvisBot.Core.Interfaces
{
    public interface ILunchMenuRepository
    {
        Task<bool> HasAnyAsync(CancellationToken cancellationToken = default);
        Task<IReadOnlyList<LunchMenuDayRecord>> GetUpcomingDaysAsync(DateOnly fromDate, CancellationToken cancellationToken = default);
        Task<LunchMenuDayRecord?> GetDayAsync(DateOnly date, CancellationToken cancellationToken = default);
        Task UpsertDaysAsync(IEnumerable<LunchMenuDayRecord> records, CancellationToken cancellationToken = default);
        Task UpdateLastCheckedAsync(IEnumerable<DateOnly> dates, DateTime checkedAtUtc, CancellationToken cancellationToken = default);
    }
}
