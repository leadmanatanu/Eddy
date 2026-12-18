using System;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;

namespace _8F.Views
{
    public partial class DeveloperPasswordDialog : Window
    {
        private const string ExpectedHashHex = "51a3a50d0857c4989fe1d183cec5d8a16e6d85cee25f8a74a3d6542b24efa0f4";
        private static readonly byte[] ExpectedHashBytes = Convert.FromHexString(ExpectedHashHex);
        private const int MaxAttempts = 3;
        private int _failedAttempts;

        public DeveloperPasswordDialog()
        {
            InitializeComponent();
            Loaded += (s, e) => txtPassword.Focus();
        }

        private void Window_MouseDown(object sender, MouseButtonEventArgs e)
        {
            if (e.LeftButton == MouseButtonState.Pressed)
            {
                try { DragMove(); }
                catch (InvalidOperationException) { }
            }
        }

        private async void btnOK_Click(object sender, RoutedEventArgs e)
        {
            await VerifyPasswordAsync();
        }

        private void btnCancel_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
            Close();
        }

        private async void txtPassword_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter)
            {
                await VerifyPasswordAsync();
            }
        }

        private async Task VerifyPasswordAsync()
        {
            string entered = txtPassword.Password;
            if (string.IsNullOrEmpty(entered))
                return;

            btnOK.IsEnabled = false;
            btnCancel.IsEnabled = false;

            try
            {
                byte[] inputHash = SHA256.HashData(Encoding.UTF8.GetBytes(entered));
                if (CryptographicOperations.FixedTimeEquals(inputHash, ExpectedHashBytes))
                {
                    DialogResult = true;
                    Close();
                    return;
                }

                await Task.Delay(500);
                _failedAttempts++;

                if (_failedAttempts >= MaxAttempts)
                {
                    MessageBox.Show("Too many failed attempts.", "Access Denied", MessageBoxButton.OK, MessageBoxImage.Error);
                    DialogResult = false;
                    Close();
                    return;
                }

                MessageBox.Show($"Invalid password. ({MaxAttempts - _failedAttempts} attempt(s) remaining)", "Access Denied", MessageBoxButton.OK, MessageBoxImage.Error);
                txtPassword.SelectAll();
                txtPassword.Focus();
            }
            finally
            {
                if (IsVisible)
                {
                    btnOK.IsEnabled = true;
                    btnCancel.IsEnabled = true;
                }
            }
        }
    }
}
