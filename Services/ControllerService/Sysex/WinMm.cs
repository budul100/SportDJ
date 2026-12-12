using System;
using System.Runtime.InteropServices;

namespace SportDJ.Services.ControllerService.Sysex;

internal static partial class WinMm
{
    #region Public Fields

    public const uint HeaderDone = 0x1;
    public const uint HeaderInQueue = 0x4;
    public const int NoError = 0;

    #endregion Public Fields

    #region Public Methods

    [LibraryImport("winmm.dll", EntryPoint = "midiInAddBuffer")]
    public static partial int midiInAddBuffer(IntPtr hMidiIn, IntPtr lpMidiInHdr, int cbMidiInHdr);

    [LibraryImport("winmm.dll", EntryPoint = "midiInPrepareHeader")]
    public static partial int midiInPrepareHeader(IntPtr hMidiIn, IntPtr lpMidiInHdr, int cbMidiInHdr);

    [LibraryImport("winmm.dll", EntryPoint = "midiInReset")]
    public static partial int midiInReset(IntPtr hMidiIn);

    [LibraryImport("winmm.dll", EntryPoint = "midiInUnprepareHeader")]
    public static partial int midiInUnprepareHeader(IntPtr hMidiIn, IntPtr lpMidiInHdr, int cbMidiInHdr);

    #endregion Public Methods
}
