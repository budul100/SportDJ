namespace SportDJ.Modules.SettingsModule.DesignTime;

public class SettingsViewModel
    : ViewModels.SettingsViewModel
{
    #region Public Constructors

    public SettingsViewModel()
        : base(containerProvider: default, eventAggregator: default, dialogService: null!, panelService: null!,
               settingsService: null!, sessionService: null!, controllerService: null!) // Design time has no services
    { }

    #endregion Public Constructors
}
