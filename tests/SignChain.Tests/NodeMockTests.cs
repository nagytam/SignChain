using Moq;
using SignChain;

namespace SignChain.Tests;

/// <summary>Node behaviour checked against a mocked <see cref="INetwork"/>: which messages it sends, and to whom.</summary>
[TestClass]
public sealed class NodeMockTests
{
    private TempFolder _folder = null!;
    private SigningKey[] _keys = null!;
    private Block _genesis = null!;

    // Index 1 is proposed by the member at position 1 mod 5, that is _keys[1].
    private const int ProposerIndex = 1;

    [TestInitialize]
    public void Setup()
    {
        _folder = new TempFolder();
        _keys = TestData.Keys(5);
        _genesis = TestData.Genesis(TestData.Policy(3, 4, _keys), _keys);
    }

    private readonly List<Node> _started = new();

    [TestCleanup]
    public void Cleanup()
    {
        foreach (var node in _started)
        {
            node.Dispose();
        }
        _folder.Dispose();
    }

    private string Id(int member) => _keys[member].Member.Fingerprint;

    private Node StartNode(INetwork network, int member)
    {
        var node = Node.Start(network, Path.Combine(_folder.Path, "node" + member), _keys[member], _genesis,
            TestData.Timestamps);
        _started.Add(node);
        return node;
    }

    [TestMethod]
    public void Start_registers_the_node_with_the_network()
    {
        var network = new Mock<INetwork>(MockBehavior.Strict);
        network.Setup(n => n.Register(It.IsAny<Node>()));

        var node = StartNode(network.Object, 0);

        network.Verify(n => n.Register(node), Times.Once);
    }

    [TestMethod]
    public async Task Proposal_is_broadcast_to_every_other_member()
    {
        var network = new Mock<INetwork>(MockBehavior.Strict);
        network.Setup(n => n.Register(It.IsAny<Node>()));
        network.Setup(n => n.Broadcast(Id(ProposerIndex), It.IsAny<IEnumerable<string>>(), It.IsAny<object>()));
        var proposer = StartNode(network.Object, ProposerIndex);

        await proposer.ProposeData("hello");

        var others = Enumerable.Range(0, 5).Where(i => i != ProposerIndex).Select(Id).ToHashSet();
        network.Verify(n => n.Broadcast(
                Id(ProposerIndex),
                It.Is<IEnumerable<string>>(to => to.ToHashSet().SetEquals(others)),
                It.Is<object>(m => m is ProposalMessage)),
            Times.Once);
    }

    [TestMethod]
    public async Task Non_proposer_cannot_propose_and_sends_nothing()
    {
        var network = new Mock<INetwork>(MockBehavior.Strict);
        network.Setup(n => n.Register(It.IsAny<Node>()));
        var notProposer = StartNode(network.Object, 0);

        var rejected = false;
        try
        {
            await notProposer.ProposeData("sneaky");
        }
        catch (SignChainException)
        {
            rejected = true;
        }
        Assert.IsTrue(rejected, "A node that is not the proposer must refuse to propose.");

        network.Verify(n => n.Broadcast(It.IsAny<string>(), It.IsAny<IEnumerable<string>>(), It.IsAny<object>()),
            Times.Never);
        network.Verify(n => n.Send(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<object>()), Times.Never);
    }

    [TestMethod]
    public void Proposal_from_the_scheduled_proposer_gets_a_vote_sent_back()
    {
        var network = new Mock<INetwork>(MockBehavior.Strict);
        network.Setup(n => n.Register(It.IsAny<Node>()));
        network.Setup(n => n.Send(Id(2), Id(ProposerIndex), It.IsAny<object>()));
        var voter = StartNode(network.Object, 2);

        var proposal = TestData.Stamp(Block.Create(1, _genesis.Hash, "payload"));
        voter.Receive(Id(ProposerIndex), new ProposalMessage(proposal.ToText(), proposal.Payload));

        network.Verify(n => n.Send(
                Id(2),
                Id(ProposerIndex),
                It.Is<object>(m => m is VoteMessage)),
            Times.Once);
    }

    [TestMethod]
    public void Proposal_from_a_non_proposer_is_ignored()
    {
        var network = new Mock<INetwork>(MockBehavior.Strict);
        network.Setup(n => n.Register(It.IsAny<Node>()));
        var voter = StartNode(network.Object, 2);

        var proposal = Block.Create(1, _genesis.Hash, "forged");
        voter.Receive(Id(3), new ProposalMessage(proposal.ToText(), proposal.Payload));

        network.Verify(n => n.Send(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<object>()), Times.Never);
    }

    [TestMethod]
    public void Request_sync_asks_the_peer_for_missing_blocks()
    {
        var network = new Mock<INetwork>(MockBehavior.Strict);
        network.Setup(n => n.Register(It.IsAny<Node>()));
        network.Setup(n => n.Send(Id(0), Id(4), It.IsAny<object>()));
        var node = StartNode(network.Object, 0);

        node.RequestSync(Id(4));

        network.Verify(n => n.Send(
                Id(0),
                Id(4),
                It.Is<object>(m => m is SyncRequestMessage)),
            Times.Once);
    }
}
