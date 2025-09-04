using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace AgentHub.Core.Contracts;

public interface IMessageBroker
{
    Task PublishAsync<T>(string topic, T message, CancellationToken cancellationToken = default);
    IAsyncEnumerable<T> SubscribeAsync<T>(string topic, CancellationToken cancellationToken = default);
}
