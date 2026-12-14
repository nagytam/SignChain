using SignChain;

namespace SignChain.Tests;

/// <summary>Five nodes on an in-process network, each with its own folder and replica.</summary>
internal sealed class Cluster : IDisposable
{
    public Cluster(int members = 5, int threshold = 3, int policyThreshold = 4)
    {
        Folder = new TempFolder();
        Keys = TestData.Keys(members);
        Policy = TestData.Policy(threshold, policyThreshold, Keys);
        Genesis = TestData.Genesis(Policy, Keys);
        for (var i = 0; i < members; i++)
        {
            Nodes.Add(StartNode(i));
        }
    }

    public TempFolder Folder { get; }
    public Network Network { get; } = new();
    public SigningKey[] Keys { get; }
    public SigningPolicy Policy { get; }
    public Block Genesis { get; }
    public List<Node> Nodes { get; } = new();

    public Node At(int index) => Nodes[index];

    /// <summary>The node that proposes the next block.</summary>
    public Node NextProposer() => Nodes.Single(n => n.IsProposerFor(At(0).Replica.NextIndex));

    public void SetOnline(bool online, params int[] nodes)
    {
        foreach (var i in nodes)
        {
            Network.SetOnline(Nodes[i].Id, online);
        }
    }

    /// <summary>Restarts a node from its folder, as after a crash. The old node is released first, as a dead process would be.</summary>
    public Node Restart(int index)
    {
        Nodes[index].Dispose();
        Nodes[index] = StartNode(index);
        return Nodes[index];
    }

    public string DirectoryOf(int index) => Path.Combine(Folder.Path, "node" + index);

    private Node StartNode(int index) => Node.Start(Network, DirectoryOf(index), Keys[index], Genesis, TestData.Timestamps);

    public void Dispose()
    {
        foreach (var node in Nodes)
        {
            node.Dispose();
        }
        Folder.Dispose();
    }
}

[TestClass]
public sealed class NodeTests
{
    // The genesis block is index 0, so a fresh chain has NextIndex 1.
    private const long GenesisHeight = 1;

    private Cluster _cluster = null!;

    [TestInitialize]
    public void Setup() => _cluster = new Cluster();

    [TestCleanup]
    public void Cleanup() => _cluster.Dispose();

    private void ProposeDataAndRun(string payload)
    {
        _cluster.NextProposer().ProposeData(payload).GetAwaiter().GetResult();
        _cluster.Network.Run();
    }

    private void AssertAgreement(params int[] nodes)
    {
        var first = _cluster.At(nodes[0]).Replica;
        foreach (var i in nodes)
        {
            Assert.AreEqual(first.NextIndex, _cluster.At(i).Replica.NextIndex, $"node {i} height");
            Assert.AreEqual(first.TipHash, _cluster.At(i).Replica.TipHash, $"node {i} tip");
        }
    }

    [TestMethod]
    public void Blocks_are_committed_by_rotating_proposers_on_every_node()
    {
        ProposeDataAndRun("first");
        ProposeDataAndRun("second");
        ProposeDataAndRun("third");

        AssertAgreement(0, 1, 2, 3, 4);
        Assert.AreEqual(GenesisHeight + 3, _cluster.At(0).Replica.NextIndex);
        Assert.IsTrue(_cluster.At(0).Replica.Validate().IsValid);
    }

    [TestMethod]
    public async Task Only_the_scheduled_proposer_can_propose()
    {
        var notProposer = _cluster.Nodes.First(n => !n.IsProposerFor(_cluster.At(0).Replica.NextIndex));

        await Assert.ThrowsAsync<SignChainException>(() => notProposer.ProposeData("sneaky"));
    }

    [TestMethod]
    public void Proposals_from_non_proposers_are_ignored()
    {
        var index = _cluster.At(0).Replica.NextIndex;
        var impostor = _cluster.Nodes.First(n => !n.IsProposerFor(index));
        var target = _cluster.At(0);
        var forged = TestData.Stamp(Block.Create(index, _cluster.At(0).Replica.TipHash, "forged"));

        _cluster.Network.Send(impostor.Id, target.Id, new ProposalMessage(forged.ToText(), forged.Payload));
        _cluster.Network.Run();

        Assert.IsNull(target.SignedHash(index));
        Assert.AreEqual(GenesisHeight, target.Replica.NextIndex);
    }

    [TestMethod]
    public void Lagging_node_catches_up_after_being_offline()
    {
        _cluster.SetOnline(false, 3, 4);
        ProposeDataAndRun("while 3 and 4 are offline");

        Assert.AreEqual(GenesisHeight + 1, _cluster.At(0).Replica.NextIndex);
        Assert.AreEqual(GenesisHeight, _cluster.At(3).Replica.NextIndex);

        _cluster.SetOnline(true, 3, 4);
        _cluster.At(3).RequestSync(_cluster.At(0).Id);
        _cluster.At(4).RequestSync(_cluster.At(0).Id);
        _cluster.Network.Run();

        AssertAgreement(0, 1, 2, 3, 4);
    }

