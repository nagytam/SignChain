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
    private string _members = "5";
    private string _threshold = "3";
    private string _policyThreshold = "4";
    private bool _classicalKeys;
    private string _payload = string.Empty;
    private string _summary = "No chain open.";
    private string _status = "Create a chain, or open an existing one.";
    private bool _busy;

    public MainViewModel(ChainService chains, string dataRoot)
    {
        _chains = chains;
        _chainDirectory = Path.Combine(dataRoot, "chain");
        _keysDirectory = Path.Combine(dataRoot, "keys");

        CreateCommand = new Command(() => _ = RunAsync(CreateAsync));
        OpenCommand = new Command(() => _ = RunAsync(OpenAsync));
        AppendCommand = new Command(() => _ = RunAsync(AppendAsync));
        VerifyCommand = new Command(() => _ = RunAsync(VerifyAsync));
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public ObservableCollection<BlockView> Blocks { get; } = new();

    public ICommand CreateCommand { get; }

    public ICommand OpenCommand { get; }

    public ICommand AppendCommand { get; }

    public ICommand VerifyCommand { get; }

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

    /// <summary>Use ECDSA P-256 keys (classical, not quantum-safe) instead of ML-DSA-65.</summary>
    public bool ClassicalKeys
    {
        get => _classicalKeys;
        set => Set(ref _classicalKeys, value);
    }

    public string Payload
    {
        get => _payload;
        set => Set(ref _payload, value);
    }

    public string Summary
    {
        get => _summary;
        private set => Set(ref _summary, value);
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
        var options = new NewChainOptions(
            ChainDirectory,
            KeysDirectory,
            ParseNumber(Members, "Members"),
            ParseNumber(Threshold, "Signatures per block (N)"),
            ParseNumber(PolicyThreshold, "Signatures per policy change (P)"),
            ClassicalKeys ? SignatureAlgorithm.EcdsaP256 : SignatureAlgorithm.MlDsa65);

        Show(await _chains.CreateChainAsync(options));
        Status = $"Created the chain. Member keys are in {KeysDirectory}; keep that folder private.";
    }

    private Task OpenAsync()
    {
        Show(_chains.OpenChain(ChainDirectory));
        Status = "Chain opened.";
        return Task.CompletedTask;
    }

    private async Task AppendAsync()
    {
        var text = Payload.Trim();
        Show(await _chains.AppendTextAsync(ChainDirectory, KeysDirectory, text));
        Payload = string.Empty;
        Status = "Block signed, stamped and appended.";
    }

    private Task VerifyAsync()
    {
        var errors = _chains.Verify(ChainDirectory);
        Status = errors.Count == 0 ? "The chain is valid." : "Invalid: " + string.Join("; ", errors);
        return Task.CompletedTask;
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

        ChainDirectory = snapshot.Directory;
        Summary = $"{snapshot.Blocks.Count} blocks · {snapshot.Threshold} of {snapshot.Members} signs data blocks · " +
                  $"{snapshot.PolicyThreshold} of {snapshot.Members} signs policy changes";
    }

    private static int ParseNumber(string text, string field) =>
        int.TryParse(text.Trim(), out var value)
            ? value
            : throw new InvalidOperationException($"{field} must be a whole number.");

    private void Set<T>(ref T field, T value, [CallerMemberName] string? name = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value))
        {
            return;
        }

        field = value;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    }
}
