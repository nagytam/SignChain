# SignChain

A blockchain library for .NET 11 where the policy is itself stored in the chain. A block is accepted
only when it carries enough valid ECDSA P-256 signatures from the members the chain's current policy
authorizes. Nodes on a network replicate the chain and run the signing protocol.

## Install

```
dotnet add package SignChain
```

A command-line tool, `signchain`, is published as the `SignChain.Cli` .NET tool:
`dotnet tool install --global SignChain.Cli`.

## Model

- **Members (M):** signing keys with an algorithm. A member's ID is the SHA-256 fingerprint of its public key.
- **Signature algorithms:** the policy lists the algorithms member keys may use. The default allows
  quantum-safe algorithms only: ML-DSA-44/65/87 (FIPS 204) and SLH-DSA-SHA2-128s (FIPS 205).
  ECDSA P-256 is available but is classical, so a policy must allow it explicitly. Members whose algorithm
  is not allowed cannot be in the policy, and blocks signed with a disallowed algorithm are rejected.
- **Policy:** threshold **N** (data blocks), policy threshold **P** (policy blocks, with **P > N**), the
  members, and the allowed signature algorithms.
  Both must be a strict majority of M, so two quorums always overlap.
- **Chain rules:** fixed in the genesis block and not changeable by policy blocks: member-count bounds,
  minimum threshold, and the maximum number of changes per policy block. Changing the allowed algorithms
  counts as one change.
- **Blocks:** index, previous hash, kind (`data` or `policy`), UTC timestamp and payload. The hash covers
  the index, previous hash, kind, timestamp, the payload's size and SHA-256 digest, and the optional file
  name. Signatures are not part of the hash.
- **Timestamps:** every block, genesis included, carries an RFC 3161 timestamp token over its hash, issued
  by a time-stamping authority. The default is FreeTSA (`https://freetsa.org/tsr`); any RFC 3161 service
  can be configured. If the authority cannot be reached, `LocalTimestampAuthority` issues the token instead:
  it uses this machine's clock and a local self-signed ECDSA P-256 certificate, so no third party vouches for
  the time. The browser app is in this position: FreeTSA's answer to a CORS preflight is HTTP 403 with no
  `Access-Control-Allow-Origin` header, so browsers block the request and every browser-made block gets the
  local token. The token is not part of the hash and signatures do not cover it. A block without a valid
  token is rejected.
  The Editor's Blocks table shows each block's time source: **This device** when the local service stamped it,
  **Third party** otherwise. The block view names the signer, taken from the token's certificate.
  The browser app's live setup therefore labels its blocks **This device** until FreeTSA answers browsers.
  - **Trust limits.** `TimestampVerifier` checks that a token covers the block's hash and that its signing
    certificate has the time-stamping usage and signed the token. It does not check that the certificate chains to
    a trusted authority, and it does not compare the token's `genTime` with the block timestamp. The token is not
    signed, so anyone who can replace a block's token can attach one from a self-made certificate. A token proves a
    time only to a reader who already trusts its signer. The **Third party** label shows the certificate's
    subject name; it does not verify that name.
- **Genesis:** block 0 is a policy block that defines the initial policy and rules. It must be signed by P
  members of that policy. Nodes pin its hash.
- **Policy blocks:** the payload is the new policy. It must be signed by P members of the policy in effect
  before it, and it takes effect from the next block on.
- **Proposers:** the proposer for index i is the member at position i mod M of the current policy.
- **Journal:** a member signs at most one block per index. Each choice is written to `journal.txt` before
  the signature is sent, so a restarted node cannot sign a second block for the same index.

## On-disk layout

```
chain/
  chain.txt                 textual chain: header and ordered block hashes
  blocks/
    00000000.block          genesis (policy block)
    00000001.block          ...
  payloads/
    <sha256>.bin            payload bytes, named by their SHA-256 digest
node/
  chain/                    the node's replica (chain.txt + blocks/)
  journal.txt               "index hash" lines: what this node has signed
```

`chain.txt`:

```
SIGNCHAIN 2
block: 0 <hash>
block: 1 <hash>
```

A policy block's payload (stored in `payloads/`) is text like:

```
threshold: 3
policy-threshold: 4
algorithms: ml-dsa-44 ml-dsa-65 ml-dsa-87 slh-dsa-sha2-128s
member: <fingerprint> ml-dsa-65 <base64 SubjectPublicKeyInfo>
...
rules: min-members=3 max-members=64 min-threshold=2 max-changes=1
```

The `rules` line appears only in the genesis block.

## Archive format (`.signchain`)

