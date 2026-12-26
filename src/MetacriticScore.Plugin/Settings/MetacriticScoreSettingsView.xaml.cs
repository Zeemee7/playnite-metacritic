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

        private void MovePlatformUp_Click(object sender, RoutedEventArgs e)
        {
            MovePlatform(sender, -1);
        }

        private void MovePlatformDown_Click(object sender, RoutedEventArgs e)
        {
            MovePlatform(sender, 1);
        }

        private void MovePlatform(object sender, int offset)
        {
            if (sender is FrameworkElement element &&
                element.DataContext is PlatformMappingRow row &&
                DataContext is PluginSettingsViewModel viewModel)
            {
                viewModel.MoveMapping(row, offset);
            }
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
