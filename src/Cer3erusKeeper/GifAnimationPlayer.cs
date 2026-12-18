using System.IO;
using System.Windows.Controls;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace Cer3erusKeeper;

internal sealed class GifAnimationPlayer : IDisposable
{
    private readonly Image _image;
    private readonly DispatcherTimer _timer;
    private IReadOnlyList<BitmapFrame> _frames;
    private int _frameIndex;

    public GifAnimationPlayer(Image image, string gifPath)
    {
        _image = image;
        if (!File.Exists(gifPath))
        {
            throw new FileNotFoundException("The animation asset is missing.", gifPath);
        }

        var decoder = new GifBitmapDecoder(
            new Uri(gifPath),
            BitmapCreateOptions.PreservePixelFormat,
            BitmapCacheOption.OnLoad);
        _frames = decoder.Frames;
        if (_frames.Count == 0)
        {
            throw new InvalidDataException("The animation contains no frames.");
        }

        _image.Source = _frames[0];
        _timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(90) };
        _timer.Tick += OnTimerTick;
    }

    public void Start() => _timer.Start();

    public void Dispose()
    {
        _timer.Stop();
        _timer.Tick -= OnTimerTick;
        _image.Source = null;
        _frames = Array.Empty<BitmapFrame>();
    }

    private void OnTimerTick(object? sender, EventArgs e)
    {
        _frameIndex = (_frameIndex + 1) % _frames.Count;
        _image.Source = _frames[_frameIndex];
    }
}
