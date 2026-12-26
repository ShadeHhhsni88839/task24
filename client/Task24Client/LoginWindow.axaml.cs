using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;

namespace Task24Client;

public partial class LoginWindow : Window
{
    public LoginWindow() => InitializeComponent();

    private void Pass_KeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter) Login_Click(sender, e);
    }

    private async void Login_Click(object? sender, RoutedEventArgs e)
    {
        ErrorText.Text = "";
        if (string.IsNullOrWhiteSpace(LoginBox.Text) || string.IsNullOrEmpty(PassBox.Text))
        {
            ErrorText.Text = "Введите логин и пароль";
            return;
        }

        LoginBtn.IsEnabled = false;
        try
        {
            await Api.DoLogin(LoginBox.Text.Trim(), PassBox.Text);
            new MainWindow().Show();
            Close();
        }
        catch (ApiException ex)
        {
            ErrorText.Text = ex.Message;
        }
        finally
        {
            LoginBtn.IsEnabled = true;
        }
    }
}
