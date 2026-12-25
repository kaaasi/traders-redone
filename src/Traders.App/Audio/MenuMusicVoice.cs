using Traders.App.Deviations;
using Traders.Audio.Opl;

namespace Traders.App.Audio;

/// <summary>
/// The second OPL2 for the music of the menus (<see cref="MenuMusic"/>, #502): adds its samples to those of the original's. Unheard it runs along, so that
/// the notes sounding are the original's when it takes over; without music it costs nothing. Belongs to the audio thread.
/// </summary>
public sealed class MenuMusicVoice
{
    /// <summary>Time in which it is faded in and out.</summary>
    // [APPROX] Host choice (#502): about the time the original's notes take to die away under the first click; no click is heard of its own.
    public const double FadeSeconds = 0.010;

    private readonly int _rate, _fade;
    private readonly MenuMusic _music;
    private OplStream _chip;
    private bool _begun;
    private short[] _samples = [];
    private int _step; // 0 unheard … _fade full

    public MenuMusicVoice(MenuMusic music, int rate)
    {
        _music = music;
        _rate = rate;
        _fade = (int)(FadeSeconds * rate);
        // the first chip runs from the beginning, as the original's, so that both are in step to the sample
        _chip = new OplStream(rate);
        music.Restarted += () =>
        {
            if (_begun) _chip = new OplStream(_rate);
            _begun = true;
            _step = 0;
        };
        music.Written += w => _chip.Write(w.Register, w.Value);
    }

    /// <summary>Adds the next samples to <paramref name="output"/>.</summary>
    public void Add(Span<short> output)
    {
        // turned off the chip stands where the fade ended, and goes on from there
        bool stands = _begun && !_music.Playing;
        if (stands && _step == 0) return;
        if (_samples.Length < output.Length) _samples = new short[output.Length];
        int n = output.Length;
        if (stands) n = Math.Min(n, _step);
        var samples = _samples.AsSpan(0, n);
        _chip.Render(samples);
        for (int i = 0; i < n; i++)
        {
            if (_music.Heard ? _step < _fade : _step > 0) _step += _music.Heard ? 1 : -1;
            if (_step == 0) continue;
            double sample = _step == _fade ? samples[i] : samples[i] * (0.5 - 0.5 * Math.Cos(Math.PI * _step / _fade));
            output[i] = (short)Math.Clamp(output[i] + (int)sample, short.MinValue, short.MaxValue);
        }
    }
}
