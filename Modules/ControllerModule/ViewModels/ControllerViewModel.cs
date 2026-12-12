using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using SportDJ.Commons.Enums;
using SportDJ.Commons.Events;
using SportDJ.Commons.Events.Aggregation;
using SportDJ.Commons.Extensions;
using SportDJ.Commons.Interfaces;
using SportDJ.Commons.Ioc;
using SportDJ.Commons.Models.Records;
using SportDJ.Commons.Models.Settings;
using SportDJ.Commons.Mvvm;

namespace SportDJ.Modules.ControllerModule.ViewModels;

public class ControllerViewModel
    : BindableBase
{
    #region Private Fields

    // A press of the talk key shorter than this switches the lowered volume, a longer one holds it while pressed
    private static readonly TimeSpan holdDuration = TimeSpan.FromMilliseconds(400);

    private readonly IControllerService? controllerService;
    private readonly IEventAggregator? eventAggregator;
    private readonly IKeyboardService? keyboardService;
    private readonly Lock lockKeys = new();
    private readonly Lock lockTalk = new();
    private readonly IMixerService? mixerService;
    private readonly IEnumerable<IMonitorService>? monitorServices;
    private readonly IOutputService? outputLiveService;
    private readonly IPanelService? panelService;
    private readonly HashSet<Key> registeredKeys = [];

    private bool isLoweredRequested;
    private bool isSettingsVisible;
    private bool isTalkPressed;
    private bool isVolumePressed;
    private Options? options;
    private long talkPressedAt;
    private bool wasLoweredOnTalkPress;

    #endregion Private Fields

    #region Public Constructors

    // The controller service is optional at the end, so the design time view model still compiles
    public ControllerViewModel(IContainerProvider? containerProvider,
        IEventAggregator? eventAggregator,
        IStorageService<Set>? settingsService, IEnumerable<IMonitorService>? monitoringServices,
        IPanelService? panelService, IKeyboardService? keyboardService,
        IControllerService? controllerService = default)
    {
        this.controllerService = controllerService;
        this.eventAggregator = eventAggregator;
        this.keyboardService = keyboardService;
        this.monitorServices = monitoringServices;
        this.panelService = panelService;

        mixerService = containerProvider?.Resolve<IMixerService>(
            name: nameof(MixerType.Base));

        outputLiveService = containerProvider?.Resolve<IOutputService>(
            name: nameof(OutputType.Live));

        LoopCommand = new DelegateCommand(
            executeMethod: SwitchLoop);

        MonitoringCommand = new DelegateCommand(
            executeMethod: SwitchMonitoring);

        VolumeLowerCommand = new DelegateCommand(
            executeMethod: LowerOutput,
            canExecuteMethod: () => IsActive);

        VolumeRaiseCommand = new DelegateCommand(
            executeMethod: RaiseOutput,
            canExecuteMethod: () => IsActive);

        PauseCommand = new DelegateCommand(
            executeMethod: () => outputLiveService?.Pause(),
            canExecuteMethod: () => IsActive);

        ShowSettingsCommand = new DelegateCommand(
            executeMethod: ShowSettings);

        // One pane for all settings: the button is only checked while the pane shows the settings of the control keys
        eventAggregator?.GetEvent<ControllerVisibleEvent>().Subscribe(
            action: () => IsSettingsVisible = true,
            threadOption: ThreadOption.PublisherThread,
            keepSubscriberReferenceAlive: true);

        eventAggregator?.GetEvent<PlayerVisibleEvent>().Subscribe(
            action: _ => IsSettingsVisible = false,
            threadOption: ThreadOption.PublisherThread,
            keepSubscriberReferenceAlive: true);

        eventAggregator?.GetEvent<TabVisibleEvent>().Subscribe(
            action: _ => IsSettingsVisible = false,
            threadOption: ThreadOption.PublisherThread,
            keepSubscriberReferenceAlive: true);

        eventAggregator?.GetEvent<PanelUpdatedEvent>().Subscribe(
            action: _ => UpdatePanelButtons(),
            threadOption: ThreadOption.PublisherThread,
            keepSubscriberReferenceAlive: true);

        eventAggregator?.GetEvent<SettingsLoadedEvent<Set>>().Subscribe(
            action: () =>
            {
                options = settingsService?.Contents?.Options;

                // Without this the key badges stay empty after loading
                UpdateOptions();

                RegisterKeys();
            },
            threadOption: ThreadOption.UIThread,
            keepSubscriberReferenceAlive: true);

        eventAggregator?.GetEvent<SettingsUpdatedEvent<Set>>().Subscribe(
            action: () =>
            {
                UpdateOptions();

                RegisterKeys();
            },
            threadOption: ThreadOption.UIThread,
            keepSubscriberReferenceAlive: true);

        // The controller may be connected, replaced or closed after the keys were registered
        eventAggregator?.GetEvent<ControllerUpdatedEvent>().Subscribe(
            action: RegisterKeys,
            threadOption: ThreadOption.PublisherThread,
            keepSubscriberReferenceAlive: true);

        eventAggregator?.GetEvent<MonitorUpdatedEvent>().Subscribe(
            action: _ => UpdateControls(),
            threadOption: ThreadOption.UIThread,
            keepSubscriberReferenceAlive: true,
            filter: v => monitoringServices?.Contains(v) == true);

        eventAggregator?.GetEvent<OutputStartedEvent>().Subscribe(
            action: _ => UpdateControls(),
            threadOption: ThreadOption.UIThread,
            keepSubscriberReferenceAlive: true,
            filter: o => outputLiveService == o);

        eventAggregator?.GetEvent<OutputStoppedEvent>().Subscribe(
            action: _ => UpdateControls(),
            threadOption: ThreadOption.UIThread,
            keepSubscriberReferenceAlive: true,
            filter: o => outputLiveService == o);

        eventAggregator?.GetEvent<OutputFadedEvent>().Subscribe(
            action: _ => UpdateControls(),
            threadOption: ThreadOption.UIThread,
            keepSubscriberReferenceAlive: true,
            filter: o => outputLiveService == o);

        eventAggregator?.GetEvent<LoopReadyEvent>().Subscribe(
            action: _ => UpdateControls(),
            threadOption: ThreadOption.UIThread,
            keepSubscriberReferenceAlive: true,
            filter: m => mixerService == m);

        eventAggregator?.GetEvent<LoopActivatedEvent>().Subscribe(
            action: _ => UpdateControls(),
            threadOption: ThreadOption.UIThread,
            keepSubscriberReferenceAlive: true,
            filter: m => mixerService == m);

        eventAggregator?.GetEvent<LoopDeactivatedEvent>().Subscribe(
            action: _ => UpdateControls(),
            threadOption: ThreadOption.UIThread,
            keepSubscriberReferenceAlive: true,
            filter: m => mixerService == m);

        eventAggregator?.GetEvent<KeyPressedEvent>().Subscribe(
            action: OnKeyPressed,
            keepSubscriberReferenceAlive: true);

        eventAggregator?.GetEvent<KeyReleasedEvent>().Subscribe(
            action: OnKeyReleased,
            keepSubscriberReferenceAlive: true);

        UpdateControls();
    }

    #endregion Public Constructors

    #region Public Properties

    public bool HasKeyPauseOutput => !string.IsNullOrWhiteSpace(options?.KeyCodeOutputPause);

    public bool HasKeyTalkVolume => !string.IsNullOrWhiteSpace(options?.KeyCodeVolumeTalk);

    public bool IsActive => (outputLiveService?.IsPlaying == true) || IsMonitoring;

    public bool IsLoop => mixerService?.IsLoop == true;

    public bool IsLoopEnabled => (outputLiveService?.IsPlaying == true)
        && (mixerService?.IsLoopReady == true);

    public bool IsMonitoring => monitorServices?.Any(s => s.IsActive) == true;

    public bool IsMonitoringEnabled => monitorServices?.Any(s => s.IsReady) == true;

    public bool IsSettingsVisible
    {
        get => isSettingsVisible;
        set => SetProperty(ref isSettingsVisible, value);
    }

    public bool IsVolumeLowered => isLoweredRequested
        && outputLiveService?.IsLowered == true;

    public bool IsVolumePressed
    {
        get => isVolumePressed;
        set => SetProperty(ref isVolumePressed, value);
    }

    public string? KeyCodePauseOutput => options?.KeyCodeOutputPause;

    public string? KeyCodeTalkVolume => options?.KeyCodeVolumeTalk;

    public DelegateCommand LoopCommand { get; }

    public DelegateCommand MonitoringCommand { get; }

    public DelegateCommand PauseCommand { get; }

    public DelegateCommand ShowSettingsCommand { get; }

    public DelegateCommand VolumeLowerCommand { get; }

    public DelegateCommand VolumeRaiseCommand { get; }

    #endregion Public Properties

    #region Private Methods

    private void LowerOutput()
    {
        isLoweredRequested = true;

        outputLiveService?.Lower();
    }

    private void OnKeyPressed(string keyCode)
    {
        // While anything waits for a key to be assigned, the key must not trigger a control
        if (keyboardService?.IsAny == true)
        {
            return;
        }

        if (keyCode == options?.KeyCodeOutputPause)
        {
            outputLiveService?.Pause();
        }
        else if (keyCode == options?.KeyCodeVolumeTalk)
        {
            PressTalk();
        }
    }

    private void OnKeyReleased(string keyCode)
    {
        if (keyCode == options?.KeyCodeVolumeTalk)
        {
            ReleaseTalk();
        }
    }

    // Lowers at once. Whether it stays lowered is decided on release: a short press switches, a long press holds.
    // Repeated key events while the key is held are ignored.
    private void PressTalk()
    {
        bool isLowering;

        lock (lockTalk)
        {
            if (isTalkPressed)
            {
                return;
            }

            isTalkPressed = true;
            wasLoweredOnTalkPress = isLoweredRequested;
            talkPressedAt = Stopwatch.GetTimestamp();

            isLowering = !isLoweredRequested;
        }

        if (isLowering)
        {
            LowerOutput();
        }
    }

    private void RaiseOutput()
    {
        isLoweredRequested = false;

        outputLiveService?.Raise();
    }

    // Registers the MIDI keys of the controls anew, as they are assigned per controller
    private void RegisterKeys()
    {
        if (controllerService == default)
        {
            return;
        }

        lock (lockKeys)
        {
            foreach (var registered in registeredKeys)
            {
                controllerService.Unregister(registered);
            }

            registeredKeys.Clear();

            var controllerId = controllerService.ControllerId;

            var keyPause = options?.KeysOutputPause
                .FindKey(controllerId) ?? default;

            if (keyPause != default
                && registeredKeys.Add(keyPause))
            {
                controllerService.Register(
                    key: keyPause,
                    strokeType: StrokeType.Down,
                    action: () => outputLiveService?.Pause());
            }

            var keyTalk = options?.KeysVolumeTalk
                .FindKey(controllerId) ?? default;

            // Like the keyboard key: short press switches, long press holds while pressed
            if (keyTalk != default
                && registeredKeys.Add(keyTalk))
            {
                controllerService.Register(
                    key: keyTalk,
                    strokeType: StrokeType.Down,
                    action: PressTalk);

                controllerService.Register(
                    key: keyTalk,
                    strokeType: StrokeType.Up,
                    action: ReleaseTalk);
            }
        }
    }

    // Short press: stays lowered, or is raised if it was lowered before. Long press: raised.
    private void ReleaseTalk()
    {
        bool isRaising;

        lock (lockTalk)
        {
            if (!isTalkPressed)
            {
                return;
            }

            isTalkPressed = false;

            var isTap = Stopwatch.GetElapsedTime(talkPressedAt) < holdDuration;

            isRaising = wasLoweredOnTalkPress
                || !isTap;
        }

        if (isRaising)
        {
            RaiseOutput();
        }
    }

    // One pane for all settings, the same button opens and closes it like at a player
    private void ShowSettings()
    {
        if (IsSettingsVisible)
        {
            panelService?.Deactivate<IPlayerService>();
        }
        else
        {
            eventAggregator?.GetEvent<ControllerVisibleEvent>().Publish();

            panelService?.Activate<IControllerService>();
        }
    }

    private void SwitchLoop()
    {
        if (IsLoop)
        {
            mixerService?.DeactivateLoop();
        }
        else
        {
            mixerService?.ActivateLoop();
        }

        UpdateControls();
    }

    private void SwitchMonitoring()
    {
        if (monitorServices?.Any() == true)
        {
            foreach (var volumeService in monitorServices)
            {
                if (IsMonitoring)
                {
                    volumeService.Deactivate();
                }
                else
                {
                    volumeService.Activate();
                }
            }
        }

        UpdateControls();
    }

    private void UpdateControls()
    {
        RaisePropertyChanged(nameof(IsActive));

        RaisePropertyChanged(nameof(IsLoop));
        RaisePropertyChanged(nameof(IsLoopEnabled));

        RaisePropertyChanged(nameof(IsMonitoring));
        RaisePropertyChanged(nameof(IsMonitoringEnabled));

        RaisePropertyChanged(nameof(IsVolumeLowered));

        VolumeLowerCommand.RaiseCanExecuteChanged();
        VolumeRaiseCommand.RaiseCanExecuteChanged();

        PauseCommand.RaiseCanExecuteChanged();
    }

    private void UpdateOptions()
    {
        RaisePropertyChanged(nameof(KeyCodePauseOutput));
        RaisePropertyChanged(nameof(HasKeyPauseOutput));

        RaisePropertyChanged(nameof(KeyCodeTalkVolume));
        RaisePropertyChanged(nameof(HasKeyTalkVolume));
    }

    private void UpdatePanelButtons()
    {
        if (panelService?.IsVisible<IPlayerService>() != true)
        {
            IsSettingsVisible = false;
        }
    }

    #endregion Private Methods
}
