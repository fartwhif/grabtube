using GrabTube.Views;
using System;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Threading;
using WatiN.Core;

namespace GrabTube
{
    public sealed class GTGlobal
    {
        private static readonly Lazy<GTGlobal> lazy =
            new Lazy<GTGlobal>(() => new GTGlobal());

        public static GTGlobal Instance => lazy.Value;

        private GTGlobal()
        {
            GrabFolder = string.Empty;
            BrowserQueue = new ConcurrentQueue<BrowserAction>();
            BrowserThread = new Thread(new ThreadStart(BrowserThreadLoop));
            BrowserThread.SetApartmentState(ApartmentState.STA);
            BrowserThread.Name = "BrowserThread";
            BrowserThreadAlive = true;
            BrowserThread.Start();
        }
        public string GrabFolder { get; set; }
        private IE _browser { get; set; }
        public IE browser
        {
            get
            {
                browserReady.WaitOne();
                return _browser;
            }
        }

        public Dispatcher MainWindowDispatcher { get; set; }
        public MainWindow MainWin { get; set; }
        public Thread BrowserThread { get; set; } = null;
        public bool BrowserThreadAlive = false;
        public ManualResetEvent BrowserWorkThreadEnd = new ManualResetEvent(false);

        public static void EndBrowserWork()
        {
            Instance.BrowserThreadAlive = false;
        }
        private static void BrowserThreadLoop()
        {
            Instance.BrowserWorkThreadEnd.Reset();
            while (Instance.BrowserThreadAlive)
            {
                Thread.Sleep(500);
                BrowserAction act = null;
                while (Instance.BrowserQueue.TryDequeue(out act) && Instance.BrowserThreadAlive)
                {
                    try
                    {
                        act.Action(Instance._browser);
                    }
                    catch (Exception) { }
                    finally
                    {
                        act.CompletionToken.Set();
                    }
                }
            }
            Instance.BrowserWorkThreadEnd.Set();
        }
        public static void RunBrowserAction(Action<IE> act)
        {
            BrowserAction ba = new BrowserAction() { Action = act, CompletionToken = new ManualResetEvent(false) };
            Instance.BrowserQueue.Enqueue(ba);
            while (!ba.CompletionToken.WaitOne(500) && Instance.BrowserThreadAlive) { }
        }
        public class BrowserAction
        {
            public Action<IE> Action { get; set; } = null;
            public ManualResetEvent CompletionToken { get; set; } = null;
        }

        private readonly ConcurrentQueue<BrowserAction> BrowserQueue;

        public static bool BrowserGoTo(string url)
        {
            RunBrowserAction(new Action<IE>((ie) =>
            {
                Instance.browser.GoTo(url);
                //Instance.browser.WaitForComplete();
            }));
            Thread.Sleep(1500);
            return true;
            //return BrowserWaitForLoad();
        }

        public static bool BrowserWaitForLoad()
        {
            bool x = false;
            RunBrowserAction(new Action<IE>((ie) =>
            {
                string loaded = Instance.browser.Eval("(document.readyState === \"complete\");");
                Stopwatch sw = new Stopwatch(); sw.Start();
                while (loaded != "true")
                {
                    if (sw.ElapsedMilliseconds > 15000) { x = false; return; } // document isn't loading, internet connection problems?
                    Thread.Sleep(500);
                    loaded = Instance.browser.Eval("(document.readyState === \"complete\");");
                }
                x = true;
            }));
            return x;
        }

