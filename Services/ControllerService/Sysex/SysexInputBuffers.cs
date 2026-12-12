using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using NAudio.Midi;
using SportDJ.Commons.Logging;

namespace SportDJ.Services.ControllerService.Sysex;

/// <summary>
/// WinMM delivers SysEx messages only to an input which has buffers for them. Depending on the NAudio version the
/// input creates these buffers on request (CreateSysexBuffers), by itself or not at all. This class asks the input
/// first and registers its own buffers if the input does not offer that. As NAudio might not hand the received
/// messages on, the own buffers are polled as well, until the input raises its SysEx event for the first time.
/// </summary>
internal sealed class SysexInputBuffers
    : IDisposable
{
    #region Private Fields

    private const int BufferCount = 32;
    private const int BufferSize = 1024;
    private const int PollIntervalMs = 25;

    private readonly CancellationTokenSource cancellation = new();
    private readonly IntPtr[] datas = new IntPtr[BufferCount];
    private readonly Lock gate = new();
    private readonly IntPtr[] headers = new IntPtr[BufferCount];
    private readonly int headerSize = Marshal.SizeOf<MidiHeader>();
    private readonly IntPtr inputHandle;
    private readonly Action<byte[]> onMessage;
    private readonly bool[] stales = new bool[BufferCount];

    private bool isDisposed;

    private volatile bool isEventWorking;
    private bool isPollLogged;
    private Task? poller;

    #endregion Private Fields

    #region Private Constructors

    private SysexInputBuffers(IntPtr inputHandle, Action<byte[]> onMessage)
    {
        this.inputHandle = inputHandle;
        this.onMessage = onMessage;
    }

    #endregion Private Constructors

    #region Public Methods

    /// <summary>
    /// Makes sure the input receives SysEx messages. Returns the own buffers, or default if NAudio takes care of them
    /// (or if no buffers could be registered, which is logged).
    /// </summary>
    public static SysexInputBuffers? Attach(MidiIn midiIn, Action<byte[]> onMessage)
    {
        LogMembers(midiIn);

        if (TryCreateByInput(midiIn))
        {
            Log.Warning("SysEx input: the MIDI input created its SysEx buffers.");

            return default;
        }

        var handle = GetHandle(midiIn);

        if (handle == IntPtr.Zero)
        {
            Log.Warning("The MIDI input offers no SysEx buffers and its handle is not accessible, so SysEx messages cannot be received.");

            return default;
        }

        var result = new SysexInputBuffers(
            inputHandle: handle,
            onMessage: onMessage);

        if (!result.Register())
        {
            result.Dispose();

            return default;
        }

        Log.Warning($"SysEx input: {BufferCount} own buffers registered for the handle {handle}.");

        result.poller = Task.Run(() => result.PollAsync(result.cancellation.Token));

        return result;
    }

    public void Dispose()
    {
        lock (gate)
        {
            if (isDisposed)
            {
                return;
            }

            isDisposed = true;

            cancellation.Cancel();

            // Gives all buffers back, a prepared buffer would keep the input from being closed
            var resetResult = WinMm.midiInReset(inputHandle);

            if (resetResult != WinMm.NoError)
            {
                Log.Warning($"Resetting MIDI input failed (WinMM error {resetResult}).");
            }

            for (var index = 0; index < BufferCount; index++)
            {
                if (headers[index] != IntPtr.Zero)
                {
                    var unprepareResult = WinMm.midiInUnprepareHeader(
                        hMidiIn: inputHandle,
                        lpMidiInHdr: headers[index],
                        cbMidiInHdr: headerSize);

                    if (unprepareResult != WinMm.NoError)
                    {
                        Log.Warning($"Unpreparing MIDI input header failed (WinMM error {unprepareResult}).");
                    }

                    Marshal.FreeHGlobal(headers[index]);
                    headers[index] = IntPtr.Zero;
                }

                if (datas[index] != IntPtr.Zero)
                {
                    Marshal.FreeHGlobal(datas[index]);
                    datas[index] = IntPtr.Zero;
                }
            }
        }
    }

    /// <summary>
    /// The input raised its SysEx event, so it hands the messages on itself and the polling only recycles buffers.
    /// </summary>
    public void NotifyEventWorking()
    {
        isEventWorking = true;
    }

    #endregion Public Methods

    #region Private Methods

    private static IntPtr GetHandle(MidiIn midiIn)
    {
        var type = midiIn.GetType();

        var property = type.GetProperty(
            name: "Handle",
            bindingAttr: BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);

        if (property?.PropertyType == typeof(IntPtr)
            && property.GetValue(midiIn) is IntPtr propertyValue
            && propertyValue != IntPtr.Zero)
        {
            return propertyValue;
        }

        // The handle is a private field (hMidiIn in NAudio), so it is searched by its type
        var fields = type
            .GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
            .Where(f => f.FieldType == typeof(IntPtr))
            .OrderByDescending(f => f.Name.Contains("midi", StringComparison.OrdinalIgnoreCase))
            .ToArray();

        foreach (var field in fields)
        {
            if (field.GetValue(midiIn) is IntPtr value
                && value != IntPtr.Zero)
            {
                return value;
            }
        }

        return IntPtr.Zero;
    }

    private static void LogMembers(MidiIn midiIn)
    {
        var names = midiIn.GetType()
            .GetMembers(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
            .Select(m => m.Name)
            .Where(n => n.Contains("sysex", StringComparison.OrdinalIgnoreCase))
            .Distinct()
            .ToArray();

        Log.Warning($"SysEx input: the members of MidiIn for SysEx are [{string.Join(", ", names)}].");
    }

    private static bool TryCreateByInput(MidiIn midiIn)
    {
        var method = midiIn.GetType().GetMethod(
            name: "CreateSysexBuffers",
            bindingAttr: BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic,
            types: [typeof(int), typeof(int)]);

        if (method == default)
        {
            return false;
        }

        try
        {
            method.Invoke(
                obj: midiIn,
                parameters: [BufferSize, BufferCount]);

            return true;
        }
        catch (Exception exception)
        {
            Log.Warning("Creating the SysEx buffers of the MIDI input failed.", exception);

            return false;
        }
    }

    private async Task PollAsync(CancellationToken cancellationToken)
    {
        try
        {
            using var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(PollIntervalMs));

            while (await timer.WaitForNextTickAsync(cancellationToken))
            {
                foreach (var message in PollOnce())
                {
                    onMessage(message);
                }
            }
        }
        catch (OperationCanceledException)
        {
            // Closing the controller
        }
        catch (Exception exception)
        {
            Log.Error("Polling the SysEx buffers failed.", exception);
        }
    }

    // A buffer which is filled and still not queued again on the second look is not taken over by the input
    private List<byte[]> PollOnce()
    {
        var result = new List<byte[]>();

        lock (gate)
        {
            if (isDisposed)
            {
                return result;
            }

            var bytesOffset = (int)Marshal.OffsetOf<MidiHeader>(nameof(MidiHeader.BytesRecorded));

            for (var index = 0; index < BufferCount; index++)
            {
                var header = Marshal.PtrToStructure<MidiHeader>(headers[index]);

                var isDone = (header.Flags & WinMm.HeaderDone) != 0
                    && (header.Flags & WinMm.HeaderInQueue) == 0;

                if (!isDone)
                {
                    stales[index] = false;
                }
                else if (!stales[index])
                {
                    stales[index] = true;
                }
                else
                {
                    if (header.BytesRecorded > 0
                        && !isEventWorking)
                    {
                        var message = new byte[header.BytesRecorded];

                        Marshal.Copy(
                            source: datas[index],
                            destination: message,
                            startIndex: 0,
                            length: message.Length);

                        result.Add(message);

                        if (!isPollLogged)
                        {
                            isPollLogged = true;

                            Log.Warning($"SysEx input: the MIDI input does not raise its SysEx event, the buffers are polled ({message.Length} bytes received).");
                        }
                    }

                    Marshal.WriteInt32(
                        ptr: headers[index],
                        ofs: bytesOffset,
                        val: 0);

                    var addBufferResult = WinMm.midiInAddBuffer(
                        hMidiIn: inputHandle,
                        lpMidiInHdr: headers[index],
                        cbMidiInHdr: headerSize);

                    if (addBufferResult != WinMm.NoError)
                    {
                        Log.Warning($"Re-queueing MIDI input SysEx buffer failed (WinMM error {addBufferResult}).");
                        stales[index] = true;
                    }
                    else
                    {
                        stales[index] = false;
                    }
                }
            }
        }

        return result;
    }

    private bool Register()
    {
        for (var index = 0; index < BufferCount; index++)
        {
            datas[index] = Marshal.AllocHGlobal(BufferSize);

            var header = new MidiHeader
            {
                Data = datas[index],
                BufferLength = BufferSize,
            };

            headers[index] = Marshal.AllocHGlobal(headerSize);

            Marshal.StructureToPtr(
                structure: header,
                ptr: headers[index],
                fDeleteOld: false);

            var result = WinMm.midiInPrepareHeader(
                hMidiIn: inputHandle,
                lpMidiInHdr: headers[index],
                cbMidiInHdr: headerSize);

            if (result == WinMm.NoError)
            {
                result = WinMm.midiInAddBuffer(
                    hMidiIn: inputHandle,
                    lpMidiInHdr: headers[index],
                    cbMidiInHdr: headerSize);
            }

            if (result != WinMm.NoError)
            {
                Log.Warning($"Registering the SysEx buffers of the MIDI input failed (WinMM error {result}).");

                return false;
            }
        }

        return true;
    }

    #endregion Private Methods
}
