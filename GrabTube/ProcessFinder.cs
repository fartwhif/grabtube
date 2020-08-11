using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using WatiN.Core;

namespace GrabTube
{
    public class ProcessFinder
    {
        public static Win GetInternetExplorerWorkerInstancePID(IE ie, int tabId)
        {
            GetWindowThreadProcessId(ie.hWnd, out uint hostPid);
            Thread.Sleep(1000);
            List<Win> windows = EnumWindows();
            //List<Win> d = windows
            //    .Where(k => !string.IsNullOrEmpty(k.ClassName))
            //    .Where(k => k
            //        .ClassName.ToLower()
            //        .Contains("tabthumbnailwindow"))
            //    .Where(k => !string.IsNullOrEmpty(k.WindowText))
            //    .Where(k => k.WindowText.Contains(tabId.ToString())).ToList();

            List<Win> e = windows.Where(k => !string.IsNullOrEmpty(k.WindowText)).Where(k => k.WindowText.ToLower().Contains("internet")).ToList();

            //for (int i = 0; i < e.Count; i++)
            //{
            //    e[i].WindowText = GetTitleHelper.GetControlText(e[i].Handle);
            //}

            List<Win> f = e.Where(k => !string.IsNullOrEmpty(k.WindowText)).Where(k => k.WindowText.ToLower().Contains(tabId.ToString())).ToList();

            int y = f.RemoveAll(k => k.Pid == hostPid);

            //if (d.Count != 1)
            //{
            //    throw new Exception("unable to find IE tab window");
            //}
            //return d.First();
            return f.FirstOrDefault();
        }
        public class Win
        {
            public IntPtr Handle { get; set; }
            public string ClassName { get; set; }
            public string WindowText { get; set; }
            public uint Pid { get; set; }
            public string ExePath { get; set; }
            public Process Process { get; set; } = null;
        }
        [DllImport("user32.dll", SetLastError = true, CharSet = CharSet.Auto)]
        public static extern int GetClassName(IntPtr hWnd, StringBuilder lpClassName, int nMaxCount);
        [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        public static extern int GetWindowText(IntPtr hWnd, StringBuilder lpString, int nMaxCount);
        private delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr data);
        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool EnumWindows(EnumWindowsProc lpEnumFunc, IntPtr data);
        [DllImport("user32.dll", SetLastError = true)]
        public static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint processId);
        public static List<Win> EnumWindows()
        {
            List<Win> list = new List<Win>();
            EnumWindows((hWnd, lParam) =>
            {
                Win x = new Win { Handle = hWnd };
                StringBuilder sb = new StringBuilder(1024);
                GetClassName(hWnd, sb, sb.Capacity);
                x.ClassName = sb.ToString();
                sb = new StringBuilder(1024);
                GetWindowText(hWnd, sb, sb.Capacity);
                x.WindowText = sb.ToString();
                GetWindowThreadProcessId(hWnd, out uint r);
                x.Pid = r;
                list.Add(x);
                return true;

            }, IntPtr.Zero);
            return list;
        }

        /// <summary>
        /// https://stackoverflow.com/a/7740920/6620171
        /// </summary>
        public class GetTitleHelper
        {
            [DllImport("user32.dll", EntryPoint = "SendMessage", CharSet = System.Runtime.InteropServices.CharSet.Auto)]
            private static extern bool SendMessage(IntPtr hWnd, uint Msg, int wParam, StringBuilder lParam);

            [DllImport("user32.dll", SetLastError = true)]
            private static extern IntPtr SendMessage(int hWnd, int Msg, int wparam, int lparam);

            private const int WM_GETTEXT = 0x000D;
            private const int WM_GETTEXTLENGTH = 0x000E;

            public static string GetControlText(IntPtr hWnd)
            {

                // Get the size of the string required to hold the window title (including trailing null.) 
                int titleSize = SendMessage((int)hWnd, WM_GETTEXTLENGTH, 0, 0).ToInt32();

                // If titleSize is 0, there is no title so return an empty string (or null)
                if (titleSize == 0)
                {
                    return string.Empty;
                }

                StringBuilder title = new StringBuilder(titleSize + 1);

                SendMessage(hWnd, WM_GETTEXT, title.Capacity, title);

                return title.ToString();
            }
        }
    }
}
