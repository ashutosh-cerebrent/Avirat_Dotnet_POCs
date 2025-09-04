using AgentHub.Core.Contracts;
using Microsoft.Extensions.Logging;
using NATS.Client;
using NATS.Client.JetStream;
using System.Text.Json;
using System.Collections.Generic;
using System.Collections.Concurrent;
using System.Threading;
using System.Threading.Tasks;
using System.Runtime.CompilerServices;

namespace AgentHub.Messaging;

public class NatsMessageBroker : IMessageBroker, IAsyncDisposable
{
    private readonly IConnection _connection;
    private readonly IJetStream? _jetStream;
    private readonly ILogger<NatsMessageBroker> _logger;

    public NatsMessageBroker(IConnectionFactory factory, ILogger<NatsMessageBroker> logger)
    {
        var url = System.Environment.GetEnvironmentVariable("NATS_URL");
        var tls = string.Equals(System.Environment.GetEnvironmentVariable("NATS_TLS"), "true", System.StringComparison.OrdinalIgnoreCase);

        if (!string.IsNullOrWhiteSpace(url) || tls)
        {
            var opts = ConnectionFactory.GetDefaultOptions();
            if (!string.IsNullOrWhiteSpace(url)) opts.Url = url;
            if (tls) opts.Secure = true;
            _connection = factory.CreateConnection(opts);
        }
        else
        {
            _connection = factory.CreateConnection();
        }
        _logger = logger;

        try
        {
            _jetStream = _connection.CreateJetStreamContext();
        }
        catch
        {
            _jetStream = null;
        }
    }

    public Task PublishAsync<T>(string topic, T message, CancellationToken cancellationToken = default)
    {
        var msg = JsonSerializer.SerializeToUtf8Bytes(message);
        if (_jetStream != null)
        {
            _jetStream.Publish(topic, msg);
        }
        else
        {
            _connection.Publish(topic, msg);
        }
        _logger.LogDebug($"Published message to {topic}");
        return Task.CompletedTask;
    }

    public async IAsyncEnumerable<T> SubscribeAsync<T>(string topic, [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        var queue = new ConcurrentQueue<T>();
        var signal = new SemaphoreSlim(0);
        IAsyncSubscription? subscription = null;

        subscription = _connection.SubscribeAsync(topic);

        subscription.MessageHandler += (sender, args) =>
        {
            var obj = JsonSerializer.Deserialize<T>(args.Message.Data);
            if (obj != null)
            {
                queue.Enqueue(obj);
                signal.Release();
            }
        };

        subscription.Start();

        try
        {
            while (!cancellationToken.IsCancellationRequested)
            {
                await signal.WaitAsync(cancellationToken);
                while (queue.TryDequeue(out var item))
                {
                    yield return item;
                }
            }
        }
        finally
        {
            subscription.Unsubscribe();
            subscription.Dispose();
        }
    }

    public async ValueTask DisposeAsync()
    {
        _connection.Dispose();
        await Task.CompletedTask;
    }
}
