using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Text;

namespace YoutubeExtractor
{
    public sealed class YTEGlobal
    {
        private static readonly Lazy<YTEGlobal> lazy =
            new Lazy<YTEGlobal>(() => new YTEGlobal());
        public static YTEGlobal Instance { get { return lazy.Value; } }

        private YTEGlobal()
        {
        }
        public void FireDownloadException(Exception ex)
        {
            Instance.OnDownloadException?.Invoke(ex);
        }
        public void FireDownloadAttemptInner(HttpWebRequest req)
        {
            Instance.OnDownloadAttemptInner?.Invoke(req);
        }
        public void FireDownloadAttemptOuter(string url)
        {
            Instance.OnDownloadAttemptOuter?.Invoke(url);
        }
        public delegate void DownloadAttemptInnerDelegate(HttpWebRequest req);
        public delegate void DownloadExceptionDelegate(Exception ex);
        public delegate void DownloadAttemptOuterDelegate(string url);
        public event DownloadExceptionDelegate OnDownloadException;
        public event DownloadAttemptInnerDelegate OnDownloadAttemptInner;
        public event DownloadAttemptOuterDelegate OnDownloadAttemptOuter;


        public string Cookies { get; set; }
    }
}
