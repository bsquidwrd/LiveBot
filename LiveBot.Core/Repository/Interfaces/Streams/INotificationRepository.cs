using System;
using System.Threading;
using System.Threading.Tasks;
using LiveBot.Core.Repository.Models.Streams;

namespace LiveBot.Core.Repository.Interfaces.Streams
{
    /// <summary>
    /// Interface for Database interaction with a Stream Notification
    /// </summary>
    public interface INotificationRepository : IRepository<StreamNotification>
    {
        /// <summary>
        /// Hard deletes every notification created before <paramref name="cutoff"/> in a single statement.
        /// </summary>
        /// <param name="cutoff">UTC time; rows with an older <c>TimeStamp</c> are deleted.</param>
        /// <param name="cancellationToken">Cancels the delete.</param>
        /// <returns>The number of rows deleted.</returns>
        Task<int> RemoveOlderThanAsync(DateTime cutoff, CancellationToken cancellationToken = default);
    }
}