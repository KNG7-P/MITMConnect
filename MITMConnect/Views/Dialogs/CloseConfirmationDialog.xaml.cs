using System.Windows;

namespace MITMConnect.Views.Dialogs
{
    public enum CloseAction
    {
        Cancel,
        Minimize,
        Exit
    }

    public partial class CloseConfirmationDialog : Window
    {
        public CloseAction Result { get; private set; } = CloseAction.Cancel;
        public bool RememberChoice => ChkRemember.IsChecked == true;

        public CloseConfirmationDialog()
        {
            InitializeComponent();
        }

        private void OnBorderMouseLeftButtonDown(object sender, System.Windows.Input.MouseButtonEventArgs e)
        {
            if (e.ButtonState == System.Windows.Input.MouseButtonState.Pressed)
                DragMove();
        }

        private void BtnMinimize_Click(object sender, RoutedEventArgs e)
        {
            Result = CloseAction.Minimize;
            DialogResult = true;
        }

        private void BtnExit_Click(object sender, RoutedEventArgs e)
        {
            Result = CloseAction.Exit;
            DialogResult = true;
        }

        private void BtnCancel_Click(object sender, RoutedEventArgs e)
        {
            Result = CloseAction.Cancel;
            DialogResult = false;
        }
    }
}
