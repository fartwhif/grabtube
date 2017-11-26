using GrabTube.Views;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace GrabTube.ViewModels
{
    public class AboutWindowPresenter : Presenter
    {
        private AboutWindow win = null;
        public AboutWindowPresenter(AboutWindow win)
            : base(win)
        {
            this.win = win;
        }

        public string Version { get { return Constants.version; } }
        public string Product { get { return Constants.appName; } }
        private delegate void voidMainWindowDelegate(MainWindow mw);
        public void Show(MainWindow win)
        {
            if (InvokeIfNecessary(new voidMainWindowDelegate(Show), win)) return;
            this.win.Owner = win;
            this.win.ShowDialog();
        }
    }
}
