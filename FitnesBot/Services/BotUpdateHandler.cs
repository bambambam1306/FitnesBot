using System;
using System.Net.Http;
using System.Net.Http.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Collections.Concurrent;
using Telegram.Bot;
using Telegram.Bot.Types;
using Telegram.Bot.Types.Enums;
using Telegram.Bot.Types.ReplyMarkups;
using FitnesBot.Models;

namespace FitnesBot.Services 
{
    public class BotUpdateHandler
    {
        private readonly HttpClient _httpClient;
        private readonly ConcurrentDictionary<long, UserSession> _userSessions;

        public BotUpdateHandler(HttpClient httpClient)
        {
            _httpClient = httpClient;
            _userSessions = new ConcurrentDictionary<long, UserSession>();
        }

        public async Task HandleUpdateAsync(ITelegramBotClient bot, Update update, CancellationToken cancellationToken)
        {
            long chatId = 0;
            if (update.Type == UpdateType.Message && update.Message != null)
                chatId = update.Message.Chat.Id;
            else if (update.Type == UpdateType.CallbackQuery && update.CallbackQuery != null)
                chatId = update.CallbackQuery.Message.Chat.Id;

            if (chatId == 0) return;

            var session = _userSessions.GetOrAdd(chatId, _ => new UserSession());

            if (update.Type == UpdateType.Message && update.Message != null && update.Message.Text != null)
            {
                string text = update.Message.Text;

                if (session.currentState == "wait_description")
                {
                    Exercise foundExercise = null;
                    for (int i = 0; i < session.mySavedExercises.Length; i++)
                    {
                        if (session.mySavedExercises[i].Id == session.editingExerciseId)
                        {
                            foundExercise = session.mySavedExercises[i];
                            break;
                        }
                    }

                    if (foundExercise != null)
                    {
                        string[] newInstructionArray = new string[1] { text };
                        foundExercise.Instructions = newInstructionArray;
                        foundExercise.UserId = chatId;

                        var putResponse = await _httpClient.PutAsJsonAsync($"api/Plan/{chatId}/{session.editingExerciseId}", foundExercise);

                        if (putResponse.IsSuccessStatusCode)
                            await bot.SendMessage(chatId, "✅ Опис вправи змінено ", cancellationToken: cancellationToken);
                        else
                            await bot.SendMessage(chatId, $"❌ Помилка {putResponse.StatusCode}", cancellationToken: cancellationToken);
                    }

                    session.currentState = "";
                    return;
                }

                if (text == "/start")
                {
                    var replyKeyboard = new ReplyKeyboardMarkup(new[]
                    {
                        new KeyboardButton[] { "Пошук вправ", "Збережені вправи" }
                    })
                    { ResizeKeyboard = true };

                    await bot.SendMessage(chatId, "Привіт! Я фітнес-бот", replyMarkup: replyKeyboard, cancellationToken: cancellationToken);
                }
                else if (text == "Пошук вправ")
                {
                    await ShowMuscleGroups(bot, chatId, null, cancellationToken);
                }
                else if (text == "Збережені вправи" || text == "/myplan")
                {
                    await ShowMyPlanDays(bot, chatId, null, cancellationToken);
                }
                else if (text == "/newplan")
                {
                    await _httpClient.DeleteAsync($"api/Plan/{chatId}");
                    await bot.SendMessage(chatId, "🗑 План тренувань очищено", cancellationToken: cancellationToken);
                    await ShowMuscleGroups(bot, chatId, null, cancellationToken);
                }
            }

            else if (update.Type == UpdateType.CallbackQuery && update.CallbackQuery != null)
            {
                int msgId = update.CallbackQuery.Message.MessageId;
                string callbackId = update.CallbackQuery.Id;
                string data = update.CallbackQuery.Data;

                if (data == "menu_build")
                {
                    await ShowMuscleGroups(bot, chatId, msgId, cancellationToken);
                }
                else if (data == "menu_myplan")
                {
                    await ShowMyPlanDays(bot, chatId, msgId, cancellationToken);
                }
                else if (data.StartsWith("viewday_"))
                {
                    string day = data.Substring(8);
                    session.viewingDay = day;
                    await ShowMyPlan(bot, chatId, session, day, msgId, cancellationToken);
                }
                else if (data.StartsWith("target_"))
                {
                    string target = data.Substring(7);
                    string safeTarget = Uri.EscapeDataString(target);

                    try
                    {
                        var response = await _httpClient.GetFromJsonAsync<Exercise[]>($"api/Public/targets/{safeTarget}");

                        if (response != null && response.Length > 0)
                        {
                            session.currentPublicExercises = response;
                            session.currentExerciseIndex = 0;
                            await ShowPublicExercisesList(bot, chatId, session, msgId, cancellationToken);
                        }
                        else
                        {
                            await bot.AnswerCallbackQuery(callbackId, "Вправ не знайдено.", cancellationToken: cancellationToken);
                        }
                    }
                    catch (Exception)
                    {
                        await bot.SendMessage(chatId, "Помилка сервера", cancellationToken: cancellationToken);
                    }
                }
                else if (data.StartsWith("pubex_"))
                {
                    session.currentExerciseIndex = int.Parse(data.Substring(6));
                    await ShowPublicExerciseDetails(bot, chatId, session, msgId, cancellationToken);
                }
                else if (data == "nav_next")
                {
                    session.currentExerciseIndex++;
                    if (session.currentExerciseIndex >= session.currentPublicExercises.Length) session.currentExerciseIndex = 0;
                    await ShowPublicExerciseDetails(bot, chatId, session, msgId, cancellationToken);
                }
                else if (data == "nav_back")
                {
                    await ShowPublicExercisesList(bot, chatId, session, msgId, cancellationToken);
                }
                else if (data == "action_save")
                {
                    var keyboard = new InlineKeyboardMarkup(new[]
                    {
                        new[] {
                            InlineKeyboardButton.WithCallbackData("Понеділок", "saveday_Понеділок"),
                            InlineKeyboardButton.WithCallbackData("Вівторок", "saveday_Вівторок"),
                            InlineKeyboardButton.WithCallbackData("Середа", "saveday_Середа")
                        },
                        new[] {
                            InlineKeyboardButton.WithCallbackData("Четвер", "saveday_Четвер"),
                            InlineKeyboardButton.WithCallbackData("П'ятниця", "saveday_П'ятниця"),
                            InlineKeyboardButton.WithCallbackData("Субота", "saveday_Субота")
                        },
                        new[] {
                            InlineKeyboardButton.WithCallbackData("Неділя", "saveday_Неділя"),
                            InlineKeyboardButton.WithCallbackData("🔙 Скасувати", "nav_back_to_ex")
                        }
                    });

                    await bot.EditMessageReplyMarkup(chatId, msgId, replyMarkup: keyboard, cancellationToken: cancellationToken);
                }
                else if (data == "nav_back_to_ex")
                {
                    await ShowPublicExerciseDetails(bot, chatId, session, msgId, cancellationToken);
                }
                else if (data.StartsWith("saveday_"))
                {
                    string day = data.Substring(8);
                    Exercise exToSave = session.currentPublicExercises[session.currentExerciseIndex];
                    exToSave.UserId = chatId;
                    exToSave.DayOfWeek = day;

                    var postResponse = await _httpClient.PostAsJsonAsync("api/Plan", exToSave);

                    if (postResponse.IsSuccessStatusCode)
                        await bot.AnswerCallbackQuery(callbackId, $"✅ Збережено на {day}!", cancellationToken: cancellationToken);
                    else
                        await bot.AnswerCallbackQuery(callbackId, $"❌ Вже є у плані на {day}!", showAlert: true, cancellationToken: cancellationToken);

                    await ShowPublicExerciseDetails(bot, chatId, session, msgId, cancellationToken);
                }
                else if (data.StartsWith("myex_"))
                {
                    int index = int.Parse(data.Substring(5));
                    Exercise myEx = session.mySavedExercises[index];

                    string fullInstruction = "";
                    if (myEx.Instructions != null)
                    {
                        foreach (var inst in myEx.Instructions)
                            fullInstruction += "- " + inst + "\n";
                    }

                    string info = $"💪 {myEx.Name}\nID: {myEx.Id}\nТаргет: {myEx.Target}\nДень: {myEx.DayOfWeek}\nІнструкція:\n{fullInstruction}";

                    var btnDelete = InlineKeyboardButton.WithCallbackData("❌ Видалити", $"del_{myEx.Id}");
                    var btnEdit = InlineKeyboardButton.WithCallbackData("✏️ Змінити опис", $"edit_{myEx.Id}");
                    var btnBack = InlineKeyboardButton.WithCallbackData("🔙 Назад до списку", "back_to_day_list");

                    var keyboard = new InlineKeyboardMarkup(new[] { new[] { btnDelete, btnEdit }, new[] { btnBack } });

                    await bot.EditMessageText(chatId, msgId, info, replyMarkup: keyboard, cancellationToken: cancellationToken);
                }
                else if (data == "back_to_day_list")
                {
                    await ShowMyPlan(bot, chatId, session, session.viewingDay, msgId, cancellationToken);
                }
                else if (data.StartsWith("del_"))
                {
                    string id = data.Substring(4);
                    await _httpClient.DeleteAsync($"api/Plan/{chatId}/{id}");

                    await bot.AnswerCallbackQuery(callbackId, "🗑 Вправу видалено.", cancellationToken: cancellationToken);
                    await ShowMyPlan(bot, chatId, session, session.viewingDay, msgId, cancellationToken);
                }
                else if (data.StartsWith("edit_"))
                {
                    session.editingExerciseId = data.Substring(5);
                    session.currentState = "wait_description";
                    await bot.SendMessage(chatId, "Редагування вправи:", cancellationToken: cancellationToken);
                }
            }
        }

