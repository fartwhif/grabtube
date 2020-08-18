using GrabTube.Views;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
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
            _rand = new Random();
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
        public static ManualResetEvent BrowserReady => browserReady;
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
                    catch (Exception ex) { act.Exception = ex; }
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
            while (!ba.CompletionToken.WaitOne(500) && Instance.BrowserThreadAlive) { Thread.Yield(); }
            if (ba.Exception != null)
            {
                throw (ba.Exception);
            }
        }
        public class BrowserAction
        {
            public Action<IE> Action { get; set; } = null;
            public ManualResetEvent CompletionToken { get; set; } = null;
            public Exception Exception { get; set; } = null;
        }

        private readonly ConcurrentQueue<BrowserAction> BrowserQueue;

        public static bool BrowserGoTo(string url)
        {
            RunBrowserAction(new Action<IE>((ie) =>
            {
                ie.GoTo(url);
                //Instance.browser.WaitForComplete();
            }));
            Thread.Sleep(1500);
            return true;
            //return BrowserWaitForLoad();
        }

        //public static bool BrowserWaitForLoad()
        //{
        //    bool x = false;
        //    RunBrowserAction(new Action<IE>((ie) =>
        //    {
        //        try
        //        {
        //            string loaded = ie.Eval("(document.readyState === \"complete\");");
        //            Stopwatch sw = new Stopwatch(); sw.Start();
        //            while (loaded != "true")
        //            {
        //                if (sw.ElapsedMilliseconds > 15000) { x = false; return; } // document isn't loading, internet connection problems?
        //                Thread.Sleep(500);
        //                loaded = ie.Eval("(document.readyState === \"complete\");");
        //            }
        //            x = true;
        //        }
        //        catch (Exception ex) { Debugger.Break(); }
        //    }));
        //    return x;
        //}

        public static bool BrowserWaitForIdle()
        {
            bool x = false;
            try
            {
                //determine moment IE process qualifies as idle
                TimeSpan idleBelow = TimeSpan.FromMilliseconds(30);
                TimeSpan minDuration = TimeSpan.FromSeconds(4);
                Stopwatch elapsed = new Stopwatch();
                TimeSpan prevTime = IEProcessorTime;
                List<long> samples = new List<long>();
                RunBrowserAction(new Action<IE>((ie) =>
                {
                    while (true)
                    {
                        TimeSpan p = IEProcessorTime;
                        TimeSpan used = p - prevTime;
                        prevTime = p;
                        samples.Add(used.Ticks);
                        if (samples.Count > 10)
                        {
                            samples.RemoveAt(0);
                        }
                        Debug.WriteLine(new TimeSpan((long)samples.Average()));
                        if (samples.Count == 10 && (long)samples.Average() < idleBelow.Ticks)
                        {
                            if (elapsed.Elapsed >= minDuration)
                            {
                                x = true;
                                break;
                            }
                            else if (!elapsed.IsRunning)
                            {
                                elapsed.Restart();
                            }
                        }
                        else
                        {
                            elapsed.Stop();
                        }
                        Thread.Sleep(250);
                    }
                }));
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
                x = ie.Eval(statement);
            }));
            return x;
        }

        public static uint BrowserGetPID()
        {
            //return Instance.IETab.Pid;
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
            return (uint)pid;
        }

        public static void BrowserRunScript(string script)
        {
            RunBrowserAction((ie) => { ie.RunScript(script); });
        }

        public static void StartBrowser()
        {
            browserReady.Reset();
            int tabId = 0;
            RunBrowserAction(new Action<IE>((ie) =>
            {
                IE browser = ie;
                if (browser != null)
                {
                    try
                    {
                        browser.ForceClose();
                        browser.Dispose();
                    }
                    catch { }
                }

                string hint = @"C:\Program Files\Internet Explorer\iexplore.exe";

                if (File.Exists(hint))
                {
                    string pathvar = Environment.GetEnvironmentVariable("PATH");
                    Environment.SetEnvironmentVariable("PATH", @$"{pathvar};{Path.GetDirectoryName(hint)}");
                }

                browser = new IE(Constants.browserInProc);
                //if (!Instance.ShowBrowser)
                //{
                //    ShowWindowAsync((int)browser.hWnd, (int)SW.HIDE);
                //}

                browser.Visible = Instance.ShowBrowser;
                Instance._browser = browser;
            }));
            Random((rng) => tabId = rng.Next(0, int.MaxValue));
            BrowserGoTo("about:blank");

            RunBrowserAction(new Action<IE>((ie) =>
            {
                //int param = true ? (int)SW.SHOW : (int)SW.HIDE;
                //ShowWindowAsync((int)ie.hWnd, param);


                ie.RunScript(@$"
document.tabId1 = function(){{ 
	document.title = ""{tabId}"";
}};
document.tabId2 = function(){{
    setTimeout(document.tabId1, 100);
}};");
                ie.RunScript("document.tabId2();");


                //Thread.Yield();
                Instance._IETab = ProcessFinder.GetInternetExplorerWorkerInstancePID(ie, tabId);
                if (Instance._IETab != null)
                {
                    Instance._IETab.Process = Process.GetProcessById((int)Instance._IETab.Pid);
                }
            }));

            //if (!loaded)
            //{
            //    throw new Exception("Failed to initialize internet explorer.");
            //}


            if (Instance._IETab == null)
            {
                throw new Exception("Failed to find PID of Internet Explorer worker process.");
            }
            browserReady.Set();
        }

        private readonly Random _rand = null;
        //private static Random rand { get { return Instance._rand; } }
        public static void Random(Action<Random> randomAction)
        {
            lock (Instance._rand)
            {
                randomAction(Instance._rand);
            }
        }
        private ProcessFinder.Win _IETab = null;
        public static ProcessFinder.Win IETab => Instance._IETab;



        public static TimeSpan IEProcessorTime
        {
            get
            {
                Process p = Instance._IETab.Process;
                p.Refresh();
                return p.TotalProcessorTime;
            }
        }

        //private Process _ieproc = null;
        //public static Process ieproc
        //{
        //    get => Instance._ieproc;
        //    set => Instance._ieproc = value;
        //}

        //private PerformanceCounter _performance_cpu = null;
        //public static PerformanceCounter performance_cpu
        //{
        //    get => Instance._performance_cpu;
        //    set => Instance._performance_cpu = value;
        //}

        //private PerformanceCounter _performance_ram = null;
        //public static PerformanceCounter performance_ram
        //{
        //    get => Instance._performance_ram;
        //    set => Instance._performance_ram = value;
        //}

        public static readonly ManualResetEvent browserReady = new ManualResetEvent(false);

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
