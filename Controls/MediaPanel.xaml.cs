using System.Windows;
using System.Windows.Controls;
using Notch2027.Services;

namespace Notch2027.Controls;

public partial class MediaPanel : System.Windows.Controls.UserControl
{
    private readonly MediaService _mediaService;

    public MediaPanel(MediaService mediaService)
    {
        InitializeComponent();
        _mediaService = mediaService;
        _mediaService.StateChanged += RenderState;
        RenderState(_mediaService.CurrentState);
        Unloaded += (_, _) => _mediaService.StateChanged -= RenderState;
    }

    private void RenderState(Notch2027.Services.MediaState state)
    {
        TitleText.Text = state.Title;
        ArtistText.Text = state.Artist;
        SourceText.Text = string.IsNullOrWhiteSpace(state.SourceApp)
            ? "NOW PLAYING"
            : $"{state.SourceApp.ToUpperInvariant()} · {(state.IsPlaying ? "PLAYING" : "PAUSED")}";

        PlayPauseLabel.Text = state.IsPlaying ? "⏸ Pause" : "▶ Play";

        if (state.Thumbnail != null)
        {
            AlbumArt.Source = state.Thumbnail;
            AlbumArt.Visibility = Visibility.Visible;
            FallbackIcon.Visibility = Visibility.Collapsed;
        }
        else
        {
            AlbumArt.Source = null;
            AlbumArt.Visibility = Visibility.Collapsed;
            FallbackIcon.Visibility = Visibility.Visible;
        }
    }

    private async void PlayPauseBtn_Click(object sender, RoutedEventArgs e) =>
        await _mediaService.TogglePlayPauseAsync();

    private async void PrevBtn_Click(object sender, RoutedEventArgs e) =>
        await _mediaService.PreviousAsync();

    private async void NextBtn_Click(object sender, RoutedEventArgs e) =>
        await _mediaService.NextAsync();
}