        public Task HandleErrorAsync(ITelegramBotClient bot, Exception exception, CancellationToken cancellationToken)
        {
            Console.WriteLine("Помилка Телеграм: " + exception.Message);
            return Task.CompletedTask;
        }

        private async Task ShowMuscleGroups(ITelegramBotClient bot, long chatId, int? messageIdToEdit, CancellationToken token)
        {
            try
            {
                var targetsResponse = await _httpClient.GetFromJsonAsync<string[]>("api/Public/targets");
                if (targetsResponse != null && targetsResponse.Length > 0)
                {
                    int rowsCount = (targetsResponse.Length + 1) / 2;
                    InlineKeyboardButton[][] rows = new InlineKeyboardButton[rowsCount][];

                    for (int i = 0; i < targetsResponse.Length; i += 2)
                    {
                        var btn1 = InlineKeyboardButton.WithCallbackData(targetsResponse[i], $"target_{targetsResponse[i]}");
                        if (i + 1 < targetsResponse.Length)
                        {
                            var btn2 = InlineKeyboardButton.WithCallbackData(targetsResponse[i + 1], $"target_{targetsResponse[i + 1]}");
                            rows[i / 2] = new[] { btn1, btn2 };
                        }
                        else
                        {
                            rows[i / 2] = new[] { btn1 };
                        }
                    }

                    var keyboard = new InlineKeyboardMarkup(rows);
                    if (messageIdToEdit.HasValue)
                        await bot.EditMessageText(chatId, messageIdToEdit.Value, "Вибери групу м'язів:", replyMarkup: keyboard, cancellationToken: token);
                    else
                        await bot.SendMessage(chatId, "Вибери групу м'язів:", replyMarkup: keyboard, cancellationToken: token);
                }
            }
            catch { await bot.SendMessage(chatId, "Помилка ", cancellationToken: token); }
        }

