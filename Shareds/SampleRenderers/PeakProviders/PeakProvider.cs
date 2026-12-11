using NAudio.Wave;

namespace NAudio.WaveFormRenderer.PeakProviders;

public abstract class PeakProvider
    : IPeakProvider
{
    #region Protected Properties

    // Set by Init, before the first peak is read
    protected ISampleProvider Provider { get; private set; } = null!;

    protected float[] ReadBuffer { get; private set; } = [];

    protected int SamplesPerPeak { get; private set; }

    #endregion Protected Properties

    #region Public Methods

    public abstract PeakInfo GetNextPeak();

    public void Init(ISampleProvider provider, int samplesPerPeak)
    {
        Provider = provider;
        SamplesPerPeak = samplesPerPeak;
        ReadBuffer = new float[samplesPerPeak];
    }

    #endregion Public Methods
}
