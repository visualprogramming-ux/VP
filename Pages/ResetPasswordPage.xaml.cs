using System;
using System.Windows;
using System.Windows.Controls;
using Project.Data;

namespace Project.Pages
{
    public partial class ResetPasswordPage : Page
    {
        private string _email;
        private string _resetCode;

        public ResetPasswordPage(string email, string resetCode)
        {
            InitializeComponent();
            _email = email;
            _resetCode = resetCode;
            
            Loaded += ResetPasswordPage_Loaded;
        }

        private void ResetPasswordPage_Loaded(object sender, RoutedEventArgs e)
        {
            txtEmail.Text = _email;
            txtResetCode.Text = _resetCode;
            txtNewPassword.Focus();
        }

        private void BtnResetPassword_Click(object sender, RoutedEventArgs e)
        {
            string resetCode = txtResetCode.Text.Trim();
            string newPassword = txtNewPassword.Password;
            string confirmPassword = txtConfirmPassword.Password;

            // Validation
            if (string.IsNullOrWhiteSpace(resetCode))
            {
                ShowError("Please enter the reset code.");
                return;
            }

            if (resetCode.Length != 6)
            {
                ShowError("Reset code must be 6 digits.");
                return;
            }

            if (string.IsNullOrWhiteSpace(newPassword))
            {
                ShowError("Please enter a new password.");
                return;
            }

            if (newPassword.Length < 6)
            {
                ShowError("Password must be at least 6 characters long.");
                return;
            }

            if (newPassword != confirmPassword)
            {
                ShowError("Passwords do not match. Please try again.");
                txtConfirmPassword.Clear();
                return;
            }

            try
            {
                // Reset password
                bool success = UserDataAccess.ResetPassword(_email, resetCode, newPassword);

                if (success)
                {
                    MessageBox.Show(
                        "Password has been reset successfully! You can now login with your new password.",
                        "Success",
                        MessageBoxButton.OK,
                        MessageBoxImage.Information
                    );
                    NavigationService.Navigate(new LoginPage());
                }
                else
                {
                    ShowError("Invalid or expired reset code. Please request a new code.");
                }
            }
            catch (Exception ex)
            {
                ShowError($"Error resetting password: {ex.Message}");
            }
        }

        private void BtnBackToLogin_Click(object sender, RoutedEventArgs e)
        {
            NavigationService.Navigate(new LoginPage());
        }

        private void ShowError(string message)
        {
            txtErrorMessage.Text = message;
            txtErrorMessage.Visibility = Visibility.Visible;
        }
    }
}



