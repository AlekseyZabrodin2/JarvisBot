using Microsoft.Extensions.Hosting;
using NLog;

namespace JarvisBot.Engine.Lunch
{
    public sealed class LunchMenuBackgroundService : BackgroundService
    {
        private static readonly ILogger Logger = LogManager.GetCurrentClassLogger();
        private static readonly TimeOnly[] WeekdaySyncTimes =
        {
            new(8, 0),
            new(13, 0)
        };

        private readonly CafeLunchMenuService _menuService;

        public LunchMenuBackgroundService(CafeLunchMenuService menuService)
        {
            _menuService = menuService;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            Logger.Info("LunchMenuBackgroundService started");

            try
            {
                await Task.Delay(TimeSpan.FromSeconds(15), stoppingToken);
                await RunSyncSafeAsync(stoppingToken);

                while (!stoppingToken.IsCancellationRequested)
                {
                    var now = DateTime.Now;
                    var nextRun = GetNextRunTime(now);
                    var delay = nextRun - now;
                    if (delay < TimeSpan.FromSeconds(1))
                        delay = TimeSpan.FromSeconds(1);

                    Logger.Info("Next lunch menu sync scheduled for {NextRun}", nextRun.ToString("dd.MM.yyyy HH:mm"));
                    await Task.Delay(delay, stoppingToken);

                    await RunSyncSafeAsync(stoppingToken);
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                Logger.Info("LunchMenuBackgroundService stopped");
            }
        }

        private async Task RunSyncSafeAsync(CancellationToken cancellationToken)
        {
            try
            {
                await _menuService.SyncWeekMenuAsync(notifyOnChanges: true, cancellationToken);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                Logger.Error(ex, "Background lunch menu sync failed");
            }
        }

        private static DateTime GetNextRunTime(DateTime now)
        {
            for (var dayOffset = 0; dayOffset <= 7; dayOffset++)
            {
                var date = DateOnly.FromDateTime(now.Date.AddDays(dayOffset));
                if (date.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday)
                    continue;

                foreach (var time in WeekdaySyncTimes)
                {
                    var candidate = date.ToDateTime(time);
                    if (candidate > now)
                        return candidate;
                }
            }

            return now.AddHours(6);
        }
    }
}
