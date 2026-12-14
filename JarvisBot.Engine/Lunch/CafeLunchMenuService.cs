using System.Globalization;
using System.Text.RegularExpressions;
using JarvisBot.Core.Interfaces;
using JarvisBot.Core.Models;
using JarvisBot.Engine.Playwright;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.Playwright;
using NLog;

namespace JarvisBot.Engine.Lunch
{
    public class CafeLunchMenuService
    {
        private static readonly TimeSpan CacheTtl = TimeSpan.FromMinutes(45);
        private static readonly ILogger Logger = LogManager.GetCurrentClassLogger();
        private readonly PlaywrightBrowser _browser;
        private readonly CafeLunchSettings _settings;
        private readonly IServiceScopeFactory _scopeFactory;
        private readonly INotificationService _notificationService;
        private readonly SemaphoreSlim _gate = new(1, 1);
        private LunchMenuWeek? _cachedWeek;
        private DateTime _cachedAt;

        public CafeLunchMenuService(
            PlaywrightBrowser browser,
            IOptions<CafeLunchSettings> options,
            IServiceScopeFactory scopeFactory,
            INotificationService notificationService)
        {
            _browser = browser;
            _settings = options.Value;
            _scopeFactory = scopeFactory;
            _notificationService = notificationService;
        }

        public static DateOnly GetLunchMenuDate(DateTime now)
        {
            var today = DateOnly.FromDateTime(now);

            return today.DayOfWeek switch
            {
                DayOfWeek.Friday => today.AddDays(3),
                DayOfWeek.Saturday => today.AddDays(2),
                DayOfWeek.Sunday => today.AddDays(1),
                _ => today.AddDays(1)
            };
        }

        public async Task<IReadOnlyList<DateOnly>> GetAvailableDatesAsync(CancellationToken cancellationToken = default)
        {
            var week = await GetWeekAsync(cancellationToken);
            return week.AvailableDates;
        }

        public async Task<LunchMenuDay> GetMenuAsync(DateOnly date, CancellationToken cancellationToken = default)
        {
            var week = await GetWeekAsync(cancellationToken);
            if (week.Days.TryGetValue(date, out var menu))
                return menu;

            return new LunchMenuDay
            {
                Date = date,
                Found = false,
                OrdersAccepted = false,
                AvailableDates = week.AvailableDates
            };
        }

