using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows.Input;
using Microsoft.Maui.Controls;
using SignChain;
using SignChain.Maui.Services;

namespace SignChain.Maui.ViewModels;

/// <summary>State and commands for the main page. The chain work itself is in <see cref="ChainService"/>.</summary>
public sealed class MainViewModel : INotifyPropertyChanged
{
    private readonly ChainService _chains;
    private string _chainDirectory;
    private string _keysDirectory;
    private string _archivePath;
    private string _genesisHash = string.Empty;
    private string _openGenesisHash = string.Empty;
    private string _tipHash = string.Empty;
    private string _members = "5";
    private string _threshold = "3";
    private string _policyThreshold = "4";
    private string _minMembers = ChainRules.Default.MinMembers.ToString();
    private string _maxMembers = ChainRules.Default.MaxMembers.ToString();
    private string _minThreshold = ChainRules.Default.MinThreshold.ToString();
    private string _maxChanges = ChainRules.Default.MaxChangesPerPolicyBlock.ToString();
    private string _selectedAlgorithm = AlgorithmName(SignatureAlgorithm.MlDsa65);
    private string _payload = string.Empty;
    private bool _useFilePayload;
    private string _payloadFile = string.Empty;
    private string _removeFingerprints = string.Empty;
    private string _addMembers = string.Empty;
    private string _generateCount = "0";
    private string _generateAlgorithm = AlgorithmName(SignatureAlgorithm.MlDsa65);
    private string _newThreshold = string.Empty;
    private string _newPolicyThreshold = string.Empty;
    private BlockView? _selectedBlock;
    private string _blockDetail = string.Empty;
    private string _summary = "No chain open.";
    private string _rules = string.Empty;
    private string _allowedAlgorithms = string.Empty;
    private string _status = "Create a chain, or open an existing one.";
    private bool _busy;

