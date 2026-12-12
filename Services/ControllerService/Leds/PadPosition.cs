namespace SportDJ.Services.ControllerService.Leds;

/// <summary>
/// Place of a pad in the configuration of a controller: the bank and the index within the bank, both zero based.
/// </summary>
internal readonly record struct PadPosition(
    int Bank,
    int Index);
