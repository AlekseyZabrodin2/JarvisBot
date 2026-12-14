using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using JarvisBot.Core.Models;

namespace JarvisBot.Engine.Lunch
{
    public static class LunchMenuDiffHelper
    {
        private static readonly CultureInfo RussianCulture = new("ru-RU");
        private static readonly JsonSerializerOptions JsonOptions = new()
        {
            PropertyNameCaseInsensitive = true
        };

        public static string SerializeComplexes(IReadOnlyList<LunchMenuComplex> complexes)
        {
            return JsonSerializer.Serialize(complexes, JsonOptions);
        }

        public static IReadOnlyList<LunchMenuComplex> DeserializeComplexes(string json)
        {
            if (string.IsNullOrWhiteSpace(json))
                return Array.Empty<LunchMenuComplex>();

            return JsonSerializer.Deserialize<List<LunchMenuComplex>>(json, JsonOptions)
                ?? new List<LunchMenuComplex>();
        }

        public static string ComputeDayHash(LunchMenuDay day)
        {
            var sb = new StringBuilder();
            sb.Append(day.OrdersAccepted ? "1" : "0").Append('\n');

            foreach (var complex in day.Complexes.OrderBy(c => c.Number))
            {
                sb.Append(complex.Number).Append('|')
                  .Append(NormalizeForCompare(complex.Title)).Append('|')
                  .Append(NormalizeForCompare(complex.OriginalPrice)).Append('|')
                  .Append(NormalizeForCompare(complex.DiscountPrice)).Append('\n');

                foreach (var dish in complex.Dishes)
                {
                    sb.Append("  - ").Append(NormalizeForCompare(dish)).Append('\n');
                }
            }

            var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(sb.ToString()));
            return Convert.ToHexString(bytes);
        }

        public static string? BuildChangeNotification(
            IReadOnlyDictionary<DateOnly, LunchMenuDay> previousDays,
            IReadOnlyDictionary<DateOnly, LunchMenuDay> currentDays,
            DateOnly today,
            DateTime updatedAtLocal)
        {
            var addedDates = new List<DateOnly>();
            var closedDates = new List<DateOnly>();
            var changedDayBlocks = new List<string>();

            var allDates = previousDays.Keys
                .Union(currentDays.Keys)
                .Where(d => d >= today)
                .OrderBy(d => d)
                .ToList();

            foreach (var date in allDates)
            {
                previousDays.TryGetValue(date, out var prev);
                currentDays.TryGetValue(date, out var curr);

                var prevOpen = prev != null && prev.OrdersAccepted;
                var currOpen = curr != null && curr.OrdersAccepted;

                if (!prevOpen && currOpen)
                {
                    addedDates.Add(date);
                    continue;
                }

                if (prevOpen && !currOpen)
                {
                    closedDates.Add(date);
                    continue;
                }

                if (prevOpen && currOpen && prev != null && curr != null)
                {
                    var prevHash = ComputeDayHash(prev);
                    var currHash = ComputeDayHash(curr);
                    if (!string.Equals(prevHash, currHash, StringComparison.Ordinal))
                    {
                        var dayDiff = BuildDayDiff(date, prev, curr);
                        if (!string.IsNullOrWhiteSpace(dayDiff))
                            changedDayBlocks.Add(dayDiff);
                    }
                }
            }

            if (addedDates.Count == 0 && closedDates.Count == 0 && changedDayBlocks.Count == 0)
                return null;

            var sb = new StringBuilder();
            sb.AppendLine($"🍽 Меню кафе «Балук» обновилось ({updatedAtLocal:dd.MM HH:mm})");

            if (addedDates.Count > 0)
            {
                sb.AppendLine();
                sb.Append("➕ Появилось меню на: ");
                sb.AppendLine(string.Join(", ", addedDates.Select(FormatShortDate)));
            }

            if (closedDates.Count > 0)
            {
                sb.AppendLine();
                sb.Append("➖ Закрыт приём заказов на: ");
                sb.AppendLine(string.Join(", ", closedDates.Select(FormatShortDate)));
            }

            foreach (var block in changedDayBlocks)
            {
                sb.AppendLine();
                sb.AppendLine(block);
            }

            var message = sb.ToString().TrimEnd();
            if (message.Length > 3900)
            {
                message = message[..3880].TrimEnd() + "\n… (сообщение сокращено)";
            }

            return message;
        }

