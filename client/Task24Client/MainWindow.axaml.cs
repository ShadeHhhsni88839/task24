using System.Globalization;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Media;

namespace Task24Client;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
        UserText.Text = $"{(Api.IsAdmin ? "Администратор" : "Сотрудник")}: {Api.Login}";

        if (!Api.IsAdmin)
        {
            EmployeesTab.IsVisible = false;
            SubEditPanel.IsVisible = false;
        }

        Opened += async (_, _) =>
        {
            await LoadSubscribers();
            if (Api.IsAdmin) await LoadEmployees();
        };
    }

    private void Info(string text) { StatusText.Foreground = Brushes.DarkGreen; StatusText.Text = text; }
    private void Error(string text) { StatusText.Foreground = Brushes.Red; StatusText.Text = text; }

    private void Logout_Click(object? sender, RoutedEventArgs e)
    {
        Api.Logout();
        new LoginWindow().Show();
        Close();
    }

    private async Task LoadSubscribers()
    {
        try
        {
            var list = await Api.GetSubscribers(SearchLast.Text?.Trim() ?? "",
                SearchFirst.Text?.Trim() ?? "", SearchMiddle.Text?.Trim() ?? "");
            SubGrid.ItemsSource = list;
            Info($"Найдено абонентов: {list.Count}");
        }
        catch (ApiException ex) { Error(ex.Message); }
    }

    private async void SubSearch_Click(object? sender, RoutedEventArgs e) => await LoadSubscribers();

    private async void SubReset_Click(object? sender, RoutedEventArgs e)
    {
        SearchLast.Text = SearchFirst.Text = SearchMiddle.Text = "";
        await LoadSubscribers();
    }

    private void SubGrid_SelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (SubGrid.SelectedItem is not Subscriber s) return;
        SubLast.Text = s.LastName; SubFirst.Text = s.FirstName; SubMiddle.Text = s.MiddleName;
        SubPhone.Text = s.Phone; SubAddress.Text = s.Address; SubTariff.Text = s.Tariff;
        SubDebt.Text = s.Debt.ToString("F2", CultureInfo.InvariantCulture);
    }

    private Subscriber? ReadSubscriberForm(int id = 0)
    {
        var debtText = (SubDebt.Text ?? "").Trim().Replace(',', '.');
        if (!double.TryParse(debtText, NumberStyles.Float, CultureInfo.InvariantCulture, out var debt))
        {
            Error("Задолженность должна быть числом");
            return null;
        }
        return new Subscriber
        {
            Id = id,
            LastName = SubLast.Text ?? "", FirstName = SubFirst.Text ?? "", MiddleName = SubMiddle.Text ?? "",
            Phone = SubPhone.Text ?? "", Address = SubAddress.Text ?? "", Tariff = SubTariff.Text ?? "",
            Debt = debt
        };
    }

    private async void SubAdd_Click(object? sender, RoutedEventArgs e)
    {
        var s = ReadSubscriberForm();
        if (s == null) return;
        try
        {
            await Api.AddSubscriber(s);
            await LoadSubscribers();
            SubClear_Click(null, new RoutedEventArgs());
            Info("Абонент добавлен");
        }
        catch (ApiException ex) { Error(ex.Message); }
    }

    private async void SubUpdate_Click(object? sender, RoutedEventArgs e)
    {
        if (SubGrid.SelectedItem is not Subscriber sel) { Error("Выберите абонента в таблице"); return; }
        var s = ReadSubscriberForm(sel.Id);
        if (s == null) return;
        try
        {
            await Api.UpdateSubscriber(s);
            await LoadSubscribers();
            Info("Данные абонента обновлены");
        }
        catch (ApiException ex) { Error(ex.Message); }
    }

    private async void SubDelete_Click(object? sender, RoutedEventArgs e)
    {
        if (SubGrid.SelectedItem is not Subscriber sel) { Error("Выберите абонента в таблице"); return; }
        try
        {
            await Api.DeleteSubscriber(sel.Id);
            await LoadSubscribers();
            SubClear_Click(null, new RoutedEventArgs());
            Info("Абонент удалён");
        }
        catch (ApiException ex) { Error(ex.Message); }
    }

    private void SubClear_Click(object? sender, RoutedEventArgs e)
    {
        SubGrid.SelectedItem = null;
        SubLast.Text = SubFirst.Text = SubMiddle.Text = SubPhone.Text =
            SubAddress.Text = SubTariff.Text = SubDebt.Text = "";
    }

    private async Task LoadEmployees()
    {
        try
        {
            var list = await Api.GetEmployees();
            EmpGrid.ItemsSource = list;
            Info($"Сотрудников в справочнике: {list.Count}");
        }
        catch (ApiException ex) { Error(ex.Message); }
    }

    private void EmpGrid_SelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (EmpGrid.SelectedItem is not Employee emp) return;
        EmpCode.Text = emp.Code; EmpLast.Text = emp.LastName; EmpFirst.Text = emp.FirstName;
        EmpMiddle.Text = emp.MiddleName; EmpLogin.Text = emp.Login; EmpPass.Text = "";
    }

    private Employee ReadEmployeeForm() => new()
    {
        Code = (EmpCode.Text ?? "").Trim(),
        LastName = EmpLast.Text ?? "", FirstName = EmpFirst.Text ?? "", MiddleName = EmpMiddle.Text ?? "",
        Login = EmpLogin.Text ?? "",
        Password = string.IsNullOrEmpty(EmpPass.Text) ? null : EmpPass.Text
    };

    private async void EmpAdd_Click(object? sender, RoutedEventArgs e)
    {
        try
        {
            await Api.AddEmployee(ReadEmployeeForm());
            await LoadEmployees();
            EmpClear_Click(null, new RoutedEventArgs());
            Info("Сотрудник добавлен");
        }
        catch (ApiException ex) { Error(ex.Message); }
    }

    private async void EmpUpdate_Click(object? sender, RoutedEventArgs e)
    {
        if (EmpGrid.SelectedItem is not Employee) { Error("Выберите сотрудника в таблице"); return; }
        try
        {
            await Api.UpdateEmployee(ReadEmployeeForm());
            await LoadEmployees();
            Info("Данные сотрудника обновлены");
        }
        catch (ApiException ex) { Error(ex.Message); }
    }

    private async void EmpDelete_Click(object? sender, RoutedEventArgs e)
    {
        if (EmpGrid.SelectedItem is not Employee sel) { Error("Выберите сотрудника в таблице"); return; }
        try
        {
            await Api.DeleteEmployee(sel.Code);
            await LoadEmployees();
            EmpClear_Click(null, new RoutedEventArgs());
            Info("Сотрудник удалён");
        }
        catch (ApiException ex) { Error(ex.Message); }
    }

    private void EmpClear_Click(object? sender, RoutedEventArgs e)
    {
        EmpGrid.SelectedItem = null;
        EmpCode.Text = EmpLast.Text = EmpFirst.Text = EmpMiddle.Text = EmpLogin.Text = EmpPass.Text = "";
    }
}
