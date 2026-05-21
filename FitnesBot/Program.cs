using System;
using System.Net.Http;
using System.Threading;
using Telegram.Bot;
using Telegram.Bot.Polling;
using Telegram.Bot.Types.Enums;
using FitnesBot.Services; 

string botToken = "8650414386:AAHB-Luq121x3iN_Ttx1nivTjPAQD3b_4N8";
var botClient = new TelegramBotClient(botToken);
using var cts = new CancellationTokenSource();

var httpClient = new HttpClient();
httpClient.BaseAddress = new Uri("https://localhost:7198/");

var botHandler = new BotUpdateHandler(httpClient);

var receiverOptions = new ReceiverOptions { AllowedUpdates = Array.Empty<UpdateType>() };

botClient.StartReceiving(
    updateHandler: botHandler.HandleUpdateAsync,
    errorHandler: botHandler.HandleErrorAsync,
    receiverOptions: receiverOptions,
    cancellationToken: cts.Token
);

Console.ReadLine();
cts.Cancel();