        public static bool BrowserWaitForIdle()
        {
            bool x = false;
            try
            {
                int iePid = BrowserGetPID();
                if (iePid > -1)
                {
                    TimeSpan maximumTimeDelta = TimeSpan.FromMilliseconds(50);
                    TimeSpan under2PercentMinimumDuration = TimeSpan.FromSeconds(4);
                    Stopwatch under2PercentDuration = new Stopwatch();
                    TimeSpan prevTime = ieTime;
                    RunBrowserAction(new Action<IE>((ie) =>
                    {
                        while (true)
                        {

                            //ieproc is mistakenly being set to the host process not the children
                            GTGlobal.ieproc.Refresh();

                            TimeSpan p = GTGlobal.ieTime;
                            TimeSpan delta = p - prevTime;
                            prevTime = p;

                            Debug.WriteLine(delta.Ticks);

                            if (delta <= maximumTimeDelta)
                            {
                                if (under2PercentDuration.Elapsed >= under2PercentMinimumDuration)
                                {
                                    x = true;
                                    break;
                                }
                                else if (!under2PercentDuration.IsRunning)
                                {
                                    under2PercentDuration.Restart();
                                }
                            }
                            else
                            {
                                under2PercentDuration.Stop();
                            }
                            Thread.Sleep(250);
                        }
                    }));
                }
            }
            catch { }
            return x;
        }



        public static string BrowserCurrentHTML => BrowserGetCurrentHTML();


        public static void BrowserStopThread()
        {
            Instance.BrowserThreadAlive = false;
        }

        public static string BrowserGetCurrentHTML()
        {
            string x = null;
            RunBrowserAction(new Action<IE>((ie) =>
            {
                x = Instance.browser.Html;
            }));
            return x;
        }

        public static string BrowserEval(string statement)
        {
            string x = null;
            RunBrowserAction(new Action<IE>((ie) =>
            {
                x = Instance.browser.Eval(statement);
            }));
            return x;
        }

        public static int BrowserGetPID()
        {
            int pid = -1;
            RunBrowserAction((ie) =>
            {

                if (Instance._browser != null)
                {
                    try
                    {
                        pid = Instance._browser.ProcessID;
                    }
                    catch (Exception)
                    {
                    }
                }
            });
            return pid;
        }

        public static void BrowserRunScript(string script)
        {
            RunBrowserAction((ie) => { Instance.browser.RunScript(script); });
        }

        public static void BrowserRenew()
        {
            browserReady.Reset();
            RunBrowserAction(new Action<IE>((ie) =>
            {
                if (Instance._browser != null)
                {
                    try
                    {
                        Instance._browser.ForceClose();
                        Instance._browser.Dispose();
                    }
                    catch { }
                }

                string hint = @"C:\Program Files\Internet Explorer\iexplore.exe";

                if (File.Exists(hint))
                {
                    string pathvar = Environment.GetEnvironmentVariable("PATH");
                    Environment.SetEnvironmentVariable("PATH", @$"{pathvar};{Path.GetDirectoryName(hint)}");
                }

                Instance._browser = new IE(Constants.browserInProc);
                if (!Instance.ShowBrowser)
                {
                    ShowWindowAsync((int)Instance._browser.hWnd, (int)SW.SHOWMAXIMIZED);
                }

                Instance._browser.Visible = Instance.ShowBrowser;

                Instance.pid = Instance._browser.DomContainer.ProcessID;
                ieproc = Process.GetProcessById(Instance.pid);


                browserReady.Set();
            }));
        }



        private int pid = -1;

        public static TimeSpan ieTime => Instance._ieproc.TotalProcessorTime;

        private Process _ieproc = null;
        public static Process ieproc
        {
            get => Instance._ieproc;
            set => Instance._ieproc = value;
        }

        private PerformanceCounter _performance_cpu = null;
        public static PerformanceCounter performance_cpu
        {
            get => Instance._performance_cpu;
            set => Instance._performance_cpu = value;
        }

        private PerformanceCounter _performance_ram = null;
        public static PerformanceCounter performance_ram
        {
            get => Instance._performance_ram;
            set => Instance._performance_ram = value;
        }

        private static readonly ManualResetEvent browserReady = new ManualResetEvent(false);

        public static void BrowserSetShowBrowser(bool show)
        {
            if (show != Instance.ShowBrowser)
            {
                Instance.ShowBrowser = show;
                RunBrowserAction(new Action<IE>((ie) =>
                {
                    int param = show ? (int)SW.SHOW : (int)SW.HIDE;
                    ShowWindowAsync((int)Instance._browser.hWnd, param);
                    //Instance.browser.Visible = show;
                }));
            }
        }

        public bool ShowBrowser = false;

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
