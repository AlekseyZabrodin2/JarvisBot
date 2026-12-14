using JarvisBot.Core.Models;
using JarvisBot.Engine.Lunch;
using System;
using System.Collections.Generic;
using System.Linq;
using Telegram.Bot.Types.ReplyMarkups;

namespace JarvisBot.KeyboardButtons
{
    public class JarvisKeyboardButtons
    {
        public const string LunchMenuCallbackPrefix = "lunchmenu:";
        public const string LunchPickComplexCallbackPrefix = "lunchpick:";
        public const string LunchConfirmOrderCallbackPrefix = "lunchorder:";


        public ReplyMarkup GetMenuButtons()
        {
            ReplyKeyboardMarkup replyKeyboard = new(new[]
                {
                    new KeyboardButton[] { "☂️ Погода", "💰 Курсы валют" },
                    new KeyboardButton[] { "😎 Ассистент" }
                })
            {
                ResizeKeyboard = true
            };
            return replyKeyboard;
        }

        public ReplyMarkup GetAdminMenuButtons()
        {
            ReplyKeyboardMarkup replyKeyboard = new(new[]
                {
                    new KeyboardButton[] { "☂️ Погода", "💰 Курсы валют" },
                    new KeyboardButton[] { "😎 Ассистент", "🙋‍♂️ Help" }
                })
            {
                ResizeKeyboard = true
            };
            return replyKeyboard;
        }

        public ReplyMarkup GetTasksMenuButtons()
        {
            ReplyKeyboardMarkup replyKeyboard = new(new[]
                {
                    new KeyboardButton[] { "📋 Задачи дня", "📋 Мониторинги" },
                    new KeyboardButton[] { "🍔 Меню - Балука", "⬅️ Back" }
                })
            {
                ResizeKeyboard = true
            };
            return replyKeyboard;
        }

        public ReplyMarkup GetMonitoringMenuButtons()
        {
            ReplyKeyboardMarkup replyKeyboard = new(new[]
                {
                    new KeyboardButton[] { "➕ Добавить мониторинг", "⏯️ Остановить мониторинг" },
                    new KeyboardButton[] { "⏩ Запустить мониторинг", "➖ Удалить мониторинг" },
                    new KeyboardButton[] { "⬅️ Back" }
                })
            {
                ResizeKeyboard = true
            };
            return replyKeyboard;
        }

        public ReplyMarkup GetHelpButtons()
        {
            ReplyKeyboardMarkup replyKeyboard = new(new[]
                {
                    new KeyboardButton[] { "🙋‍♂️ Help" }
                })
            {
                ResizeKeyboard = true
            };
            return replyKeyboard;
        }

        public ReplyMarkup GetBackButtons()
        {
            ReplyKeyboardMarkup replyKeyboard = new(new[]
                {
                    new KeyboardButton[] { "⬅️ Back" }
                })
            {
                ResizeKeyboard = true
            };
            return replyKeyboard;
        }

        public ReplyMarkup GetMoneyButtons()
        {
            ReplyKeyboardMarkup replyKeyboard = new(new[]
                {
                    new KeyboardButton[] { "💵 USD", "💷 RUB" },
                    new KeyboardButton[] { "💶 EUR", "Auto 🔄️" },
                    new KeyboardButton[] {  "⬅️ Back" },
                })
            {
                ResizeKeyboard = true
            };
            return replyKeyboard;
        }

        public ReplyMarkup GetAutoRateButtons()
        {
            ReplyKeyboardMarkup replyKeyboard = new(new[]
                {
                    new KeyboardButton[] { "Auto 💵 💷 💶", "Stop 🔄️" },
                    new KeyboardButton[] {  "⬅️ Back" },
                })
            {
                ResizeKeyboard = true
            };
            return replyKeyboard;
        }

        public ReplyMarkup GetHelpSubmenuButtons()
        {
            ReplyKeyboardMarkup replyKeyboard = new(new[]
                {
                    new KeyboardButton[] { "💻 Device", "🛠️ Something" },
                    new KeyboardButton[] { "⬅️ Back" }
                })
            {
                ResizeKeyboard = true
            };
            return replyKeyboard;
        }

        public ReplyMarkup GetStartAnyDeskButtons()
        {
            InlineKeyboardMarkup inlineKeyboard = new(new[]
            {
                new []
                {
                    InlineKeyboardButton.WithCallbackData(text: "🚀 Start AnyDesk", callbackData: "Start_AnyDesk"),
                    InlineKeyboardButton.WithCallbackData(text: "🛑 Cancel AnyDesk", callbackData: "Cancel_AnyDesk"),
                }
            });

            return inlineKeyboard;
        }

        public ReplyMarkup GetRebootButtons()
        {
            InlineKeyboardMarkup inlineKeyboard = new(new[]
            {
                new []
                {
                    InlineKeyboardButton.WithCallbackData(text: "🔐 Lock PC", callbackData: "PC_Lock"),
                    InlineKeyboardButton.WithCallbackData(text: "♻️ Reboot", callbackData: "PC_Reboot"),
                    InlineKeyboardButton.WithCallbackData(text: "💡 Power OFF", callbackData: "PC_PowerOFF")
                }
            });

            return inlineKeyboard;
        }

