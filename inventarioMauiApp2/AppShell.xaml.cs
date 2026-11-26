using inventarioMauiApp2;

namespace inventarioMauiApp2
{
    public partial class AppShell : Shell
    {
        public AppShell()
        {
            InitializeComponent();

            Routing.RegisterRoute(nameof(ReportePage), typeof(ReportePage));
        }
    }
}