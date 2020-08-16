using GrabTube.Views;
using HTMLConverter;
using SafeConfig;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Data.SQLite;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Markup;
using System.Windows.Threading;
using WatiN.Core;
using YoutubeExplode.Videos;

namespace GrabTube.ViewModels
{
    public partial class MainWindowPresenter : Presenter
    {
        private SQLiteConnection db = null;
        private readonly ConfigManager cfg = null;
        private readonly MainWindow win = null;
        public MainWindowPresenter(MainWindow win)
            : base(win)
        {
            this.win = win;
            cfg = new ConfigManager()
                .WithCurrentUserScope()
                .WithEntropy(Support.entropy)
                .AtFolder(Support.path_data)
                .Load();
            _Settings.Load(cfg);
            this.win.Loaded += win_Loaded;
            this.win.Closing += win_Closing;
            Lists = new ObservableCollection<YoutubePlaylist>();

            GTGlobal.Instance.MainWindowDispatcher = Dispatcher.CurrentDispatcher;
            GTGlobal.Instance.MainWin = win;
            GTGlobal.Instance.ShowBrowser = _Settings.ShowBrowser;
            GTGlobal.StartBrowser();
        }
        private void win_Closing(object sender, System.ComponentModel.CancelEventArgs e)
        {
            if (db != null)
            {
                try { db.Close(); }
                catch { }
            }

            Disposables.ToList().ForEach(k => { if (k != null) { k.Dispose(); } });
            closed = true;
            cancelled = true;
            FeedWatchCanceller.Set();
            _Settings.Save(cfg);
            cfg.Save();


            Support.BrowserShutdown();
        }
        private bool closed = false;
        private readonly CookieContainer CookieJar = null;



        private void win_Loaded(object sender, System.Windows.RoutedEventArgs e)
        {


            bool newDb = false;
            if (!GrabDbExists)
            {
                startNewDb();
                OpenDb();
                newDb = true;
            }
            if (newDb)
            {
                Login();
                UpdateLibraryAndLists();
            }
            if (CookieJar == null)
            {
                FillCookieJar();
            }

            win.lvLists.ItemsSource = Lists;
            ListsView = CollectionViewSource.GetDefaultView(Lists);
            if (!GrabFolderExists)
            {
                SetGrabFolder(true);
            }
            else
            {
                OpenDb();
            }

            List<YoutubePlaylist> Lishts = GetLists(db);
            //Lists.Clear();
            //Lishts.ForEach(k => Lists.Add(k));
            GTGlobal.Instance.GrabFolder = GrabFolder;
            SyncLists(Lishts, null, null, null);
            updateTimer = new Timer((r) =>
            {
                tick();
            });
            updateTimer.Change(0, 1000);
            win.fdrDescription.MouseWheel += fdrDescription_MouseWheel;
            win.fdrDescription.PreviewMouseWheel += fdrDescription_PreviewMouseWheel;

            YTEGlobal.Instance.OnDownloadException += Instance_OnDownloadException;
            YTEGlobal.Instance.OnDownloadAttemptInner += Instance_OnDownloadAttemptInner;
            YTEGlobal.Instance.OnDownloadAttemptOuter += Instance_OnDownloadAttemptOuter;

        }

        private void Instance_OnDownloadAttemptOuter(string url)
        {
            outer = url;
        }

        private void Instance_OnDownloadAttemptInner(HttpWebRequest req)
        {
            inner = req;
        }

        private string outer;
        private HttpWebRequest inner;

        private void Instance_OnDownloadException(Exception ex)
        {
            string url = string.Empty;
            if (ex.GetType() == typeof(System.Net.WebException))
            {
                WebException a = ex as System.Net.WebException;
                url = $"response url: {a.Response?.ResponseUri?.OriginalString}";
            }

            string b = $"{DateTime.Now.ToString()} ERROR:{Environment.NewLine}VidUrl: {outer}{Environment.NewLine}{ex.Message}{Environment.NewLine}{url}{Environment.NewLine}{Environment.NewLine}";

            File.AppendAllText(Path.Combine(Support.path_data, "errors.log"), b);

        }

