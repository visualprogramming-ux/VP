using System;
using System.Windows;
using System.Windows.Controls;
using Project.Data;

namespace Project.Pages
{
    public partial class ForgotPasswordPage : Page
    {
        private string _resetCode = string.Empty;
        private string _email = string.Empty;

        public ForgotPasswordPage()
        {
            InitializeComponent();
            Loaded += ForgotPasswordPage_Loaded;
        }

        private void ForgotPasswordPage_Loaded(object sender, RoutedEventArgs e)
        {
            txtEmail.Focus();
        }

        private void BtnSendCode_Click(object sender, RoutedEventArgs e)
        {
            string email = txtEmail.Text.Trim();

            if (string.IsNullOrWhiteSpace(email))
            {
                ShowError("Please enter your email address.");
                return;
            }

            if (!IsValidEmail(email))
            {
                ShowError("Please enter a valid email address.");
                return;
            }

            try
            {
                // Generate and store reset code
                _resetCode = UserDataAccess.GenerateResetCode(email);
                _email = email;

                // Show success message and reset code
                txtSuccessMessage.Text = $"Reset code has been generated for {email}";
                txtSuccessMessage.Visibility = Visibility.Visible;
                txtErrorMessage.Visibility = Visibility.Collapsed;

                // Display reset code
                txtResetCode.Text = _resetCode;
                pnlResetCode.Visibility = Visibility.Visible;
                btnSendCode.Visibility = Visibility.Collapsed;
                btnContinue.Visibility = Visibility.Visible;
                txtEmail.IsEnabled = false;
            }
            catch (Exception ex)
            {
                ShowError(ex.Message);
            }
        }

        private void BtnContinue_Click(object sender, RoutedEventArgs e)
        {
            if (string.IsNullOrWhiteSpace(_resetCode) || string.IsNullOrWhiteSpace(_email))
            {
                ShowError("Please generate a reset code first.");
                return;
            }

            // Navigate to reset password page with email and code
            NavigationService.Navigate(new ResetPasswordPage(_email, _resetCode));
        }

        private void BtnBackToLogin_Click(object sender, RoutedEventArgs e)
        {
            NavigationService.Navigate(new LoginPage());
        }

        private bool IsValidEmail(string email)
        {
            try
            {
                var addr = new System.Net.Mail.MailAddress(email);
                return addr.Address == email;
            }
            catch
            {
                return false;
            }
        }

        private void ShowError(string message)
        {
            txtErrorMessage.Text = message;
            txtErrorMessage.Visibility = Visibility.Visible;
            txtSuccessMessage.Visibility = Visibility.Collapsed;
        }
    }
}



