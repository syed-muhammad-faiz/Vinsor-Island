using System.Threading;
using VinsorIsland.App.Services;

namespace VinsorIsland.App;

public static class Program
{
    [STAThread]
    public static void Main(string[] args)
    {
        var restart = args.Any(a => string.Equals(a, "--restart", StringComparison.OrdinalIgnoreCase));
        SingleInstance? instance = null;

        if (restart)
        {
            for (var attempt = 0; attempt < 40 && instance == null; attempt++)
            {
                var candidate = new SingleInstance();
                if (candidate.IsPrimary) instance = candidate;
                else
                {
                    candidate.Dispose();
                    Thread.Sleep(250);
                }
            }
        }
        else
        {
            var candidate = new SingleInstance();
            if (candidate.IsPrimary)
            {
                instance = candidate;
            }
            else
            {
                // Launching the app a second time surfaces the existing instance's Settings.
                SingleInstance.SendCommand("SHOW_SETTINGS");
                candidate.Dispose();
                return;
            }
        }

        instance ??= new SingleInstance();
        try
        {
            var app = new App(instance);
            app.InitializeComponent();
            app.Run();
        }
        finally
        {
            instance.Dispose();
        }
    }
}