A chain or node folder can be packed into one file with the `.signchain` extension. The file is a ZIP
archive (deflate compressed) of every file in the folder: `chain.txt`, `blocks/*.block`, `payloads/*.bin`, and
for a node `journal.txt` and its replica. A marker entry, `signchain.txt`, holds the format header
`SIGNCHAIN-ARCHIVE 1`. Unpacking restores the folder exactly, without the marker.

Unpacking checks every entry before it writes anything: entry names must be relative paths inside the
target folder, with no duplicates. The target folder must be empty or absent, and existing files are never
overwritten. Run `chain verify` after unpacking.

```
signchain archive pack --dir mychain --out mychain.signchain
signchain archive unpack --file mychain.signchain --dir restored
```

A block file (its payload is in `payloads/<payload-sha256>.bin`):

```
SIGNCHAIN-BLOCK 1
index: 1
previous: <hash of block 0>
kind: data
timestamp: 2026-12-13T10:00:00.0000000+00:00
payload-size: 12
payload-sha256: <sha256 hex of the payload>
file-name: report.pdf                 (optional; only for file payloads)
hash: <sha256 hex>
rfc3161: <base64 DER RFC 3161 TimeStampToken over the hash>
signature: <fingerprint> <base64 signature>
```

## Usage

```csharp
using SignChain;

// Keys default to ML-DSA-65; the policy defaults to quantum-safe algorithms only.
var keys = Enumerable.Range(0, 5).Select(_ => SigningKey.Generate()).ToArray();
var policy = new SigningPolicy(threshold: 3, policyThreshold: 4, keys.Select(k => k.Member));

// Allowing a classical algorithm explicitly:
// new SigningPolicy(3, 4, members, new[] { SignatureAlgorithm.EcdsaP256, SignatureAlgorithm.MlDsa65 });

// The time-stamping authority. FreeTSA is the default; any RFC 3161 service works.
// If it is unavailable, the local service signs the token instead.
var authority = new FallbackTimestampAuthority(Rfc3161TimestampAuthority.FreeTsa, new LocalTimestampAuthority());

// Genesis: signed by P = 4 members, then timestamped
var genesis = Chain.CreateGenesis(policy, ChainRules.Default, keys.Take(4));
await genesis.StampAsync(authority);

// Single chain
var chain = Chain.Create("path/to/chain", genesis);
var block = Block.Create(chain.NextIndex, chain.TipHash, "pay 10 to Dana");
foreach (var k in keys.Take(3)) block.Sign(k);
await block.StampAsync(authority);
chain.Append(block);

// Distributed: nodes on a network; the proposer's authority stamps the blocks it proposes
var network = new Network();
var node = Node.Start(network, "path/to/node0", keys[0], genesis, authority);
await node.ProposeData("pay 10"); // only the scheduled proposer may call this
network.Run();                    // deliver messages until quiet
```

## Protocol (per block)

1. The proposer creates the block, timestamps it, and sends its unsigned content to all members.
2. A member that accepts the content signs it, journals the choice, and sends a vote.
3. The proposer collects votes until the block has N signatures (or P for policy blocks), then appends it
   and broadcasts the commit to all nodes.
4. A node that is behind requests the missing blocks with a sync request.
5. A stalled proposal is resent with `RebroadcastPending()` once members return.

## Safety limits

A block with N signatures from a majority is safe against forks only while no member signs two blocks for
the same index. The journal enforces this for honest members. A Byzantine member can still sign two blocks
itself. Two conflicting blocks can both reach N when `2N − M` is not larger than the number of such members.
Choose N and P so that `2N − M` exceeds the number of members you expect to misbehave.

## Tests

```
dotnet test SignChain.slnx
```

The MSTest project is in `tests/SignChain.Tests`.

## Deploying the web app

`.github/workflows/deploy-web.yml` publishes `SignChain.Web` and copies the static files to
`/home/tamas/www/signchain` on the tnagy.app host, where nginx serves them at `/signchain/`. It runs after the CI workflow succeeds on `main`, and can be started
by hand from the Actions tab. The copy uses `rsync --delete`, so the folder mirrors the build exactly.

The `tnagy.app` GitHub environment must provide:

- variable `TNAGY_APP_HOST`: the host name or address
- variable `TNAGY_APP_USER`: the SSH user, which must be able to write to `/home/tamas/www/signchain`
- secret `TNAGY_APP_SSH_KEY`: a private key whose public half is in the user's `~/.ssh/authorized_keys` on the host
- secret `TNAGY_APP_KNOWN_HOSTS`: the host's public keys, for example the output of `ssh-keyscan <host>`
