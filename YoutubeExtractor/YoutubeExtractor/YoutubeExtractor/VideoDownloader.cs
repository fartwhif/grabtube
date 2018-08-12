using System;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Text;

namespace YoutubeExtractor
{
    /// <summary>
    /// Provides a method to download a video from YouTube.
    /// </summary>
    public class VideoDownloader : Downloader
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="VideoDownloader"/> class.
        /// </summary>
        /// <param name="video">The video to download.</param>
        /// <param name="savePath">The path to save the video.</param>
        /// <param name="bytesToDownload">An optional value to limit the number of bytes to download.</param>
        /// <exception cref="ArgumentNullException"><paramref name="video"/> or <paramref name="savePath"/> is <c>null</c>.</exception>
        public VideoDownloader(VideoInfo video, string savePath, int? bytesToDownload = null)
            : base(video, savePath, bytesToDownload)
        { }

        /// <summary>
        /// Occurs when the downlaod progress of the video file has changed.
        /// </summary>
        public event EventHandler<ProgressEventArgs> DownloadProgressChanged;

        public CookieContainer CookieJar = null;

        public bool cancelExecution = false;

        /// <summary>
        /// Starts the video download.
        /// </summary>
        /// <exception cref="IOException">The video file could not be saved.</exception>
        /// <exception cref="WebException">An error occured while downloading the video.</exception>
        public override bool Execute()
        {
            this.OnDownloadStarted(EventArgs.Empty);

            var request = (HttpWebRequest)WebRequest.Create(this.Video.DownloadUrl);

            request.CookieContainer = null;
            request.Headers.Add(HttpRequestHeader.Cookie, YTEGlobal.Instance.Cookies);
            //request.Headers.Add(HttpRequestHeader.UserAgent, "Mozilla/5.0 (Windows NT 10.0; WOW64; Trident/7.0; rv:11.0) like Gecko");
            //request.Headers.Add(HttpRequestHeader.Accept, "*/*");
            request.Headers.Add(HttpRequestHeader.AcceptLanguage, "en-US");
            request.Headers.Add("DNT", "1");
            //request.Encoding = Encoding.UTF8;

            request.UserAgent = "Mozilla/5.0 (Windows NT 10.0; WOW64; Trident/7.0; rv:11.0) like Gecko";
            request.Accept = "*/*";
            


            //if (CookieJar != null)
            //    request.CookieContainer = CookieJar;

            if (this.BytesToDownload.HasValue)
            {
                request.AddRange(0, this.BytesToDownload.Value - 1);
            }

            YTEGlobal.Instance.FireDownloadAttemptInner(request);

            // the following code is alternative, you may implement the function after your needs
            using (WebResponse response = request.GetResponse())
            {
                if (File.Exists(this.SavePath))
                {
                    FileInfo fi = new FileInfo(SavePath);
                    if (fi.Length == response.ContentLength)
                    {
                        this.DownloadProgressChanged(this, new ProgressEventArgs(100) { Cancel = true });
                        this.OnDownloadFinished(EventArgs.Empty);
                        return true;
                    }
                    else
                    {
                        this.DownloadProgressChanged(this, new ProgressEventArgs(100) { Cancel = true });
                        this.OnDownloadFinished(EventArgs.Empty);
                        return false;
                    }
                }
                using (Stream source = response.GetResponseStream())
                {
                 
                    bool cancel = false;
                    using (FileStream target = File.Open(this.SavePath, FileMode.Create, FileAccess.Write))
                    {
                        var buffer = new byte[1024];

                        int bytes;
                        int copiedBytes = 0;

                        Stopwatch sw = new Stopwatch();
                        sw.Start();
                        while (!cancel && (bytes = source.Read(buffer, 0, buffer.Length)) > 0)
                        {
                            target.Write(buffer, 0, bytes);

                            copiedBytes += bytes;



                            if (cancelExecution)
                            { cancel = true; break; }


                            if (this.DownloadProgressChanged != null)
                            {
                                if (sw.ElapsedMilliseconds > 500)
                                {
                                    var eventArgs = new ProgressEventArgs((copiedBytes * 1.0 / response.ContentLength) * 100);
                                    this.DownloadProgressChanged(this, eventArgs);

                                    if (eventArgs.Cancel)
                                    {
                                        cancel = true;
                                    }
                                    sw.Reset();
                                    sw.Start();
                                }
                            }
                        }
                        if (this.DownloadProgressChanged != null)
                        {
                            if (cancel)
                                this.DownloadProgressChanged(this, new ProgressEventArgs(100) { Cancel = true });
                        }
                    }
                    if (this.DownloadProgressChanged != null)
                        this.DownloadProgressChanged(this, new ProgressEventArgs(100));
                    if (cancel)
                    {
                        try
                        {
                            File.Delete(this.SavePath);
                        }
                        catch { Debug.WriteLine("Couldn't delete partial file" + this.SavePath); }
                        return false;
                    }
                }
            }

            this.OnDownloadFinished(EventArgs.Empty);
            return true;
        }
    }
}