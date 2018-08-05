using GrabTube.Views;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Threading;
using WatiN.Core;

namespace GrabTube
{
    public sealed class GTGlobal
    {
        private static readonly Lazy<GTGlobal> lazy =
            new Lazy<GTGlobal>(() => new GTGlobal());

        public static GTGlobal Instance { get { return lazy.Value; } }

        private GTGlobal()
        {
            GrabFolder = string.Empty;
        }
        public string GrabFolder { get; set; }
        public IE browser { get; set; }

        public Dispatcher MainWindowDispatcher { get; set; }
        public MainWindow MainWin { get; set; }

        public async void RunAction(Action act)
        {
            await MainWindowDispatcher.BeginInvoke(act);
        }

        public void RenewBrowser()
        {
            if (Instance.browser != null)
                try
                {
                    Instance.browser.ForceClose();
                    Instance.browser.Dispose();
                }
                catch { }

            Instance.browser = new IE(Constants.browserInProc);
            ShowWindowAsync((int)Instance.browser.hWnd, (int)SW.SHOWMAXIMIZED);
            Instance.browser.Visible = Constants.showBrowser;
        }

        [DllImport("user32.dll")]
        public static extern bool ShowWindowAsync(int hWnd, int nCmdShow);

        public enum SW : int
        {
            HIDE = 0,
            SHOWNORMAL = 1,
            SHOWMINIMIZED = 2,
            SHOWMAXIMIZED = 3,
            SHOWNOACTIVATE = 4,
            SHOW = 5,
            MINIMIZE = 6,
            SHOWMINNOACTIVE = 7,
            SHOWNA = 8,
            RESTORE = 9,
            SHOWDEFAULT = 10
        }
    }
}
