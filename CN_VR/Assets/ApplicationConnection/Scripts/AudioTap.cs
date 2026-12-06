using System;
using UnityEngine;

// Zit op hetzelfde object als de AudioListener: OnAudioFilterRead krijgt daar de volledige mix die de speler hoort.
// Laat het geluid zelf ongemoeid; maakt er een kopie van (mono, omlaag gesampled met een gemiddelde per stap).
public class AudioTap : MonoBehaviour
{
    readonly object _lock = new object();
    short[] _buffer = new short[1];
    int _count;
    double _step = 1, _phase;
    float _sum;
    int _n;
    bool _ready;

    public void Begin(int targetRate)
    {
        lock (_lock)
        {
            _step = Math.Max(1.0, (double)AudioSettings.outputSampleRate / Math.Max(8000, targetRate));
            _buffer = new short[Math.Max(8000, targetRate)]; // hooguit 1 s; komt er niets weg, dan valt het oudste niet in
            _count = 0;
            _phase = 0;
            _sum = 0;
            _n = 0;
            _ready = true;
        }
    }

    // Audio-thread: alleen rekenen, geen Unity-API.
    void OnAudioFilterRead(float[] data, int channels)
    {
        if (!_ready || channels <= 0) return;
        lock (_lock)
        {
            int frames = data.Length / channels;
            for (int f = 0; f < frames; f++)
            {
                float mono = 0f;
                for (int c = 0; c < channels; c++) mono += data[f * channels + c];
                _sum += mono / channels;
                _n++;
                _phase += 1.0;
                if (_phase < _step) continue;
                _phase -= _step;
                float v = _sum / _n;
                _sum = 0f;
                _n = 0;
                if (_count < _buffer.Length)
                {
                    if (v > 1f) v = 1f; else if (v < -1f) v = -1f;
                    _buffer[_count++] = (short)(v * 32767f);
                }
            }
        }
    }

    // Main thread: alles wat er sinds de vorige keer bijkwam, als little-endian bytes.
    public byte[] Take()
    {
        lock (_lock)
        {
            var bytes = new byte[_count * 2];
            Buffer.BlockCopy(_buffer, 0, bytes, 0, bytes.Length);
            _count = 0;
            return bytes;
        }
    }
}
