using System.Net.WebSockets;
using System.Reflection;
using DSharpPlus;
using DSharpPlus.EventArgs;
using Newtonsoft.Json.Linq;

namespace Requestrr.WebApi.RequestrrBot.Extensions
{
    public static class DiscordClientExtensions
    {
        // DSharpPlus has no public way to do this, check these when it is updated
        private static readonly FieldInfo _lastSequenceField = typeof(DiscordClient).GetField("_lastSequence", BindingFlags.NonPublic | BindingFlags.Instance);
        private static readonly FieldInfo _messageField = typeof(SocketTextMessageEventArgs).GetField("<Message>k__BackingField", BindingFlags.NonPublic | BindingFlags.Instance);
        private static readonly FieldInfo _socketClientField = typeof(DiscordClient).GetField("_webSocketClient", BindingFlags.NonPublic | BindingFlags.Instance);

        /// <summary>
        /// Cuts the connection to Discord without waiting for a reply, DSharpPlus then sees it as closed and reconnects.
        /// When a connection is lost without notice, DSharpPlus waits forever for Discord to confirm that it is closed.
        /// </summary>
        /// <returns>Returns false if the connection could not be found</returns>
        public static bool AbortConnection(this DiscordClient discordClient)
        {
            var socketClient = _socketClientField?.GetValue(discordClient);
            var socket = socketClient?.GetType().GetField("_ws", BindingFlags.NonPublic | BindingFlags.Instance)?.GetValue(socketClient) as ClientWebSocket;

            socket?.Abort();
            return socket != null;
        }

        /// <summary>
        /// Discord can ask for a heartbeat without a sequence number, DSharpPlus crashes on this and never replies.
        /// This fills in the last sequence number before DSharpPlus reads the message.
        /// </summary>
        public static void FixEmptyHeartbeatRequest(this DiscordClient discordClient, SocketTextMessageEventArgs message)
        {
            // A heartbeat request is always tiny, this avoids reading every message twice
            if (message.Message.Length > 100 || _lastSequenceField == null || _messageField == null)
                return;

            var payload = JObject.Parse(message.Message);

            if ((int?)payload["op"] != 1 || payload["d"]?.Type == JTokenType.Integer)
                return;

            payload["d"] = (long)_lastSequenceField.GetValue(discordClient);
            _messageField.SetValue(message, payload.ToString());
        }
    }
}