        public async Task<LunchOrderResult> OrderComplexAsync(
            DateOnly date,
            int complexNumber,
            CancellationToken cancellationToken = default)
        {
            await _gate.WaitAsync(cancellationToken);
            try
            {
                var week = _cachedWeek != null && DateTime.Now - _cachedAt < CacheTtl
                    ? _cachedWeek
                    : await TryLoadWeekFromDbAsync(cancellationToken)
                        ?? await SyncWeekMenuCoreAsync(notifyOnChanges: false, cancellationToken);

                _cachedWeek = week;
                _cachedAt = DateTime.Now;

                if (!week.Days.TryGetValue(date, out var dayMenu) || !dayMenu.Found || !dayMenu.OrdersAccepted)
                {
                    return new LunchOrderResult
                    {
                        Success = false,
                        Date = date,
                        ComplexNumber = complexNumber,
                        ErrorMessage = "На выбранную дату заказы сейчас не принимаются."
                    };
                }

                var complex = dayMenu.Complexes.FirstOrDefault(item => item.Number == complexNumber);
                if (complex == null)
                {
                    return new LunchOrderResult
                    {
                        Success = false,
                        Date = date,
                        ComplexNumber = complexNumber,
                        ErrorMessage = $"Комплекс {complexNumber} не найден на {date:dd.MM.yyyy}."
                    };
                }

                Logger.Info("Ordering complex {Number} for {Date}", complexNumber, date.ToString("dd.MM.yyyy"));

                await using var context = await _browser.CreateContextAsync();
                var page = await context.NewPageAsync();
                page.Dialog += async (_, dialog) =>
                {
                    Logger.Info("Cafe dialog [{Type}]: {Message}", dialog.Type, dialog.Message);
                    await dialog.AcceptAsync();
                };
                await page.SetViewportSizeAsync(1900, 925);
                await LoginAsync(page);

                await page.GotoAsync(_settings.WeekMenuUrl, new PageGotoOptions
                {
                    WaitUntil = WaitUntilState.NetworkIdle,
                    Timeout = 60000
                });

                await OpenDayAsync(page, date);

                var cards = await page.QuerySelectorAllAsync(".menu-classic.bg-menu-1");
                if (complexNumber < 1 || complexNumber > cards.Count)
                {
                    return new LunchOrderResult
                    {
                        Success = false,
                        Date = date,
                        ComplexNumber = complexNumber,
                        ErrorMessage = $"Не удалось найти карточку комплекса {complexNumber} на сайте."
                    };
                }

                var card = cards[complexNumber - 1];
                var addButton = await card.QuerySelectorAsync(".add-to-cart-kompleks");
                if (addButton == null)
                {
                    return new LunchOrderResult
                    {
                        Success = false,
                        Date = date,
                        ComplexNumber = complexNumber,
                        ErrorMessage = $"Кнопка заказа для комплекса {complexNumber} не найдена."
                    };
                }

                await addButton.ClickAsync();
                await page.WaitForLoadStateAsync(LoadState.NetworkIdle);
                await page.WaitForTimeoutAsync(500);
                Logger.Info("Complex {Number} added to cart for {Date}", complexNumber, date.ToString("dd.MM.yyyy"));

                var cartLink = await page.QuerySelectorAsync("a[href*='cart']");
                var cartHref = cartLink == null ? null : await cartLink.GetAttributeAsync("href");
                var targetCartUrl = string.IsNullOrWhiteSpace(cartHref)
                    ? _settings.CartUrl
                    : new Uri(new Uri(_settings.CafeUrl), cartHref).ToString();

                Logger.Info("Navigating to cart: {Url}", targetCartUrl);
                await page.GotoAsync(targetCartUrl, new PageGotoOptions
                {
                    WaitUntil = WaitUntilState.NetworkIdle,
                    Timeout = 60000
                });
                Logger.Info("Cart page loaded: {Url}", page.Url);

                var submitButton = await page.WaitForSelectorAsync(".cart-send-a", new PageWaitForSelectorOptions
                {
                    Timeout = 15000,
                    State = WaitForSelectorState.Visible
                });

                if (submitButton == null)
                {
                    return new LunchOrderResult
                    {
                        Success = false,
                        Date = date,
                        ComplexNumber = complexNumber,
                        ErrorMessage = "Не удалось найти кнопку подтверждения заказа в корзине."
                    };
                }

                Logger.Info("Scrolling cart page and clicking submit order button (.cart-send-a)");
                await submitButton.ScrollIntoViewIfNeededAsync();
                await page.Mouse.WheelAsync(0, 150);
                await page.Mouse.WheelAsync(0, -100);
                await page.Mouse.WheelAsync(0, 150);
                await page.EvaluateAsync("() => { if (typeof is_bot !== 'undefined' && is_bot < 5) is_bot = 5; }");
                await page.WaitForTimeoutAsync(200);
                await submitButton.ClickAsync();

                try
                {
                    await page.WaitForURLAsync(
                        url => url.Contains("/user?orders", StringComparison.OrdinalIgnoreCase),
                        new PageWaitForURLOptions { Timeout = 20000 });
                }
                catch (TimeoutException)
                {
                    Logger.Error("Did not navigate to /user?orders after submit. Current URL: {Url}", page.Url);
                    try
                    {
                        var logsDir = Path.Combine(AppContext.BaseDirectory, "logs");
                        Directory.CreateDirectory(logsDir);
                        var screenshotPath = Path.Combine(logsDir, $"order-error-{DateTime.Now:yyyyMMdd-HHmmss}.png");
                        await page.ScreenshotAsync(new PageScreenshotOptions { Path = screenshotPath, FullPage = true });
                        Logger.Info("Saved order error screenshot: {Path}", screenshotPath);
                    }
                    catch (Exception screenshotEx)
                    {
                        Logger.Warn(screenshotEx, "Failed to save order error screenshot");
                    }

                    throw;
                }

                _cachedWeek = null;
                Logger.Info("Order confirmed for {Date}, complex {Number}, URL: {Url}", date.ToString("dd.MM.yyyy"), complexNumber, page.Url);

                return new LunchOrderResult
                {
                    Success = true,
                    Date = date,
                    ComplexNumber = complex.Number,
                    ComplexTitle = complex.Title,
                    OriginalPrice = complex.OriginalPrice,
                    DiscountPrice = complex.DiscountPrice,
                    Dishes = complex.Dishes
                };
            }
            finally
            {
                _gate.Release();
            }
        }

        public async Task<LunchMenuWeek> SyncWeekMenuAsync(
            bool notifyOnChanges = true,
            CancellationToken cancellationToken = default)
        {
            await _gate.WaitAsync(cancellationToken);
            try
            {
                return await SyncWeekMenuCoreAsync(notifyOnChanges, cancellationToken);
            }
            finally
            {
                _gate.Release();
            }
        }

