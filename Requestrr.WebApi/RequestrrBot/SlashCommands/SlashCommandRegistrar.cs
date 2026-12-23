using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using DSharpPlus.SlashCommands;
using Microsoft.Extensions.Logging;

namespace Requestrr.WebApi.RequestrrBot
{
    /// <summary>
    /// Registers slash commands with Discord for one server at a time, so a failure only affects that server and can be tried again.
    /// DSharpPlus registers all servers at the same moment, and after one failure it refuses every command until the program is restarted.
    /// </summary>
    public class SlashCommandRegistrar
    {
        private const int MaxAttempts = 3;
        private static readonly TimeSpan RegistrationTimeout = TimeSpan.FromMinutes(2);

        // DSharpPlus has no public way to do this, check these when it is updated
        private static readonly PropertyInfo _updateListProperty = typeof(SlashCommandsExtension).GetProperty("_updateList", BindingFlags.NonPublic | BindingFlags.Instance);
        private static readonly PropertyInfo _erroredProperty = typeof(SlashCommandsExtension).GetProperty("_errored", BindingFlags.NonPublic | BindingFlags.Static);
        private static readonly MethodInfo _updateMethod = typeof(SlashCommandsExtension).GetMethod("Update", BindingFlags.NonPublic | BindingFlags.Instance, Type.EmptyTypes);

        private readonly SlashCommandsExtension _slashCommands;
        private readonly ILogger _logger;

        public SlashCommandRegistrar(SlashCommandsExtension slashCommands, ILogger logger)
        {
            if (_updateListProperty == null || _erroredProperty == null || _updateMethod == null)
                throw new Exception("This version of DSharpPlus is not supported, its slash command registration has changed.");

            _slashCommands = slashCommands;
            _logger = logger;
        }

        /// <summary>
        /// Forgets all commands that were registered before, needed when the commands have changed
        /// </summary>
        public async Task ClearAsync()
        {
            SetUpdateList();
            await _slashCommands.RefreshCommands();
        }

        /// <summary>
        /// Registers the commands of each target
        /// </summary>
        /// <param name="targets">Class with the commands by server ID, the ID is null for global commands</param>
        /// <returns>Returns the targets that could not be registered</returns>
        public async Task<KeyValuePair<ulong?, Type>[]> RegisterAsync(IEnumerable<KeyValuePair<ulong?, Type>> targets)
        {
            var failedTargets = new List<KeyValuePair<ulong?, Type>>();

            foreach (var target in targets)
            {
                if (!await TryRegisterAsync(target))
                {
                    _logger.LogError($"Could not register the slash commands for {GetTargetName(target.Key)}, they will not work there until this succeeds.");
                    failedTargets.Add(target);
                }
            }

            return failedTargets.ToArray();
        }

        private async Task<bool> TryRegisterAsync(KeyValuePair<ulong?, Type> target)
        {
            for (int attempt = 1; attempt <= MaxAttempts; attempt++)
            {
                SetUpdateList(target);
                await (Task)_updateMethod.Invoke(_slashCommands, null);

                // DSharpPlus registers this list again each time Discord starts a new session, Discord keeps the commands so that is not needed
                SetUpdateList();

                var startedAt = DateTime.UtcNow;

                while (!HasFailed && !IsRegistered(target.Key))
                {
                    // The request could still be running, so do not start another one
                    if (DateTime.UtcNow - startedAt > RegistrationTimeout)
                        return false;

                    await Task.Delay(100);
                }

                if (!HasFailed)
                    return true;

                // DSharpPlus refuses the commands of every server while this is set
                HasFailed = false;

                if (attempt < MaxAttempts)
                    await Task.Delay(TimeSpan.FromSeconds(2 * attempt));
            }

            return false;
        }

        private static bool HasFailed
        {
            get => (bool)_erroredProperty.GetValue(null);
            set => _erroredProperty.SetValue(null, value);
        }

        private bool IsRegistered(ulong? guildId)
        {
            return _slashCommands.RegisteredCommands.ToArray().Any(x => x.Key == guildId);
        }

        private void SetUpdateList(params KeyValuePair<ulong?, Type>[] targets)
        {
            _updateListProperty.SetValue(_slashCommands, targets.ToList());
        }

        private string GetTargetName(ulong? guildId)
        {
            if (guildId == null)
                return "all servers";

            return _slashCommands.Client.Guilds.TryGetValue(guildId.Value, out var guild) ? $"server \"{guild.Name}\" ({guildId})" : $"server {guildId}";
        }
    }
}
