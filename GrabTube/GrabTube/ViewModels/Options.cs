using SafeConfig;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace GrabTube.ViewModels
{
    public class Options
    {
        public int MonitorNumber { get; set; }
        public bool D3dfs { get; set; }
        public bool DefaultVidDev { get; set; }
        public Options()
        {
            MonitorNumber = 1;
            D3dfs = false;
        }
        public void Save(ConfigManager cfg)
        {
            try
            {
                cfg.Set("MonitorNumber", MonitorNumber);
                cfg.Set("D3dfs", D3dfs);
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
                MonitorNumber = cfg.Get<int>("MonitorNumber");
                D3dfs = cfg.Get<bool>("D3dfs");
                D3dfs = cfg.Get<bool>("DefaultVidDev");
            }
            catch
            {

            }
        }
    }
}
