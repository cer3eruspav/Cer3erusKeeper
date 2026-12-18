using System.IO;
using System.Windows;

namespace Cer3erusKeeper;

public partial class SplashWindow : Window
{
    private readonly GifAnimationPlayer _animation;

    public SplashWindow(string theme)
    {
        InitializeComponent();
        var fileName = theme.Equals("dark", StringComparison.OrdinalIgnoreCase)
            ? "Cer3erusTECH_dark_rainbow_spin_slow.gif"
            : "Cer3erusTECH_rainbow_spin_slow.gif";
        var imagePath = Path.Combine(AppContext.BaseDirectory, "Assets", fileName);
        _animation = new GifAnimationPlayer(BrandImage, imagePath);
        _animation.Start();
        Closed += (_, _) => _animation.Dispose();
    }
}
