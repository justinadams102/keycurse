using System;
using System.Drawing;
using System.Reflection;
using System.Runtime.Versioning;
using System.Threading;
using System.Windows;
using Forms = System.Windows.Forms;

[assembly: AssemblyTitle("Keycurse")]
[assembly: AssemblyProduct("Keycurse")]
[assembly: AssemblyDescription("Keyboard pointer for Windows")]
[assembly: AssemblyVersion("1.1.0.0")]
[assembly: TargetFramework(".NETFramework,Version=v4.8")]

namespace Keycurse
{
    internal static class App
    {
        internal static Icon TrayIcon;

        [STAThread]
        private static void Main(string[] args)
        {
            bool first;
            using (var show = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\Keycurse.ShowGuide", out first))
            {
                if (!first) { show.Set(); return; }
                Forms.Application.EnableVisualStyles();
                var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
                using (TrayIcon = Icon.ExtractAssociatedIcon(Assembly.GetExecutingAssembly().Location))
                using (var menu = new Forms.ContextMenuStrip())
                using (var tray = new Forms.NotifyIcon { Icon = TrayIcon, ContextMenuStrip = menu })
                {
                    Action<string> notify = text => tray.ShowBalloonTip(4000, "Keycurse", text, Forms.ToolTipIcon.Info);
                    var overlay = new Overlay(notify, Native.Perform);
                    var guide = new Guide(overlay.Shortcut, overlay.Toggle, app.Shutdown);
                    Action openGuide = delegate { overlay.Cancel(true); guide.Show(); };
                    overlay.Opening += guide.Window.Hide;
                    overlay.HelpRequested += openGuide;
                    tray.Text = "Keycurse  |  " + (overlay.Shortcut ?? "Click for help");
                    tray.MouseClick += delegate(object sender, Forms.MouseEventArgs e)
                    {
                        if (e.Button == Forms.MouseButtons.Left) openGuide();
                    };
                    menu.Items.Add("Open desktop grid    " + overlay.Shortcut, null,
                        delegate { app.Dispatcher.BeginInvoke(new Action(overlay.Toggle)); });
                    menu.Items.Add("Practice and shortcuts", null, delegate { openGuide(); });
                    menu.Items.Add(new Forms.ToolStripSeparator());
                    menu.Items.Add("Quit Keycurse", null, delegate { app.Shutdown(); });
                    tray.Visible = true;
                    var listener = ThreadPool.RegisterWaitForSingleObject(show,
                        delegate { app.Dispatcher.BeginInvoke(openGuide); }, null, Timeout.Infinite, false);
                    try
                    {
                        if (Array.IndexOf(args, "--tray") < 0 || overlay.Shortcut == null) openGuide();
                        if (overlay.Shortcut == null)
                            notify("The shortcuts are in use. Open the grid from the tray menu.");
                        else if (!overlay.Shortcut.EndsWith("G"))
                            notify("Ctrl + Alt + G is in use. Press " + overlay.Shortcut + " for the grid.");
                        app.Run();
                    }
                    finally
                    {
                        listener.Unregister(null);
                        overlay.ReleaseShortcut();
                        tray.Visible = false;
                    }
                }
            }
        }
    }
}
