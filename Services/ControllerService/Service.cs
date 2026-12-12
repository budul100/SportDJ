using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Xml.Serialization;
using Avalonia.Threading;
using NAudio.Midi;
using SportDJ.Commons.Enums;
using SportDJ.Commons.Events;
using SportDJ.Commons.Events.Aggregation;
using SportDJ.Commons.Interfaces;
using SportDJ.Commons.Logging;
using SportDJ.Commons.Models.Records;
using SportDJ.Commons.Models.Settings;
using SportDJ.Services.ControllerService.Assets;
using SportDJ.Services.ControllerService.Exceptions;
using SportDJ.Services.ControllerService.Extensions;
using SportDJ.Services.ControllerService.Leds;
using SportDJ.Services.ControllerService.Records;
using SportDJ.Services.ControllerService.Sysex;

namespace SportDJ.Services.ControllerService;

public partial class Service
    : IControllerService
{
    #region Private Fields

    private const int InitialUpdateWaitSeconds = 15;

    private static readonly System.Text.RegularExpressions.Regex duplicatePrefix = DuplicatePrefixRegex();
    private static readonly System.Text.RegularExpressions.Regex secondaryInput = SecondaryInputRegex();

    private readonly IEventAggregator eventAggregator;
    private readonly Task initialUpdate;

    // The colors the owners want to show, the latest one at the end
    private readonly List<(object Owner, Key Key, PlayerColorType ColorType)> ledColors = [];

    private readonly Lock lockLeds = new();
    private readonly IStorageService<Session> sessionService;

    private string? activeControllerId;

    private IEnumerable<Controller> controllers = [];
    private bool isDisposed;
    private LedDriver? ledDriver;
    private TaskCompletionSource<Key>? listenerTcs;
    private MidiIn? midiIn;
    private MidiOut? midiOut;
    private IEnumerable<Profile> profiles = [];
    private SysexInputBuffers? sysexBuffers;
    private byte[]? sysExFinal;
    private byte[]? sysExInit;

    #endregion Private Fields

    #region Public Constructors

    public Service(IEventAggregator eventAggregator, IStorageService<Session> sessionService)
    {
        this.eventAggregator = eventAggregator;
        this.sessionService = sessionService;

        eventAggregator?.GetEvent<AppInitializedEvent>().Subscribe(
            action: InitializeController,
            keepSubscriberReferenceAlive: true);

        eventAggregator?.GetEvent<SettingsLoadedEvent<Session>>().Subscribe(
            action: InitializeController,
            keepSubscriberReferenceAlive: true);

        // Reading the profiles and listing the MIDI devices takes a while, so it runs while the windows are created
        initialUpdate = Task.Run(UpdateInitially);
    }

    #endregion Public Constructors

    #region Public Properties

    public Controller? Controller { get; private set; }

    public string? ControllerId => activeControllerId
        ?? sessionService?.Contents?.ControllerId;

    public IEnumerable<Controller> Controllers
    {
        get
        {
            WaitForInitialUpdate();

            return controllers;
        }
    }

    public bool IsActive => midiIn != default;

    #endregion Public Properties

    #region Public Methods

    public void Colorize(Key key, int colorValue)
    {
        midiOut?.SendColor(
            key: key,
            colorValue: colorValue);
    }

    public void Colorize(Key key, PlayerColorType colorType)
    {
        // Controllers without a profile or without this color keep their LEDs untouched
        if (key.Channel > 0)
        {
            ledDriver?.Colorize(
                key: key,
                colorType: colorType);
        }
    }

    public void Dispose()
    {
        Dispose(
            disposing: true);

        GC.SuppressFinalize(
            obj: this);
    }

    public void HideColor(object owner)
    {
        ShowColor(
            owner: owner,
            key: default,
            colorType: PlayerColorType.None);
    }

    public async Task<Key> ListenAsync(CancellationToken cancellationToken)
    {
        CloseListener();

        var tcs = new TaskCompletionSource<Key>(
            creationOptions: TaskCreationOptions.RunContinuationsAsynchronously);

        listenerTcs = tcs;

        using (cancellationToken.Register(() => tcs.TrySetCanceled()))
        {
            try
            {
                return await tcs.Task.ConfigureAwait(false);
            }
            finally
            {
                // A cancelled listener must not remove the listener of its successor
                Interlocked.CompareExchange(
                    location1: ref listenerTcs,
                    value: default,
                    comparand: tcs);
            }
        }
    }

    public void Set(string? name)
    {
        var controller = default(Controller);

        if (!string.IsNullOrWhiteSpace(name))
        {
            if (Controllers.Any())
            {
                controller = Controllers.SingleOrDefault(d => d.Name == name);
            }
            else
            {
                throw new NoControllerAvailableException();
            }
        }

        if (controller != Controller)
        {
            CloseController();

            // The colors belong to the keys of the previous controller, the owners show them anew on the event
            lock (lockLeds)
            {
                ledColors.Clear();
            }

            SetController(controller);

            sessionService.Contents.ControllerName = controller?.Name;

            if (activeControllerId != default)
            {
                sessionService.Contents.ControllerId = activeControllerId;
            }

            sessionService.Save();
        }

        eventAggregator.GetEvent<ControllerUpdatedEvent>().Publish();
    }

    public void ShowColor(object owner, Key key, PlayerColorType colorType)
    {
        lock (lockLeds)
        {
            var previousKey = ledColors
                .Find(c => c.Owner == owner).Key;

            ledColors.RemoveAll(c => c.Owner == owner);

            if (key != default
                && colorType != PlayerColorType.None)
            {
                ledColors.Add((owner, key, colorType));
            }

            if (previousKey != key)
            {
                RefreshColor(previousKey);
            }

            RefreshColor(key);
        }
    }

    public void Update()
    {
        WaitForInitialUpdate();

        UpdateControllers();
    }

    #endregion Public Methods

    #region Protected Methods

    protected virtual void Dispose(bool disposing)
    {
        if (!isDisposed)
        {
            if (disposing)
            {
                CloseListener();
                CloseController();
            }

            isDisposed = true;
        }
    }

    #endregion Protected Methods

    #region Private Methods

    [System.Text.RegularExpressions.GeneratedRegex(@"^\d+- ")]
    private static partial System.Text.RegularExpressions.Regex DuplicatePrefixRegex();

    // Windows numbers devices of the same name ("2- Name"), which must not change the identity in the settings
    private static string GetControllerId(Controller controller, Profile? profile)
    {
        return profile?.Name
            ?? duplicatePrefix.Replace(controller.Name, string.Empty);
    }

    private static IEnumerable<Controller> GetControllers()
    {
        for (var indexIn = 0; indexIn < MidiIn.NumberOfDevices; indexIn++)
        {
            var deviceIn = MidiIn.DeviceInfo(indexIn);
            var indexOut = GetIndexOut(deviceIn);

            var result = new Controller(
                Name: deviceIn.ProductName,
                IndexIn: indexIn,
                IndexOut: indexOut);

            yield return result;
        }
    }

    private static int? GetIndexOut(MidiInCapabilities deviceIn)
    {
        // Windows names the further ports of a device "MIDIIN2 (Name)" and "MIDIOUT2 (Name)"
        var nameOut = secondaryInput.Replace(
            input: deviceIn.ProductName,
            replacement: "MIDIOUT$1 (");

        for (var index = 0; index < MidiOut.NumberOfDevices; index++)
        {
            var deviceOut = MidiOut.DeviceInfo(index);

            if (deviceOut.ProductName == deviceIn.ProductName
                || deviceOut.ProductName == nameOut)
            {
                return index;
            }
        }

        return default;
    }

    private static IEnumerable<Profile> GetProfiles()
    {
        var sourceFile = Path.Combine(
            AppDomain.CurrentDomain.BaseDirectory,
            Constants.ControllerProfilesSource,
            Constants.ControllerProfilesFile);

        var serializer = new XmlSerializer(typeof(ControllerProfiles));

        using var file = new StreamReader(sourceFile);

        var profiles = default(ControllerProfiles);

        try
        {
            profiles = serializer.Deserialize(file) as ControllerProfiles;
        }
        catch (Exception exception)
        {
            Log.Error($"Reading the controller profiles from '{sourceFile}' failed.", exception);

            Debugger.Break();
        }

        if (profiles?.Profiles?.Count > 0)
        {
            foreach (var profile in profiles.Profiles)
            {
                yield return profile;
            }
        }
    }

    [System.Text.RegularExpressions.GeneratedRegex(@"^MIDIIN(\d+) \(")]
    private static partial System.Text.RegularExpressions.Regex SecondaryInputRegex();

    private void CloseController()
    {
        try
        {
            midiIn?.Stop();

            if (midiIn != default)
            {
                midiIn.SysexMessageReceived -= OnSysexReceived;
            }

            // Before the input is closed, a registered buffer would keep it open
            sysexBuffers?.Dispose();
            sysexBuffers = default;

            // Before the output is closed, as the driver might still write
            ledDriver?.Dispose();
            ledDriver = default;

            if (midiOut != default)
            {
                if (sysExFinal?.Length > 0)
                {
                    midiOut.SendBuffer(sysExFinal);
                }

                midiOut.Dispose();
                midiOut = default;
            }

            if (midiIn != default)
            {
                midiIn.MessageReceived -= OnMessageReceived;
                midiIn.SysexMessageReceived -= OnSysexReceived;

                midiIn.Dispose();
                midiIn = default;
            }
        }
        catch (Exception exception)
        {
            Log.Error("Closing the controller failed.", exception);
        }
        finally
        {
            activeControllerId = default;
            sysExInit = default;
            sysExFinal = default;

            Controller = default;
        }
    }

    private void CloseListener()
    {
        listenerTcs?.TrySetCanceled();
        listenerTcs = default;
    }

    private void InitializeController()
    {
        var name = sessionService?.Contents?.ControllerName;

        try
        {
            Set(name);
        }
        catch (Exception exception)
        {
            Log.Warning($"Opening the controller '{name}' failed.", exception);
        }
    }

    private void OnKeyPressed(Key key, StrokeType type)
    {
        var tcs = listenerTcs;

        if (tcs != default)
        {
            // A release must not be learned as the key
            if (type == StrokeType.Down)
            {
                tcs.TrySetResult(key);
            }
        }
        else
        {
            // Handled on the UI thread like the keyboard keys, as the receivers depend on what is visible
            Dispatcher.UIThread.Post(() => PublishKey(key, type));
        }
    }

    private void OnMessageReceived(object? sender, MidiInMessageEventArgs e)
    {
        // The driver might be replaced meanwhile
        ledDriver?.OnReceived();

        if (e.MidiEvent is MidiEvent midiOnEvent
            && midiOnEvent.CommandCode == MidiCommandCode.NoteOn
            && midiOnEvent is NoteOnEvent noteOnEvent)
        {
            var key = new Key(
                Type: KeyType.Note,
                Channel: noteOnEvent.Channel,
                Number: noteOnEvent.NoteNumber);

            // Many controllers send Note On with velocity 0 instead of Note Off
            OnKeyPressed(
                key: key,
                type: noteOnEvent.Velocity > 0
                    ? StrokeType.Down
                    : StrokeType.Up);
        }
        else if (e.MidiEvent is MidiEvent midiOffEvent
            && midiOffEvent.CommandCode == MidiCommandCode.NoteOff
            && midiOffEvent is NoteEvent noteOffEvent)
        {
            var key = new Key(
                Type: KeyType.Note,
                Channel: noteOffEvent.Channel,
                Number: noteOffEvent.NoteNumber);

            OnKeyPressed(
                key: key,
                type: StrokeType.Up);
        }
        else if (e.MidiEvent is ControlChangeEvent controlEvent)
        {
            var key = new Key(
                Type: KeyType.Control,
                Channel: controlEvent.Channel,
                Number: (int)controlEvent.Controller);

            var type = controlEvent.ControllerValue > 0
                ? StrokeType.Down
                : StrokeType.Up;

            OnKeyPressed(
                key: key,
                type: type);
        }
    }

    private void OnSysexReceived(object? sender, MidiInSysexMessageEventArgs e)
    {
        ledDriver?.OnSysex(e.SysexBytes);

        // From now on the input hands the messages on itself
        sysexBuffers?.NotifyEventWorking();
    }

    private void PublishKey(Key key, StrokeType type)
    {
        if (type == StrokeType.Down)
        {
            eventAggregator?.GetEvent<MidiKeyPressedEvent>().Publish(key);
        }
        else
        {
            eventAggregator?.GetEvent<MidiKeyReleasedEvent>().Publish(key);
        }
    }

    // Without any owner the color is None, so the key gets dark
    private void RefreshColor(Key key)
    {
        Colorize(
            key: key,
            colorType: ledColors.FindLast(c => c.Key == key).ColorType);
    }

    private void SetController(Controller? controller)
    {
        if (controller != default)
        {
            try
            {
                var profile = profiles.GetProfile(controller);

                if (profile != default)
                {
                    sysExInit = profile.InitSysEx?.Parse();
                    sysExFinal = profile.FinalSysEx?.Parse();
                }

                var indexOut = controller.IndexOut?.ToString(CultureInfo.InvariantCulture);
                var products = Enumerable
                    .Range(0, MidiOut.NumberOfDevices)
                    .Select(i => $"{i}: {MidiOut.DeviceInfo(i).ProductName}");

                Log.Warning($"MIDI ports: " +
                    $"input {controller.IndexIn} '{controller.Name}', " +
                    $"output {indexOut ?? "none"}, " +
                    $"all outputs [{string.Join(", ", products)}].");

                midiIn = new MidiIn(controller.IndexIn);

                midiIn.MessageReceived += OnMessageReceived;

                if (controller.IndexOut.HasValue)
                {
                    midiOut = new MidiOut(controller.IndexOut.Value);

                    if (sysExInit?.Length > 0)
                    {
                        midiOut.SendBuffer(sysExInit);
                    }
                }

                ledDriver = LedDriverFactory.Create(
                    profile: profile,
                    midiOut: midiOut);

                // Some controllers keep their colors in a configuration which is read by SysEx
                if (ledDriver.ReceivesSysex)
                {
                    midiIn.SysexMessageReceived += OnSysexReceived;

                    sysexBuffers = SysexInputBuffers.Attach(
                        midiIn: midiIn,
                        onMessage: m => ledDriver?.OnSysex(m));
                }

                midiIn.Start();

                ledDriver.Start();

                Controller = controller;

                activeControllerId = GetControllerId(controller, profile);
            }
            catch (Exception exception)
            {
                // Most common reason: the MIDI input is already opened by another application (WinMM is exclusive)
                Log.Error($"Opening the controller '{controller.Name}' failed.", exception);

                CloseController();
            }
        }
    }

    private void UpdateControllers()
    {
        controllers = GetControllers().ToArray();

        eventAggregator?.GetEvent<ControllersUpdatedEvent>().Publish();
    }

    private void UpdateInitially()
    {
        try
        {
            profiles = GetProfiles().ToArray();

            UpdateControllers();
        }
        catch (Exception exception)
        {
            Log.Error("Listing the controllers failed.", exception);
        }
    }

    private void WaitForInitialUpdate()
    {
        if (initialUpdate?.IsCompleted == false
            && !initialUpdate.Wait(TimeSpan.FromSeconds(InitialUpdateWaitSeconds)))
        {
            Log.Warning("Listing the controllers takes longer than expected.");
        }
    }

    #endregion Private Methods
}
