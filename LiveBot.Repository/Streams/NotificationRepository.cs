using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using LiveBot.Core.Repository.Interfaces.Streams;
using LiveBot.Core.Repository.Models.Streams;
using Microsoft.EntityFrameworkCore;

namespace LiveBot.Repository.Streams
{
    public class NotificationRepository : ModelRepository<StreamNotification>, INotificationRepository
    {
        /// <inheritdoc/>
        public NotificationRepository(LiveBotDBContext context) : base(context)
        {
        }

        /// <inheritdoc/>
        public Task<int> RemoveOlderThanAsync(DateTime cutoff, CancellationToken cancellationToken = default) =>
            DbSet
                .Where(n => n.TimeStamp < cutoff)
                .ExecuteDeleteAsync(cancellationToken);
    }
}