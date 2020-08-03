using GrabTube.Views;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace GrabTube.ViewModels
{
   public class OptionsWindowPresenter:Presenter
    {
          private OptionsWindow win = null;
          public OptionsWindowPresenter(OptionsWindow win)
            : base(win)
        {
            this.win = win;
        }

        public string Version { get { return Constants.version; } }
        public string Product { get { return Constants.appName; } }
        private delegate void voidMainWindowDelegate(MainWindow mw);
        public MainWindow MainWin { get; set; }
        public void Show(MainWindow win)
        {
            if (InvokeIfNecessary(new voidMainWindowDelegate(Show), win)) return;
            this.MainWin = win;
            this.win.Owner = win;
            this.win.ShowDialog();
        }
    }
}
