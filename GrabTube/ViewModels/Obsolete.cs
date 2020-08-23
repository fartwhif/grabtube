using HtmlAgilityPack;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data.SQLite;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using YoutubeExplode.Videos;

namespace GrabTube.ViewModels
{
    public partial class MainWindowPresenter : Presenter
    {
        internal static void GetDescription(string fpThumb, string fpVid, string vidId, Vid v)
        {
            try
            {
                using HttpHelper.CookieAwareWebClient client = YTEGlobal.NewWebClient();
                byte[] byaDesc = client.DownloadData(GetVideoUrlFromId(vidId));
                if (byaDesc.Length > 0)
                {
                    HtmlDocument doc = new HtmlDocument();
                    doc.LoadHtml(Encoding.UTF8.GetString(byaDesc));
                    HtmlNodeCollection elems = doc.DocumentNode.SelectNodes("//div[@id='watch-description-text']");
                    if (elems == null)
                    {
                        elems = doc.DocumentNode.SelectNodes("//ytd-expander[@class='description style-scope ytd-video-secondary-info-renderer']");
                    }
                    if (elems != null)
                    {
                        HtmlNode descNode = elems.First();
                        v.Description = descNode.InnerHtml;
                    }
                    elems = doc.DocumentNode.SelectNodes("//meta[@itemprop='datePublished']");// <meta itemprop="datePublished" content="2015-01-18">
                    if (elems != null)
                    {
                        HtmlNode descNode = elems.First();
                        HtmlAttribute att = descNode.Attributes.ToList().Where(g => g.Name.ToLower() == "content").FirstOrDefault();
                        if (att != null)
                        {
                            string date = att.Value;
                            DateTime dt = DateTime.Parse(date);
                            if (v.Uploaded == 0)
                            {
                                v.UploadedDT = dt;
                            }
                            SetTimesOnFiles(v);
                        }
                    }
                }
            }
            catch { }
        }
        [Obsolete]
        private void Impmine()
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
            //            if (GetVideo(GrabFolder, k, GetVideoIdFromUrl(r.Url), ref r, progress, CookieJar))
            //            {
            //                f++;
            //            }
            //        });
            //    });
            //    message(string.Format("Missing videos: {0}, Grabbed {1}", g, f));
            //}) { ApartmentState = ApartmentState.STA }).Start();
        }
        [Obsolete]
        private async Task<Video> GetVidMetadata(string idOrUrl)
        {
            YoutubeExplode.YoutubeClient client = YTEGlobal.ExplodeClient;
            return await client.Videos.GetAsync(new YoutubeExplode.Videos.VideoId(idOrUrl));
        }
        [Obsolete]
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
        [Obsolete]
        private async Task CheckForMissingOrDamagedVideos2Async()
        {
            Busy = true;
            cancelled = false;
            Playlist pl = EnsureList(new Playlist() { Grab = false, Name = "regrabbed", Type = (int)PlaylistType.Normal });
            Func<string, double, bool> progress = (t, d) => { return UpdateProgress(null, pl, t, d); };
            BlockingCollection<DamagedOrMissingVideo> damages = new BlockingCollection<DamagedOrMissingVideo>();
            CancellationTokenSource cts = new CancellationTokenSource();
            try
            {
                List<Vid> vids = GetVideos(db);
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
                                ProbationReport pr = ProbationReport.FromProbeOutput(RunProcess(Path.Combine(Environment.CurrentDirectory, "ffmpeg"), "ffprobe.exe", $"\"{vid.FilePath}\"", (t, g) => { return true; }));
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
                        Message(ex.Message);
                        cts.Cancel();
                    }
                    po.CancellationToken.ThrowIfCancellationRequested();
                });
            }
            catch (Exception ex)
            {
                Message(ex.Message);
            }
            if (!cts.IsCancellationRequested && damages.Any() && Ask($"Proceed?", $"Regrabbing {damages.Where(k => k.Kind == DamagedOrMissingVideo.Type.Damaged).Count()} damaged and {damages.Where(k => k.Kind == DamagedOrMissingVideo.Type.Missing).Count()} missing videos") == MessageBoxResult.OK)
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
                            if (await GetVideo(GrabFolder, pl, vid.Url, vid, progress, CookieJar))
                            {
                                UpdateVideoData(db, vid);
                                InsertListVideoLookup(db, new PlaylistVidLookup(0, vid.Id, pl.Id));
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
                    Message(ex.Message);
                }
            }
            else if (!cts.IsCancellationRequested && !damages.Any())
            {
                Message("Did not find any missing or damaged videos.");
            }
            Busy = false;
            pl.Status = string.Empty;
            RefreshLists(true);
        }
        [Obsolete]
        private void CheckForMissingOrDamagedVideos()
        {
            if (Ask("EXPERIMENTAL!!!", "EXPERIMENTAL!!!") != MessageBoxResult.OK)
            {
                return;
            }
            new Thread((r) => { CheckForMissingOrDamagedVideos2Async(); }) { ApartmentState = ApartmentState.STA }.Start();
        }
        [Obsolete]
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
        [Obsolete]
        private Playlist BuildList(Playlist pl)
        {
            List<PlaylistVidLookup> lookups = GetPlaylistVidLookups(db, " where list_id = " + pl.Id);
            List<Playlist> _pl = GetLists(db, " where id=" + pl.Id);
            _pl[0].Videos = GetVideos(db, " where list_id in (" + lookups.Select(k => k.Id.ToString()).Aggregate((r, g) => r + "," + g) + ")");
            return _pl[0];
        }
        [Obsolete]
        private void UpdateData2()
        {
            List<Vid> vids = GetVideos(db);
            foreach (Vid vid in vids)
            {
                vid.FilePath = Path.Combine(new DirectoryInfo(Path.GetDirectoryName(vid.FilePath)).Name, Path.GetFileName(vid.FilePath));
                if (!string.IsNullOrWhiteSpace(vid.FilePathThumb))
                {
                    vid.FilePathThumb = Path.Combine(new DirectoryInfo(Path.GetDirectoryName(vid.FilePathThumb)).Name, Path.GetFileName(vid.FilePathThumb));
                }
                UpdateVideoData(db, vid);
            }
        }
        [Obsolete]
        private void GetMissingMetadata()
        {
            if (System.Windows.MessageBox.Show(win, "EXPERIMENTAL!!!", "EXPERIMENTAL!!!", MessageBoxButton.OKCancel, MessageBoxImage.Exclamation, MessageBoxResult.Cancel) != MessageBoxResult.OK)
            {
                return;
            }
            Busy = true;
            try
            {
                List<Vid> vids = GetVideos(db).Where(k => k.Author == "" || k.Title == "").ToList();
                foreach (Vid vid in vids)
                {
                    try
                    {
                        if (File.Exists(vid.FilePath))
                        {
                            string fnam = Path.GetFileName(vid.FilePath);
                            //var infos = DownloadUrlResolver.GetDownloadUrls(vid.Url);
                            //var info = infos.FirstOrDefault(k => k.Author != "" && k.Title != "");
                            //if (info != null)
                            //{
                            //    vid.SetInfo(info);
                            //    Debug.WriteLine(vid);
                            //    string t = MakeValidFileName(vid) + ".mp4";
                            //    if (t != fnam)
                            //    {
                            //        string u = Path.Combine(Path.GetDirectoryName(vid.FilePath), t);
                            //        try
                            //        {
                            //            File.Move(vid.FilePath, u);
                            //            vid.FilePath = u;
                            //            string fpTh = Path.Combine(Path.GetDirectoryName(vid.FilePath), Path.GetFileNameWithoutExtension(u) + ".jpg");
                            //            if (File.Exists(vid.FilePathThumb) && !File.Exists(fpTh))
                            //            {
                            //                try
                            //                {
                            //                    File.Move(vid.FilePathThumb, fpTh);
                            //                    vid.FilePathThumb = fpTh;
                            //                }
                            //                catch
                            //                {
                            //                    try
                            //                    {
                            //                        using (var client = YTEGlobal.NewWebClient()) { client.DownloadFile(info.CoverArt, fpTh); }
                            //                        vid.FilePathThumb = fpTh;
                            //                    }
                            //                    catch { }
                            //                }
                            //            }
                            //            else if (!File.Exists(fpTh))
                            //            {
                            //                try
                            //                {
                            //                    using (var client = YTEGlobal.NewWebClient()) { client.DownloadFile(info.CoverArt, fpTh); }
                            //                    vid.FilePathThumb = fpTh;
                            //                }
                            //                catch { }
                            //            }
                            //            else
                            //            {
                            //            }
                            //            updateVideoData(db, vid);
                            //        }
                            //        catch { }
                            //    }
                            //}
                        }
                    }
                    catch (Exception)
                    {
                    }
                }
            }
            catch (Exception)
            {
            }
            RefreshLists(true);
            Busy = false;
        }
        [Obsolete]
        private void UpdateData()
        {
            //UpdateData2(); return;
            if (System.Windows.MessageBox.Show(win, "EXPERIMENTAL!!!", "EXPERIMENTAL!!!", MessageBoxButton.OKCancel, MessageBoxImage.Exclamation, MessageBoxResult.Cancel) != MessageBoxResult.OK)
            {
                return;
            }

            try
            {
                List<Vid> vids = GetVideos(db);
                vids.ForEach(vid =>
                {
                    try
                    {
                        if (File.Exists(vid.FilePath))
                        {
                            string fnam = Path.GetFileName(vid.FilePath);
                            string t = MakeValidFileName(vid) + ".mp4";
                            if (t != fnam)
                            {
                                string u = Path.Combine(Path.GetDirectoryName(vid.FilePath), t);
                                try
                                {
                                    File.Move(vid.FilePath, u);
                                    vid.FilePath = u;
                                    try
                                    {
                                        if (File.Exists(vid.FilePathThumb))
                                        {
                                            string fpTh = Path.Combine(Path.GetDirectoryName(vid.FilePath), Path.GetFileNameWithoutExtension(u) + ".jpg");
                                            File.Move(vid.FilePathThumb, fpTh);
                                            vid.FilePathThumb = fpTh;
                                        }
                                    }
                                    catch { }
                                    UpdateVideoData(db, vid);
                                }
                                catch { }
                            }
                        }
                    }
                    catch (Exception)
                    {
                    }
                });
                TimeSpan throttle = new TimeSpan(0, 0, 1);
                vids = GetVideos(db);
                Stopwatch sw = new Stopwatch();
                vids.ForEach(vid =>
                {
                    //while (vub)
                    //{
                    //    i++;
                    //    try
                    //    {
                    //        sw.Stop();
                    //        var dif = throttle - sw.Elapsed;
                    //        if (dif.TotalMilliseconds > 0)
                    //            Thread.Sleep(dif);
                    //        sw.Reset();
                    //        sw.Start();
                    //        IEnumerable<Video> infos = DownloadUrlResolver.GetDownloadUrls(vid.Url);
                    //        var info = GetBestVideo(infos);
                    //        vid.SetInfo(info);
                    //        updateVideoData(db, vid);
                    //        Debug.WriteLine(vid.ToString());
                    //        return;
                    //    }

                    //    catch (YoutubeExtractor.VideoNotAvailableException ex)
                    //    {
                    //        return;
                    //    }
                    //    catch (Exception ex)
                    //    {
                    //        if (i > 3) vub = false;
                    //        Thread.Sleep(1000);
                    //    }
                    //}
                });
                vids = GetVideos(db);
                vids.ForEach(vid =>
                {
                    //var vub = true;
                    //while (vub)
                    //{
                    //    i++;
                    //    try
                    //    {
                    //        sw.Stop();
                    //        var dif = throttle - sw.Elapsed;
                    //        if (dif.TotalMilliseconds > 0)
                    //            Thread.Sleep(dif);
                    //        sw.Reset();
                    //        sw.Start();
                    //        GetDescription(vid.FilePathThumb, vid.FilePath, GetVideoIdFromUrl(vid.Url), vid);
                    //        var p = string.Copy(vid.Description);
                    //        if (!string.IsNullOrWhiteSpace(p) && string.IsNullOrWhiteSpace(p))
                    //        {
                    //        }
                    //        else
                    //        {
                    //            updateVideoData(db, vid);
                    //        }
                    //        Debug.WriteLine(vid.ToString());
                    //        return;
                    //    }
                    //    catch (YoutubeExtractor.VideoNotAvailableException ex)
                    //    {
                    //        return;
                    //    }
                    //    catch (Exception ex)
                    //    {
                    //        if (i > 3) vub = false;
                    //        Thread.Sleep(1000);
                    //    }
                    //}
                });
            }
            catch (Exception)
            {
            }
            RefreshLists(true);
        }
        //internal static void UpgradeThumbnails(SQLiteConnection db)
        //{
        //    List<Vid> allvids = GetVideos(db);
        //    allvids.ToList().ForEach(k =>
        //    {
        //        FileInfo fi = new FileInfo(k.FilePathThumb);
        //        if (!fi.Exists || fi.Length < 150000)
        //        {
        //            string vid = "";
        //            if (!GetVideoIdFromUrl(k.Url, ref vid))
        //            {
        //                vid = k.Url;
        //            }
        //            string candidateUrl = GetThumbUrlFromId(vid, THUMB_QUALITY.hqdefault);
        //            long bytes_total = 0;
        //            try
        //            {
        //                using (System.Net.WebClient client2 = new System.Net.WebClient())
        //                {
        //                    using (Stream t = client2.OpenRead(candidateUrl))
        //                    {
        //                        bytes_total = Convert.ToInt64(client2.ResponseHeaders["Content-Length"]);
        //                    }
        //                }
        //            }
        //            catch (Exception ex)
        //            {
        //                if (ex.Message.Contains("(404) Not Found"))
        //                {
        //                    //Console.WriteLine("Skipping thumbnail due to error 404: " + k.FilePathThumb);
        //                    return;
        //                }
        //            }
        //            if (bytes_total != 0 && fi.Exists && fi.Length == bytes_total)
        //            {
        //                //Console.WriteLine("Skipping already upgraded thumbnail: " + k.FilePathThumb);
        //                return;
        //            }
        //            string tmpfil = Path.Combine(Path.GetTempPath(), Path.GetTempFileName());
        //            try
        //            {
        //                using (HttpHelper.CookieAwareWebClient client = YTEGlobal.NewWebClient())
        //                {
        //                    client.DownloadFile(candidateUrl, tmpfil);
        //                    FileInfo fi2 = new FileInfo(tmpfil);
        //                    if (fi2.Exists)
        //                    {
        //                        if (fi.Exists && fi.Length < fi2.Length)
        //                        {
        //                            string tnfp = MakeValidFileName(new Video() { Author = k.Author, Title = k.Title }, k.Url) + ".jpg";
        //                            string tnfp2 = Path.Combine(Path.GetDirectoryName(k.FilePath), tnfp);
        //                            if (File.Exists(k.FilePathThumb))
        //                            {
        //                                File.Delete(k.FilePathThumb);
        //                            }
        //                            fi2.MoveTo(tnfp2);
        //                            Console.WriteLine("Saved: " + tnfp2);
        //                            System.DateTime dt = new DateTime(1970, 1, 1, 0, 0, 0, 0, System.DateTimeKind.Utc);
        //                            dt = dt.AddSeconds(k.Uploaded).ToLocalTime();
        //                            File.SetCreationTime(tnfp2, dt);
        //                            File.SetLastWriteTime(tnfp2, dt);
        //                            File.SetLastAccessTime(tnfp2, DateTime.Now);
        //                            if (k.FilePathThumb != tnfp2)
        //                            {
        //                                k.FilePathThumb = tnfp2;
        //                                updateVideoData(db, k);
        //                            }
        //                        }
        //                    }
        //                }
        //            }
        //            catch { }
        //        }
        //    });
        //}
    }
}
