# SignChain.Cli

`signchain` is a command-line tool for SignChain: a blockchain whose blocks are accepted only with
N-of-M signatures from the members of the chain's current policy. The policy is stored in the chain
and can be changed by policy blocks that need a higher threshold P.

## Install

```
dotnet tool install --global SignChain.Cli
```

## Quick start

```
# 1. Each member creates a key (ML-DSA-65 by default, quantum safe) and a member file
signchain key new --algorithm ml-dsa-65 --out alice.key --public alice.pub

# 2. The genesis block: threshold 3 of 5, policy threshold 4, signed by 4 members
signchain genesis create --threshold 3 --policy-threshold 4 \
    --member alice.pub --member bob.pub --member carol.pub --member dave.pub --member erin.pub \
    --sign alice.key --sign bob.key --sign carol.key --sign dave.key \
    --out genesis.block

# 3. Create the chain
signchain chain init --dir mychain --genesis genesis.block
signchain chain info --dir mychain

# 4. A data block: created, signed by N members, checked and appended
#    (every block gets an RFC 3161 timestamp when it is created; see --tsa below)
signchain block new --dir mychain --payload "pay 10 to Dana" --out pay.block
signchain block sign --file pay.block --key alice.key
signchain block sign --file pay.block --key bob.key
signchain block sign --file pay.block --key carol.key
signchain block check --dir mychain --file pay.block
signchain block append --dir mychain --file pay.block

# 5. Verify the whole chain
signchain chain verify --dir mychain --genesis-hash <genesis hash>
```

## Commands

| Command | Purpose |
| --- | --- |
| `algorithms` | List signature algorithms (`*` = quantum safe) |
| `key new --algorithm <alg> --out <file> [--public <file>]` | Create a signing key and its member file |
| `key public --key <file>` | Print a key's member line |
| `genesis create --threshold N --policy-threshold P --member <pub>... [--allow <alg>...] --sign <key>... --out <file>` | Create the signed genesis block |
| `chain init --dir <dir> --genesis <file>` | Create a chain from a genesis block |
| `chain info --dir <dir> [--genesis-hash <hash>]` | Show height, policy, algorithms and members |
| `chain verify --dir <dir> [--genesis-hash <hash>]` | Replay and verify the whole chain |
| `chain show --dir <dir> --index <n>` | Print one block |
| `chain timestamp --dir <dir> [--tsa <url>]` | Add a timestamp to every block that lacks one (for chains made before timestamps) |
| `archive pack --dir <dir> --out <file.signchain>` | Pack a chain or node folder into one `.signchain` file (ZIP) |
| `archive unpack --file <file.signchain> --dir <dir>` | Unpack an archive into an empty or new folder |
| `block new --dir <dir> (--payload <text> \| --payload-file <file>) --out <file>` | Create an unsigned data block at the next index |
| `policy change --dir <dir> --threshold N --policy-threshold P --member <pub>... [--allow <alg>...] --out <file>` | Create an unsigned policy block |
| `block sign --file <file> --key <key>` | Add a signature to a block file |
| `block check --dir <dir> --file <file>` | Check a block has enough signatures for its kind |
| `block append --dir <dir> --file <file>` | Append a signed block to the chain |

## Notes

- Key files contain the **private key in plain text**. They are created with owner-only permissions
  (on Unix). Keep them secret and never commit them.
- Existing files are never overwritten.
- **YubiKey.** A key can stay on a YubiKey: pass `--key yubikey:<slot>` wherever a key file is accepted
  (`block sign`, `genesis create --sign`, `key public`). The slot is a PIV slot with an ECDSA P-256 key and a
  certificate: 9a, 9c, 9d, 9e or 82 to 95. The key is ECDSA P-256, so the policy must allow it with
  `--allow ecdsa-p256`. The PIV PIN is asked for once per command, without echo. The private key never leaves the device.
- `--genesis-hash` pins the chain to a genesis block. Record the hash from `genesis create` or `chain info`
  and pass it on every command, so a replaced chain folder is detected.
- Timestamps: every block created by the tool gets an RFC 3161 timestamp token. The authority is FreeTSA
  by default. Use `--tsa <url>` on `genesis create`, `block new`, `policy change` and `chain timestamp`, or set
  the `SIGNCHAIN_TSA` environment variable. If the authority is unavailable, a local time-stamping service
  signs the token instead (its clock, its own certificate; no third party vouches for the time).
- Exit codes: `0` success, `1` a SignChain error (invalid block, signature, timestamp or chain), `2` a usage error.

The chain format and rules are described in the SignChain library README.