    public MainViewModel(ChainService chains, string dataRoot)
    {
        _chains = chains;
        _chainDirectory = Path.Combine(dataRoot, "chain");
        _keysDirectory = Path.Combine(dataRoot, "keys");
        _archivePath = Path.Combine(dataRoot, "chain" + ChainService.ArchiveExtension);

        Algorithms = new ObservableCollection<string>(
            SignatureAlgorithms.All
                .Select(AlgorithmName)
                .OrderBy(name => SignatureAlgorithms.IsQuantumSafe(SignatureAlgorithms.Parse(name)) ? 0 : 1)
                .ThenBy(name => name, StringComparer.Ordinal));

        CreateCommand = new Command(() => _ = RunAsync(CreateAsync));
        OpenCommand = new Command(() => _ = RunAsync(OpenAsync));
        ImportCommand = new Command(() => _ = RunAsync(ImportAsync));
        ExportCommand = new Command(() => _ = RunAsync(ExportAsync));
        AppendCommand = new Command(() => _ = RunAsync(AppendAsync));
        PolicyChangeCommand = new Command(() => _ = RunAsync(PolicyChangeAsync));
        VerifyCommand = new Command(() => _ = RunAsync(VerifyAsync));
        TimestampCommand = new Command(() => _ = RunAsync(TimestampAsync));
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>Key algorithms offered on the forms; names as the command-line tool prints them.</summary>
    public ObservableCollection<string> Algorithms { get; }

    public ObservableCollection<BlockView> Blocks { get; } = new();

    /// <summary>Members of the open chain's current policy.</summary>
    public ObservableCollection<MemberView> Roster { get; } = new();

    public ICommand CreateCommand { get; }

    public ICommand OpenCommand { get; }

    public ICommand ImportCommand { get; }

    public ICommand ExportCommand { get; }

    public ICommand AppendCommand { get; }

    public ICommand PolicyChangeCommand { get; }

    public ICommand VerifyCommand { get; }

    public ICommand TimestampCommand { get; }

    public string ChainDirectory
    {
        get => _chainDirectory;
        set => Set(ref _chainDirectory, value);
    }

    public string KeysDirectory
    {
        get => _keysDirectory;
        set => Set(ref _keysDirectory, value);
    }

    /// <summary>The <c>.signchain</c> file to import from or export to.</summary>
    public string ArchivePath
    {
        get => _archivePath;
        set => Set(ref _archivePath, value);
    }

    /// <summary>Optional genesis hash. When given, the chain must start from that block.</summary>
    public string GenesisHash
    {
        get => _genesisHash;
        set => Set(ref _genesisHash, value);
    }

    /// <summary>Genesis hash of the open chain.</summary>
    public string OpenGenesisHash
    {
        get => _openGenesisHash;
        private set => Set(ref _openGenesisHash, value);
    }

    /// <summary>Hash of the chain's last block.</summary>
    public string TipHash
    {
        get => _tipHash;
        private set => Set(ref _tipHash, value);
    }

    /// <summary>Members M, as typed in the form.</summary>
    public string Members
    {
        get => _members;
        set => Set(ref _members, value);
    }

    /// <summary>Data-block threshold N, as typed in the form.</summary>
    public string Threshold
    {
        get => _threshold;
        set => Set(ref _threshold, value);
    }

    /// <summary>Policy threshold P, as typed in the form.</summary>
    public string PolicyThreshold
    {
        get => _policyThreshold;
        set => Set(ref _policyThreshold, value);
    }

    public string MinMembers
    {
        get => _minMembers;
        set => Set(ref _minMembers, value);
    }

    public string MaxMembers
    {
        get => _maxMembers;
        set => Set(ref _maxMembers, value);
    }

    public string MinThreshold
    {
        get => _minThreshold;
        set => Set(ref _minThreshold, value);
    }

    public string MaxChanges
    {
        get => _maxChanges;
        set => Set(ref _maxChanges, value);
    }

    /// <summary>Key algorithm for the members of a new chain. The policy allows it with the quantum-safe defaults.</summary>
    public string SelectedAlgorithm
    {
        get => _selectedAlgorithm;
        set => Set(ref _selectedAlgorithm, value);
    }

    /// <summary>Text recorded by a new data block, when <see cref="UseFilePayload"/> is off.</summary>
    public string Payload
    {
        get => _payload;
        set => Set(ref _payload, value);
    }

    /// <summary>Record a file instead of the text.</summary>
    public bool UseFilePayload
    {
        get => _useFilePayload;
        set
        {
            if (Set(ref _useFilePayload, value))
            {
                Raise(nameof(TextPayloadVisible));
                Raise(nameof(FilePayloadVisible));
            }
        }
    }

    /// <summary>Whether the text box of the new data block is shown.</summary>
    public bool TextPayloadVisible => !UseFilePayload;

    /// <summary>Whether the file box of the new data block is shown.</summary>
    public bool FilePayloadVisible => UseFilePayload;

    /// <summary>The file a new data block records, when <see cref="UseFilePayload"/> is on.</summary>
    public string PayloadFile
    {
        get => _payloadFile;
        set => Set(ref _payloadFile, value);
    }

    /// <summary>Fingerprints of members to remove, separated by commas or spaces.</summary>
    public string RemoveFingerprints
    {
        get => _removeFingerprints;
        set => Set(ref _removeFingerprints, value);
    }

    /// <summary>Member lines (<c>fingerprint algorithm public-key</c>) of members to add, one per line.</summary>
    public string AddMembers
    {
        get => _addMembers;
        set => Set(ref _addMembers, value);
    }

    /// <summary>How many new members to generate into the keys folder.</summary>
    public string GenerateCount
    {
        get => _generateCount;
        set => Set(ref _generateCount, value);
    }

    public string GenerateAlgorithm
    {
        get => _generateAlgorithm;
        set => Set(ref _generateAlgorithm, value);
    }

    /// <summary>Threshold N of the new policy, as typed in the form.</summary>
    public string NewThreshold
    {
        get => _newThreshold;
        set => Set(ref _newThreshold, value);
    }

    /// <summary>Threshold P of the new policy, as typed in the form.</summary>
    public string NewPolicyThreshold
    {
        get => _newPolicyThreshold;
        set => Set(ref _newPolicyThreshold, value);
    }

    /// <summary>The block selected in the list. Its file text is shown in <see cref="BlockDetail"/>.</summary>
    public BlockView? SelectedBlock
    {
        get => _selectedBlock;
        set
        {
            Set(ref _selectedBlock, value);
            BlockDetail = value is null ? string.Empty : LoadBlockDetail(value.Index);
        }
    }

    public string BlockDetail
    {
        get => _blockDetail;
        private set => Set(ref _blockDetail, value);
    }

    public string Summary
    {
        get => _summary;
        private set => Set(ref _summary, value);
    }

    /// <summary>The chain rules fixed in the genesis block.</summary>
    public string Rules
    {
        get => _rules;
        private set => Set(ref _rules, value);
    }

    /// <summary>The signature algorithms the policy allows.</summary>
    public string AllowedAlgorithms
    {
        get => _allowedAlgorithms;
        private set => Set(ref _allowedAlgorithms, value);
    }

    public string Status
    {
        get => _status;
        private set => Set(ref _status, value);
    }

    public bool IsBusy
    {
        get => _busy;
        private set => Set(ref _busy, value);
    }

    private async Task CreateAsync()
    {
        var rules = new ChainRules(
            ParseNumber(MinMembers, "Minimum members"),
            ParseNumber(MaxMembers, "Maximum members"),
            ParseNumber(MinThreshold, "Minimum threshold"),
            ParseNumber(MaxChanges, "Maximum changes per policy block"));
        var options = new NewChainOptions(
            ChainDirectory,
            KeysDirectory,
            ParseNumber(Members, "Members"),
            ParseNumber(Threshold, "Signatures per block (N)"),
            ParseNumber(PolicyThreshold, "Signatures per policy change (P)"),
            SignatureAlgorithms.Parse(SelectedAlgorithm),
            rules);

        Show(await _chains.CreateChainAsync(options));
        Status = $"Created the chain. Member keys are in {KeysDirectory}; keep that folder private.";
    }

    private Task OpenAsync()
    {
        Show(_chains.OpenChain(ChainDirectory, GenesisHash));
        Status = "Chain opened.";
        return Task.CompletedTask;
    }

    private Task ImportAsync()
    {
        Show(_chains.ImportArchive(ArchivePath, ChainDirectory, GenesisHash));
        Status = "Archive unpacked and opened.";
        return Task.CompletedTask;
    }

    private Task ExportAsync()
    {
        _chains.ExportArchive(ChainDirectory, ArchivePath);
        Status = $"Archive written to {ArchivePath}.";
        return Task.CompletedTask;
    }

    private async Task AppendAsync()
    {
        var snapshot = UseFilePayload
            ? await _chains.AppendFileAsync(ChainDirectory, KeysDirectory, PayloadFile.Trim())
            : await _chains.AppendTextAsync(ChainDirectory, KeysDirectory, Payload.Trim());
        Show(snapshot);
        if (!UseFilePayload)
        {
            Payload = string.Empty;
        }
        Status = "Block signed, stamped and appended.";
    }

    private async Task PolicyChangeAsync()
    {
        var options = new PolicyChangeOptions(
            SplitList(RemoveFingerprints),
            AddMembers.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries),
            ParseNumber(GenerateCount, "Members to generate"),
            SignatureAlgorithms.Parse(GenerateAlgorithm),
            ParseNumber(NewThreshold, "New N"),
            ParseNumber(NewPolicyThreshold, "New P"));

        Show(await _chains.PolicyChangeAsync(ChainDirectory, KeysDirectory, options));
        RemoveFingerprints = string.Empty;
        AddMembers = string.Empty;
        GenerateCount = "0";
        Status = "Policy block signed, stamped and appended.";
    }

