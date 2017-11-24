using GrabTube.Views;
using HTMLConverter;
using SafeConfig;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data.SQLite;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Markup;
using WatiN.Core;
using YoutubeExtractor;
using WinForms = System.Windows.Forms;

namespace GrabTube.ViewModels
{
    public partial class MainWindowPresenter : Presenter
    {
        private SQLiteConnection db = null;
        private ConfigManager cfg = null;
        private MainWindow win = null;
        public MainWindowPresenter(MainWindow win)
            : base(win)
        {
            this.win = win;
            cfg = new ConfigManager()
                .WithCurrentUserScope()
                .WithEntropy(Support.entropy)
                .AtFolder(Support.path_data)
                .Load();
            this.win.Loaded += win_Loaded;
            this.win.Closing += win_Closing;
        }
        private void win_Closing(object sender, System.ComponentModel.CancelEventArgs e)
        {
            if (db != null)
                try { db.Close(); }
                catch { }
            Disposables.ToList().ForEach(k => { if (k != null) k.Dispose(); });
            closed = true;
            cancelled = true;
        }
        private bool closed = false;
        private CookieContainer CookieJar = null;
        private void win_Loaded(object sender, System.Windows.RoutedEventArgs e)
        {
            var newDb = false;
            if (!GrabDbExists)
            {
                startNewDb();
                OpenDb();
                newDb = true;
            }
            if (newDb)
            {
                Login();
                YoutubePlaylist pl = null;
                var r = Support.GetLibraryUrl(ref pl);
                if (r == Support.GetLibraryUrlResult.DocumentNotLoading)
                {
                    MessageBox.Show(win, "Problem loading Youtube homepage, try again later.");
                    win.Close();
                    return;
                }
                else if (r == Support.GetLibraryUrlResult.FoundLink)
                {
                    if (pl != null && !string.IsNullOrWhiteSpace(pl.Url))
                    {
                        UpdateList(pl);
                        GatherLists();
                    }
                }
            }

            if (CookieJar == null)
                FillCookieJar();



         

            if (!GrabFolderExists)
                SetGrabFolder(true);
            else OpenDb();
            Lists = GetLists();
            NotifyPropertyChanged("Lists");
            updateTimer = new Timer((r) =>
            {
                tick();
            });
            updateTimer.Change(0, 1000);

        }
        private void FillCookieJar()
        {
            
            (new Thread(() =>
            {
            Busy = true;
            using (var ie = new IE(Constants.subscriptionsUrl))
            {
                ie.Visible = false;
                Support.WaitForLoad(ie);
                ie.WaitForComplete();
               // CookieJar = ie.GetCookieContainerForUrl(new Uri(Constants.subscriptionsUrl));//doesn't work
               // var f = GetCookieString(Constants.subscriptionsUrl); //doesn't work
               // var u = GetUriCookieContainer(new Uri(Constants.subscriptionsUrl));
                var c = FullWebBrowserCookie.GetCookieInternal(new Uri(Constants.subscriptionsUrl), false);
                Debug.WriteLine(c);
                CookieJar = new CookieContainer();
                CookieJar.SetCookies(new Uri(Constants.subscriptionsUrl), c.Replace(';', ','));

                var scj = YoutubeExtractor.SingleCookieJar.Instance;

                scj.CookieJar = CookieJar;
                scj.CookieString = c;
                //var k = ie.Eval("document.cookie");
                //CookieJar = GetCc(k, Constants.tubeDomain);
                //YoutubeExtractor.SingleCookieJar.Instance.CookieJar = CookieJar;
                ie.Close();
            }


            Busy = false;
            }) { ApartmentState = ApartmentState.STA }).Start();
        }
        //取当前webBrowser登录后的Cookie值   
        [DllImport("wininet.dll", CharSet = CharSet.Auto, SetLastError = true)]
        static extern bool InternetGetCookieEx(string pchURL, string pchCookieName, StringBuilder pchCookieData, ref System.UInt32 pcchCookieData, int dwFlags, IntPtr lpReserved);