        private async Task ShowMyPlanDays(ITelegramBotClient bot, long chatId, int? messageIdToEdit, CancellationToken token)
        {
            var keyboard = new InlineKeyboardMarkup(new[]
            {
                new[] {
                    InlineKeyboardButton.WithCallbackData("Понеділок", "viewday_Понеділок"),
                    InlineKeyboardButton.WithCallbackData("Вівторок", "viewday_Вівторок"),
                    InlineKeyboardButton.WithCallbackData("Середа", "viewday_Середа")
                },
                new[] {
                    InlineKeyboardButton.WithCallbackData("Четвер", "viewday_Четвер"),
                    InlineKeyboardButton.WithCallbackData("П'ятниця", "viewday_П'ятниця"),
                    InlineKeyboardButton.WithCallbackData("Субота", "viewday_Субота")
                },
                new[] {
                    InlineKeyboardButton.WithCallbackData("Неділя", "viewday_Неділя")
                }
            });

            if (messageIdToEdit.HasValue)
                await bot.EditMessageText(chatId, messageIdToEdit.Value, "Вибери день тижня:", replyMarkup: keyboard, cancellationToken: token);
            else
                await bot.SendMessage(chatId, "Вибери день тижня:", replyMarkup: keyboard, cancellationToken: token);
        }

