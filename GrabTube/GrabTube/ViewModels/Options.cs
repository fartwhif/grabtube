using SafeConfig;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Text;
using System.Threading.Tasks;

namespace GrabTube.ViewModels
{
    public class Options
    {
        public int MonitorNumber { get; set; }
        public bool D3dfs { get; set; }
        private bool _ShowBrowser = false;
        public bool ShowBrowser { get { return _ShowBrowser; } set { if (_ShowBrowser != value) { _ShowBrowser = value; GTGlobal.BrowserSetShowBrowser(value); } } }
        public bool DefaultVidDev { get; set; }
        public int FeedWatchServerPort { get; set; }
        public string FeedWatchServerListenIP { get; set; }
        public Options()
        {
            FeedWatchServerListenIP = "0.0.0.0";
            FeedWatchServerPort = 80;
            MonitorNumber = 1;
            D3dfs = false;
            ShowBrowser = false;
        }
        public void Save(ConfigManager cfg)
        {
            try
            {
                cfg.Set("FeedWatchServerListenIP", FeedWatchServerListenIP);
                cfg.Set("FeedWatchServerPort", FeedWatchServerPort);
                cfg.Set("MonitorNumber", MonitorNumber);
                cfg.Set("D3dfs", D3dfs);
                cfg.Set("ShowBrowser", ShowBrowser);
                cfg.Set("DefaultVidDev", D3dfs);
            }
            catch
            {

            }
        }
        public void Load(ConfigManager cfg)
        {
            try
            {
                FeedWatchServerListenIP = cfg.Get<string>("FeedWatchServerListenIP");
                if (string.IsNullOrEmpty(FeedWatchServerListenIP))
                    FeedWatchServerListenIP = "0.0.0.0";
                IPAddress r = null;
                if (!IPAddress.TryParse(FeedWatchServerListenIP, out r))
                    FeedWatchServerListenIP = "0.0.0.0";
                FeedWatchServerPort = cfg.Get<int>("FeedWatchServerPort");
                if (FeedWatchServerPort == 0)
                    FeedWatchServerPort = 80;
                if (FeedWatchServerPort > 65534)
                    FeedWatchServerPort = 80;
                MonitorNumber = cfg.Get<int>("MonitorNumber");
                D3dfs = cfg.Get<bool>("D3dfs");
                D3dfs = cfg.Get<bool>("DefaultVidDev");
                ShowBrowser = cfg.Get<bool>("ShowBrowser");

                if (!ShowBrowser)
                {

                }
            }
            catch
            {

            }
        }
    }
}
