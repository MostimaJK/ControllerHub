using System.Windows.Controls;
using System.Windows.Input;
using H.NotifyIcon;

namespace ControllerFusion;

public sealed class TrayHost : IDisposable
{
    sealed class ShowCommand(Action show) : ICommand
    {
        public event EventHandler? CanExecuteChanged { add { } remove { } }
        public bool CanExecute(object? parameter) => true;
        public void Execute(object? parameter) => show();
    }

    readonly TaskbarIcon icon;
    readonly MenuItem restore = new(), quit = new();
    public TrayHost(Action show, Action exit)
    {
        using var stream = System.Windows.Application.GetResourceStream(new Uri("pack://application:,,,/app.ico")).Stream;
        using var source = new System.Drawing.Icon(stream, 16, 16);
        var menu = new ContextMenu();
        restore.Click += (_, _) => show();
        quit.Click += (_, _) => exit();
        menu.Items.Add(restore);
        menu.Items.Add(quit);
        ApplyLanguage();
        icon = new TaskbarIcon {
            ToolTipText = "ControllerHub",
            Icon = (System.Drawing.Icon)source.Clone(),
            ContextMenu = menu,
            DoubleClickCommand = new ShowCommand(show)
        };
        icon.ForceCreate();
    }
    public void Dispose() => icon.Dispose();
    public void ApplyLanguage()
    {
        restore.Header = UiText.Get("顯示工作台");
        quit.Header = UiText.Get("退出並釋放手柄");
    }
}