        private async Task ShowPublicExercisesList(ITelegramBotClient bot, long chatId, UserSession session, int? messageIdToEdit, CancellationToken token)
        {
            int count = Math.Min(session.currentPublicExercises.Length, 10);
            InlineKeyboardButton[][] rows = new InlineKeyboardButton[count + 1][];

            for (int i = 0; i < count; i++)
            {
                rows[i] = new[] { InlineKeyboardButton.WithCallbackData($"{i + 1}. {session.currentPublicExercises[i].Name}", $"pubex_{i}") };
            }
            rows[count] = new[] { InlineKeyboardButton.WithCallbackData("🔙 До груп м'язів", "menu_build") };

            var keyboard = new InlineKeyboardMarkup(rows);

            if (messageIdToEdit.HasValue)
                await bot.EditMessageText(chatId, messageIdToEdit.Value, "Знайдені вправи:", replyMarkup: keyboard, cancellationToken: token);
            else
                await bot.SendMessage(chatId, "Знайдені вправи:", replyMarkup: keyboard, cancellationToken: token);
        }

        private async Task ShowPublicExerciseDetails(ITelegramBotClient bot, long chatId, UserSession session, int? messageIdToEdit, CancellationToken token)
        {
            Exercise ex = session.currentPublicExercises[session.currentExerciseIndex];
            string fullInstruction = "";
            if (ex.Instructions != null)
            {
                foreach (var inst in ex.Instructions)
                    fullInstruction += "- " + inst + "\n";
            }

            string info = $"🏋️‍♂️ Назва: {ex.Name}\nID: {ex.Id}\nТіло: {ex.BodyPart}\n\nІнструкція:\n{fullInstruction}";
            var keyboard = new InlineKeyboardMarkup(new[] {
                new[] { InlineKeyboardButton.WithCallbackData("💾 Зберегти вправу", "action_save") },
                new[] { InlineKeyboardButton.WithCallbackData("🔙 Назад", "nav_back"), InlineKeyboardButton.WithCallbackData("➡️ Наступна", "nav_next") }
            });

            if (messageIdToEdit.HasValue)
                await bot.EditMessageText(chatId, messageIdToEdit.Value, info, replyMarkup: keyboard, cancellationToken: token);
            else
                await bot.SendMessage(chatId, info, replyMarkup: keyboard, cancellationToken: token);
        }

        private async Task ShowMyPlan(ITelegramBotClient bot, long chatId, UserSession session, string day, int? messageIdToEdit, CancellationToken token)
        {
            string safeDay = Uri.EscapeDataString(day);
            var response = await _httpClient.GetFromJsonAsync<Exercise[]>($"api/Plan/{chatId}/{safeDay}");

            if (response == null || response.Length == 0)
            {
                var keyboardEmpty = new InlineKeyboardMarkup(new[] { InlineKeyboardButton.WithCallbackData("🔙 До вибору днів", "menu_myplan") });
                if (messageIdToEdit.HasValue)
                    await bot.EditMessageText(chatId, messageIdToEdit.Value, $"Твій план на {day} порожній.", replyMarkup: keyboardEmpty, cancellationToken: token);
                else
                    await bot.SendMessage(chatId, $"Твій план на {day} порожній.", replyMarkup: keyboardEmpty, cancellationToken: token);
                return;
            }

            session.mySavedExercises = response;
            int count = Math.Min(session.mySavedExercises.Length, 10);
            InlineKeyboardButton[][] rows = new InlineKeyboardButton[count + 1][];

            for (int i = 0; i < count; i++)
            {
                rows[i] = new[] { InlineKeyboardButton.WithCallbackData($"{i + 1}. {session.mySavedExercises[i].Name}", $"myex_{i}") };
            }
            rows[count] = new[] { InlineKeyboardButton.WithCallbackData("🔙 До вибору днів", "menu_myplan") };

            var keyboard = new InlineKeyboardMarkup(rows);
            if (messageIdToEdit.HasValue)
                await bot.EditMessageText(chatId, messageIdToEdit.Value, $"Твої збережені вправи на {day}:", replyMarkup: keyboard, cancellationToken: token);
            else
                await bot.SendMessage(chatId, $"Твої збережені вправи на {day}:", replyMarkup: keyboard, cancellationToken: token);
        }
    }
}