        private async Task<LunchMenuWeek> GetWeekAsync(CancellationToken cancellationToken)
        {
            var dbWeek = await TryLoadWeekFromDbAsync(cancellationToken);
            if (dbWeek != null)
            {
                Logger.Info("Lunch week menu returned from database ({Count} dates)", dbWeek.AvailableDates.Count);
                return dbWeek;
            }

            await _gate.WaitAsync(cancellationToken);
            try
            {
                dbWeek = await TryLoadWeekFromDbAsync(cancellationToken);
                if (dbWeek != null)
                    return dbWeek;

                return await SyncWeekMenuCoreAsync(notifyOnChanges: false, cancellationToken);
            }
            finally
            {
                _gate.Release();
            }
        }

        private async Task<LunchMenuWeek?> TryLoadWeekFromDbAsync(CancellationToken cancellationToken)
        {
            var today = DateOnly.FromDateTime(DateTime.Today);
            using var scope = _scopeFactory.CreateScope();
            var repository = scope.ServiceProvider.GetRequiredService<ILunchMenuRepository>();
            var records = await repository.GetUpcomingDaysAsync(today, cancellationToken);
            if (records.Count == 0)
                return null;

            var availableDates = records
                .Where(r => r.OrdersAccepted)
                .Select(r => r.Date)
                .OrderBy(d => d)
                .ToList();

            var days = new Dictionary<DateOnly, LunchMenuDay>();
            foreach (var record in records)
            {
                days[record.Date] = new LunchMenuDay
                {
                    Date = record.Date,
                    Found = true,
                    OrdersAccepted = record.OrdersAccepted,
                    AvailableDates = availableDates,
                    Complexes = LunchMenuDiffHelper.DeserializeComplexes(record.ComplexesJson)
                };
            }

            return new LunchMenuWeek
            {
                AvailableDates = availableDates,
                Days = days
            };
        }

        private async Task<LunchMenuWeek> SyncWeekMenuCoreAsync(
            bool notifyOnChanges,
            CancellationToken cancellationToken)
        {
            var week = await ScrapeWeekAsync(cancellationToken);
            var nowUtc = DateTime.UtcNow;
            var nowLocal = DateTime.Now;
            var today = DateOnly.FromDateTime(nowLocal);

            string? notificationMessage = null;

            using (var scope = _scopeFactory.CreateScope())
            {
                var repository = scope.ServiceProvider.GetRequiredService<ILunchMenuRepository>();
                var hadAnyRecords = await repository.HasAnyAsync(cancellationToken);
                var existingRecords = await repository.GetUpcomingDaysAsync(today, cancellationToken);
                var existingByDate = existingRecords.ToDictionary(r => r.Date);

                var previousDays = existingRecords.ToDictionary(
                    r => r.Date,
                    r => new LunchMenuDay
                    {
                        Date = r.Date,
                        Found = true,
                        OrdersAccepted = r.OrdersAccepted,
                        Complexes = LunchMenuDiffHelper.DeserializeComplexes(r.ComplexesJson)
                    });

                var toUpsert = new List<LunchMenuDayRecord>();
                var unchangedDates = new List<DateOnly>();

                foreach (var (date, day) in week.Days)
                {
                    var hash = LunchMenuDiffHelper.ComputeDayHash(day);
                    if (existingByDate.TryGetValue(date, out var existing) &&
                        string.Equals(existing.ContentHash, hash, StringComparison.Ordinal))
                    {
                        unchangedDates.Add(date);
                    }
                    else
                    {
                        toUpsert.Add(new LunchMenuDayRecord
                        {
                            Date = date,
                            OrdersAccepted = day.OrdersAccepted,
                            ComplexesJson = LunchMenuDiffHelper.SerializeComplexes(day.Complexes),
                            ContentHash = hash,
                            UpdatedAt = nowUtc,
                            LastCheckedAt = nowUtc
                        });
                    }
                }

                foreach (var existing in existingRecords)
                {
                    if (!week.Days.ContainsKey(existing.Date) && existing.OrdersAccepted)
                    {
                        var closedDay = new LunchMenuDay
                        {
                            Date = existing.Date,
                            Found = false,
                            OrdersAccepted = false,
                            Complexes = Array.Empty<LunchMenuComplex>()
                        };

                        toUpsert.Add(new LunchMenuDayRecord
                        {
                            Date = existing.Date,
                            OrdersAccepted = false,
                            ComplexesJson = "[]",
                            ContentHash = LunchMenuDiffHelper.ComputeDayHash(closedDay),
                            UpdatedAt = nowUtc,
                            LastCheckedAt = nowUtc
                        });
                    }
                }

                await repository.UpsertDaysAsync(toUpsert, cancellationToken);
                await repository.UpdateLastCheckedAsync(unchangedDates, nowUtc, cancellationToken);

                Logger.Info("Lunch menu synced to DB: {Upserted} updated, {Unchanged} unchanged",
                    toUpsert.Count, unchangedDates.Count);

                if (notifyOnChanges && hadAnyRecords && toUpsert.Count > 0)
                {
                    notificationMessage = LunchMenuDiffHelper.BuildChangeNotification(
                        previousDays,
                        week.Days,
                        today,
                        nowLocal);
                }
            }

            _cachedWeek = week;
            _cachedAt = nowLocal;

            if (!string.IsNullOrWhiteSpace(notificationMessage))
            {
                try
                {
                    await _notificationService.NotifyAdminAsync(notificationMessage, cancellationToken);
                    Logger.Info("Sent lunch menu change notification to admin chat");
                }
                catch (Exception ex)
                {
                    Logger.Error(ex, "Failed to send lunch menu change notification");
                }
            }

            return week;
        }

