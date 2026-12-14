using System.Globalization;
using System.Net;
using System.Text;
using JarvisBot.Core.Models;

namespace JarvisBot.Engine.Lunch
{
    public static class LunchMenuMessageFormatter
    {
        private static readonly CultureInfo RussianCulture = CultureInfo.GetCultureInfo("ru-RU");

        public static string Format(LunchMenuDay menu)
        {
            var dayName = menu.Date.ToString("dddd", RussianCulture);
            var header = $"Меню на {dayName}, {menu.Date:dd.MM.yyyy}";

            if (!menu.Found)
                return $"{header}\n\nМеню на эту дату сейчас на сайте нет.";

            if (!menu.OrdersAccepted || menu.Complexes.Count == 0)
                return $"{header}\n\nНа эту дату заказы не принимаются.";

            var builder = new StringBuilder();
            builder.AppendLine(header);

            foreach (var complex in menu.Complexes)
            {
                builder.AppendLine();
                var title = string.IsNullOrWhiteSpace(complex.Title)
                    ? $"Комплекс {complex.Number}"
                    : complex.Title;

                builder.AppendLine($"{complex.Number}. {Escape(title)}{FormatPrice(complex)}");

                foreach (var dish in complex.Dishes)
                    builder.AppendLine($"• {Escape(dish)}");
            }

            return builder.ToString().TrimEnd();
        }

        public static string FormatDateButton(DateOnly date, int? orderedComplexNumber = null)
        {
            var dayName = date.ToString("ddd", RussianCulture);
            if (!string.IsNullOrWhiteSpace(dayName))
                dayName = char.ToUpper(dayName[0], RussianCulture) + dayName[1..].TrimEnd('.');

            var baseLabel = $"{dayName} {date:dd.MM}";
            if (!orderedComplexNumber.HasValue)
                return baseLabel;

            return orderedComplexNumber.Value > 0
                ? $"✅ {baseLabel} · к.{orderedComplexNumber.Value}"
                : $"✅ {baseLabel}";
        }

        public static string FormatOrderConfirmation(
            LunchMenuDay menu,
            LunchMenuComplex complex,
            int? existingComplexNumber = null)
        {
            var dayName = menu.Date.ToString("dddd", RussianCulture);
            var title = string.IsNullOrWhiteSpace(complex.Title)
                ? $"Комплекс {complex.Number}"
                : complex.Title;

            var builder = new StringBuilder();
            builder.AppendLine($"Подтвердить заказ на {dayName}, {menu.Date:dd.MM.yyyy}?");
            builder.AppendLine();
            builder.AppendLine($"{complex.Number}. {Escape(title)}{FormatPrice(complex)}");

            foreach (var dish in complex.Dishes)
                builder.AppendLine($"• {Escape(dish)}");

            if (existingComplexNumber.HasValue)
            {
                builder.AppendLine();
                builder.AppendLine(existingComplexNumber.Value > 0
                    ? $"На эту дату уже заказан комплекс {existingComplexNumber.Value}. Оформить ещё один?"
                    : "На эту дату уже есть заказ. Оформить ещё один?");
            }

            return builder.ToString().TrimEnd();
        }

        public static string FormatOrderSuccess(LunchOrderResult result, bool taskCreated)
        {
            var dayName = result.Date.ToString("dddd", RussianCulture);
            var title = string.IsNullOrWhiteSpace(result.ComplexTitle)
                ? $"Комплекс {result.ComplexNumber}"
                : result.ComplexTitle;

            var complex = new LunchMenuComplex
            {
                Number = result.ComplexNumber,
                Title = title,
                OriginalPrice = result.OriginalPrice,
                DiscountPrice = result.DiscountPrice,
                Dishes = result.Dishes
            };

            var builder = new StringBuilder();
            builder.AppendLine($"✅ Заказ оформлен на {dayName}, {result.Date:dd.MM.yyyy}");
            builder.AppendLine();
            builder.AppendLine($"{result.ComplexNumber}. {Escape(title)}{FormatPrice(complex)}");

            foreach (var dish in result.Dishes)
                builder.AppendLine($"• {Escape(dish)}");

            builder.AppendLine();
            if (taskCreated)
                builder.AppendLine("Задача «Заказ обеда» добавлена в календарь.");
            else
                builder.AppendLine("Заказ на сайте оформлен, но задачу в DeskAssistant добавить не удалось.");

            return builder.ToString().TrimEnd();
        }

        private static string FormatPrice(LunchMenuComplex complex)
        {
            if (!string.IsNullOrWhiteSpace(complex.OriginalPrice) &&
                !string.IsNullOrWhiteSpace(complex.DiscountPrice) &&
                !string.Equals(complex.OriginalPrice, complex.DiscountPrice, StringComparison.OrdinalIgnoreCase))
            {
                return $" (<s>{Escape(complex.OriginalPrice)}</s> {Escape(complex.DiscountPrice)})";
            }

            var price = !string.IsNullOrWhiteSpace(complex.DiscountPrice)
                ? complex.DiscountPrice
                : complex.OriginalPrice;

            return string.IsNullOrWhiteSpace(price) ? string.Empty : $" ({Escape(price)})";
        }

        private static string Escape(string value)
        {
            return WebUtility.HtmlEncode(value);
        }
    }
}
