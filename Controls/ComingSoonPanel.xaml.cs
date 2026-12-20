namespace Notch2027.Controls;

public partial class ComingSoonPanel : System.Windows.Controls.UserControl
{
    public ComingSoonPanel(string featureName)
    {
        InitializeComponent();
        FeatureTitle.Text = $"{featureName.ToUpperInvariant()} · PHASE 3";
    }
}