    [TestMethod]
    public void Chain_halts_without_a_data_quorum_and_recovers_when_members_return()
    {
        _cluster.SetOnline(false, 2, 3, 4);
        ProposeDataAndRun("no quorum");

        Assert.AreEqual(GenesisHeight, _cluster.At(0).Replica.NextIndex);
        Assert.AreEqual(GenesisHeight, _cluster.At(1).Replica.NextIndex);

        _cluster.SetOnline(true, 2, 3, 4);
        _cluster.NextProposer().RebroadcastPending();
        _cluster.Network.Run();

        AssertAgreement(0, 1, 2, 3, 4);
        Assert.AreEqual(GenesisHeight + 1, _cluster.At(0).Replica.NextIndex);
    }

    [TestMethod]
    public void Policy_change_stalls_with_only_the_data_threshold_of_signatures()
    {
        _cluster.SetOnline(false, 3, 4);
        _cluster.NextProposer().ProposePolicy(TestData.Policy(3, 5, _cluster.Keys)).GetAwaiter().GetResult();
        _cluster.Network.Run();

        // Only 3 members signed (= N, below P = 4), so the policy change does not commit.
        for (var i = 0; i < 3; i++)
        {
            Assert.AreEqual(GenesisHeight, _cluster.At(i).Replica.NextIndex);
            Assert.AreEqual(4, _cluster.At(i).Replica.Policy.PolicyThreshold);
        }
    }

    [TestMethod]
    public void Policy_change_commits_with_the_policy_threshold_and_applies_to_all_nodes()
    {
        _cluster.SetOnline(false, 4);
        _cluster.NextProposer().ProposePolicy(TestData.Policy(3, 5, _cluster.Keys)).GetAwaiter().GetResult();
        _cluster.Network.Run();

        for (var i = 0; i < 4; i++)
        {
            Assert.AreEqual(GenesisHeight + 1, _cluster.At(i).Replica.NextIndex);
            Assert.AreEqual(5, _cluster.At(i).Replica.Policy.PolicyThreshold);
        }

        // Node 4 missed the commit; it catches up and applies the new policy.
        _cluster.SetOnline(true, 4);
        _cluster.At(4).RequestSync(_cluster.At(0).Id);
        _cluster.Network.Run();
        Assert.AreEqual(5, _cluster.At(4).Replica.Policy.PolicyThreshold);
        AssertAgreement(0, 1, 2, 3, 4);

        // Data blocks continue under the data threshold N = 3.
        ProposeDataAndRun("after the policy change");
        AssertAgreement(0, 1, 2, 3, 4);
    }

    [TestMethod]
    public void Restarted_node_does_not_sign_a_second_block_at_the_same_index()
    {
        // Node 1 proposes block A at index 1; with 0, 3 and 4 offline it only gets 2 signatures, so A does not commit.
        // Node 2 signs and journals A.
        _cluster.SetOnline(false, 0, 3, 4);
        var index = _cluster.At(1).Replica.NextIndex;
        _cluster.At(1).ProposeData("A").GetAwaiter().GetResult();
        _cluster.Network.Run();
        var signedA = _cluster.At(2).SignedHash(index);
        Assert.IsNotNull(signedA);

        var restarted = _cluster.Restart(2);
        Assert.AreEqual(signedA, restarted.SignedHash(index));

        // A conflicting, otherwise valid block B for the same index arrives from the same proposer after the restart.
        var blockB = TestData.Stamp(Block.Create(index, restarted.Replica.TipHash, "B"));
        _cluster.Network.Send(_cluster.At(1).Id, restarted.Id, new ProposalMessage(blockB.ToText(), blockB.Payload));
        _cluster.Network.Run();

        Assert.AreEqual(signedA, restarted.SignedHash(index));

        // The journal is locked while the node runs, so release the node before reading the file.
        restarted.Dispose();
        Assert.AreEqual(1, File.ReadAllLines(Path.Combine(_cluster.DirectoryOf(2), "journal.txt")).Length);
    }

    [TestMethod]
    public void Conflicting_votes_from_one_member_are_recorded_as_equivocation()
    {
        var observer = _cluster.At(1);
        var index = observer.Replica.NextIndex;
        var member = _cluster.Keys[2];

        var blockA = TestData.Stamp(Block.Create(index, observer.Replica.TipHash, "A"));
        blockA.Sign(member);
        var blockB = TestData.Stamp(Block.Create(index, observer.Replica.TipHash, "B"));
        blockB.Sign(member);

        observer.Receive(member.Member.Fingerprint, new VoteMessage(blockA.ToText(), blockA.Signatures[0], blockA.Payload));
        Assert.AreEqual(0, observer.Equivocations.Count);

        observer.Receive(member.Member.Fingerprint, new VoteMessage(blockB.ToText(), blockB.Signatures[0], blockB.Payload));

        Assert.AreEqual(1, observer.Equivocations.Count);
        Assert.AreEqual(member.Member.Fingerprint, observer.Equivocations[0].Signer);
        Assert.AreEqual(blockA.Hash, observer.Equivocations[0].FirstHash);
        Assert.AreEqual(blockB.Hash, observer.Equivocations[0].SecondHash);
    }

    [TestMethod]
    public void Node_restarts_from_disk_with_the_same_chain()
    {
        ProposeDataAndRun("persisted");
        var before = _cluster.At(2).Replica.TipHash;

        var restarted = _cluster.Restart(2);

        Assert.AreEqual(before, restarted.Replica.TipHash);
        Assert.AreEqual(GenesisHeight + 1, restarted.Replica.NextIndex);
    }
}
