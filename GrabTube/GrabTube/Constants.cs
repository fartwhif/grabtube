using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace GrabTube
{
    internal class Constants
    {
        public const string appName = "GrabTube";
        public const string subscriptionsUrl = "https://youtube.com/feed/subscriptions";
        public const string urlHistory = "https://youtube.com/feed/history";
        public const string urlWatchLater = "https://youtube.com/playlist?list=WL";
        public const string urlTube = "https://youtube.com";
        public const string tubeDomain = "youtube.com";
        public const string urlWatchUrl = "https://youtube.com/watch?v=";
        public const string urlViewPlUrl = "https://youtube.com/playlist?list=";
        public const string version = "0.23";
        public static string[] MPC = {
                                  "C:\\Program Files (x86)\\K-Lite Codec Pack\\MPC-HC64\\mpc-hc64_nvo.exe",
                                  "C:\\Program Files (x86)\\K-Lite Codec Pack\\MPC-HC\\mpc-hc_nvo.exe",
                                  "C:\\Program Files (x86)\\MPC-HC\\mpc-hc.exe",
                                  "C:\\Program Files\\K-Lite Codec Pack\\MPC-HC64\\mpc-hc64_nvo.exe",
                                  "C:\\Program Files\\K-Lite Codec Pack\\MPC-HC\\mpc-hc_nvo.exe",
                                  "C:\\Program Files\\MPC-HC\\mpc-hc.exe",
                              };
        public static string GetMPCPath()
        {
            foreach (string k in MPC)
            {
                if (File.Exists(k)) return k;
            }
            return null;
        }
        public const bool browserInProc = true;
        public const bool showBrowser = false;
    }
}
