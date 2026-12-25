using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Navigation;

namespace MetacriticScore.Plugin.Settings
{
    public partial class MetacriticScoreSettingsView : UserControl
    {
        public MetacriticScoreSettingsView()
        {
            InitializeComponent();
        }

        private void Hyperlink_RequestNavigate(object sender, RequestNavigateEventArgs e)
        {
            try
            {
                Process.Start(new ProcessStartInfo(e.Uri.AbsoluteUri)
                {
                    UseShellExecute = true
                });
            }
            catch
            {
                // Opening the browser is a convenience only; settings remain usable if it fails.
            }

            e.Handled = true;
        }
    }
}
