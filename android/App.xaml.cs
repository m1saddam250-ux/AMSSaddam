namespace CreativeAccountant.Mobile;

public partial class App : Application
{
    public App()
    {
        InitializeComponent();
        MobileAppState.Initialize();
        MainPage = new AppShell();
    }
}