        //private IE browser = null;
        public void Search(string SearchInput)
        {
            if (string.IsNullOrWhiteSpace(SearchInput)) { SetSelectedPlaylist(null); return; }
            string inp = SearchInput.Trim().ToLower();
            List<Vid> Videos = Lists.SelectMany(k => k.Videos).ToList();
            List<Vid> SearchResults = Videos.Where(k => { return k.Author.ToLower().Contains(inp) || k.Title.ToLower().Contains(inp) || k.Description.ToLower().Contains(inp) || k.Keywords.ToLower().Contains(inp); })
                .GroupBy(k => k.Id)
                .Select(g => g.First())
                .ToList();
            YoutubePlaylist pl = new YoutubePlaylist() { Name = "Search Results" };
            pl.Videos = SearchResults;
            pl.NumVideos = pl.Videos.Count;
            SetSelectedPlaylist(pl);
        }
        private GridViewColumnHeader listViewSortCol_Videos = null;
        private SortAdorner listViewSortAdorner_Videos = null;
        private GridViewColumnHeader listViewSortCol_Lists = null;
        private SortAdorner listViewSortAdorner_Lists = null;
        public void VideosColumnClicked(GridViewColumnHeader column)
        {
            string sortBy = column.Tag.ToString();
            if (listViewSortCol_Videos != null)
            {
                AdornerLayer.GetAdornerLayer(listViewSortCol_Videos).Remove(listViewSortAdorner_Videos);
                win.lvVideos.Items.SortDescriptions.Clear();
            }
            ListSortDirection newDir = ListSortDirection.Ascending;
            if (listViewSortCol_Videos == column && listViewSortAdorner_Videos.Direction == newDir)
            {
                newDir = ListSortDirection.Descending;
            }

            listViewSortCol_Videos = column;
            listViewSortAdorner_Videos = new SortAdorner(listViewSortCol_Videos, newDir);
            AdornerLayer.GetAdornerLayer(listViewSortCol_Videos).Add(listViewSortAdorner_Videos);
            win.lvVideos.Items.SortDescriptions.Add(new SortDescription(sortBy, newDir));
        }
        public void ListsColumnClicked(GridViewColumnHeader column)
        {
            string sortBy = column.Tag.ToString();
            if (listViewSortCol_Lists != null)
            {
                AdornerLayer.GetAdornerLayer(listViewSortCol_Lists).Remove(listViewSortAdorner_Lists);
                win.lvLists.Items.SortDescriptions.Clear();
            }
            ListSortDirection newDir = ListSortDirection.Ascending;
            if (listViewSortCol_Lists == column && listViewSortAdorner_Lists.Direction == newDir)
            {
                newDir = ListSortDirection.Descending;
            }

            listViewSortCol_Lists = column;
            listViewSortAdorner_Lists = new SortAdorner(listViewSortCol_Lists, newDir);
            AdornerLayer.GetAdornerLayer(listViewSortCol_Lists).Add(listViewSortAdorner_Lists);
            win.lvLists.Items.SortDescriptions.Add(new SortDescription(sortBy, newDir));
        }
        private ICollectionView ListsView = null;
        private void fdrDescription_PreviewMouseWheel(object sender, System.Windows.Input.MouseWheelEventArgs e)
        {
            //throw new NotImplementedException();
        }
        private void fdrDescription_MouseWheel(object sender, System.Windows.Input.MouseWheelEventArgs e)
        {
            //win.svDescription.ScrollToVerticalOffset(e.o)
            //ScrollView.ScrollToVerticalOffset(ScrollView.VerticalOffset - e.GetCurrentPoint(ScrollView).Properties.MouseWheelDelta);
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
            Assembly assembly = Assembly.GetExecutingAssembly();
            string resourceName = "GrabTube.grab.db";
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
        private bool GrabFolderExists => Directory.Exists(GrabFolder);
        private bool GrabDbExists => File.Exists(GrabDbPath);
        private string GrabDbPath => Path.Combine(Support.path_data, "grab.db");
        private string GrabFolder { get => cfg.Get<string>("grabfolder"); set => cfg.Set("grabfolder", value); }
        private void SetGrabFolder(bool ExitIfCancel)
        {
            //var dialog = new WinForms.FolderBrowserDialog();
            //dialog.Description = "Set the grab (download) folder.";
            //if (GrabFolderExists)
            //    dialog.SelectedPath = GrabFolder;
            //WinForms.DialogResult result = dialog.ShowDialog(win.GetIWin32Window());
            //if (result != WinForms.DialogResult.OK)
            //{
            //    if (ExitIfCancel)
            //    {
            //        MessageBox.Show(win, "You must set a grab (download) folder to use " + Constants.appName);
            //        win.Close();
            //    }
            //    return;
            //}
            //GrabFolder = dialog.SelectedPath;
            //GTGlobal.Instance.GrabFolder = dialog.SelectedPath;
            ////var vids = Support.GetVideos(db);

        }
        private void SingleGrabStart()
        {
            if (Busy)
            {
                return;
            }

            string txt = "";
            try { txt = Clipboard.GetText(); } catch { }
            if (!string.IsNullOrWhiteSpace(txt))
            {
                txt = Support.GetVideoIdFromUrl(txt);
                if (txt != null)
                {
                    txt = Support.GetVideoUrlFromId(txt);
                }
            }
            StringInputWindow siw = new StringInputWindow(new StringInputWindowPresenter.StringInputWindowData() { Title = "Single Grab - Enter Youtube video URL", ButtonText = "OK", Input = txt });
            bool? res = siw.ShowDialog(win);
            if (res.HasValue && res.Value)
            {
                string url = siw.ViewModel.Data.Input;
                if (string.IsNullOrWhiteSpace(url))
                {
                    return;
                } (new Thread((r) => { SingleGrab(url); }) { ApartmentState = ApartmentState.STA }).Start();
            }
        }
        private delegate void voidStringDelegate(string str);
        private void message(string msg)
        {
            if (InvokeIfNecessary(new voidStringDelegate(message), msg))
            {
                return;
            }

            MessageBox.Show(win, msg);
        }
        private async void SingleGrab(string url)
        {
            Busy = true;
            cancelled = false;
            if (string.IsNullOrWhiteSpace(url))
            {
                return;
            }

            YoutubePlaylist pl = EnsureList(new YoutubePlaylist() { Grab = false, Name = "single grabs", Type = (int)PlaylistType.Normal });
            Func<string, double, bool> progress = (t, d) => { return UpdateProgress(null, pl, t, d); };
            Vid v = Support.GetExistingData(Support.GetVideoUrlFromId(url), db);
            if (!string.IsNullOrWhiteSpace(v.Url))
            {
                if (pl.Videos.Any(k => k.Id == v.Id))
                {
                    message("This video is already in the grabs folder.");
                    Busy = false;
                    return;
                }
                else
                {
                    Support.InsertListVideoLookup(db, new PlaylistVidLookup(0, v.Id, pl.Id));
                    //pl = BuildList(pl);
                    //RefreshLists(false, pl, v);
                    pl.Videos.Add(v);
                    RefreshLists(false, pl);
                    Busy = false;
                    return;
                }
            }
            else if (await Support.GetVideo(GrabFolder, pl, url, v, progress, CookieJar))
            {
                Support.updateVideoData(db, v);
                Support.InsertListVideoLookup(db, new PlaylistVidLookup(0, v.Id, pl.Id));
                //pl.Videos.Add(v);
                //pl.Videos = pl.Videos.OrderByDescending(k => k.UploadedDT).ThenByDescending(k => k.TimeDownloadedDT).ToList();
                //if (pl.NumVideos < pl.Videos.Count) pl.NumVideos = pl.Videos.Count;

                //pl = BuildList(pl);
                //RefreshLists(true, pl);

                pl.Videos.Add(v);
                RefreshLists(false, pl);
            }
            else if (cancelled) { pl.Status = string.Empty; Busy = false; return; }
            Busy = false;
        }
        private void UpdateData2()
        {
            List<Vid> vids = Support.GetVideos(db);
            foreach (Vid vid in vids)
            {
                vid.FilePath = Path.Combine(new DirectoryInfo(Path.GetDirectoryName(vid.FilePath)).Name, Path.GetFileName(vid.FilePath));
                if (!string.IsNullOrWhiteSpace(vid.FilePathThumb))
                {
                    vid.FilePathThumb = Path.Combine(new DirectoryInfo(Path.GetDirectoryName(vid.FilePathThumb)).Name, Path.GetFileName(vid.FilePathThumb));
                }

                Support.updateVideoData(db, vid);

            }
        }
        //private void GetMissingMetadata()
        //{
        //    if (MessageBox.Show(win, "EXPERIMENTAL!!!", "EXPERIMENTAL!!!", MessageBoxButton.OKCancel, MessageBoxImage.Exclamation, MessageBoxResult.Cancel) != MessageBoxResult.OK)
        //    {
        //        return;
        //    }
        //    Busy = true;
        //    try
        //    {
        //        List<Vid> vids = Support.GetVideos(db).Where(k => k.Author == "" || k.Title == "").ToList();
        //        foreach (var vid in vids)
        //        {
        //            try
        //            {
        //                if (File.Exists(vid.FilePath))
        //                {
        //                    string fnam = Path.GetFileName(vid.FilePath);
        //                    var infos = DownloadUrlResolver.GetDownloadUrls(vid.Url);
        //                    var info = infos.FirstOrDefault(k => k.Author != "" && k.Title != "");
        //                    if (info != null)
        //                    {
        //                        vid.SetInfo(info);
        //                        Debug.WriteLine(vid);
        //                        string t = Support.MakeValidFileName(vid) + ".mp4";
        //                        if (t != fnam)
        //                        {
        //                            string u = Path.Combine(Path.GetDirectoryName(vid.FilePath), t);
        //                            try
        //                            {
        //                                File.Move(vid.FilePath, u);
        //                                vid.FilePath = u;
        //                                string fpTh = Path.Combine(Path.GetDirectoryName(vid.FilePath), Path.GetFileNameWithoutExtension(u) + ".jpg");

        //                                if (File.Exists(vid.FilePathThumb) && !File.Exists(fpTh))
        //                                {
        //                                    try
        //                                    {
        //                                        File.Move(vid.FilePathThumb, fpTh);
        //                                        vid.FilePathThumb = fpTh;
        //                                    }
        //                                    catch
        //                                    {
        //                                        try
        //                                        {
        //                                            using (var client = YTEGlobal.NewWebClient()) { client.DownloadFile(info.CoverArt, fpTh); }
        //                                            vid.FilePathThumb = fpTh;
        //                                        }
        //                                        catch { }
        //                                    }
        //                                }
        //                                else if (!File.Exists(fpTh))
        //                                {
        //                                    try
        //                                    {
        //                                        using (var client = YTEGlobal.NewWebClient()) { client.DownloadFile(info.CoverArt, fpTh); }
        //                                        vid.FilePathThumb = fpTh;
        //                                    }
        //                                    catch { }
        //                                }
        //                                else
        //                                {

        //                                }

        //                                Support.updateVideoData(db, vid);
        //                            }
        //                            catch { }
        //                        }
        //                    }
        //                }
        //            }
        //            catch (Exception)
        //            {
        //            }
        //        }
        //    }
        //    catch (Exception)
        //    {
        //    }
        //    RefreshLists(true);
        //    Busy = false;
        //}
        //private void UpdateData()
        //{
        //    //UpdateData2(); return;
        //    if (MessageBox.Show(win, "EXPERIMENTAL!!!", "EXPERIMENTAL!!!", MessageBoxButton.OKCancel, MessageBoxImage.Exclamation, MessageBoxResult.Cancel) != MessageBoxResult.OK) return;
        //    try
        //    {
        //        var vids = Support.GetVideos(db);
        //        vids.ForEach(vid =>
        //        {
        //            try
        //            {
        //                if (File.Exists(vid.FilePath))
        //                {
        //                    var fnam = Path.GetFileName(vid.FilePath);
        //                    var t = Support.MakeValidFileName(vid) + ".mp4";
        //                    if (t != fnam)
        //                    {
        //                        var u = Path.Combine(Path.GetDirectoryName(vid.FilePath), t);
        //                        try
        //                        {
        //                            File.Move(vid.FilePath, u);
        //                            vid.FilePath = u;
        //                            try
        //                            {
        //                                if (File.Exists(vid.FilePathThumb))
        //                                {
        //                                    var fpTh = Path.Combine(Path.GetDirectoryName(vid.FilePath), Path.GetFileNameWithoutExtension(u) + ".jpg");
        //                                    File.Move(vid.FilePathThumb, fpTh);
        //                                    vid.FilePathThumb = fpTh;
        //                                }
        //                            }
        //                            catch { }
        //                            Support.updateVideoData(db, vid);
        //                        }
        //                        catch { }
        //                    }
        //                }
        //            }
        //            catch (Exception ex)
        //            {
        //            }
        //        });
        //        TimeSpan throttle = new TimeSpan(0, 0, 1);
        //        vids = Support.GetVideos(db);
        //        Stopwatch sw = new Stopwatch();
        //        vids.ForEach(vid =>
        //        {
        //            int i = 0;
        //            var vub = true;
        //            while (vub)
        //            {
        //                i++;
        //                try
        //                {
        //                    sw.Stop();
        //                    var dif = throttle - sw.Elapsed;
        //                    if (dif.TotalMilliseconds > 0)
        //                        Thread.Sleep(dif);
        //                    sw.Reset();
        //                    sw.Start();
        //                    IEnumerable<Video> infos = DownloadUrlResolver.GetDownloadUrls(vid.Url);
        //                    var info = Support.GetBestVideo(infos);
        //                    vid.SetInfo(info);
        //                    Support.updateVideoData(db, vid);
        //                    Debug.WriteLine(vid.ToString());
        //                    return;
        //                }
        //                catch (YoutubeExtractor.VideoNotAvailableException ex)
        //                {
        //                    return;
        //                }
        //                catch (Exception ex)
        //                {
        //                    if (i > 3) vub = false;
        //                    Thread.Sleep(1000);
        //                }
        //            }
        //        });
        //        vids = Support.GetVideos(db);
        //        vids.ForEach(vid =>
        //        {
        //            int i = 0;
        //            var vub = true;
        //            while (vub)
        //            {
        //                i++;
        //                try
        //                {
        //                    sw.Stop();
        //                    var dif = throttle - sw.Elapsed;
        //                    if (dif.TotalMilliseconds > 0)
        //                        Thread.Sleep(dif);
        //                    sw.Reset();
        //                    sw.Start();
        //                    Support.GetDescription(vid.FilePathThumb, vid.FilePath, Support.GetVideoIdFromUrl(vid.Url), vid);
        //                    var p = string.Copy(vid.Description);
        //                    if (!string.IsNullOrWhiteSpace(p) && string.IsNullOrWhiteSpace(p))
        //                    {
        //                    }
        //                    else
        //                    {
        //                        Support.updateVideoData(db, vid);
        //                    }
        //                    Debug.WriteLine(vid.ToString());
        //                    return;
        //                }
        //                catch (Exception ex)
        //                {
        //                    if (i > 3) vub = false;
        //                    Thread.Sleep(1000);
        //                }
        //            }
        //        });
        //    }
        //    catch (Exception ex)
        //    {
        //    }
        //    RefreshLists(true);
        //}
        private void ExportDatabase()
        {
            try
            {
                Microsoft.Win32.SaveFileDialog dlg = new Microsoft.Win32.SaveFileDialog
                {
                    Title = "Select destination for export",
                    DefaultExt = ".db",
                    Filter = "Database Files (.db)|*.db",
                    FileName = "grabtube.db"
                };
                Nullable<bool> result = dlg.ShowDialog();
                if (result == true)
                {
                    string filename = dlg.FileName;
                    File.Copy(GrabDbPath, filename);
                    MessageBox.Show(string.Format("video metadata exported"));
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message);
            }
        }
        private YoutubePlaylist EnsureList(YoutubePlaylist template)
        {
            YoutubePlaylist pl = Lists.Where(k => k.Type == template.Type && k.Name == template.Name).FirstOrDefault();
            //var lists = GetLists(db, " where type=" + template.Type + " and name='" + template.Name + "'");
            if (pl == null)
            {
                pl = UpdateList(template);
                //RefreshLists(true);
                SyncLists(null, pl, null, null);
                if (pl.Videos == null)
                {
                    pl.Videos = new List<Vid>();
                }

                return pl;
            }
            else
            {
                if (pl.Videos == null)
                {
                    pl.Videos = new List<Vid>();
                }

                return pl;
            }
        }
        private readonly ConcurrentBag<IDisposable> Disposables = new ConcurrentBag<IDisposable>();
        private void Login()
        {
            bool synchronous = true;
            string msg1 = @"A browser window will appear.  Login and ensure you're logged in.  This process is necessary to access private lists and videos.
After Login is complete close the browser window.    To forego this process and stay logged out close the browser window and your private lists will be unavailable.  You can log in/out again later via the login menu item.";
            if (!synchronous)
            {
                msg1 += "  After 100 seconds the browser will be forced to close.";
                MessageBox.Show(win, msg1);
                (new Thread(() =>
                {
                    IE ie = new IE(Constants.subscriptionsUrl, Constants.browserInProc);
                    Disposables.Add(ie);
                })
                { ApartmentState = ApartmentState.STA }).Start();
            }
            else
            {
                MessageBox.Show(win, msg1);
                using (IE br = new IE(Constants.subscriptionsUrl, Constants.browserInProc))
                {
                    try
                    {
                        while (true)
                        {
                            IntPtr r = br.hWnd;
                            Thread.Sleep(100);
                        }
                    }
                    catch (Exception)
                    {
                    }
                    FillCookieJar();
                }

            }
        }
        public YoutubePlaylist UpdateList(YoutubePlaylist lis = null)
        {
            YoutubePlaylist t = null;
            if (lis != null)
            {
                t = lis;
            }
            else
            {
                string txt = "";
                try { txt = Clipboard.GetText(); } catch { }
                if (!string.IsNullOrWhiteSpace(txt))
                {
                    if (txt.StartsWith("http") && txt.Contains("/playlist?list=")) { } else { txt = null; }
                }
                else
                {
                    txt = null;
                }

                StringInputWindow siw = new StringInputWindow(new StringInputWindowPresenter.StringInputWindowData() { Title = "Enter List URL", ButtonText = "OK", Input = txt });
                bool? res = siw.ShowDialog(win);
                if (!res.HasValue || res.HasValue && !res.Value)
                {
                    return null;
                }

                t = new YoutubePlaylist() { Url = siw.ViewModel.Data.Input, Grab = true };
            }
            int id = t.Id;
            string sql = string.Empty;
            bool insert = false;
            if (id > -1)
            {
                sql = string.Format(@"update list SET url = '{0}',name='{1}',vidcount={2},thumb_url='{3}', grab={5}, type={6} where id = {4}",
                    t.Url.Replace("'", "''"), t.Name.Replace("'", "''"), t.NumVideos, t.UrlThumb.Replace("'", "''"), id, t.Grab.ToBinaryInt(), (int)t.Type);
            }
            else
            {
                sql = string.Format(@"insert into list (url,name,vidcount,thumb_url,grab,type) values ('{0}','{1}','{2}','{3}',{4},{5})",
                    t.Url.Replace("'", "''"), t.Name.Replace("'", "''"), t.NumVideos, t.UrlThumb.Replace("'", "''"), t.Grab.ToBinaryInt(), (int)t.Type);
                insert = true;
            }
            SQLiteCommand command = new SQLiteCommand(sql, db);
            command.ExecuteNonQuery();
            if (insert)
            {
                t.Id = Support.GetLastInsertedId(db);// list.Id;
            }
            //Lists = GetLists(this.db);
            SyncLists(null, t, null, null);
            NotifyPropertyChanged("Lists");
            return t;
        }
        private delegate void SyncListsDelegate(List<YoutubePlaylist> addMany, YoutubePlaylist addSingle, List<YoutubePlaylist> removeMany, YoutubePlaylist removeSingle);
        private void SyncLists(List<YoutubePlaylist> addMany, YoutubePlaylist addSingle, List<YoutubePlaylist> removeMany, YoutubePlaylist removeSingle)
        {
            if (InvokeIfNecessary(new SyncListsDelegate(SyncLists), addMany, addSingle, removeMany, removeSingle))
            {
                return;
            }

            List<YoutubePlaylist> add = new List<YoutubePlaylist>();
            if (addMany != null)
            {
                add.AddRange(addMany);
            }

            if (addSingle != null)
            {
                add.Add(addSingle);
            }

            List<YoutubePlaylist> remove = new List<YoutubePlaylist>();
            if (removeMany != null)
            {
                remove.AddRange(removeMany);
            }

            if (removeSingle != null)
            {
                remove.Add(removeSingle);
            }

            object sel = win.lvVideos.SelectedItem;
            object lsel = win.lvLists.SelectedItem;
            if (remove.Contains(lsel))
            {
                lsel = null;
            }

            IEnumerable<int> removeIds = remove.Select(k => k.Id);
            List<YoutubePlaylist> toRemove = Lists.Where(k => removeIds.Contains(k.Id)).ToList();
            toRemove.ForEach(k => Lists.Remove(k));
            if (toRemove.Count > 0)
            {
                NotifyPropertyChanged("Lists");
            }

            add.ForEach(k =>
            {
                int i = Lists.IndexOf(k);
                if (i > -1)
                {
                    Lists[i] = k;
                    NotifyPropertyChanged("Lists[" + i + "]");
                }
                else
                {
                    Lists.Add(k);
                    NotifyPropertyChanged("Lists[" + Lists.IndexOf(k) + "]");
                }
            });
            if (win.lvLists.SelectedItem != lsel)
            {
                win.lvLists.SelectedItem = lsel;
            }

            if (win.lvVideos.SelectedItem != sel)
            {
                win.lvVideos.SelectedItem = sel;
            }
        }
        private readonly object updateListSync = new object();
        public ObservableCollection<YoutubePlaylist> Lists { get; set; }
        private YoutubePlaylist GetList(string listUrl)
        {
            List<YoutubePlaylist> lists = GetLists(db, string.Format(" where url like '%{0}%'", listUrl));
            if (lists.Count > 0)
            {
                return lists[0];
            }

            return null;
        }
        private YoutubePlaylist BuildList(YoutubePlaylist pl)
        {
            List<PlaylistVidLookup> lookups = Support.GetPlaylistVidLookups(db, " where list_id = " + pl.Id);
            List<YoutubePlaylist> _pl = GetLists(db, " where id=" + pl.Id);
            _pl[0].Videos = Support.GetVideos(db, " where list_id in (" + lookups.Select(k => k.Id.ToString()).Aggregate((r, g) => r + "," + g) + ")");
            return _pl[0];
        }
        private List<YoutubePlaylist> GetLists(SQLiteConnection db, string where = "")
        {
            List<PlaylistVidLookup> lookups = Support.GetPlaylistVidLookups(db);
            List<Vid> vids = Support.GetVideos(db);
            List<YoutubePlaylist> Lists = new List<YoutubePlaylist>();
            string sql = string.Format("select * from list " + where);
            SQLiteCommand command = new SQLiteCommand(sql, db);
            SQLiteDataReader reader = command.ExecuteReader();
            while (reader.Read())
            {
                YoutubePlaylist list = new YoutubePlaylist
                {
                    Id = reader.SafeGetInt("id"),
                    Url = reader.SafeGetString("url"),
                    NumVideos = reader.SafeGetInt("vidcount"),
                    UrlThumb = reader.SafeGetString("thumb_url"),
                    Name = reader.SafeGetString("name"),
                    Grab = (reader.SafeGetInt("grab") == 1),
                    Type = (PlaylistType)reader.SafeGetInt("type")
                };
                List<int> mylooks = lookups.Where(k => k.ListId == list.Id).Select(k => k.VideoId).ToList();
                list.Videos = vids.Where(k => mylooks.Contains(k.Id)).OrderByDescending(k => k.UploadedDT).ThenByDescending(k => k.TimeDownloadedDT).ToList();
                Lists.Add(list);
            }
            Lists.ForEach(k => { if (k.Videos.Count > k.NumVideos) { k.NumVideos = k.Videos.Count; } });
            return Lists;
        }
        private void DeleteList()
        {
            object objItem = win.lvLists.SelectedItem;
            if (objItem == null)
            {
                return;
            }

            YoutubePlaylist item = (YoutubePlaylist)objItem;
            if (MessageBox.Show(win, $"Are you sure you want to delete the playlist \"{item.Name}\"", "WARNING", MessageBoxButton.YesNo, MessageBoxImage.Warning) == MessageBoxResult.Yes)
            {
                string sql = string.Format("delete from list where id = {0}", item.Id);
                SQLiteCommand command = new SQLiteCommand(sql, db);
                command.ExecuteNonQuery();
                SyncLists(null, null, null, item);
                NotifyPropertyChanged("Lists");
            }
        }
        private List<YoutubePlaylist> GetLibraries()
        {
            return Lists.Where(k => k.Type == PlaylistType.Library).ToList();
        }
        private List<YoutubePlaylist> FindPlaylists()
        {
            //Busy = true;
            //cancelled = false;
            //List<YoutubePlaylist> foundPlaylists = new List<YoutubePlaylist>();
            //List<YoutubePlaylist> mainplaylists = GetLibraries();
            //if (mainplaylists != null && mainplaylists.Count > 0)
            //{
            //    foreach (YoutubePlaylist mainplaylist in mainplaylists)
            //    {
            //        Func<string, double, bool> progress2 = (t, d) => { return UpdateProgress(null, mainplaylist, t, d); };
            //        while (true)
            //        {
            //            try
            //            {
            //                string j = mainplaylist.Url;
            //                if (j.StartsWith("/channel"))
            //                {
            //                    j = Constants.urlTube + j;
            //                }
            //                var lists = Support.getPlaylists(j, ref cancelled, progress2);
            //                if (cancelled) { Busy = false; return new List<YoutubePlaylist>(); }
            //                if (lists != null)
            //                {
            //                    foundPlaylists.AddRange(lists);
            //                }
            //            }
            //            catch
            //            {
            //                Thread.Sleep(1000);
            //                continue;
            //            }
            //            break;
            //        }
            //        progress2("", 100);
            //    }
            //}
            //Busy = false;
            //return foundPlaylists;
            return null;
        }

        private void UpdateLibraryAndLists()
        {
            if (UpdateLibrary())
            {
                GatherLists();
            }
        }

        private bool UpdateLibrary()
        {
            YoutubePlaylist pl = null;
            Support.GetLibraryUrlResult r = Support.GetLibraryUrl(ref pl);
            if (r == Support.GetLibraryUrlResult.DocumentNotLoading)
            {
                MessageBox.Show(win, "Problem loading Youtube homepage, try again later.");
                win.Close();
                return false;
            }
            else if (r == Support.GetLibraryUrlResult.FoundLink)
            {
                if (pl != null && !string.IsNullOrWhiteSpace(pl.Url))
                {
                    pl.Type = PlaylistType.Library;
                    YoutubePlaylist oldList = GetList(pl.Url);
                    if (oldList != null)
                    {
                        pl.Id = oldList.Id;
                    }

                    UpdateList(pl);
                    return true;
                }
            }
            return false;
        }

        private void GatherLists()
        {
            (new Thread(() =>
            {
                List<YoutubePlaylist> found = FindPlaylists();
                if (found != null)
                {
                    found.Where(k => !Lists.Any(r => r.Url == k.Url)).ToList().ForEach(k =>
                    {
                        YoutubePlaylist oldList = GetList(k.Url);
                        if (oldList != null)
                        {
                            k.Id = oldList.Id;
                        }

                        UpdateList(k);
                    });
                    if (!Lists.Any(k => k.Url == Constants.urlHistory))
                    {
                        UpdateList(new YoutubePlaylist() { Name = "History", Url = Constants.urlHistory, Grab = false });
                    }

                    if (!Lists.Any(k => k.Url == Constants.urlWatchLater))
                    {
                        UpdateList(new YoutubePlaylist() { Name = "Watch later", Url = Constants.urlWatchLater, Grab = true });
                    }
                }
            }
            )
            { ApartmentState = ApartmentState.STA }).Start();
        }
        private void Start()
        {
            if (Busy)
            {
                return;
            } (new Thread(() => { Grab(); }) { ApartmentState = ApartmentState.STA }).Start();
        }
        private delegate bool BoolVidYoutubePlaylistStringDoubleDelegate(Vid vid, YoutubePlaylist pl, string m, double k);
        private delegate void voidBoolYoutubePlaylistVidDelegate(bool r, YoutubePlaylist list, Vid vid);
        private void About()
        {
            AboutWindow aw = new AboutWindow();
            aw.Show(win);
        }
        private void RefreshLists(bool getLists = false, YoutubePlaylist list = null, Vid vid = null)
        {
            try
            {
                if (InvokeAsyncIfNecessary(new voidBoolYoutubePlaylistVidDelegate(RefreshLists), getLists, list, vid))
                {
                    return;
                }

                if (getLists)
                {
                    SyncLists(GetLists(db), list, null, null);
                }

                object sel = win.lvVideos.SelectedItem;
                object lsel = win.lvLists.SelectedItem;
                ListsView.Refresh();
                if (SelectedPlaylist != null)
                {
                    ICollectionView view2 = CollectionViewSource.GetDefaultView(SelectedPlaylist.Videos);
                    view2.Refresh();
                }
                if (vid != null && !getLists)
                {
                    if (SelectedPlaylist != null)
                    {
                        string r = "SelectedPlaylist.Videos[" + SelectedPlaylist.Videos.IndexOf(vid) + "]";
                        //Debug.WriteLine(r);
                        NotifyPropertyChanged(r);
                    }
                }
                else
                {
                    NotifyPropertyChanged("SelectedPlaylist.Videos");
                }

                if (list != null && !getLists)
                {
                    string r = "Lists[" + Lists.IndexOf(list) + "]";
                    //Debug.WriteLine(r);
                    NotifyPropertyChanged(r);
                }
                else
                {
                    NotifyPropertyChanged("Lists");
                }

                ListView lv = win.lvLists;
                //win.lvLists.GetBindingExpression(ListView.ItemsSourceProperty).UpdateTarget();
                //win.lvVideos.GetBindingExpression(ListView.ItemsSourceProperty).UpdateTarget();
                //((ComboBox)sender).GetBindingExpression(ComboBox.ItemsSourceProperty)
                //         .UpdateTarget();
                if (win.lvLists.SelectedItem != lsel)
                {
                    win.lvLists.SelectedItem = lsel;
                }

                if (win.lvVideos.SelectedItem != sel)
                {
                    win.lvVideos.SelectedItem = sel;
                }
            }
            catch (Exception) { }
        }
        private void impmine()
        {
            //(new Thread((h) =>
            //{
            //    int g = 0;
            //    int f = 0;
            //    Lists.ForEach(k =>
            //    {
            //        k.Videos.Where(r => !File.Exists(r.FilePath)).ToList().ForEach(r =>
            //        {
            //            g++;
            //            Func<string, double, bool> progress = (t, d) => { return UpdateProgress(r, k, t, d); };
            //            if (Support.GetVideo(GrabFolder, k, Support.GetVideoIdFromUrl(r.Url), ref r, progress, CookieJar))
            //            {
            //                f++;
            //            }
            //        });
            //    });
            //    message(string.Format("Missing videos: {0}, Grabbed {1}", g, f));
            //}) { ApartmentState = ApartmentState.STA }).Start();
        }
        private delegate void voidDelegate();
        private delegate void voidUpdateDelegate(Update d);
        private void tick(Update last = null)
        {
            if (last == null && (DateTime.Now - latestUpdate > new TimeSpan(0, 0, 2) || updates.Count < 1))
            {
                return;
            }

            if (last == null)
            {
                if (updates.TryPop(out Update g))
                {
                    updates.Clear();
                    if (InvokeAsyncIfNecessary(new voidUpdateDelegate(tick), g))
                    {
                        return;
                    }
                }
            }
            if (last.d == 100)
            {
                last.pl.Status = string.Empty;
            }
            else
            {
                if (last.d == 0)
                {
                    last.pl.Status = string.Format("{0}", last.blurb);
                }
                else
                {
                    last.pl.Status = string.Format("{0:F1}% {1}", last.d, last.blurb);
                }
            }
            //ICollectionView view = CollectionViewSource.GetDefaultView(Lists);
            //var r = "Lists[" + Lists.IndexOf(last.pl) + "].Status";
            //Debug.WriteLine(r);
            //NotifyPropertyChanged(r);
            //ListsView.Refresh();
            //RefreshLists(false, last.pl);
            SyncLists(null, last.pl, null, null);
            //todo: fix this not refreshing the view...
        }
        private class Update
        {
            public Vid vid;
            public YoutubePlaylist pl;
            public string blurb;
            public double d;
        }
        private readonly ConcurrentStack<Update> updates = new ConcurrentStack<Update>();
        private DateTime latestUpdate = DateTime.MinValue;
        private Timer updateTimer = null;
        private bool UpdateProgress(Vid vid, YoutubePlaylist pl, string blurb, double d)
        {
            //object res = false;
            //if (InvokeIfNecessaryWithRes(new BoolVidYoutubePlaylistStringDoubleDelegate(UpdateProgress), ref res, vid, pl, blurb, d)) return (bool)res;
            // updates.em
            updates.Push(new Update() { vid = vid, pl = pl, d = d, blurb = blurb });
            latestUpdate = DateTime.Now;
            if (cancelled)
            {
                return false;
            }

            return (!closed);
        }
        public bool Busy { get => _Busy; set { _Busy = value; NotifyPropertyChanged("Busy"); } }
        private bool _Busy = false;
        private void Cancel()
        {
            cancelled = true;
            FeedWatchCanceller.Set();
            NotifyPropertyChanged("cancelled");
        }
        private bool cancelled = false;
        private void Grab()
        {
            Busy = true;
            cancelled = false;
            try
            {
                List<YoutubePlaylist> listsGrab = new List<YoutubePlaylist>();
                listsGrab.AddRange(Lists.Where(k => k.Name != "Liked videos" && k.Name != "History" && !k.Url.EndsWith("/playlists")).ToList());
                listsGrab = listsGrab.OrderBy(k => k.NumVideos).ToList();
                listsGrab.AddRange(Lists.Where(k => k.Name == "Liked videos" || k.Name == "History").ToList());
                listsGrab = listsGrab.Where(k => k.Grab && k.Type == PlaylistType.Normal).ToList();
                foreach (YoutubePlaylist pl in listsGrab)
                {
                    if (cancelled) { pl.Status = string.Empty; Busy = false; return; }
                    GrabList(pl);
                }
            }
            catch (Exception)
            {
                //MessageBox.Show(ex.Message);
            }
            RefreshLists(true);
            Busy = false;
            return;

        }

        private async Task<Video> GetVidMetadata(string idOrUrl)
        {
            YoutubeExplode.YoutubeClient client = YTEGlobal.ExplodeClient;

            return await client.Videos.GetAsync(new VideoId(idOrUrl));
        }

        private List<string> fileCache = new List<string>();

        private async Task GrabList(YoutubePlaylist pl, int pageLimit = -1, GotVid gotVid = null, bool checkForLocalFile = true, ConfirmGetVid shouldGet = null)
        {

            Func<string, double, bool> progress2 = (t, d) => { return UpdateProgress(null, pl, t, d); };
            string urlPl = Support.GetPlaylistUrlFromId(pl.Url);
            if (urlPl.EndsWith("="))
            {
                urlPl = pl.Url;
            }

            Console.WriteLine(pl.ToString());
            DateTime GrabVideoIdsTime = DateTime.Now;
            List<Support.VideoId> vids = Support.getVideoIds(urlPl, ref cancelled, progress2, $"found {{0}} pages of links", pageLimit);
            if (cancelled) { pl.Status = string.Empty; Busy = false; return; }
            while (vids == null)
            {
                GrabVideoIdsTime = DateTime.Now;
                vids = Support.getVideoIds(urlPl, ref cancelled, progress2, $"found {{0}} pages of links", pageLimit);
                if (cancelled) { pl.Status = string.Empty; Busy = false; return; }
                Thread.Sleep(60000);
            }

            vids = vids.Distinct().ToList();
            if (pl.NumVideos != vids.Count) { pl.NumVideos = vids.Count; UpdateList(pl); }
            List<Tuple<Vid, Support.VideoId>> pending = new List<Tuple<Vid, Support.VideoId>>();
            int cacheCheckN = vids.Count;
            int cacheCheckI = 0;
            vids.ForEach(async videoId =>
            {
                cacheCheckI++;
                if (cacheCheckI % 10 == 0)
                { UpdateProgress(null, pl, "Checking grab folder for " + videoId.url, 100d * (cacheCheckI / (double)cacheCheckN)); }
                if (cancelled) { pl.Status = string.Empty; Busy = false; return; }
                Vid v = Support.GetExistingData(videoId.url, db);
                if (string.IsNullOrWhiteSpace(v.Url))
                {
                    v.Url = Support.GetVideoUrlFromId(videoId.url);
                }

                List<Vid> cached = Support.VideoDownloaded(videoId.url, db, checkForLocalFile);
                List<string> existings = null;
                existings = Support.GetVideoRelatedFiles(GrabFolder, v.Url, ref fileCache);

                if (Settings.FetchMissingVideoFiles && existings.Where(k => Support.IsVideo(k)).Count() < 1)
                {
                    pending.Add(new Tuple<Vid, Support.VideoId>(v, videoId));
                }
                else if (cached.Count < 1 && existings.Where(k => Support.IsVideo(k)).Count() > 0)
                {
                    //TODO:
                    //Fetch metadata from YT
                    //Fallback to derive from filename
                }
                else if (cached.Count < 1)
                {
                    pending.Add(new Tuple<Vid, Support.VideoId>(v, videoId));
                }

                //TODO: reimplement cross library linking


                //else
                //{
                //    found = true;
                //}
                //if (/*cached.Count < 1 &&*/ !found)
                //{
                //    pending.Add(new Tuple<Vid, Support.VideoId>(v, u));
                //}

                ///

                //if (!string.IsNullOrWhiteSpace(existingFile))
                //{
                //    Vid d = Support.GetExistingData(u.url, db);
                //    if (d.FilePath == existingFile)
                //    {
                //        Support.InsertListVideoLookup(db, new PlaylistVidLookup(0, d.Id, pl.Id));
                //        pl.Videos.Add(d);
                //        pl.Videos = pl.Videos.OrderByDescending(k => k.UploadedDT).ThenByDescending(k => k.TimeDownloadedDT).ToList();
                //        if (pl.NumVideos < pl.Videos.Count)
                //        {
                //            pl.NumVideos = pl.Videos.Count;
                //        }

                //        RefreshLists(false, pl);
                //    }
                //    else
                //    {
                //        Vid g = null;
                //        try
                //        {
                //            Video video = await GetVidMetadata(u.url); //DownloadUrlResolver.GetDownloadUrls(Support.GetVideoUrlFromId(u.url));
                //            //var video = Support.GetBestVideo(videoInfos);
                //            d.SetInfo(video);
                //            d.Downloaded = true;
                //            d.TimeDownloadedDT = DateTime.Now;
                //            d.FilePath = existingFile;
                //            d.Url = Support.GetVideoUrlFromId(u.url);
                //            string fpTh = Path.Combine(Path.GetDirectoryName(existingFile), Path.GetFileNameWithoutExtension(existingFile) + ".jpg");
                //            if (File.Exists(fpTh))
                //            {
                //                d.FilePathThumb = fpTh;
                //            }
                //            else
                //            {
                //                //if (Support.DownloadThumbnail(fpTh, video.Download(, Support.GetVideoIdFromUrl(d.Url)))
                //                //{
                //                //    d.FilePathThumb = fpTh;
                //                //}
                //            }
                //            Support.GetDescription(fpTh, existingFile, Support.GetVideoIdFromUrl(d.Url), d);
                //            g = d;
                //        }
                //        catch (Exception) { }
                //        if (g == null)
                //        {
                //            g = new Vid() { FilePath = existingFile };
                //            string fpTh = Path.Combine(Path.GetDirectoryName(existingFile), Path.GetFileNameWithoutExtension(existingFile) + ".jpg");
                //            if (File.Exists(fpTh))
                //            {
                //                g.FilePathThumb = fpTh;
                //            }

                //            g.SetInfoFromFilename(existingFile);
                //            g.Downloaded = true;
                //            g.TimeDownloadedDT = DateTime.Now;
                //            g.UploadedDT = new FileInfo(existingFile).CreationTime;
                //        }
                //        Support.updateVideoData(db, g);
                //        Support.InsertListVideoLookup(db, new PlaylistVidLookup(0, g.Id, pl.Id));
                //        pl.Videos.Add(d);
                //        pl.Videos = pl.Videos.OrderByDescending(k => k.UploadedDT).ThenByDescending(k => k.TimeDownloadedDT).ToList();
                //        if (pl.NumVideos < pl.Videos.Count)
                //        {
                //            pl.NumVideos = pl.Videos.Count;
                //        }

                //        RefreshLists(false, pl);
                //    }
                //}
                //else
                //{
                //    List<PlaylistVidLookup> r = GetPlaylistVidLookups("where list_id =" + pl.Id + " and video_id=" + v.Id);
                //    if (r.Count == 0)
                //    {
                //        Support.InsertListVideoLookup(db, new PlaylistVidLookup(0, v.Id, pl.Id));
                //        pl.Videos.Add(v);
                //        pl.Videos = pl.Videos.OrderByDescending(k => k.UploadedDT).ThenByDescending(k => k.TimeDownloadedDT).ToList();
                //        if (pl.NumVideos < pl.Videos.Count)
                //        {
                //            pl.NumVideos = pl.Videos.Count;
                //        }

                //        RefreshLists(false, pl);
                //    }
                //}
            });
            UpdateProgress(null, pl, null, 100);
            Console.WriteLine("{0}, Pending: {1}", pl.ToString(), pending.Count);
            bool gotVidKeepGoing = true;

            pending = pending.GroupBy(k => k.Item2.UploadedTimeOffset).SelectMany(k => k.Reverse()).ToList();

            int remaining = 0;

            foreach (Tuple<Vid, Support.VideoId> u in pending)
            {
                if (shouldGet != null)
                {
                    if (!shouldGet(u.Item2))
                    {
                        return;
                    }
                }
                if (!gotVidKeepGoing) { return; }
                if (cancelled) { pl.Status = string.Empty; Busy = false; return; }
                Func<string, double, bool> progress = (t, d) => { return UpdateProgress(u.Item1, pl, $"[ {remaining}/{pending.Count} ] {t}", d); };
                Vid p = u.Item1;
                if (await Support.GetVideo(GrabFolder, pl, u.Item1.Url, p, progress, CookieJar))
                {
                    remaining++;
                    fileCache.Add(p.FilePath);
                    if (u.Item2.UploadedTimeOffset != TimeSpan.MaxValue)
                    {
                        p.UploadedDT = (GrabVideoIdsTime - u.Item2.UploadedTimeOffset);
                        Support.SetTimesOnFiles(p);
                    }
                    else
                    {
                        Support.SetTimesOnFiles(p);
                    }

                    Support.updateVideoData(db, p);
                    Support.InsertListVideoLookup(db, new PlaylistVidLookup(0, p.Id, pl.Id));
                    pl.Videos.Add(p);
                    pl.Videos = pl.Videos.OrderByDescending(k => k.UploadedDT).ThenByDescending(k => k.TimeDownloadedDT).ToList();
                    if (pl.NumVideos < pl.Videos.Count)
                    {
                        pl.NumVideos = pl.Videos.Count;
                    }

                    RefreshLists(false, pl);
                    if (gotVid != null)
                    {
                        gotVidKeepGoing = gotVid(p);
                    }
                }
                else
                    if (cancelled) { pl.Status = string.Empty; Busy = false; return; }
            };
        }
        private delegate bool ConfirmGetVid(Support.VideoId vidid);
        private delegate bool GotVid(Vid vid);
        private void FeedWatchStart()
        {
            (new Thread((r) => { FeedWatch(); }) { ApartmentState = ApartmentState.STA, Priority = ThreadPriority.BelowNormal }).Start();
        }
        private class Player : IDisposable
        {
            public Process PlayerProcess = null;
            public void Play(Vid vid, Options options)
            {
                Stop();
                PlayerProcess = Support.playMedia(vid.FilePath, options);
                CurrentlyPlaying = vid;
                PlayTimer.Restart();
            }
            public bool Playing
            {
                get
                {
                    if (PlayerProcess != null)
                    {
                        return !PlayerProcess.HasExited;
                    }

                    Process[] pname = Process.GetProcessesByName("mpc-hc64");
                    Process[] pname2 = Process.GetProcessesByName("mpc-hc64_nvo");
                    Process[] pname3 = Process.GetProcessesByName("mpc-hc");
                    Process[] pname4 = Process.GetProcessesByName("mpc-hc_nvo");
                    if (pname.Length == 0 && pname2.Length == 0 && pname3.Length == 0 && pname4.Length == 0)
                    {
                        return false;
                    }

                    return true;
                }
            }
            public void Stop()
            {
                PlayTimer.Stop();
                if (PlayerProcess != null)
                {
                    if (Playing)
                    {
                        try { PlayerProcess.Kill(); }
                        catch (Exception) { }
                    }
                }
            }
            public TimeSpan Remaining
            {
                get
                {
                    if (!Playing)
                    {
                        return TimeSpan.Zero;
                    }

                    return CurrentlyPlaying.LengthTS - PlayTimer.Elapsed;
                }
            }
            public Stopwatch PlayTimer = new Stopwatch();
            public Vid CurrentlyPlaying = null;
            public void Dispose()
            {
                //Stop();
            }
        }

        private void FeedWatchServerStart()
        {
            (new Thread((r) => { FeedWatchServer(); }) { ApartmentState = ApartmentState.STA, Priority = ThreadPriority.BelowNormal }).Start();
        }
        private async void FeedWatchServer()
        {
            Busy = true;
            cancelled = false;
            YoutubePlaylist pl = EnsureList(new YoutubePlaylist() { Grab = false, Name = "subscriptions", Type = PlaylistType.Subscriptions, Url = Constants.subscriptionsUrl });
            using (IE ie = new IE(Constants.showBrowser))
            {
                ie.Visible = false;
                using (Server server = new Server())
                {
                    DateTime tim = DateTime.Now - new TimeSpan(100, 0, 0);
                    TimeSpan goodround = new TimeSpan(0, 10, 0);
                    TimeSpan goodness = TimeSpan.Zero;
                    TimeSpan futureGoodness = TimeSpan.Zero;
                    server.Listen(Settings, pl);
                    while (true)
                    {
                        if (cancelled) { pl.Status = string.Empty; Busy = false; return; }

                        DateTime timeVidListGrabbed = DateTime.Now;
                        ConfirmGetVid decider = new ConfirmGetVid((vidid) =>
                        {

                            DateTime vidTimeStamp = (vidid.UploadedTimeOffset != TimeSpan.MaxValue) ? timeVidListGrabbed - vidid.UploadedTimeOffset : timeVidListGrabbed;

                            //futureGoodness = new TimeSpan(0, 0, pl.Videos.Where(k => !k.Watched).Sum(k => k.Length));

                            List<Vid> vidGraph1 = pl.Videos.Where(k => !k.Streamed).ToList();
                            vidGraph1.Add(new Vid() { Url = vidid.url, UploadedDT = vidTimeStamp });
                            vidGraph1 = vidGraph1.OrderByDescending(k => k.UploadedDT).ToList();

                            TimeSpan timeIn = TimeSpan.Zero;

                            foreach (Vid r in vidGraph1)
                            {
                                if (r.Url.Contains(vidid.url))
                                {
                                    break;
                                }

                                timeIn = timeIn.Add(r.LengthTS);
                            }


                            //if (futureGoodness < goodround)
                            //    return true;
                            if (timeIn < goodround)
                            {
                                return true;
                            }

                            return false;
                        });

                        timeVidListGrabbed = DateTime.Now;
                        await GrabList(pl, 1, new GotVid((vid) =>
                         {
                             return true;
                            //if (cancelled) { pl.Status = string.Empty; Busy = false; return false; }
                            //good++;
                            //goodness += vid.LengthTS;
                            //futureGoodness = new TimeSpan(0, 0, pl.Videos.Where(k => !k.Watched).Sum(k => k.Length));
                            //return (futureGoodness < goodround) ? true : false;
                        }), false, decider);
                        if (cancelled) { pl.Status = string.Empty; Busy = false; return; }
                        Thread.Sleep(1100);
                        updates.Push(new Update() { vid = null, pl = pl, d = 0, blurb = "Waiting for new videos." });
                        FeedWatchCanceller.WaitOne(30000);
                        pl.Status = string.Empty;
                        RefreshLists(false, pl);
                        goodness = TimeSpan.Zero;
                        futureGoodness = TimeSpan.Zero;
                        if (cancelled) { pl.Status = string.Empty; Busy = false; return; }
                    }
                }
            }

            ;


        }
        private void FeedWatch()
        {
            if (Constants.GetMPCPath() == null)
            {
                message("To use FeedWatch Media Player Classic must be installed.  Please download and install MPC.");
                return;
            }
            Busy = true;
            cancelled = false;
            YoutubePlaylist pl = EnsureList(new YoutubePlaylist() { Grab = false, Name = "subscriptions", Type = PlaylistType.Subscriptions, Url = Constants.subscriptionsUrl });
            using (IE ie = new IE(Constants.showBrowser))
            {
                ie.Visible = false;
                using (Player player = new Player())
                {
                    (new Thread((r) =>
                    {
                        while (true)
                        {
                            if (!player.Playing)
                            {
                                Vid vid = pl.Videos.Where(k => !k.Watched).FirstOrDefault();
                                if (vid != null)
                                {
                                    player.Play(vid, Settings);
                                    vid.Watched = true;
                                    Support.updateVideoData(db, vid);
                                    RefreshLists(false, SelectedPlaylist, vid);
                                }
                            }
                            Thread.Sleep(1000);
                            if (cancelled)
                            {
                                return;
                            }
                        }
                    })
                    { ApartmentState = ApartmentState.STA }).Start();
                    DateTime tim = DateTime.Now - new TimeSpan(100, 0, 0);
                    TimeSpan goodround = new TimeSpan(0, 10, 0);
                    TimeSpan goodness = TimeSpan.Zero;
                    TimeSpan futureGoodness = TimeSpan.Zero;
                    while (true)
                    {
                        if (cancelled) { pl.Status = string.Empty; Busy = false; return; }

                        DateTime timeVidListGrabbed = DateTime.Now;
                        ConfirmGetVid decider = new ConfirmGetVid((vidid) =>
                        {

                            DateTime vidTimeStamp = (vidid.UploadedTimeOffset != TimeSpan.MaxValue) ? timeVidListGrabbed - vidid.UploadedTimeOffset : timeVidListGrabbed;

                            //futureGoodness = new TimeSpan(0, 0, pl.Videos.Where(k => !k.Watched).Sum(k => k.Length));

                            List<Vid> vidGraph1 = pl.Videos.Where(k => !k.Watched).ToList();
                            vidGraph1.Add(new Vid() { Url = vidid.url, UploadedDT = vidTimeStamp });
                            vidGraph1 = vidGraph1.OrderByDescending(k => k.UploadedDT).ToList();

                            TimeSpan timeIn = TimeSpan.Zero;

                            foreach (Vid r in vidGraph1)
                            {
                                if (r.Url.Contains(vidid.url))
                                {
                                    break;
                                }

                                timeIn = timeIn.Add(r.LengthTS);
                            }


                            //if (futureGoodness < goodround)
                            //    return true;
                            if (timeIn < goodround)
                            {
                                return true;
                            }

                            return false;
                        });

                        timeVidListGrabbed = DateTime.Now;
                        GrabList(pl, 1, new GotVid((vid) =>
                        {
                            return true;
                            //if (cancelled) { pl.Status = string.Empty; Busy = false; return false; }
                            //good++;
                            //goodness += vid.LengthTS;
                            //futureGoodness = new TimeSpan(0, 0, pl.Videos.Where(k => !k.Watched).Sum(k => k.Length));
                            //return (futureGoodness < goodround) ? true : false;
                        }), false, decider);
                        if (cancelled) { pl.Status = string.Empty; Busy = false; return; }
                        Thread.Sleep(1100);
                        updates.Push(new Update() { vid = null, pl = pl, d = 0, blurb = "Waiting for new videos." });
                        FeedWatchCanceller.WaitOne(30000);
                        pl.Status = string.Empty;
                        RefreshLists(false, pl);
                        goodness = TimeSpan.Zero;
                        futureGoodness = TimeSpan.Zero;
                        if (cancelled) { pl.Status = string.Empty; Busy = false; return; }
                    }
                }
            }
        }
        private readonly AutoResetEvent FeedWatchCanceller = new AutoResetEvent(false);
        private void Options()
        {
            OptionsWindow ow = new OptionsWindow();
            ow.Show(win);
        }
        private readonly Options _Settings = new Options();
        public Options Settings => _Settings;
        private List<PlaylistVidLookup> GetPlaylistVidLookups(string where = "")
        {
            List<PlaylistVidLookup> pvlus = new List<PlaylistVidLookup>();
            string sql = string.Format("select * from list_video_lookup " + where);
            SQLiteCommand command = new SQLiteCommand(sql, db);
            SQLiteDataReader reader = command.ExecuteReader();
            while (reader.Read())
            {
                PlaylistVidLookup pvlu = new PlaylistVidLookup
                {
                    Id = reader.SafeGetInt("id"),
                    VideoId = reader.SafeGetInt("video_id"),
                    ListId = reader.SafeGetInt("list_id")
                };
                pvlus.Add(pvlu);
            }
            return pvlus;
        }
        private void ImportDatabase()
        {
            throw new NotImplementedException();
            //MessageBox.Show("UNFINISHED FEATURE")
            try
            {
                //if (!MessageBox.Show(win,"WARNING: REPLACING DATABASE))
                Microsoft.Win32.OpenFileDialog dlg = new Microsoft.Win32.OpenFileDialog
                {
                    Title = "Select database to import",
                    DefaultExt = ".db",
                    Filter = "Database Files (.db)|*.db"
                };
                Nullable<bool> result = dlg.ShowDialog();
                if (result == true)
                {
                    string filename = dlg.FileName;
                    string tmpf = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
                    File.Copy(filename, tmpf);
                    SQLiteConnection edb = new SQLiteConnection("Data Source='" + tmpf + "';Version=3;");
                    edb.Open();
                    List<Vid> vids = Support.GetVideos(edb);
                    edb.Close();
                    vids.ForEach(k =>
                    {
                        Support.updateVideoData(db, k);//nope, need to do a merge
                    });
                    List<PlaylistVidLookup> looks = Support.GetPlaylistVidLookups(edb);
                    looks.ForEach(k =>
                    {
                        Support.InsertListVideoLookup(db, k);//nope, need to do a merge
                    });
                    MessageBox.Show(string.Format("video metadata imported for {0} videos", vids.Count));
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message);
            }
        }
        public void SetSelectedPlaylist(YoutubePlaylist pl)
        {
            _SelectedPlaylist = pl;
            NotifyPropertyChanged("SelectedPlaylist");
        }
        private YoutubePlaylist _SelectedPlaylist = null;
        public YoutubePlaylist SelectedPlaylist => _SelectedPlaylist;
        public void SetSelectedVideo(Vid v)
        {
            _SelectedVideo = v;
            if (_SelectedVideo != null && !string.IsNullOrWhiteSpace(_SelectedVideo.Description))
            {
                string ht = _SelectedVideo.Description;
                ////slimy fix to some of the encoding damage
                //ht = ht.Replace("â€™", "'");
                //ht = ht.Replace("â€œ", "&quot;");
                //ht = ht.Replace("â€", "&quot;");
                //ht = ht.Replace("â†“", "↓");
                //ht = ht.Replace("âœœ", "✜");
                //ht = ht.Replace("â", "●");
                string xa = HtmlToXamlConverter.ConvertHtmlToXaml(ht, true).Replace(" xml:space=\"preserve\" ", " ");
                FlowDocument doc = null;
                try
                {
                    doc = XamlReader.Parse(xa) as FlowDocument;
                    SubscribeToAllHyperlinks(doc);
                }
                catch
                {
                }
                if (doc == null)
                {
                    try
                    {
                        doc = new FlowDocument();
                        Paragraph p = new Paragraph(new Run(HtmlToText.ConvertHtml(ht)))
                        {
                            FontSize = 14
                        };
                        doc.Blocks.Add(p);
                    }
                    catch
                    {
                        doc = new FlowDocument();
                        Paragraph p = new Paragraph(new Run(ht));
                    }
                }
                //if (win.fdrDescription.Document != null)
                //{
                //    win.fdrDescription.Document.
                //}
                win.fdrDescription.Document = doc;
            }
            else
            {
                win.fdrDescription.Document = null;
            }

            NotifyPropertyChanged("SelectedVideo");
        }
        private void SubscribeToAllHyperlinks(FlowDocument flowDocument)
        {
            //http://stackoverflow.com/questions/5465667/handle-all-hyperlinks-mouseenter-event-in-a-loaded-loose-flowdocument
            IEnumerable<Hyperlink> hyperlinks = Support.GetVisuals(flowDocument).OfType<Hyperlink>();
            foreach (Hyperlink link in hyperlinks)
            {
                link.RequestNavigate += new System.Windows.Navigation.RequestNavigateEventHandler(link_RequestNavigate);
            }
        }
        private void link_RequestNavigate(object sender, System.Windows.Navigation.RequestNavigateEventArgs e)
        {
            //http://stackoverflow.com/questions/2288999/how-can-i-get-a-flowdocument-hyperlink-to-launch-browser-and-go-to-url-in-a-wpf
            string url = e.Uri.OriginalString;
            if (url.StartsWith("/"))
            {
                url = Constants.urlTube + url;
            }

            Process.Start(new ProcessStartInfo(url));
            e.Handled = true;
        }
        private Vid _SelectedVideo = null;
        public Vid SelectedVideo => _SelectedVideo;
        public void ShareVideo(Vid vid)
        {
            try
            {
                string t = Support.GetVideoUrlFromId(vid.Url);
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
            if (File.Exists(vid.FilePath))
            {
                try
                {
                    vid.Watched = true;
                    Support.updateVideoData(db, vid);
                    RefreshLists(false, SelectedPlaylist, vid);
                    Process process = new Process();
                    process.StartInfo.FileName = vid.FilePath;
                    process.StartInfo.WindowStyle = ProcessWindowStyle.Maximized;
                    process.Start();
                }
                catch (Exception)
                {

                }
            }
        }

        private class DamagedOrMissingVideo
        {
            public Vid Vid { get; set; }
            public enum Type
            {
                Damaged,
                Missing
            }
            public Type Kind { get; set; }
        }
        private void CheckForMissingOrDamagedVideos()
        {
            if (ask("EXPERIMENTAL!!!", "EXPERIMENTAL!!!") != MessageBoxResult.OK)
            {
                return;
            }

            new Thread((r) => { CheckForMissingOrDamagedVideos2Async(); }) { ApartmentState = ApartmentState.STA }.Start();
        }
        private MessageBoxResult ask(string title, string body)
        {
            object res = MessageBoxResult.No;
            Func<MessageBoxResult> func = new Func<MessageBoxResult>(() => { return MessageBox.Show(win, title, body, MessageBoxButton.OKCancel, MessageBoxImage.Exclamation, MessageBoxResult.Cancel); });
            if (InvokeIfNecessaryWithRes(func, ref res))
            {
                return (MessageBoxResult)res;
            }

            return func();
        }

        private async Task CheckForMissingOrDamagedVideos2Async()
        {
            Busy = true;
            cancelled = false;
            YoutubePlaylist pl = EnsureList(new YoutubePlaylist() { Grab = false, Name = "regrabbed", Type = (int)PlaylistType.Normal });
            Func<string, double, bool> progress = (t, d) => { return UpdateProgress(null, pl, t, d); };
            BlockingCollection<DamagedOrMissingVideo> damages = new BlockingCollection<DamagedOrMissingVideo>();
            CancellationTokenSource cts = new CancellationTokenSource();
            try
            {
                List<Vid> vids = Support.GetVideos(db);
                ParallelOptions po = new ParallelOptions
                {
                    CancellationToken = cts.Token,
                    MaxDegreeOfParallelism = Environment.ProcessorCount
                };

                /*await */
                Task.Factory.StartNew(() =>
       {
           void CancelFunction(object sender, PropertyChangedEventArgs e)
           {
               if (e.PropertyName == "cancelled" && cancelled) { cts.Cancel(); }
           }
           PropertyChanged += CancelFunction;
           while (Busy)
           {
               Thread.Sleep(100);
           }
           PropertyChanged -= CancelFunction;
       });

                Parallel.ForEach(vids, po, (vid2) =>
                 {
                     Vid vid = vid2;
                     try
                     {
                         bool damaged = false;
                         bool missing = false;
                         if (File.Exists(vid.FilePath))
                         {
                             try
                             {
                                 ProbationReport pr = ProbationReport.FromProbeOutput(Support.RunProcess(Path.Combine(Environment.CurrentDirectory, "ffmpeg"), "ffprobe.exe", $"\"{vid.FilePath}\"", (t, g) => { return true; }));
                                 if (!pr.HasBothVideoAndAudio)
                                 {
                                     damaged = true;
                                 }
                             }
                             catch
                             {
                                 damaged = true;
                             }
                         }
                         else
                         {
                             missing = true;
                         }
                         if (damaged || missing)
                         {
                             damages.Add(new DamagedOrMissingVideo() { Vid = vid, Kind = (damaged) ? DamagedOrMissingVideo.Type.Damaged : DamagedOrMissingVideo.Type.Missing });
                         }
                     }
                     catch (Exception ex)
                     {
                         message(ex.Message);
                         cts.Cancel();
                     }
                     po.CancellationToken.ThrowIfCancellationRequested();
                 });
            }
            catch (Exception ex)
            {
                message(ex.Message);
            }
            if (!cts.IsCancellationRequested && damages.Any() && ask($"Proceed?", $"Regrabbing {damages.Where(k => k.Kind == DamagedOrMissingVideo.Type.Damaged).Count()} damaged and {damages.Where(k => k.Kind == DamagedOrMissingVideo.Type.Missing).Count()} missing videos") == MessageBoxResult.OK)
            {
                try
                {
                    foreach (DamagedOrMissingVideo damaged in damages)
                    {
                        Vid vid = damaged.Vid;
                        string bakFilePath = vid.FilePath + ".bak";
                        string bakThumbFilePath = vid.FilePathThumb + ".bak";
                        bool restoreBak = false;
                        if (damaged.Kind != DamagedOrMissingVideo.Type.Missing)
                        {
                            //make backup

                            File.Move(vid.FilePath, bakFilePath);
                            if (File.Exists(vid.FilePathThumb))
                            {
                                File.Move(vid.FilePathThumb, bakThumbFilePath);
                            }
                        }
                        try
                        {
                            if (await Support.GetVideo(GrabFolder, pl, vid.Url, vid, progress, CookieJar))
                            {
                                Support.updateVideoData(db, vid);
                                Support.InsertListVideoLookup(db, new PlaylistVidLookup(0, vid.Id, pl.Id));
                                pl.Videos.Add(vid);
                                RefreshLists(false, pl);
                            }
                            else if (cancelled) { restoreBak = true; }
                            else
                            {
                                restoreBak = true;
                            }
                        }
                        catch
                        {
                            restoreBak = true;
                        }
                        if (restoreBak)
                        {
                            //restore backup
                            if (File.Exists(vid.FilePath) && File.Exists(bakFilePath))
                            {
                                File.Delete(vid.FilePath);
                            }

                            if (File.Exists(bakFilePath))
                            {
                                File.Move(bakFilePath, vid.FilePath);
                            }

                            if (File.Exists(vid.FilePathThumb) && File.Exists(bakThumbFilePath))
                            {
                                File.Delete(vid.FilePathThumb);
                            }

                            if (File.Exists(bakThumbFilePath))
                            {
                                File.Move(bakThumbFilePath, vid.FilePathThumb);
                            }
                        }
                        else
                        {
                            //success, discard backup
                            if (File.Exists(bakFilePath))
                            {
                                File.Delete(bakFilePath);
                            }

                            if (File.Exists(bakThumbFilePath))
                            {
                                File.Delete(bakThumbFilePath);
                            }
                        }
                        if (cancelled)
                        {
                            break;
                        }
                    }
                }
                catch (Exception ex)
                {
                    message(ex.Message);
                }
            }
            else if (!cts.IsCancellationRequested && !damages.Any())
            {
                message("Did not find any missing or damaged videos.");
            }
            Busy = false;
            pl.Status = string.Empty;
            RefreshLists(true);
        }

    }
}