        private async Task<LunchMenuWeek> ScrapeWeekAsync(CancellationToken cancellationToken)
        {
            Logger.Info("Opening cafe week menu");

            await using var context = await _browser.CreateContextAsync();
            var page = await context.NewPageAsync();
            await page.SetViewportSizeAsync(1900, 925);
            await LoginAsync(page);

            await page.GotoAsync(_settings.WeekMenuUrl, new PageGotoOptions
            {
                WaitUntil = WaitUntilState.NetworkIdle,
                Timeout = 60000
            });

            cancellationToken.ThrowIfCancellationRequested();

            var weekDates = await ReadWeekDatesAsync(page);
            var days = new Dictionary<DateOnly, LunchMenuDay>();
            var availableDates = new List<DateOnly>();

            foreach (var weekDate in weekDates)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var dayMenu = await ReadDayMenuAsync(page, weekDate);
                days[weekDate] = dayMenu;
                if (dayMenu.OrdersAccepted)
                    availableDates.Add(weekDate);
            }

            foreach (var date in days.Keys.ToList())
            {
                days[date] = new LunchMenuDay
                {
                    Date = days[date].Date,
                    Found = days[date].Found,
                    OrdersAccepted = days[date].OrdersAccepted,
                    AvailableDates = availableDates,
                    Complexes = days[date].Complexes
                };
            }

            Logger.Info("Cafe menu is available for {Dates}",
                availableDates.Count == 0
                    ? "none"
                    : string.Join(", ", availableDates.Select(item => item.ToString("dd.MM.yyyy"))));

            return new LunchMenuWeek
            {
                AvailableDates = availableDates,
                Days = days
            };
        }

        private static async Task<LunchMenuDay> ReadDayMenuAsync(IPage page, DateOnly date)
        {
            await OpenDayAsync(page, date);

            var cards = await page.QuerySelectorAllAsync(".menu-classic.bg-menu-1");
            var complexes = new List<LunchMenuComplex>();

            for (var index = 0; index < cards.Count; index++)
            {
                var card = cards[index];
                var titleElement = await card.QuerySelectorAsync(".title.h4");
                var title = Normalize(titleElement == null ? string.Empty : await titleElement.TextContentAsync());

                var dishes = new List<string>();
                var dishElements = await card.QuerySelectorAllAsync(".menu-item.h6");
                foreach (var dishElement in dishElements)
                {
                    var nameElement = await dishElement.QuerySelectorAsync("span");
                    var dish = Normalize(nameElement == null
                        ? await dishElement.TextContentAsync()
                        : await nameElement.TextContentAsync());
                    if (!string.IsNullOrWhiteSpace(dish))
                        dishes.Add(dish);
                }

                var (originalPrice, discountPrice) = await ReadComplexPriceAsync(card);

                complexes.Add(new LunchMenuComplex
                {
                    Number = index + 1,
                    Title = title,
                    OriginalPrice = originalPrice,
                    DiscountPrice = discountPrice,
                    Dishes = dishes
                });
            }

            var ordersAccepted = complexes.Any(complex => complex.Dishes.Count > 0);
            Logger.Info("Lunch menu for {Date}: {Count} complexes, orders accepted: {Accepted}",
                date.ToString("dd.MM.yyyy"), complexes.Count, ordersAccepted);

            return new LunchMenuDay
            {
                Date = date,
                Found = true,
                OrdersAccepted = ordersAccepted,
                Complexes = complexes
            };
        }

