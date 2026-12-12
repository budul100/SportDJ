using System;
using System.Runtime.InteropServices;

namespace SportDJ.Services.ControllerService.Sysex;

internal static class WinMm
{
    #region Public Fields

    public const uint HeaderDone = 0x1;
    public const uint HeaderInQueue = 0x4;
    public const int NoError = 0;

    #endregion Public Fields

    #region Public Methods

    [DllImport("winmm.dll")]
    public static extern int midiInAddBuffer(IntPtr hMidiIn, IntPtr lpMidiInHdr, int cbMidiInHdr);

    [DllImport("winmm.dll")]
    public static extern int midiInPrepareHeader(IntPtr hMidiIn, IntPtr lpMidiInHdr, int cbMidiInHdr);

    [DllImport("winmm.dll")]
    public static extern int midiInReset(IntPtr hMidiIn);

    [DllImport("winmm.dll")]
    public static extern int midiInUnprepareHeader(IntPtr hMidiIn, IntPtr lpMidiInHdr, int cbMidiInHdr);

    #endregion Public Methods
}