        //取出Cookie，当登录后才能取    
        private static string GetCookieString(string url)
        {
            // Determine the size of the cookie      
            UInt32 datasize = 256 * 1024;
            StringBuilder cookieData = new StringBuilder(Convert.ToInt32(datasize));
            if (!InternetGetCookieEx(url, null, cookieData, ref datasize, 0x00002000, IntPtr.Zero))
            {
                if (datasize < 0)
                    return null;
                // Allocate stringbuilder large enough to hold the cookie    
                cookieData = new StringBuilder(Convert.ToInt32(datasize));
                if (!InternetGetCookieEx(url, null, cookieData, ref datasize, 0x00002000, IntPtr.Zero))
                    return null;
            }
            return cookieData.ToString();
        }
        [DllImport("wininet.dll", SetLastError = true)]
        public static extern bool InternetGetCookieEx(
            string url,
            string cookieName,
            StringBuilder cookieData,
            ref int size,
            Int32 dwFlags,
            IntPtr lpReserved);

        private const Int32 InternetCookieHttponly = 0x2000;

        /// <summary>
        /// Gets the URI cookie container.
        /// </summary>
        /// <param name="uri">The URI.</param>
        /// <returns></returns>
        public static CookieContainer GetUriCookieContainer(Uri uri)
        {
            CookieContainer cookies = null;
            // Determine the size of the cookie
            int datasize = 8192 * 16;
            StringBuilder cookieData = new StringBuilder(datasize);
            if (!InternetGetCookieEx(uri.ToString(), null, cookieData, ref datasize, InternetCookieHttponly, IntPtr.Zero))
            {
                if (datasize < 0)
                    return null;
                // Allocate stringbuilder large enough to hold the cookie
                cookieData = new StringBuilder(datasize);
                if (!InternetGetCookieEx(
                    uri.ToString(),
                    null, cookieData,
                    ref datasize,
                    InternetCookieHttponly,
                    IntPtr.Zero))
                    return null;
            }
            if (cookieData.Length > 0)
            {
                cookies = new CookieContainer();
                cookies.SetCookies(uri, cookieData.ToString().Replace(';', ','));
            }
            return cookies;
        }

        private static CookieContainer GetCc(string cookie, string Domain)
        {
            //https://stackoverflow.com/questions/24385490/how-to-get-all-cookies-from-watin
            //https://stackoverflow.com/questions/6137310/getting-a-list-of-cookies-set-using-watin
            CookieContainer Cc = new CookieContainer();
            string[] arrCookie;
            string[] allcookies = cookie.Split(';');
            for (int i = 0; i < allcookies.Length; i++)
            {
                arrCookie = allcookies[i].Split('=');
                Cookie TCookie = new Cookie();
                TCookie.Name = arrCookie[0].Trim().ToString();
                TCookie.Value = arrCookie[1].Trim().ToString();
                TCookie.Domain = Domain;
                Cc.Add(TCookie);
            }
            return Cc;
        }

