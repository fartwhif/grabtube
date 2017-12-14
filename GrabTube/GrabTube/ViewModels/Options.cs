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
        public Options()
        {
            MonitorNumber = 1;
        }
        public void Save(ConfigManager cfg)
        {
            try
            {
                cfg.Set("MonitorNumber", MonitorNumber);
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
            }
            catch
            {

            }
        }
    }
}