        private static string BuildDayDiff(DateOnly date, LunchMenuDay prev, LunchMenuDay curr)
        {
            var prevMap = prev.Complexes.ToDictionary(c => c.Number);
            var currMap = curr.Complexes.ToDictionary(c => c.Number);
            var numbers = prevMap.Keys.Union(currMap.Keys).OrderBy(n => n).ToList();

            var lines = new List<string> { $"📅 {FormatShortDate(date)}:" };

            foreach (var number in numbers)
            {
                var hasPrev = prevMap.TryGetValue(number, out var prevComplex);
                var hasCurr = currMap.TryGetValue(number, out var currComplex);

                if (!hasPrev && hasCurr && currComplex != null)
                {
                    lines.Add($"• Комплекс {number}: добавлен ({FormatPriceSummary(currComplex)})");
                    continue;
                }

                if (hasPrev && !hasCurr)
                {
                    lines.Add($"• Комплекс {number}: удалён");
                    continue;
                }

                if (prevComplex == null || currComplex == null)
                    continue;

                var details = new List<string>();

                if (!EqualsNormalized(prevComplex.Title, currComplex.Title))
                {
                    details.Add($"название «{CleanDisplay(prevComplex.Title)}» → «{CleanDisplay(currComplex.Title)}»");
                }

                if (!EqualsNormalized(prevComplex.OriginalPrice, currComplex.OriginalPrice) ||
                    !EqualsNormalized(prevComplex.DiscountPrice, currComplex.DiscountPrice))
                {
                    details.Add($"цена {FormatPriceSummary(prevComplex)} → {FormatPriceSummary(currComplex)}");
                }

                var prevDishesNorm = prevComplex.Dishes.Select(NormalizeForCompare).ToList();
                var currDishesNorm = currComplex.Dishes.Select(NormalizeForCompare).ToList();

                if (!prevDishesNorm.SequenceEqual(currDishesNorm))
                {
                    var prevCounts = CountItems(prevDishesNorm);
                    var currCounts = CountItems(currDishesNorm);

                    if (DictionariesEqual(prevCounts, currCounts))
                    {
                        details.Add("изменился порядок блюд");
                    }
                    else
                    {
                        var removed = FindRemoved(prevComplex.Dishes, currDishesNorm);
                        var added = FindRemoved(currComplex.Dishes, prevDishesNorm);

                        if (removed.Count > 0)
                            details.Add("убрано: " + string.Join("; ", removed.Select(CleanDisplay)));
                        if (added.Count > 0)
                            details.Add("добавлено: " + string.Join("; ", added.Select(CleanDisplay)));
                    }
                }

                if (details.Count > 0)
                {
                    lines.Add($"• Комплекс {number}: {string.Join(", ", details)}");
                }
            }

            return lines.Count > 1 ? string.Join("\n", lines) : string.Empty;
        }

        private static List<string> FindRemoved(IReadOnlyList<string> source, List<string> otherNormalized)
        {
            var remaining = CountItems(otherNormalized);
            var removed = new List<string>();

            foreach (var item in source)
            {
                var key = NormalizeForCompare(item);
                if (remaining.TryGetValue(key, out var count) && count > 0)
                {
                    remaining[key] = count - 1;
                }
                else
                {
                    removed.Add(item);
                }
            }

            return removed;
        }

        private static Dictionary<string, int> CountItems(IEnumerable<string> items)
        {
            var dict = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (var item in items)
            {
                dict[item] = dict.TryGetValue(item, out var count) ? count + 1 : 1;
            }
            return dict;
        }

        private static bool DictionariesEqual(Dictionary<string, int> a, Dictionary<string, int> b)
        {
            if (a.Count != b.Count)
                return false;

            foreach (var pair in a)
            {
                if (!b.TryGetValue(pair.Key, out var value) || value != pair.Value)
                    return false;
            }

            return true;
        }

        private static string FormatPriceSummary(LunchMenuComplex complex)
        {
            var orig = CleanDisplay(complex.OriginalPrice);
            var disc = CleanDisplay(complex.DiscountPrice);

            if (!string.IsNullOrWhiteSpace(orig) && !string.IsNullOrWhiteSpace(disc) &&
                !EqualsNormalized(orig, disc))
            {
                return $"{orig} / {disc}";
            }

            return !string.IsNullOrWhiteSpace(disc) ? disc : orig;
        }

        private static string FormatShortDate(DateOnly date)
        {
            var day = RussianCulture.DateTimeFormat.GetAbbreviatedDayName(date.DayOfWeek);
            day = char.ToUpper(day[0], RussianCulture) + day[1..];
            return $"{day} {date:dd.MM}";
        }

        private static bool EqualsNormalized(string a, string b)
        {
            return string.Equals(NormalizeForCompare(a), NormalizeForCompare(b), StringComparison.Ordinal);
        }

        private static string NormalizeForCompare(string? value)
        {
            return CleanDisplay(value).ToLowerInvariant();
        }

        private static string CleanDisplay(string? value)
        {
            if (string.IsNullOrWhiteSpace(value))
                return string.Empty;

            return Regex.Replace(value.Replace('\u00A0', ' '), @"\s+", " ").Trim();
        }
    }
}