        private void Exit()
        {
            win.Close();
        }
        private void OpenDb()
        {
            if (db == null)
            {
                db = new SQLiteConnection("Data Source='" + GrabDbPath + "';Version=3;");
                db.Open();
            }
        }
        private void startNewDb()
        {
            var assembly = Assembly.GetExecutingAssembly();
            var resourceName = "GrabTube.grab.db";
            byte[] dbTemplate = null;
            using (Stream stream = assembly.GetManifestResourceStream(resourceName))
            {
                using (MemoryStream ms = new MemoryStream())
                {
                    stream.CopyTo(ms);
                    dbTemplate = ms.ToArray();
                }
            }
            File.WriteAllBytes(GrabDbPath, dbTemplate);
        }
        private bool GrabFolderExists { get { return Directory.Exists(GrabFolder); } }
        private bool GrabDbExists { get { return File.Exists(GrabDbPath); } }
        private string GrabDbPath { get { return Path.Combine(Support.path_data, "grab.db"); } }
        private string GrabFolder { get { return cfg.Get<string>("grabfolder"); } set { cfg.Set("grabfolder", value); cfg.Save(); } }
        private void SetGrabFolder(bool ExitIfCancel)
        {
            var dialog = new WinForms.FolderBrowserDialog();
            dialog.Description = "Set the grab (download) folder.";
            if (GrabFolderExists)
                dialog.SelectedPath = GrabFolder;
            WinForms.DialogResult result = dialog.ShowDialog(win.GetIWin32Window());
            if (result != WinForms.DialogResult.OK)
            {
                if (ExitIfCancel)
                {
                    MessageBox.Show(win, "You must set a grab (download) folder to use " + Constants.appName);
                    win.Close();
                }
                return;
            }
            GrabFolder = dialog.SelectedPath;
        }
        private void SingleGrab()
        {
            StringInputWindow siw = new StringInputWindow(new StringInputWindowPresenter.StringInputWindowData() { Title = "Single Grab - Enter Youtube video URL", ButtonText = "OK" });
            var res = siw.ShowDialog(win);
            if (res.HasValue && res.Value)
            {
                var url = siw.ViewModel.Data.Input;
                if (string.IsNullOrWhiteSpace(url)) return;
                VideoInfo info = null;
                string fpThumb = null;
                string fpVid = null;
                Support.Download(url, GrabFolder, (t, d) =>
                {
                    return true;
                }, ref info, ref fpThumb, ref fpVid, CookieJar);
            }
        }
        private ConcurrentBag<IDisposable> Disposables = new ConcurrentBag<IDisposable>();
        private void Login()
        {
            bool synchronous = true;
            var msg1 = @"A browser window will appear.  Login and ensure you're logged in.  This process is necessary to access private lists and videos.
After Login is complete close the browser window.    To forego this process and stay logged out close the browser window and your private lists and videos will be unavailable.  You can log in/out again later via the login menu item.";
            if (!synchronous)
            {
                msg1 += "  After 100 seconds the browser will be forced to close.";
                MessageBox.Show(win, msg1);
                (new Thread(() =>
                {
                    var ie = new IE(Constants.subscriptionsUrl);
                    Disposables.Add(ie);

                }) { ApartmentState = ApartmentState.STA }).Start();
            }
            else
            {
                MessageBox.Show(win, msg1);
                using (var browser = new IE(Constants.subscriptionsUrl,false)) {

                    try
                    {
                        while (true)
                        {
                            var r = browser.hWnd;
                            Thread.Sleep(1000);
                        }
                    }
                    catch (Exception ex)
                    {

                    }

                    //browser.AutoClose = false; 
                    //while(browser)
                }
                FillCookieJar();
            }
        }
        public void UpdateList(YoutubePlaylist lis = null)
        {
            YoutubePlaylist t = null;
            if (lis != null) t = lis;
            else
            {
                StringInputWindow siw = new StringInputWindow(new StringInputWindowPresenter.StringInputWindowData() { Title = "Enter List URL", ButtonText = "OK" });
                var res = siw.ShowDialog(win);
                if (!res.HasValue || res.HasValue && !res.Value) return;
                t = new YoutubePlaylist() { Url = siw.ViewModel.Data.Input, Grab = true };
            }
            int id = t.Id;
            var sql = string.Empty;
            var insert = false;
            if (id > -1)
                sql = string.Format(@"update list SET url = '{0}',name='{1}',vidcount={2},thumb_url='{3}', grab={5} where id = {4}",
                    t.Url.Replace("'", "''"), t.Name.Replace("'", "''"), t.NumVideos, t.UrlThumb.Replace("'", "''"), id, t.Grab.ToBinaryInt());
            else
            {
                sql = string.Format(@"insert into list (url,name,vidcount,thumb_url,grab) values ('{0}','{1}','{2}','{3}',{4})",
                    t.Url.Replace("'", "''"), t.Name.Replace("'", "''"), t.NumVideos, t.UrlThumb.Replace("'", "''"), t.Grab.ToBinaryInt());
                insert = true;
            }
            SQLiteCommand command = new SQLiteCommand(sql, db);
            command.ExecuteNonQuery();
            if (insert)
                t.Id = Support.GetLastInsertedId(db);// list.Id;
            Lists = GetLists();
            NotifyPropertyChanged("Lists");
        }
        private readonly object updateListSync = new object();
        public List<YoutubePlaylist> Lists { get; set; }
        private YoutubePlaylist GetList(string listUrl)
        {
            var lists = GetLists(string.Format(" where url like '%{0}%'", listUrl));
            if (lists.Count > 0)
                return lists[0];
            return null;
        }
        private List<YoutubePlaylist> GetLists(string where = "")
        {
            var lookups = Support.GetPlaylistVidLookups(db);
            var vids = Support.GetAllVideos(db);
            List<YoutubePlaylist> Lists = new List<YoutubePlaylist>();
            string sql = string.Format("select * from list" + where);
            SQLiteCommand command = new SQLiteCommand(sql, db);
            SQLiteDataReader reader = command.ExecuteReader();
            while (reader.Read())
            {
                YoutubePlaylist list = new YoutubePlaylist();
                list.Id = reader.SafeGetInt("id");
                list.Url = reader.SafeGetString("url");
                list.NumVideos = reader.SafeGetInt("vidcount");
                list.UrlThumb = reader.SafeGetString("thumb_url");
                list.Name = reader.SafeGetString("name");
                list.Grab = (reader.SafeGetInt("grab") == 1);
                var mylooks = lookups.Where(k => k.ListId == list.Id).Select(k => k.VideoId).ToList();
                list.Videos = vids.Where(k => mylooks.Contains(k.Id)).OrderByDescending(k => k.TimeDownloadedDT).ToList();
                Lists.Add(list);
            }
            return Lists;
        }
        private void DeleteList()
        {
            var objItem = win.lvLists.SelectedItem;
            if (objItem == null) return;
            var item = (YoutubePlaylist)objItem;
            string sql = string.Format("delete from list where id = {0}", item.Id);
            SQLiteCommand command = new SQLiteCommand(sql, db);
            command.ExecuteNonQuery();
            Lists = GetLists();
            NotifyPropertyChanged("Lists");
        }
        private YoutubePlaylist GetMainPlayList()
        {
            return Lists.FirstOrDefault(k => k.Url.EndsWith("/playlists"));
        }
        private List<YoutubePlaylist> FindPlaylists()
        {
            Busy = true;
            cancelled = false;
            List<YoutubePlaylist> foundPlaylists = new List<YoutubePlaylist>();
            var mainplaylist = GetMainPlayList();
            if (mainplaylist != null)
            {
                Func<string, double, bool> progress2 = (t, d) => { return UpdateProgress(null, mainplaylist, t, d); };
                while (true)
                {
                    try
                    {
                        var j = mainplaylist.Url;
                        if (j.StartsWith("/channel"))
                            j = Constants.urlTube + j;
                        foundPlaylists = Support.getPlaylists(j, ref cancelled, progress2);
                        if (cancelled) { Busy = false; return new List<YoutubePlaylist>(); }
                    }
                    catch
                    {
                        Thread.Sleep(1000);
                        continue;
                    }
                    break;
                }
            }
            Busy = false;
            return foundPlaylists;
        }
        private void GatherLists()
        {
            (new Thread(() =>
            {
                var found = FindPlaylists();
                found.Where(k => !Lists.Any(r => r.Url == k.Url)).ToList().ForEach(k =>
                {
                    UpdateList(k);
                });
                if (!Lists.Any(k => k.Url == Constants.urlHistory))
                    UpdateList(new YoutubePlaylist() { Name = "History", Url = Constants.urlHistory, Grab = false });
                if (!Lists.Any(k => k.Url == Constants.urlWatchLater))
                    UpdateList(new YoutubePlaylist() { Name = "Watch later", Url = Constants.urlWatchLater, Grab = true });
            }
            ) { ApartmentState = ApartmentState.STA }).Start();
        }
        private void Start()
        {
            if (Busy) return;
            (new Thread(() => { Grab(); }) { ApartmentState = ApartmentState.STA }).Start();
        }
        private delegate bool BoolVidYoutubePlaylistStringDoubleDelegate(Vid vid, YoutubePlaylist pl, string m, double k);
        private void RefreshLists()
        {
            if (InvokeAsyncIfNecessary(new voidDelegate(RefreshLists))) return;
            Lists = GetLists();
            NotifyPropertyChanged("Lists");
        }
        private void refreshSelectedPlaylistVideos()
        {
            if (InvokeAsyncIfNecessary(new voidDelegate(refreshSelectedPlaylistVideos))) return;
            ICollectionView view = CollectionViewSource.GetDefaultView(Lists);
            view.Refresh();
            ICollectionView view2 = CollectionViewSource.GetDefaultView(SelectedPlaylist.Videos);
            view.Refresh();
            NotifyPropertyChanged("SelectedPlaylist");
            NotifyPropertyChanged("Lists");
        }
        private delegate void voidDelegate();
        private delegate void voidUpdateDelegate(Update d);
        private void tick(Update last = null)
        {
            if (last == null && (DateTime.Now - latestUpdate > new TimeSpan(0, 0, 2) || updates.Count < 1)) return;

            if (last == null)
            {
                Update g = null;
                var upds = updates.Take(updates.Count);
                g = upds.Last();
                if (InvokeAsyncIfNecessary(new voidUpdateDelegate(tick), g)) return;
            }

            if (last.d == 100)
            {
                last.pl.Status = string.Empty;
            }
            else
            {
                if (last.d == 0)
                    last.pl.Status = string.Format("{0}", last.blurb);
                else
                    last.pl.Status = string.Format("{0:F1}% {1}", last.d, last.blurb);
            }
            ICollectionView view = CollectionViewSource.GetDefaultView(Lists);
            view.Refresh();
        }
        private class Update
        {
            public Vid vid;
            public YoutubePlaylist pl;
            public string blurb;
            public double d;
        }
        private ConcurrentQueue<Update> updates = new ConcurrentQueue<Update>();
        private DateTime latestUpdate = DateTime.MinValue;
        private Timer updateTimer = null;
        private bool UpdateProgress(Vid vid, YoutubePlaylist pl, string blurb, double d)
        {
            //object res = false;
            //if (InvokeIfNecessaryWithRes(new BoolVidYoutubePlaylistStringDoubleDelegate(UpdateProgress), ref res, vid, pl, blurb, d)) return (bool)res;
            // updates.em
            updates.Enqueue(new Update() { vid = vid, pl = pl, d = d, blurb = blurb });
            latestUpdate = DateTime.Now;
            if (cancelled) return false;
            return (!closed);
        }
        public bool Busy { get { return _Busy; } set { _Busy = value; NotifyPropertyChanged("Busy"); } }
        private bool _Busy = false;
        private void Cancel()
        {
            cancelled = true;
        }
        private bool cancelled = false;
        private void Grab()
        {
            Busy = true;
            cancelled = false;
            try
            {
                var listsGrab = new List<YoutubePlaylist>();
                listsGrab.AddRange(Lists.Where(k => k.Name != "Liked videos" && k.Name != "History" && !k.Url.EndsWith("/playlists")).ToList());
                listsGrab = listsGrab.OrderBy(k => k.NumVideos).ToList();
                listsGrab.AddRange(Lists.Where(k => k.Name == "Liked videos" || k.Name == "History").ToList());
                listsGrab = listsGrab.Where(k => k.Grab).ToList();
                //listsGrab = listsGrab.GroupBy(g => new { g.Url })
                //              .Select(g => g.First())
                //              .Where(k => k.Grab)
                //              .ToList();
                foreach (YoutubePlaylist pl in listsGrab)//  listsGrab.ForEach(pl =>
                {
                    if (cancelled) { pl.Status = string.Empty; Busy = false; return; }
                    Func<string, double, bool> progress2 = (t, d) => { return UpdateProgress(null, pl, t, d); };
                    var urlPl = Support.GetPlaylistUrlFromId(pl.Url);
                    Console.WriteLine(pl.ToString());
                    var vids = Support.getVideoIds(urlPl, ref cancelled, progress2);
                    if (cancelled) { pl.Status = string.Empty; Busy = false; return; }
                    while (vids == null)
                    {
                        vids = Support.getVideoIds(urlPl, ref cancelled, progress2);
                        if (cancelled) { pl.Status = string.Empty; Busy = false; return; }
                        Thread.Sleep(1000);
                    }
                    vids = vids.Distinct().ToList();
                    if (pl.NumVideos != vids.Count) { pl.NumVideos = vids.Count; UpdateList(pl); }
                    List<Vid> pending = new List<Vid>();
                    vids.ForEach(u =>
                    {
                        if (cancelled) { pl.Status = string.Empty; Busy = false; return; }
                        Vid v = Support.GetExistingData(Support.GetVideoUrlFromId(u), db);
                        if (string.IsNullOrWhiteSpace(v.Url))
                            v.Url = Support.GetVideoUrlFromId(u);
                        var cached = Support.VideoDownloaded(u, db);
                        bool foundFile = false;
                        if (cached.Count < 1)
                        {
                            var p = Support.VideoDownloadedInfer(GrabFolder, v.Url);
                            if (p != null)
                                foundFile = true;
                        }
                        if (cached.Count < 1 && !foundFile)
                        {
                            pending.Add(v);
                        }
                    });
                    Console.WriteLine("{0}, Pending: {1}", pl.ToString(), pending.Count);
                    pending.ForEach(u =>
                    {
                        if (cancelled) { pl.Status = string.Empty; Busy = false; return; }
                        Func<string, double, bool> progress = (t, d) => { return UpdateProgress(u, pl, t, d); };
                        if (Support.GetVideo(GrabFolder, pl, u.Url, ref u, progress, CookieJar))
                        {
                            Support.updateVideoData(db, u);
                            Support.InsertListVideoLookup(db, new PlaylistVidLookup(0, u.Id, pl.Id));
                            pl.Videos.Add(u);
                            if (SelectedPlaylist == pl)
                                refreshSelectedPlaylistVideos();
                        }
                        else
                            if (cancelled) { pl.Status = string.Empty; Busy = false; return; }
                    });
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message);
            }
            RefreshLists();
            Busy = false;
            return;
            #region crap
            //var db = new SQLiteConnection("Data Source=watched.db;Version=3;");
            //db.Open();
            //DateTime tim = DateTime.Now - new TimeSpan(100, 0, 0);
            //while (true)
            //{
            //    while (true)
            //    {
            //        if (DateTime.Now - tim > new TimeSpan(0, 5, 0))
            //            break;//refresh
            //        Thread.Sleep(1000);
            //    }
            //    var latest = getLatest(urlSubscriptions,1);
            //    tim = DateTime.Now;
            //    foreach (var vgr in latest)
            //    {
            //        Vid v = GetExistingData(vgr, db);
            //        if (v.Url != "")
            //        {
            //            if (v.Watched)
            //                continue;
            //        }
            //        else
            //        {
            //            v.Url = vgr;
            //            updateRow(db, v);
            //        }
            //        if (!v.Downloaded)
            //        {
            //            doMedia(v, db);
            //            v = GetExistingData(vgr, db);
            //        }
            //        if (v.Watched)
            //            continue;
            //        v = GetExistingData(vgr, db);
            //        playMedia(v.FilePath);
            //        v.Watched = true;
            //        updateRow(db, v);
            //        if (DateTime.Now - tim > new TimeSpan(0, 20, 0))
            //            break;//refresh
            //    }
            //}
            #endregion
        }
        public void SetSelectedPlaylist(YoutubePlaylist pl)
        {
            _SelectedPlaylist = pl;
            NotifyPropertyChanged("SelectedPlaylist");
        }
        private YoutubePlaylist _SelectedPlaylist = null;
        public YoutubePlaylist SelectedPlaylist { get { return _SelectedPlaylist; } }
        public void SetSelectedVideo(Vid v)
        {
            _SelectedVideo = v;
            if (_SelectedVideo != null && !string.IsNullOrWhiteSpace(_SelectedVideo.Description))
            {
                var ht = _SelectedVideo.Description;
                //slimy fix to some of the encoding damage
                ht = ht.Replace("â€™", "'");
                ht = ht.Replace("â€œ", "&quot;");
                ht = ht.Replace("â€", "&quot;");
                ht = ht.Replace("â†“", "↓");
                ht = ht.Replace("âœœ", "✜");
                var xa = HtmlToXamlConverter.ConvertHtmlToXaml(ht, true).Replace(" xml:space=\"preserve\" ", " ");
                var doc = XamlReader.Parse(xa) as FlowDocument;
                SubscribeToAllHyperlinks(doc);
                win.fdrDescription.Document = doc;
            }
            else
                win.fdrDescription.Document = null;
            NotifyPropertyChanged("SelectedVideo");
        }
        void SubscribeToAllHyperlinks(FlowDocument flowDocument)
        {
            //http://stackoverflow.com/questions/5465667/handle-all-hyperlinks-mouseenter-event-in-a-loaded-loose-flowdocument
            var hyperlinks = Support.GetVisuals(flowDocument).OfType<Hyperlink>();
            foreach (var link in hyperlinks)
                link.RequestNavigate += new System.Windows.Navigation.RequestNavigateEventHandler(link_RequestNavigate);
        }
        void link_RequestNavigate(object sender, System.Windows.Navigation.RequestNavigateEventArgs e)
        {
            //http://stackoverflow.com/questions/2288999/how-can-i-get-a-flowdocument-hyperlink-to-launch-browser-and-go-to-url-in-a-wpf
            var url = e.Uri.OriginalString;
            if (url.StartsWith("/"))
                url = Constants.urlTube + url;
            Process.Start(new ProcessStartInfo(url));
            e.Handled = true;
        }
        private Vid _SelectedVideo = null;
        public Vid SelectedVideo { get { return _SelectedVideo; } }
        public void ShareVideo(Vid vid)
        {
            try
            {
                var t = Support.GetVideoUrlFromId(vid.Url);
                Clipboard.SetText(t, TextDataFormat.Text);
                MessageBox.Show(win, "URL copied to clipboard.");
            }
            catch { }
        }
        internal void GoToPage(Vid vid)
        {
            Process.Start(new ProcessStartInfo(Support.GetVideoUrlFromId(vid.Url)));
        }
        internal void Watch(Vid vid)
        {
            Process process = new Process();
            process.StartInfo.FileName = vid.FilePath;
            process.StartInfo.WindowStyle = ProcessWindowStyle.Maximized;
            process.Start();
        }
    }
}
