using System;
using System.Threading;
using System.Threading.Tasks;
using SportDJ.Commons.Extensions;
using SportDJ.Commons.Interfaces;
using SportDJ.Commons.Models.Records;
using SportDJ.Commons.Mvvm;

namespace SportDJ.Modules.DefinitionsModule.ViewModels;

/// <summary>
/// One assignable key of the controls (e.g. pause), shown as one row in the settings of the controls.
/// The MIDI key is optional, as not every control has one (e.g. the screen change).
/// </summary>
public class ControlKeyViewModel
    : BindableBase
{
    #region Private Fields

    private const string KeyboardHint = "Press a key...";
    private const string MidiHint = "Press a MIDI key...";
    private const string NoKey = "None";

    private readonly IControllerService? controllerService;
    private readonly IDispatcherService? dispatcherService;
    private readonly Func<Key>? getKey;
    private readonly Func<string?> getKeyCode;
    private readonly IKeyboardService keyboardService;
    private readonly Action<Key>? setKey;
    private readonly Action<string> setKeyCode;

    private bool isListeningMidi;
    private CancellationTokenSource? midiSource;

    #endregion Private Fields

    #region Public Constructors

    public ControlKeyViewModel(string title, Func<string?> getKeyCode, Action<string> setKeyCode,
        IKeyboardService keyboardService, IControllerService? controllerService = default,
        IDispatcherService? dispatcherService = default, Func<Key>? getKey = default,
        Action<Key>? setKey = default)
    {
        this.controllerService = controllerService;
        this.dispatcherService = dispatcherService;
        this.getKey = getKey;
        this.getKeyCode = getKeyCode ?? throw new ArgumentNullException(nameof(getKeyCode));
        this.keyboardService = keyboardService;
        this.setKey = setKey;
        this.setKeyCode = setKeyCode ?? throw new ArgumentNullException(nameof(setKeyCode));

        Title = title;

        ListenCommand = new DelegateCommand(
            executeMethod: ToggleListening);

        ClearCommand = new DelegateCommand(
            executeMethod: Clear);

        ListenMidiCommand = new DelegateCommand(
            executeMethod: ToggleMidi);

        ClearMidiCommand = new DelegateCommand(
            executeMethod: ClearMidi);
    }

    #endregion Public Constructors

    #region Public Properties

    public DelegateCommand ClearCommand { get; }

    public DelegateCommand ClearMidiCommand { get; }

    public bool HasKey => !IsListening
        && !string.IsNullOrWhiteSpace(KeyCode);

    public bool IsListening => keyboardService?.IsListening(this) == true;

    public bool IsListeningMidi => isListeningMidi;

    public bool IsMidiSupported => controllerService != default
        && getKey != default
        && setKey != default;

    public string KeyboardText => IsListening
        ? KeyboardHint
        : NoKey;

    public string? KeyCode => getKeyCode();

    public DelegateCommand ListenCommand { get; }

    public DelegateCommand ListenMidiCommand { get; }

    public string MidiText => IsListeningMidi
        ? MidiHint
        : getKey?.Invoke().GetText() ?? NoKey;

    public string Title { get; }

    #endregion Public Properties

    #region Public Methods

    // Takes the key, the assignment is ended by the caller
    public void Assign(string keyCode)
    {
        setKeyCode(keyCode);

        Refresh();
    }

    // Pending keyboard and MIDI assignments are dropped
    public void Cancel()
    {
        CancelMidi();

        keyboardService?.End(this);

        Refresh();
    }

    public void Refresh()
    {
        RaisePropertyChanged(nameof(HasKey));
        RaisePropertyChanged(nameof(IsListening));
        RaisePropertyChanged(nameof(IsListeningMidi));
        RaisePropertyChanged(nameof(KeyboardText));
        RaisePropertyChanged(nameof(KeyCode));
        RaisePropertyChanged(nameof(MidiText));
    }

    #endregion Public Methods

    #region Private Methods

    private void CancelMidi()
    {
        try
        {
            midiSource?.Cancel();
        }
        catch (ObjectDisposedException)
        {
            // The listener has already finished
        }
    }

    private void Clear()
    {
        // An empty text instead of null, otherwise the default key comes back after loading
        setKeyCode(string.Empty);

        Cancel();
    }

    private void ClearMidi()
    {
        if (IsMidiSupported)
        {
            CancelMidi();

            setKey?.Invoke(default);

            Refresh();
        }
    }

    private async Task ListenMidiAsync()
    {
        // Replaces a pending keyboard or MIDI assignment
        keyboardService?.End(this);

        CancelMidi();

        var source = new CancellationTokenSource();

        midiSource = source;
        isListeningMidi = true;

        Refresh();

        try
        {
            var key = await controllerService!.ListenAsync(
                cancellationToken: source.Token);

            setKey?.Invoke(key);
        }
        catch (OperationCanceledException)
        {
            // Listening was replaced by another assignment, cancelled or the controller was closed
        }
        finally
        {
            // A replaced listener must not reset the state of its successor
            if (ReferenceEquals(midiSource, source))
            {
                midiSource = default;
                isListeningMidi = false;
            }

            source.Dispose();

            RefreshOnUi();
        }
    }

    // The listener finishes on the thread of the MIDI input
    private void RefreshOnUi()
    {
        if (dispatcherService != default)
        {
            dispatcherService.Post(Refresh);
        }
        else
        {
            Refresh();
        }
    }

    private void ToggleListening()
    {
        if (IsListening)
        {
            Cancel();
        }
        else
        {
            CancelMidi();

            keyboardService?.Begin(this);

            Refresh();
        }
    }

    private void ToggleMidi()
    {
        if (!IsMidiSupported)
        {
            return;
        }

        if (IsListeningMidi)
        {
            CancelMidi();
        }
        else
        {
            _ = ListenMidiAsync();
        }
    }

    #endregion Private Methods
}
