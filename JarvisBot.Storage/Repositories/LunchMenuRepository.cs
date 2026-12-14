using JarvisBot.Core.Interfaces;
using JarvisBot.Core.Models;
using JarvisBot.Storage.DataBase;
using Microsoft.EntityFrameworkCore;

namespace JarvisBot.Storage.Repositories
{
    public sealed class LunchMenuRepository : ILunchMenuRepository
    {
        private readonly JarvisBotDbContext _dbContext;

        public LunchMenuRepository(JarvisBotDbContext dbContext)
        {
            _dbContext = dbContext;
        }

        public async Task<bool> HasAnyAsync(CancellationToken cancellationToken = default)
        {
            return await _dbContext.LunchMenuDays
                .AsNoTracking()
                .AnyAsync(cancellationToken);
        }

        public async Task<IReadOnlyList<LunchMenuDayRecord>> GetUpcomingDaysAsync(
            DateOnly fromDate,
            CancellationToken cancellationToken = default)
        {
            return await _dbContext.LunchMenuDays
                .AsNoTracking()
                .Where(x => x.Date >= fromDate)
                .OrderBy(x => x.Date)
                .ToListAsync(cancellationToken);
        }

        public async Task<LunchMenuDayRecord?> GetDayAsync(
            DateOnly date,
            CancellationToken cancellationToken = default)
        {
            return await _dbContext.LunchMenuDays
                .AsNoTracking()
                .FirstOrDefaultAsync(x => x.Date == date, cancellationToken);
        }

        public async Task UpsertDaysAsync(
            IEnumerable<LunchMenuDayRecord> records,
            CancellationToken cancellationToken = default)
        {
            var list = records.ToList();
            if (list.Count == 0)
                return;

            var dates = list.Select(x => x.Date).ToList();
            var existing = await _dbContext.LunchMenuDays
                .Where(x => dates.Contains(x.Date))
                .ToDictionaryAsync(x => x.Date, cancellationToken);

            foreach (var record in list)
            {
                if (existing.TryGetValue(record.Date, out var entity))
                {
                    entity.OrdersAccepted = record.OrdersAccepted;
                    entity.ComplexesJson = record.ComplexesJson;
                    entity.ContentHash = record.ContentHash;
                    entity.UpdatedAt = record.UpdatedAt;
                    entity.LastCheckedAt = record.LastCheckedAt;
                }
                else
                {
                    _dbContext.LunchMenuDays.Add(record);
                }
            }

            await _dbContext.SaveChangesAsync(cancellationToken);
        }

        public async Task UpdateLastCheckedAsync(
            IEnumerable<DateOnly> dates,
            DateTime checkedAtUtc,
            CancellationToken cancellationToken = default)
        {
            var dateList = dates.Distinct().ToList();
            if (dateList.Count == 0)
                return;

            var existing = await _dbContext.LunchMenuDays
                .Where(x => dateList.Contains(x.Date))
                .ToListAsync(cancellationToken);

            foreach (var entity in existing)
            {
                entity.LastCheckedAt = checkedAtUtc;
            }

            if (existing.Count > 0)
            {
                await _dbContext.SaveChangesAsync(cancellationToken);
            }
        }
    }
}
