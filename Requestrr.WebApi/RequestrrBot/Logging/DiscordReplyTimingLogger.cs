using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Net.Http;
using DSharpPlus;
using Microsoft.Extensions.Logging;

namespace Requestrr.WebApi.RequestrrBot.Logging
{
    /// <summary>
    /// Logs how long it took to reply to a command or button when Discord refuses the reply, or when it was close to the limit.
    /// It listens to the web requests, so every reply is covered without changing the code that sends them.
    /// </summary>
    public class DiscordReplyTimingLogger : IObserver<DiagnosticListener>, IObserver<KeyValuePair<string, object>>
    {
        private const int ReplyLimitSeconds = 3;
        private const int SlowReplySeconds = 2;

        private readonly ILogger _logger;

        public DiscordReplyTimingLogger(ILogger logger)
        {
            _logger = logger;
        }

        public void OnNext(DiagnosticListener listener)
        {
            if (listener.Name == "HttpHandlerDiagnosticListener")
                listener.Subscribe(this, (name, request, _) => request == null || IsReply(request as HttpRequestMessage));
        }

        public void OnNext(KeyValuePair<string, object> diagnosticEvent)
        {
            if (diagnosticEvent.Key != "System.Net.Http.HttpRequestOut.Stop")
                return;

            var request = GetValue<HttpRequestMessage>(diagnosticEvent.Value, "Request");

            if (!IsReply(request) || !ulong.TryParse(request.RequestUri.Segments[^3].Trim('/'), out var interactionId))
                return;

            var response = GetValue<HttpResponseMessage>(diagnosticEvent.Value, "Response");

            // Uses the clock of Discord when possible, the clock of this computer could be wrong
            var repliedAt = response?.Headers.Date ?? DateTimeOffset.UtcNow;
            var sendingSeconds = Activity.Current?.Duration.TotalSeconds ?? 0;

            // Discord only gives whole seconds, so this can be up to a second too low
            var totalSeconds = Math.Max((repliedAt - interactionId.GetSnowflakeTime()).TotalSeconds, sendingSeconds);

            if (response?.IsSuccessStatusCode == true && totalSeconds < SlowReplySeconds)
                return;

            var result = response == null ? "failed" : response.IsSuccessStatusCode ? "was slow" : $"was refused ({(int)response.StatusCode})";
            _logger.LogWarning($"A reply to Discord {result}. It took about {totalSeconds:0.0}s from the moment the user sent the command or pressed the button, the limit is {ReplyLimitSeconds}s. Sending it took {sendingSeconds:0.0}s of that.");
        }

        public void OnCompleted() { }

        public void OnError(Exception error) { }

        private static bool IsReply(HttpRequestMessage request)
        {
            return request?.RequestUri?.Host == "discord.com" && request.RequestUri.AbsolutePath.Contains("/interactions/") && request.RequestUri.AbsolutePath.EndsWith("/callback");
        }

        private static T GetValue<T>(object source, string name) where T : class
        {
            return source?.GetType().GetProperty(name)?.GetValue(source) as T;
        }
    }
}
