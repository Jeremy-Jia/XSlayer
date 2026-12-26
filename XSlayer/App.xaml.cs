using System.Windows;
namespace XSlayer;
public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        MainWindow = new PlayerWindow(e.Args);
        MainWindow.Show();
    }
}
