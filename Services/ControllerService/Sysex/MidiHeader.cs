using System;
using System.Runtime.InteropServices;

namespace SportDJ.Services.ControllerService.Sysex;

/// <summary>
/// The MIDIHDR structure of the WinMM API.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
internal struct MidiHeader
{
    public IntPtr Data;
    public uint BufferLength;
    public uint BytesRecorded;
    public IntPtr User;
    public uint Flags;
    public IntPtr Next;
    public IntPtr Reserved;
    public uint Offset;
    public IntPtr Reserved0;
    public IntPtr Reserved1;
    public IntPtr Reserved2;
    public IntPtr Reserved3;
}