        public ReplyMarkup GetStopMonitoringButtons(List<WatchTask> tasks)
        {
            var buttons = new List<InlineKeyboardButton[]>();

            foreach (var task in tasks)
            {
                buttons.Add(new[]
                {
                    InlineKeyboardButton.WithCallbackData(text: $"🟢 {task.Name}", callbackData: $"monitor_stop:{task.Id}")
                });
            }
            return new InlineKeyboardMarkup(buttons);
        }

        public ReplyMarkup GetStartMonitoringButtons(List<WatchTask> tasks)
        {
            var buttons = new List<InlineKeyboardButton[]>();

            foreach (var task in tasks)
            {
                buttons.Add(new[]
                {
                    InlineKeyboardButton.WithCallbackData(
                        text: $"⏩ {task.Name}",
                        callbackData: $"monitor_start:{task.Id}")
                });
            }

            return new InlineKeyboardMarkup(buttons);
        }

        public ReplyMarkup GetDeleteMonitoringButtons(List<WatchTask> tasks)
        {
            var buttons = new List<InlineKeyboardButton[]>();

            foreach (var task in tasks)
            {
                buttons.Add(new[]
                {
                    InlineKeyboardButton.WithCallbackData(
                        text: $"➖ {task.Name}",
                        callbackData: $"monitor_delete:{task.Id}")
                });
            }

            return new InlineKeyboardMarkup(buttons);
        }        

        public InlineKeyboardMarkup GetLunchMenuDateButtons(IReadOnlyList<DateOnly> dates,
            IReadOnlyDictionary<DateOnly, int>? orderedComplexes = null)
        {
            return new InlineKeyboardMarkup(BuildLunchDateRows(dates, orderedComplexes));
        }

        public InlineKeyboardMarkup GetLunchDayActionButtons(LunchMenuDay menu, IReadOnlyList<DateOnly> dates,
            IReadOnlyDictionary<DateOnly, int>? orderedComplexes = null)
        {
            var rows = new List<InlineKeyboardButton[]>();

            if (menu.OrdersAccepted && menu.Complexes.Count > 0)
            {
                var complexRow = menu.Complexes
                    .Select(complex => InlineKeyboardButton.WithCallbackData(
                        $"Комплекс {complex.Number}",
                        $"{LunchPickComplexCallbackPrefix}{menu.Date:yyyy-MM-dd}:{complex.Number}"))
                    .ToArray();

                for (var index = 0; index < complexRow.Length; index += 3)
                {
                    rows.Add(complexRow.Skip(index).Take(3).ToArray());
                }
            }

            rows.AddRange(BuildLunchDateRows(dates, orderedComplexes));
            return new InlineKeyboardMarkup(rows);
        }

        public InlineKeyboardMarkup GetLunchOrderConfirmButtons(DateOnly date, int complexNumber)
        {
            return new InlineKeyboardMarkup(new[]
            {
                new[]
                {
                    InlineKeyboardButton.WithCallbackData(
                        "✅ Заказать",
                        $"{LunchConfirmOrderCallbackPrefix}{date:yyyy-MM-dd}:{complexNumber}"),
                    InlineKeyboardButton.WithCallbackData(
                        "⬅️ Назад",
                        $"{LunchMenuCallbackPrefix}{date:yyyy-MM-dd}")
                }
            });
        }

        private static List<InlineKeyboardButton[]> BuildLunchDateRows(IReadOnlyList<DateOnly> dates,
            IReadOnlyDictionary<DateOnly, int>? orderedComplexes)
        {
            var buttons = new List<InlineKeyboardButton[]>();
            for (var index = 0; index < dates.Count; index += 2)
            {
                var firstDate = dates[index];
                int? firstOrdered = orderedComplexes != null && orderedComplexes.TryGetValue(firstDate, out var firstComplex)
                    ? firstComplex
                    : null;

                var row = new List<InlineKeyboardButton>
                {
                    InlineKeyboardButton.WithCallbackData(LunchMenuMessageFormatter.FormatDateButton(firstDate, firstOrdered),
                        $"{LunchMenuCallbackPrefix}{firstDate:yyyy-MM-dd}")
                };

                if (index + 1 < dates.Count)
                {
                    var secondDate = dates[index + 1];
                    int? secondOrdered = orderedComplexes != null && orderedComplexes.TryGetValue(secondDate, out var secondComplex)
                        ? secondComplex
                        : null;

                    row.Add(InlineKeyboardButton.WithCallbackData(LunchMenuMessageFormatter.FormatDateButton(secondDate, secondOrdered),
                        $"{LunchMenuCallbackPrefix}{secondDate:yyyy-MM-dd}"));
                }

                buttons.Add(row.ToArray());
            }

            return buttons;
        }
    }
}
