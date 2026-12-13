namespace SignChain;

/// <summary>
/// The message transport a <see cref="Node"/> sends through. <see cref="Network"/> is the in-process implementation.
/// </summary>
public interface INetwork
{
    /// <summary>The ids of all nodes registered with the network.</summary>
    IEnumerable<string> NodeIds { get; }

    /// <summary>Makes a node reachable under its id. <see cref="Node.Start"/> calls this once.</summary>
    void Register(Node node);

    /// <summary>Sends a message from one node to another.</summary>
    void Send(string from, string to, object message);

    /// <summary>Sends the same message from one node to each of the given nodes, except the sender.</summary>
    void Broadcast(string from, IEnumerable<string> to, object message);
}
