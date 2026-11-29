using Discord.WebSocket;
using LiveBot.Core.Contracts.Discord;
using LiveBot.Core.Repository.Interfaces;
using LiveBot.Core.Repository.Models.Discord;
using LiveBot.Discord.SlashCommands.Contracts.Discord;
using MassTransit;

namespace LiveBot.Discord.SlashCommands.Consumers.Discord
{
    public class DiscordGuildAvailableConsumer : IConsumer<IDiscordGuildAvailable>
    {
        private readonly ILogger<DiscordGuildAvailableConsumer> _logger;
        private readonly IUnitOfWork _work;
        private readonly DiscordShardedClient _client;
        private readonly IBus _bus;

        public DiscordGuildAvailableConsumer(ILogger<DiscordGuildAvailableConsumer> logger, IUnitOfWork work, DiscordShardedClient client, IBus bus)
        {
            _logger = logger;
            _work = work;
            _client = client;
            _bus = bus;
        }

        public async Task Consume(ConsumeContext<IDiscordGuildAvailable> context)
        {
            var message = context.Message;
            var guild = _client.GetGuild(message.GuildId);

            if (guild == null)
                return;

            var existingDiscordGuild = await _work.GuildRepository.SingleOrDefaultAsync(d => d.DiscordId == message.GuildId);

            var newDiscordGuild = new DiscordGuild()
            {
                DiscordId = message.GuildId,
                Name = message.GuildName,
                IconUrl = guild.IconUrl,
                IsInBeta = existingDiscordGuild?.IsInBeta ?? false
            };

            await _work.GuildRepository.AddOrUpdateAsync(newDiscordGuild, (d => d.DiscordId == message.GuildId));
            var discordGuild = await _work.GuildRepository.SingleOrDefaultAsync(d => d.DiscordId == message.GuildId);

            #region Handle Channels

            var dbChannels = await _work.ChannelRepository.FindAsync(i => i.DiscordGuild == discordGuild);

            var guildTextChannels = guild.TextChannels;
            foreach (var channel in guildTextChannels)
            {
                var existingChannels = dbChannels.Where(i => i.DiscordId == channel.Id && i.Name == channel.Name);
                if (existingChannels.Any())
                    continue;
                await _bus.Publish(new DiscordChannelUpdate
                {
                    GuildId = guild.Id,
                    ChannelId = channel.Id,
                    ChannelName = channel.Name,
                });
            }

            var channelIDs = guildTextChannels.Select(i => i.Id).Distinct().ToList();
            var missingChannelIds = dbChannels.Select(i => i.DiscordId).Distinct().Except(channelIDs).ToList();

            #endregion Handle Channels

            #region Handle Roles

            var dbRoles = await _work.RoleToMentionRepository.FindAsync(i => i.StreamSubscription.DiscordGuild == discordGuild);
            var dbRoleIds = dbRoles.Select(i => i.DiscordRoleId).Distinct().ToList();
            var roleIDs = guild.Roles.Select(i => i.Id).Distinct().ToList();

            if (discordGuild.Config?.AdminRoleDiscordId != null) dbRoleIds.Add((ulong)discordGuild.Config.AdminRoleDiscordId);
            if (discordGuild.Config?.MonitorRoleDiscordId != null) dbRoleIds.Add((ulong)discordGuild.Config.MonitorRoleDiscordId);
            if (discordGuild.Config?.MentionRoleDiscordId != null) dbRoleIds.Add((ulong)discordGuild.Config.MentionRoleDiscordId);

            var missingRoleIds = dbRoleIds.Distinct().Except(roleIDs).ToList();

            #endregion Handle Roles

            if (missingChannelIds.Count == 0 && missingRoleIds.Count == 0)
                return;

            // The socket cache can be partial during a reconnect and this consumer can run late, so only Discord's REST view can justify a delete.
            HashSet<ulong> restChannelIds;
            HashSet<ulong> restRoleIds;
            try
            {
                var restGuild = await _client.Rest.GetGuildAsync(guild.Id);
                if (restGuild == null)
                    return;

                restChannelIds = (await restGuild.GetChannelsAsync()).Select(i => i.Id).ToHashSet();
                restRoleIds = restGuild.Roles.Select(i => i.Id).ToHashSet();
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Skipping channel and role cleanup for {GuildId}: could not confirm against Discord REST", guild.Id);
                return;
            }

            if (restChannelIds.Count > 0)
            {
                foreach (var channelId in missingChannelIds.Where(i => !restChannelIds.Contains(i)))
                {
                    await _bus.Publish(new DiscordChannelDelete
                    {
                        GuildId = guild.Id,
                        ChannelId = channelId,
                    });
                }
            }

            if (restRoleIds.Count > 0)
            {
                foreach (var roleId in missingRoleIds.Where(i => !restRoleIds.Contains(i)))
                {
                    await _bus.Publish(new DiscordRoleDelete
                    {
                        GuildId = guild.Id,
                        RoleId = roleId,
                    });
                }
            }
        }
    }
}