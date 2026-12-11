using System;
using System.IO;
using System.Threading;
using NAudio.Wave;

namespace SportDJ.Tests.SignalServiceTests;

internal static class WavFileFactory
{
    #region Private Fields

    private const int DeleteAttempts = 20;
    private const int DeleteWaitMilliseconds = 100;

    #endregion Private Fields

    #region Public Methods

    /// <summary>
    /// Writes a silent 16 bit stereo WAV file with the given duration into the temp folder.
    /// </summary>
    public static string CreateSilent(TimeSpan duration, int sampleRate = 44100)
    {
        var path = Path.Combine(Path.GetTempPath(), $"SportDJ_{Guid.NewGuid():N}.wav");

        var format = new WaveFormat(
            rate: sampleRate,
            bits: 16,
            channels: 2);

        using var writer = new WaveFileWriter(path, format);

        var bytes = new byte[format.BlockAlign * (int)(sampleRate * duration.TotalSeconds)];

        writer.Write(bytes, 0, bytes.Length);

        return path;
    }

    /// <summary>
    /// Deletes the file, retries for a while because the reader of the service may still release it.
    /// A file which stays locked is left in the temp folder, that must not fail a test.
    /// </summary>
    public static void Delete(string path)
    {
        for (var attempt = 0; attempt < DeleteAttempts; attempt++)
        {
            try
            {
                File.Delete(path);

                return;
            }
            catch (IOException)
            {
                Thread.Sleep(DeleteWaitMilliseconds);
            }
        }
    }

    #endregion Public Methods
}