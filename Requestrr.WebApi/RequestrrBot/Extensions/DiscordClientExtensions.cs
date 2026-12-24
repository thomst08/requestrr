using System.Net.WebSockets;
using System.Reflection;
using DSharpPlus;

namespace Requestrr.WebApi.RequestrrBot.Extensions
{
    public static class DiscordClientExtensions
    {
        // DSharpPlus has no public way to do this, check these when it is updated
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
    }
}