        private static async Task<List<DateOnly>> ReadWeekDatesAsync(IPage page)
        {
            var dates = new List<DateOnly>();
            var dayButtons = await page.QuerySelectorAllAsync(".col-md-2.week_days");

            foreach (var dayButton in dayButtons)
            {
                var dayText = await dayButton.InnerTextAsync() ?? string.Empty;
                var match = Regex.Match(dayText, @"\d{2}\.\d{2}\.\d{4}");
                if (!match.Success)
                    continue;

                if (DateOnly.TryParseExact(match.Value, "dd.MM.yyyy", CultureInfo.InvariantCulture, DateTimeStyles.None, out var dayDate) &&
                    !dates.Contains(dayDate))
                {
                    dates.Add(dayDate);
                }
            }

            return dates;
        }

        private static async Task OpenDayAsync(IPage page, DateOnly date)
        {
            var dayButtons = await page.QuerySelectorAllAsync(".col-md-2.week_days");
            foreach (var dayButton in dayButtons)
            {
                var dayText = await dayButton.InnerTextAsync() ?? string.Empty;
                var match = Regex.Match(dayText, @"\d{2}\.\d{2}\.\d{4}");
                if (!match.Success)
                    continue;

                if (!DateOnly.TryParseExact(match.Value, "dd.MM.yyyy", CultureInfo.InvariantCulture, DateTimeStyles.None, out var dayDate) ||
                    dayDate != date)
                {
                    continue;
                }

                var dayClass = await dayButton.GetAttributeAsync("class") ?? string.Empty;
                if (!dayClass.Contains("active", StringComparison.OrdinalIgnoreCase))
                {
                    await dayButton.ClickAsync();
                    await page.WaitForLoadStateAsync(LoadState.NetworkIdle);
                }

                try
                {
                    await page.WaitForSelectorAsync(".menu-classic.bg-menu-1", new PageWaitForSelectorOptions
                    {
                        Timeout = 8000,
                        State = WaitForSelectorState.Attached
                    });
                }
                catch (TimeoutException)
                {
                    Logger.Info("No menu cards for {Date}", date.ToString("dd.MM.yyyy"));
                }

                await page.WaitForTimeoutAsync(300);
                return;
            }
        }

        private async Task LoginAsync(IPage page)
        {
            if (string.IsNullOrWhiteSpace(_settings.Login) || string.IsNullOrWhiteSpace(_settings.Password))
            {
                throw new InvalidOperationException(
                    "Не заданы телефон или пароль кафе в настройке CafeLunch (appsettings).");
            }

            await page.GotoAsync(_settings.CafeUrl, new PageGotoOptions
            {
                WaitUntil = WaitUntilState.NetworkIdle,
                Timeout = 60000
            });

            await page.ClickAsync("[title='Авторизация']");
            await page.FillAsync("#client_phone", _settings.Login);
            await page.FillAsync("#client_pass", _settings.Password);
            await page.ClickAsync("#cart-login-btn");
            await page.WaitForLoadStateAsync(LoadState.NetworkIdle);
            Logger.Info("Cafe login completed");
        }

        private static async Task<(string OriginalPrice, string DiscountPrice)> ReadComplexPriceAsync(IElementHandle card)
        {
            var priceElement = await card.QuerySelectorAsync(".text-center .h6");
            if (priceElement == null)
                return (string.Empty, string.Empty);

            var strikeElement = await priceElement.QuerySelectorAsync("s");
            var originalPrice = strikeElement == null
                ? string.Empty
                : Normalize(await strikeElement.TextContentAsync());

            var fullPrice = Normalize(await priceElement.InnerTextAsync());
            if (fullPrice.StartsWith("Итого:", StringComparison.OrdinalIgnoreCase))
                fullPrice = fullPrice["Итого:".Length..].Trim();

            if (string.IsNullOrWhiteSpace(originalPrice))
                return (fullPrice, fullPrice);

            var discountPrice = fullPrice;
            if (discountPrice.StartsWith(originalPrice, StringComparison.OrdinalIgnoreCase))
                discountPrice = discountPrice[originalPrice.Length..].Trim();

            if (string.IsNullOrWhiteSpace(discountPrice))
                discountPrice = originalPrice;

            return (originalPrice, discountPrice);
        }

        private static string Normalize(string? value)
        {
            return string.Join(" ", (value ?? string.Empty).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        }
    }
}