    private Task VerifyAsync()
    {
        var errors = _chains.Verify(ChainDirectory, GenesisHash);
        Status = errors.Count == 0 ? "The chain is valid." : "Invalid: " + string.Join("; ", errors);
        return Task.CompletedTask;
    }

    private async Task TimestampAsync()
    {
        var count = await _chains.AddMissingTimestampsAsync(ChainDirectory);
        Show(_chains.OpenChain(ChainDirectory, GenesisHash));
        Status = count == 0
            ? "Every block already has a timestamp."
            : $"Added timestamps to {count} block(s).";
    }

    /// <summary>Runs a command, reporting any error in <see cref="Status"/> instead of crashing the page.</summary>
    private async Task RunAsync(Func<Task> action)
    {
        IsBusy = true;
        try
        {
            await action();
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            Status = ex.Message;
        }
        finally
        {
            IsBusy = false;
        }
    }

    private void Show(ChainSnapshot snapshot)
    {
        Blocks.Clear();
        foreach (var block in snapshot.Blocks)
        {
            Blocks.Add(block);
        }

        Roster.Clear();
        foreach (var member in snapshot.Roster)
        {
            Roster.Add(member);
        }

        ChainDirectory = snapshot.Directory;
        Summary = $"{snapshot.Blocks.Count} blocks · {snapshot.Threshold} of {snapshot.Members} signs data blocks · " +
                  $"{snapshot.PolicyThreshold} of {snapshot.Members} signs policy changes";
        OpenGenesisHash = snapshot.GenesisHash;
        TipHash = snapshot.TipHash;
        Rules = snapshot.Rules;
        AllowedAlgorithms = string.Join(", ", snapshot.AllowedAlgorithms);
        // The policy form starts from the policy in effect.
        NewThreshold = snapshot.Threshold.ToString();
        NewPolicyThreshold = snapshot.PolicyThreshold.ToString();
        SelectedBlock = null;
    }

    private string LoadBlockDetail(long index)
    {
        try
        {
            return _chains.BlockText(ChainDirectory, index);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return ex.Message;
        }
    }

    private static string AlgorithmName(SignatureAlgorithm algorithm) => SignatureAlgorithms.ToName(algorithm);

    private static List<string> SplitList(string text) =>
        text.Split([',', ' ', '\n', '\t'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList();

    private static int ParseNumber(string text, string field) =>
        int.TryParse(text.Trim(), out var value)
            ? value
            : throw new InvalidOperationException($"{field} must be a whole number.");

    /// <summary>Sets the field and reports the change. Returns false when the value was already set.</summary>
    private bool Set<T>(ref T field, T value, [CallerMemberName] string? name = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value))
        {
            return false;
        }

        field = value;
        Raise(name);
        return true;
    }

    private void Raise(string? name) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}
