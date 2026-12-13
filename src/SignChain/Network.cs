namespace SignChain;

/// <summary>
/// A deterministic in-process message bus. Messages are queued and delivered by <see cref="Run"/>.
/// Nodes can be taken offline to simulate crashes and partitions; messages to or from an offline node are dropped.
/// </summary>
public sealed class Network : INetwork
{
    private readonly Dictionary<string, Node> _nodes = new(StringComparer.Ordinal);
    private readonly HashSet<string> _offline = new(StringComparer.Ordinal);
    private readonly Queue<(string From, string To, object Message)> _queue = new();

    public IEnumerable<string> NodeIds => _nodes.Keys;

    public Node this[string id] => _nodes[id];

    public void Register(Node node) => _nodes[node.Id] = node;

    public bool IsOnline(string id) => _nodes.ContainsKey(id) && !_offline.Contains(id);

    public void SetOnline(string id, bool online)
    {
        if (online)
        {
            _offline.Remove(id);
        }
        else
        {
            _offline.Add(id);
        }
    }

    public void Send(string from, string to, object message) => _queue.Enqueue((from, to, message));

    public void Broadcast(string from, IEnumerable<string> to, object message)
    {
        foreach (var id in to)
        {
            if (id != from)
            {
                Send(from, id, message);
            }
        }
    }

    /// <summary>Delivers queued messages until none remain. Returns how many were delivered.</summary>
    public int Run(int maxDeliveries = 100_000)
    {
        var delivered = 0;
        while (_queue.Count > 0)
        {
            if (delivered >= maxDeliveries)
            {
                throw new SignChainException("Message limit exceeded; the protocol may be looping.");
            }

            var (from, to, message) = _queue.Dequeue();
            if (!IsOnline(from) || !IsOnline(to))
            {
                continue;
            }

            _nodes[to].Receive(from, message);
            delivered++;
        }
        return delivered;
    }
}
