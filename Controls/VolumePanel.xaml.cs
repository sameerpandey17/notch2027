using System.Windows;
using Notch2027.Services;

namespace Notch2027.Controls;

public partial class VolumePanel : System.Windows.Controls.UserControl
{
    private bool _initializing = true;
    private bool _isMuted;

    public VolumePanel()
    {
        InitializeComponent();
        Loaded += (_, _) => Refresh();
    }

    private void Refresh()
    {
        _initializing = true;
        var (vol, muted) = AudioBrightnessService.GetVolume();
        _isMuted = muted;
        VolumeSlider.Value = vol;
        VolumeValueText.Text = muted ? "MUTE" : $"{vol}%";
        MuteIcon.Text = muted ? "🔇" : "🔊";

        var bright = AudioBrightnessService.GetBrightness();
        if (bright.HasValue)
        {
            BrightnessSlider.IsEnabled = true;
            BrightnessSlider.Value = bright.Value;
            BrightnessValueText.Text = $"{bright.Value}%";
        }
        else
        {
            BrightnessSlider.IsEnabled = false;
            BrightnessValueText.Text = "N/A";
        }
        _initializing = false;
    }

    private void VolumeSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_initializing) return;
        int val = (int)Math.Round(e.NewValue);
        AudioBrightnessService.SetVolume(val);
        if (_isMuted && val > 0)
        {
            _isMuted = false;
            AudioBrightnessService.SetMute(false);
            MuteIcon.Text = "🔊";
        }
        VolumeValueText.Text = $"{val}%";
    }

    private void MuteBtn_Click(object sender, RoutedEventArgs e)
    {
        _isMuted = !_isMuted;
        AudioBrightnessService.SetMute(_isMuted);
        MuteIcon.Text = _isMuted ? "🔇" : "🔊";
        VolumeValueText.Text = _isMuted ? "MUTE" : $"{(int)Math.Round(VolumeSlider.Value)}%";
    }

    private void BrightnessSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_initializing) return;
        int val = (int)Math.Round(e.NewValue);
        AudioBrightnessService.SetBrightness(val);
        BrightnessValueText.Text = $"{val}%";
    }
}
