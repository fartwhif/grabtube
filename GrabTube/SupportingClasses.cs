using GrabTube.ViewModels;
using HtmlAgilityPack;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data.SQLite;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Web;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using WatiN.Core;
using YoutubeExplode.Videos;
using YoutubeExplode.Videos.Streams;

namespace GrabTube
{
    public enum PlaylistType
    {
        Normal,
        SingleGrabs,
        Subscriptions,
        Library
    }
    public static class HtmlToText
    {
        //https://stackoverflow.com/questions/731649/how-can-i-convert-html-to-text-in-c
        //small but important modification to class https://github.com/zzzprojects/html-agility-pack/blob/master/src/Samples/Html2Txt/HtmlConvert.cs
        public static string Convert(string path)
        {
            HtmlDocument doc = new HtmlDocument();
            doc.Load(path);
            return ConvertDoc(doc);
        }

        public static string ConvertHtml(string html)
        {
            HtmlDocument doc = new HtmlDocument();
            doc.LoadHtml(html);
            return ConvertDoc(doc);
        }

        public static string ConvertDoc(HtmlDocument doc)
        {
            using (StringWriter sw = new StringWriter())
            {
                ConvertTo(doc.DocumentNode, sw);
                sw.Flush();
                return sw.ToString();
            }
        }

        internal static void ConvertContentTo(HtmlNode node, TextWriter outText, PreceedingDomTextInfo textInfo)
        {
            foreach (HtmlNode subnode in node.ChildNodes)
            {
                ConvertTo(subnode, outText, textInfo);
            }
        }
        public static void ConvertTo(HtmlNode node, TextWriter outText)
        {
            ConvertTo(node, outText, new PreceedingDomTextInfo(false));
        }
        internal static void ConvertTo(HtmlNode node, TextWriter outText, PreceedingDomTextInfo textInfo)
        {
            string html;
            switch (node.NodeType)
            {
                case HtmlNodeType.Comment:
                    // don't output comments
                    break;
                case HtmlNodeType.Document:
                    ConvertContentTo(node, outText, textInfo);
                    break;
                case HtmlNodeType.Text:
                    // script and style must not be output
                    string parentName = node.ParentNode.Name;
                    if ((parentName == "script") || (parentName == "style"))
                    {
                        break;
                    }
                    // get text
                    html = ((HtmlTextNode)node).Text;
                    // is it in fact a special closing node output as text?
                    if (HtmlNode.IsOverlappedClosingElement(html))
                    {
                        break;
                    }
                    // check the text is meaningful and not a bunch of whitespaces
                    if (html.Length == 0)
                    {
                        break;
                    }
                    if (!textInfo.WritePrecedingWhiteSpace || textInfo.LastCharWasSpace)
                    {
                        html = html.TrimStart();
                        if (html.Length == 0) { break; }
                        textInfo.IsFirstTextOfDocWritten.Value = textInfo.WritePrecedingWhiteSpace = true;
                    }
                    outText.Write(HtmlEntity.DeEntitize(Regex.Replace(html.TrimEnd(), @"\s{2,}", " ")));
                    if (textInfo.LastCharWasSpace = char.IsWhiteSpace(html[html.Length - 1]))
                    {
                        outText.Write(' ');
                    }
                    break;
                case HtmlNodeType.Element:
                    string endElementString = null;
                    bool isInline;
                    bool skip = false;
                    int listIndex = 0;
                    switch (node.Name)
                    {
                        case "nav":
                            skip = true;
                            isInline = false;
                            break;
                        case "body":
                        case "section":
                        case "article":
                        case "aside":
                        case "h1":
                        case "h2":
                        case "header":
                        case "footer":
                        case "address":
                        case "main":
                        case "div":
                        case "p": // stylistic - adjust as you tend to use
                            if (textInfo.IsFirstTextOfDocWritten)
                            {
                                outText.Write("\r\n");
                            }
                            endElementString = "\r\n";
                            isInline = false;
                            break;
                        case "br":
                            outText.Write("\r\n");
                            skip = true;
                            textInfo.WritePrecedingWhiteSpace = false;
                            isInline = true;
                            break;
                        case "a":
                            if (node.Attributes.Contains("href"))
                            {
                                string href = node.Attributes["href"].Value.Trim();
                                if (node.InnerText.IndexOf(href, StringComparison.InvariantCultureIgnoreCase) == -1)
                                {
                                    endElementString = "<" + href + ">";
                                }
                            }
                            isInline = true;
                            break;
                        case "li":
                            if (textInfo.ListIndex > 0)
                            {
                                outText.Write("\r\n{0}.\t", textInfo.ListIndex++);
                            }
                            else
                            {
                                outText.Write("\r\n*\t"); //using '*' as bullet char, with tab after, but whatever you want eg "\t->", if utf-8 0x2022
                            }
                            isInline = false;
                            break;
                        case "ol":
                            listIndex = 1;
                            goto case "ul";
                        case "ul": //not handling nested lists any differently at this stage - that is getting close to rendering problems
                            endElementString = "\r\n";
                            isInline = false;
                            break;
                        case "img": //inline-block in reality
                            if (node.Attributes.Contains("alt"))
                            {
                                outText.Write('[' + node.Attributes["alt"].Value);
                                endElementString = "]";
                            }
                            if (node.Attributes.Contains("src"))
                            {
                                outText.Write('<' + node.Attributes["src"].Value + '>');
                            }
                            isInline = true;
                            break;
                        default:
                            isInline = true;
                            break;
                    }
                    if (!skip && node.HasChildNodes)
                    {
                        ConvertContentTo(node, outText, isInline ? textInfo : new PreceedingDomTextInfo(textInfo.IsFirstTextOfDocWritten) { ListIndex = listIndex });
                    }
                    if (endElementString != null)
                    {
                        outText.Write(endElementString);
                    }
                    break;
            }
        }
    }
    internal class PreceedingDomTextInfo
    {
        public PreceedingDomTextInfo(BoolWrapper isFirstTextOfDocWritten)
        {
            IsFirstTextOfDocWritten = isFirstTextOfDocWritten;
        }
        public bool WritePrecedingWhiteSpace { get; set; }
        public bool LastCharWasSpace { get; set; }
        public readonly BoolWrapper IsFirstTextOfDocWritten;
        public int ListIndex { get; set; }
    }
    internal class BoolWrapper
    {
        public BoolWrapper() { }
        public bool Value { get; set; }
        public static implicit operator bool(BoolWrapper boolWrapper)
        {
            return boolWrapper.Value;
        }
        public static implicit operator BoolWrapper(bool boolWrapper)
        {
            return new BoolWrapper { Value = boolWrapper };
        }
    }
    /// <summary>
    /// https://stackoverflow.com/questions/315164/how-to-use-a-folderbrowserdialog-from-a-wpf-application
    /// </summary>
    internal static class Extensions
    {
        public static int ToBinaryInt(this bool bol)
        {
            return (bol) ? 1 : 0;
        }
        public static string SafeGetString(this SQLiteDataReader reader, string col)
        {
            if (!reader.IsDBNull(reader.GetOrdinal(col)))
            {
                return reader.GetString(reader.GetOrdinal(col));
            }

            return string.Empty;
        }
        public static int SafeGetInt(this SQLiteDataReader reader, string col)
        {
            if (!reader.IsDBNull(reader.GetOrdinal(col)))
            {
                return reader.GetInt32(reader.GetOrdinal(col));
            }

            return 0;
        }
        //public static System.Windows.Forms.IWin32Window GetIWin32Window(this System.Windows.Media.Visual visual)
        //{
        //    System.Windows.Interop.HwndSource source = System.Windows.PresentationSource.FromVisual(visual) as System.Windows.Interop.HwndSource;
        //    System.Windows.Forms.IWin32Window win = new OldWindow(source.Handle);
        //    return win;
        //}
        //private class OldWindow : System.Windows.Forms.IWin32Window
        //{
        //    private readonly System.IntPtr _handle;
        //    public OldWindow(System.IntPtr handle)
        //    {
        //        _handle = handle;
        //    }
        //    #region IWin32Window Members
        //    System.IntPtr System.Windows.Forms.IWin32Window.Handle => _handle;
        //    #endregion
        //}
    }
    public class Support
    {
        public static void BrowserShutdown()
        {
            try
            {
                GTGlobal.RunBrowserAction((ie2) =>
                {
                    Process ie = Process.GetProcessById(ie2.ProcessID);
                    try { ie2.ForceClose(); } finally { }
                    try { ie2.Dispose(); } finally { }
                    try { ie.Kill(); } finally { }
                    try { GTGlobal.IETab.Process.Kill(); } finally { }
                    GTGlobal.EndBrowserWork();
                });

                //uint iePID = GTGlobal.BrowserGetPID();
                //if (iePID != 0)
                //{
                //    Process[] ies = Process.GetProcessesByName("iexplore");
                //    foreach (Process ie in ies)
                //    {
                //        if (ie.Id == iePID)
                //        {
                //            Process parentProcess = ParentProcessUtilities.GetParentProcess(ie.Id, out bool accessDenied);
                //            if (parentProcess.ProcessName.Contains("svchost"))
                //            {
                //                GTGlobal.RunBrowserAction((ie2) =>
                //                {
                //                    try { ie2.ForceClose(); } finally { }
                //                    try { ie2.Dispose(); } finally { }
                //                    try { ie.Kill(); } finally { }
                //                    GTGlobal.EndBrowserWork();
                //                });
                //            }
                //        }
                //    }
                //}
            }
            catch
            {

            }
        }
        /// <summary>
        /// A utility class to determine a process parent.
        /// </summary>
        [StructLayout(LayoutKind.Sequential)]
        public struct ParentProcessUtilities
        {
            // These members must match PROCESS_BASIC_INFORMATION
            internal IntPtr Reserved1;
            internal IntPtr PebBaseAddress;
            internal IntPtr Reserved2_0;
            internal IntPtr Reserved2_1;
            internal IntPtr UniqueProcessId;
            internal IntPtr InheritedFromUniqueProcessId;

            [DllImport("ntdll.dll")]
            private static extern int NtQueryInformationProcess(IntPtr processHandle, int processInformationClass, ref ParentProcessUtilities processInformation, int processInformationLength, out int returnLength);

            /// <summary>
            /// Gets the parent process of the current process.
            /// </summary>
            /// <returns>An instance of the Process class.</returns>
            public static Process GetParentProcess()
            {
                return GetParentProcess(Process.GetCurrentProcess().Handle);
            }

            /// <summary>
            /// Gets the parent process of specified process.
            /// </summary>
            /// <param name="id">The process id.</param>
            /// <returns>An instance of the Process class.</returns>
            public static Process GetParentProcess(int id, out bool accessDenied)
            {
                accessDenied = false;
                try
                {
                    Process process = Process.GetProcessById(id);
                    return GetParentProcess(process.Handle);
                }
                catch (Win32Exception)
                {
                    //if (ex.ErrorCode == 1234)
                    //{
                    //    accessDenied = true;
                    //}
                    return null;
                }
            }
            /// <summary>
            /// Gets the parent process of a specified process.
            /// </summary>
            /// <param name="handle">The process handle.</param>
            /// <returns>An instance of the Process class.</returns>
            public static Process GetParentProcess(IntPtr handle)
            {
                ParentProcessUtilities pbi = new ParentProcessUtilities();
                int status = NtQueryInformationProcess(handle, 0, ref pbi, Marshal.SizeOf(pbi), out int returnLength);
                if (status != 0)
                {
                    throw new Win32Exception(status);
                }

                try
                {
                    return Process.GetProcessById(pbi.InheritedFromUniqueProcessId.ToInt32());
                }
                catch (ArgumentException)
                {
                    // not found
                    return null;
                }
            }
        }

        public static IEnumerable<DependencyObject> GetVisuals(DependencyObject root)
        {
            foreach (DependencyObject child in LogicalTreeHelper.GetChildren(root).OfType<DependencyObject>())
            {
                yield return child;
                foreach (DependencyObject descendants in GetVisuals(child))
                {
                    yield return descendants;
                }
            }
        }
        public static ImageSource GetPic(string filPth)
        {
            if (!File.Exists(filPth))
            {
                return null;
            }

            try
            {
                BitmapSource bs = new BitmapImage(new Uri(filPth, UriKind.Absolute));
                return bs;
            }
            catch
            {
                return null;
            }
        }
        public static string path_data
        {
            get
            {
                string pth = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), Constants.appName);
                if (!Directory.Exists(pth))
                {
                    try
                    {
                        Directory.CreateDirectory(pth);
                    }
                    catch { return null; }
                }

                return pth;
            }
        }
        public static string path_entropy => Path.Combine(path_data, ".entropy");
        public static byte[] entropy
        {
            get
            {
                byte[] ent = null;
                if (File.Exists(path_entropy))
                {
                    ent = File.ReadAllBytes(path_entropy);
                }
                else
                {
                    ent = new byte[32];
                    rand.NextBytes(ent);
                    File.WriteAllBytes(path_entropy, ent);
                }
                return ent;
            }
        }
        public static Random rand = new Random();
        //public static Video GetBestVideo(IEnumerable<Video> selection)
        //{
        //    Video video = null;

        //    int maxFramerate = selection.GroupBy(k => k.FrameRate).Select(k => k.First()).Max(k => k.FrameRate);

        //    if (maxFramerate > 0)
        //    {
        //        selection = selection.Where(k => k.FrameRate == maxFramerate);
        //    }

        //    int maxRes = selection.GroupBy(k => k.Resolution).Select(k => k.First()).Max(k => k.Resolution);

        //    if (maxRes > 0)
        //    {
        //        selection = selection.Where(k => k.Resolution == maxRes);
        //    }

        //    video = selection.FirstOrDefault(info => info.VideoType == VideoType.Av1); if (video != null)
        //    {
        //        return video;
        //    }

        //    video = selection.FirstOrDefault(info => info.VideoType == VideoType.Vp9); if (video != null)
        //    {
        //        return video;
        //    }

        //    video = selection.FirstOrDefault(info => info.VideoType == VideoType.H264); if (video != null)
        //    {
        //        return video;
        //    }

        //    video = selection.FirstOrDefault(info => info.VideoType == VideoType.Mp4); if (video != null)
        //    {
        //        return video;
        //    }

        //    video = selection.FirstOrDefault(info => info.VideoType == VideoType.Vp8); if (video != null)
        //    {
        //        return video;
        //    }

        //    video = selection.FirstOrDefault(info => info.VideoType == VideoType.WebM); if (video != null)
        //    {
        //        return video;
        //    }

        //    video = selection.FirstOrDefault(info => info.VideoType == VideoType.Mobile); if (video != null)
        //    {
        //        return video;
        //    }

        //    video = selection.FirstOrDefault(info => info.VideoType == VideoType.Flash); if (video != null)
        //    {
        //        return video;
        //    }

        //    video = selection.FirstOrDefault(info => info.VideoType == VideoType.Unknown); if (video != null)
        //    {
        //        return video;
        //    }

        //    return selection.FirstOrDefault();
        //}
        //public static Video GetBestAudio(IEnumerable<Video> selection)
        //{
        //    Video video = null;
        //    int maxBitrate = selection.GroupBy(k => k.AudioBitrate).Select(k => k.First()).Max(k => k.AudioBitrate);

        //    if (maxBitrate > 0)
        //    {
        //        selection = selection.Where(k => k.AudioBitrate == maxBitrate);
        //    }

        //    video = selection.FirstOrDefault(info => info.AudioType == AudioType.Opus); if (video != null)
        //    {
        //        return video;
        //    }

        //    video = selection.FirstOrDefault(info => info.AudioType == AudioType.Aac); if (video != null)
        //    {
        //        return video;
        //    }

        //    video = selection.FirstOrDefault(info => info.AudioType == AudioType.Mp3); if (video != null)
        //    {
        //        return video;
        //    }

        //    video = selection.FirstOrDefault(info => info.AudioType == AudioType.Vorbis); if (video != null)
        //    {
        //        return video;
        //    }

        //    video = selection.FirstOrDefault(info => info.AudioType == AudioType.Unknown); if (video != null)
        //    {
        //        return video;
        //    }

        //    return selection.FirstOrDefault();
        //}
        public static string MakeValidFileName(Video vid)
        {
            return MakeVideoFileNameSuggestion(vid.Author, vid.Title, GetVideoIdFromUrl(vid.Url));
        }
        public static string MakeValidFileName(string name)
        {
            //string invalidChars = Regex.Escape(new string(System.IO.Path.GetInvalidFileNameChars()));
            //string invalidRegStr = string.Format(@"([{0}]*\.+$)|([{0}]+)", invalidChars);
            //var g = Regex.Replace(name, invalidRegStr, "_");
            //return g;
            //return g.Replace("'", "");////results in "valid" filenames but cause issues in .NET

            //string t = "";
            //var r = System.IO.Path.GetInvalidFileNameChars();
            //foreach (char c in name)
            //{
            //    if (!r.Contains(c))
            //        t += c;
            //    else
            //        t += "_";
            //}
            //t = t.TrimEnd('.');
            //return t.Trim();

            string t = "";
            foreach (char c in name)
            {
                if (validFileChars.Contains(c))
                {
                    t += c;
                }
                else
                {
                    t += "_";
                }
            }
            t = t.TrimEnd('.');
            return t.Trim();
        }
        public const string validFileChars = "abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ _-[].01234567890";
        public static string MakeValidFileName(Video vid, string url)
        {
            //if (DownloadUrlResolver.TryNormalizeYoutubeUrl(url, out string normalUrl))
            //{
            //    url = normalUrl;
            //}

            return MakeVideoFileNameSuggestion(vid.Author, vid.Title, GetVideoIdFromUrl(url));
            //return MakeValidFileName(string.Format("{0} - {1}", vid.Author, vid.Title)) + " [" + GetVideoIdFromUrl(url) + "]";
        }
        public static string MakeVideoFileNameSuggestion(string author, string title, string id)
        {
            return MakeValidFileName(string.Format("{0} - {1}", author, title)) + " [" + id + "]";
        }
        public enum THUMB_QUALITY
        {
            @default,
            hqdefault,
            mqdefault,
            sddefault
        }
        public static string GetThumbUrlFromId(string videoId, THUMB_QUALITY qual)
        {
            string t = videoId.Trim();
            return "http://img.youtube.com/vi/" + t + "/" + qual.ToString() + ".jpg";
        }
        public static string GetVideoIdFromUrl(string videoUrl)
        {
            string vidid = "";
            if (GetVideoIdFromUrl(videoUrl, ref vidid))
            {
                return vidid;
            }
            else
            {
                return null;
            }
        }
        public static bool GetVideoIdFromUrl(string videoUrl, ref string VideoId)
        {
            VideoId = null;
            string link2 = videoUrl.Trim();
            //if (link2.Contains("/watch?"))
            //{
            Match match = Regex.Match(link2, "\\/watch\\?v=([a-zA-Z0-9\\-_]+)");
            if (match.Success)
            { VideoId = match.Groups[1].Value; return true; }
            else
            {
                Match match2 = Regex.Match(link2, "v=([a-zA-Z0-9\\-_]+)");
                if (match2.Success)
                { VideoId = match2.Groups[1].Value; return true; }
                else
                {
                    Match match3 = Regex.Match(link2, "/([a-zA-Z0-9-_]+)$");
                    if (match3.Success)
                    { VideoId = match3.Groups[1].Value; return true; }
                    else
                    {
                        return false;
                    }
                }
            }
            //}
            return false;
        }
        public static bool DownloadFileFromURL(string filePath, string url)
        {
            bool ret = false;
            if (!string.IsNullOrWhiteSpace(url) && !string.IsNullOrWhiteSpace(filePath))
            {
                try
                {
                    using (HttpHelper.CookieAwareWebClient client = YTEGlobal.NewWebClient()) { client.DownloadFile(url, filePath); }
                    if (File.Exists(filePath))
                    {
                        ret = true;
                    }
                }
                catch { return false; }
            }
            return ret;
        }
        public static bool DownloadThumbnail(string filePath, string urlFallback, string vid)
        {
            bool ret = false;

            if (urlFallback != "")
            {
                string mcafe = System.IO.Path.GetExtension(urlFallback);
                try
                {
                    using (HttpHelper.CookieAwareWebClient client = YTEGlobal.NewWebClient()) { client.DownloadFile(urlFallback, filePath); }
                    if (File.Exists(filePath))
                    {
                        ret = true;
                    }
                }
                catch { return false; }
            }
            if (!ret && !string.IsNullOrWhiteSpace(vid))
            {
                string urlThumb = GetThumbUrlFromId(vid, THUMB_QUALITY.hqdefault);
                try
                {
                    using (HttpHelper.CookieAwareWebClient client = YTEGlobal.NewWebClient()) { client.DownloadFile(urlThumb, filePath); }
                    if (File.Exists(filePath))
                    {
                        ret = true;
                    }
                }
                catch { }
            }
            return ret;
        }
        private class RebuildMedia
        {
            //public VideoType PartA_VideoType { get; set; }
            //public int PartA_VideoResolution { get; set; }
            //public VideoType PartB_VideoType { get; set; }
            //public int PartB_VideoResolution { get; set; }
            //public AudioType PartA_AudioType { get; set; }
            //public int PartA_AudioBitrate { get; set; }
            //public AudioType PartB_AudioType { get; set; }
            //public int PartB_AudioType { get; set; }
            //public VideoType Best_VideoType { get; set; }
            //public int Best_VideoResolution { get; set; }
            //public AudioType Best_AudioType { get; set; }
            //public int Best_AudioType { get; set; }

            public IVideoStreamInfo BestVid { get; set; }
            public IAudioStreamInfo BestAud { get; set; }

            public string FinalVideo { get; set; }
            public string FinalAudio { get; set; }

            public class Pass
            {
                public IVideoStreamInfo video { get; set; }
                public IAudioStreamInfo audio { get; set; }
                // public IStream media { get; set; }
                public bool KeepVideo { get; set; }
                public bool KeepAudio { get; set; }
                public bool ConvertVideo { get; set; }
                public bool ConvertAudio { get; set; }
            }

            public List<Pass> GetStrategy()
            {
                VideoType vidType = GetVideoType(BestVid);
                AudioType audType = GetAudioType(BestAud);
                List<Pass> passes = new List<Pass>
                {
                    new Pass()
                    {
                        video = BestVid,
                        KeepVideo = true,
                        ConvertVideo = vidType != VideoType.mp4 && vidType != VideoType.h264 && vidType != VideoType.vp9 && vidType != VideoType.av1,
                        KeepAudio = false, //BestVid.AudioBitrate == BestAud.AudioBitrate,
                        ConvertAudio = false //audType != AudioType.Aac && audType != AudioType.Opus
                    }
                };
                //if (BestVid.AudioBitrate != BestAud.AudioBitrate)
                //{

                //detect incompatibilities
                //var convertAud = false;

                //if (vidType == VideoType.Av1 
                //    || vidType == VideoType.Flash 
                //    || vidType == VideoType.Mobile 
                //    || vidType == VideoType.Vp8
                //    || vidType == VideoType.Vp9
                //    || vidType == VideoType.WebM 

                //    && vidType != VideoType.H264 && audType == AudioType.Aac)

                //    convertAud = true;

                //if ((vidType == VideoType.Mp4 || vidType == VideoType.H264) && (audType != AudioType.Aac && audType!= AudioType.Mp3))
                //    convertAud = true;

                //if (audType != AudioType.Aac && audType != AudioType.Mp3 && audType != AudioType.)
                //    convertAud = true;

                passes.Add(new Pass()
                {
                    audio = BestAud,
                    ConvertAudio = true, // audType != AudioType.Aac && audType != AudioType.Opus,
                    KeepAudio = true,
                    KeepVideo = false,
                }); ;
                // }

                return passes;
            }
        }

        public static AudioType GetAudioType(IAudioStreamInfo info)
        {
            if (info.AudioCodec.ToLower().StartsWith("mp4a"))
            {
                return AudioType.mp4a;
            }
            AudioType type = AudioType.unknown;
            if (!Enum.TryParse<AudioType>(info.AudioCodec.ToLower(), out type))
            {
                Debugger.Break();
                throw new Exception($"unknown audio container name: {info.Container.Name}");
            }
            return type;
        }
        public static VideoType GetVideoType(IVideoStreamInfo info)
        {
            VideoType type = VideoType.unknown;
            if (!Enum.TryParse<VideoType>(info.Container.Name.ToLower(), out type))
            {
                Debugger.Break();
                throw new Exception($"unknown video container name: {info.Container.Name}");
            }
            return type;
        }

        public enum AudioType
        {
            mp4a,

            none,
            aac,
            mp3,
            vorbis,
            opus,

            /// <summary>
            /// The audio type is unknown. This can occur if YoutubeExtractor is not up-to-date.
            /// </summary>
            unknown
        }



        /// <summary>
        /// The video type. Also known as video container.
        /// </summary>
        public enum VideoType
        {
            none,
            /// <summary>
            /// Video for mobile devices (3GP).
            /// </summary>
            mobile,

            flash,
            mp4,
            webm,


            av1,
            h264,
            //Mp4V,
            vp8,
            vp9,


            /// <summary>
            /// The video type is unknown. This can occur if YoutubeExtractor is not up-to-date.
            /// </summary>
            unknown
        }


        /// <summary>
        /// Gets the audio extension.
        /// </summary>
        /// <value>The audio extension, or <c>null</c> if the audio extension is unknown.</value>
        public static string AudioExtension(AudioType info)
        {
            switch (info)
            {
                case AudioType.aac:
                    return ".aac";
                case AudioType.mp3:
                    return ".mp3";
                case AudioType.vorbis:
                    return ".ogg";
                case AudioType.opus:
                    return ".opus";
                case AudioType.mp4a:
                    return ".aac";
            }
            Debugger.Break();
            return null;
            //throw new Exception($"unknown audio type: {info}");
        }

        /// <summary>
        /// Gets the video extension.
        /// </summary>
        /// <value>The video extension, or <c>null</c> if the video extension is unknown.</value>
        public static string VideoExtension(VideoType type)
        {
            switch (type)
            {
                case VideoType.av1:
                    return ".mkv";

                case VideoType.h264:
                    return ".mp4";

                case VideoType.vp8:
                    return ".mkv";

                case VideoType.vp9:
                    return ".mkv";

                case VideoType.unknown:
                    return ".mkv";

                case VideoType.mp4:
                    return ".mp4";

                case VideoType.mobile:
                    return ".3gp";

                case VideoType.flash:
                    return ".flv";

                case VideoType.webm:
                    return ".webm";
            }

            return null;
        }

        /// <summary>
        /// Tests a file extension to see if it's a video file
        /// </summary>
        /// <value>The video extension, or <c>null</c> if the video extension is unknown.</value>
        public static bool IsVideo(string fExt)
        {
            fExt = Path.GetExtension(fExt).Replace(".", "").ToLower();
            bool itIs = (fExt == "mkv" || fExt == "mp4" || fExt == "3gp" || fExt == "flv" || fExt == "webm" || fExt == "avi");
            return itIs;
        }

        //private static RebuildMedia GetBestWithFallback(IEnumerable<Video> infors)
        //{
        //    List<Video> blacklist = new List<Video>();
        //    string deets = string.Empty;

        //    while (true)
        //    {
        //        List<Video> candidates = infors.ToList().Except(blacklist).ToList();
        //        if (candidates.Count < 1)
        //        {
        //            throw new Exception(deets);
        //        }

        //        Video bestVideo = GetBestVideo(candidates);
        //        Video bestAudio = GetBestAudio(candidates);

        //        if (bestVideo.AudioBitrate == 0 && bestAudio.AudioBitrate == 0)
        //        {
        //            throw new Exception(deets);
        //        }

        //        RebuildMedia rm = new RebuildMedia
        //        {
        //            BestAud = bestAudio,
        //            BestVid = bestVideo
        //        };
        //        List<RebuildMedia.Pass> strat = rm.GetStrategy();

        //        if (!canDl(rm.BestVid.DownloadUrl, ref deets))
        //        {
        //            blacklist.Add(rm.BestVid);
        //            continue;
        //        }
        //        if (!canDl(rm.BestAud.DownloadUrl, ref deets))
        //        {
        //            blacklist.Add(rm.BestAud);
        //            continue;
        //        }
        //        return rm;
        //    }
        //}

        private static bool canDl(string url, ref string output)
        {
            HttpWebRequest req = YTEGlobal.NewWebRequest(url);
            try
            {
                using (WebResponse response = req.GetResponse())
                {
                    using (Stream source = response.GetResponseStream())
                    {
                        byte[] test = new byte[100];
                        return source.Read(test, 0, 100) > 0;
                    }
                }
            }
            catch (WebException wex)
            {
                //wex.
                if (wex.Status == WebExceptionStatus.ProtocolError)
                {
                    if (wex.Message.Contains("(403)"))
                    {
                        output += wex.ToString() + Environment.NewLine;
                        return false;
                    }
                }
                throw;
            }
            catch (Exception)
            {
                throw;
            }
        }

        public class DownloadResults
        {
            public string fpMediaCoverArt { get; set; } = string.Empty;
            public bool Success { get; set; } = false;
            public string fpVidSrc { get; set; } = string.Empty;
            public Video info { get; set; } = null;
            public IStreamInfo stream = null;
            public string fpSrt { get; set; }
            public string fpVtt { get; set; }
        }

        public static async Task<DownloadResults> Download(string url, string savePath, Func<string, double, bool> progress, CookieContainer cookieJar, DownloadResults results)
        {
            //DownloadResults results = new DownloadResults();

            ExplodingDownloader downloader = new ExplodingDownloader(YTEGlobal.ExplodeClient)
            {
                Query = url
            };

            await downloader.PullData();

            Video metadata = downloader.Video;

            results.info = metadata;


            IVideoStreamInfo bestVideo = downloader.VideoOnlyStreamInfos.Where(k => k.Size.TotalBytes > 65536).WithHighestVideoQuality();

            IEnumerable<VideoOnlyStreamInfo> besties = downloader.VideoOnlyStreamInfos.Where(k => k.Size.TotalBytes > 65536).Where(k => k.VideoQuality == bestVideo.VideoQuality);






            VideoOnlyStreamInfo zVp9 = besties.FirstOrDefault(k => k.VideoCodec == "vp9" && bestVideo.VideoCodec.StartsWith("avc1"));
            if (zVp9 != null)
            {
                bestVideo = zVp9;
            }

            VideoOnlyStreamInfo zAv1 = besties.FirstOrDefault(k => k.VideoCodec == "av1" && (bestVideo.VideoCodec.StartsWith("vp9") || bestVideo.VideoCodec.StartsWith("avc1")));
            if (zAv1 != null)
            {
                bestVideo = zAv1;
            }
            if (bestVideo != null && bestVideo.VideoCodec.Length > 2)
            {
                IEnumerable<VideoOnlyStreamInfo> besties60 = besties.Where(k => k.VideoCodec.Length > 2).Where(k => k.Framerate.FramesPerSecond > 59 && k.VideoCodec.StartsWith(bestVideo.VideoCodec.Substring(0, 3)));
                if (bestVideo.Framerate.FramesPerSecond < 60 && besties60.Count() > 0)
                {
                    VideoOnlyStreamInfo validUpgrade = besties60.FirstOrDefault(k => k.VideoQuality == bestVideo.VideoQuality);
                    if (validUpgrade != null)
                    {
                        bestVideo = validUpgrade;
                    }
                }
            }


            if (bestVideo == null)
            {
                //TODO: maybe try some others?
                results.Success = false;
                return results;
            }

            IStreamInfo bestAudio = downloader.AudioOnlyStreamInfos.WithHighestBitrate();

            if (bestAudio != null)
            {

                if (AudioExtension(GetAudioType((IAudioStreamInfo)bestAudio)) != ".aac" && VideoExtension(GetVideoType(bestVideo)) == ".mp4")
                {
                    AudioOnlyStreamInfo g = downloader.AudioOnlyStreamInfos.Where(k => k.AudioCodec == "aac").OrderBy(k => k.Bitrate).FirstOrDefault();
                    if (g != null)
                    {
                        bestAudio = g;
                    }
                }
            }
            if (bestAudio == null)
            {
                //TODO: maybe try some others?
                results.Success = false;
                return results;
            }
            //IEnumerable<Video> videoInfos = DownloadUrlResolver.GetDownloadUrls(url);
            //List<Video> blacklist = new List<Video>();
            // while (fallingBack)
            // {
            //IEnumerable<Video> infosAvail = videoInfos.Except(blacklist);
            //if (infosAvail.Count() < 1)
            //{
            //    break;
            //}

            //RebuildMedia rm = GetBestWithFallback(infosAvail);
            RebuildMedia rm = new RebuildMedia
            {
                BestAud = (IAudioStreamInfo)bestAudio,
                BestVid = bestVideo
            };

            if (rm == null)
            {
                throw new Exception($"problem downloading {url}");
            }

            List<RebuildMedia.Pass> strat = rm.GetStrategy();

            //keep the video and convert the audio

            strat[0].KeepAudio = false;
            strat[1].KeepAudio = true;

            strat[0].ConvertVideo = false;
            strat[1].ConvertVideo = false;

            strat[0].ConvertAudio = false;
            strat[1].ConvertAudio = true;

            strat[0].KeepVideo = true;
            strat[1].KeepVideo = false;

            if (strat.Count > 1 && strat[0].KeepAudio)
            {
                throw new Exception("problem");
            }

            if (strat.Count > 1 && !strat[0].KeepAudio && !strat[1].KeepAudio)
            {
                throw new Exception("could not find audio download");
            }

            if (strat.Count > 1 && !strat[0].KeepVideo && !strat[1].KeepVideo)
            {
                throw new Exception("could not find video download");
            }

            if (strat.Count == 1 && !strat[0].KeepVideo)
            {
                throw new Exception("could not find video download");
            }

            if (strat.Count == 1 && !strat[0].KeepAudio)
            {
                throw new Exception("could not find audio download");
            }

            //info = strat[0].media;

            //bestVideo = GetBestVideo(videoInfos);
            //var bestAudio = GetBestAudio(videoInfos);

            //if (bestVideo.AudioBitrate == 0 && bestAudio.AudioBitrate == 0)
            //    return false;//can't find the audio?

            VideoType srcVidTyp = GetVideoType(strat[0].video);
            AudioType srcAudTyp = GetAudioType(strat[1].audio);
            string mediaTitle = MakeValidFileName(metadata, url);
            string fpVidSrc = System.IO.Path.Combine(savePath, mediaTitle + "vidsrc" + VideoExtension(srcVidTyp));

            results.fpVidSrc = fpVidSrc;



            string basePth = Path.Combine(savePath, mediaTitle);
            string vidPath = fpVidSrc;
            string vidExtr = basePth + "extractedVid" + VideoExtension(srcVidTyp);
            string vidCvt = basePth + "convertedVid.mp4";
            string audExtr = basePth + "extractedAud" + AudioExtension(srcAudTyp);
            bool rAudCvtToAAC = (VideoExtension(srcVidTyp) == ".mp4" && AudioExtension(srcAudTyp) != ".aac");
            bool rAudCvtFromAAC = (VideoExtension(srcVidTyp) != ".mp4" && AudioExtension(srcAudTyp) == ".aac");


            string rAudExt = rAudCvtToAAC ? ".aac" : AudioExtension(srcAudTyp);
            string audCvt = $"{basePth}extractedConvertedAud{rAudExt}";
            strat[1].ConvertAudio = rAudCvtToAAC;

            //if (rAudCvtFromAAC)
            //{
            //    rAudExt = ".mp3";
            //    audCvt = $"{basePth}extractedConvertedAud{rAudExt}";
            //    strat[1].ConvertAudio = true;
            //}


            string cap = basePth + ".vtt";


            string capSrt = basePth + ".srt";

            //var _fpVid = basePth + "auds rc" + bestAudio.VideoExtension;


            string fnlExt = VideoExtension(srcVidTyp);

            string comb = $"{basePth}combined{fnlExt}";
            string fnl = $"{basePth}{fnlExt}";
            //string fpMediaCoverArt = $"{basePth}.jpg";
            string vid = "";
            string fnlCC = null;

            if (File.Exists(vidExtr))
            {
                File.Delete(vidExtr);
            }

            if (File.Exists(vidCvt))
            {
                File.Delete(vidCvt);
            }

            if (File.Exists(audExtr))
            {
                File.Delete(audExtr);
            }

            if (File.Exists(audCvt))
            {
                File.Delete(audCvt);
            }

            if (File.Exists(comb))
            {
                File.Delete(comb);
            }

            if (!GetVideoIdFromUrl(url, ref vid))
            {
                vid = url;
            }

            string[] thumbs = new string[] {
                 metadata.Thumbnails.MaxResUrl,
                 metadata.Thumbnails.HighResUrl,
                 metadata.Thumbnails.MediumResUrl,
                 metadata.Thumbnails.StandardResUrl,
                 metadata.Thumbnails.LowResUrl,
                };
            for (int i = 0; i < thumbs.Length; i++)
            {
                if (DownloadFileFromURL($"{basePth}.jpg", thumbs[i]))
                {
                    results.fpMediaCoverArt = $"{basePth}.jpg";
                    break;
                }
            }
            if (!File.Exists(capSrt))
            {
                if (downloader.ClosedCaptionTrackInfos != null && downloader.ClosedCaptionTrackInfos.Count > 0)
                {
                    IEnumerable<YoutubeExplode.Videos.ClosedCaptions.ClosedCaptionTrackInfo> primary = downloader.ClosedCaptionTrackInfos.Where(k => k.Language.Code.ToLower() == "en" && !k.IsAutoGenerated);
                    YoutubeExplode.Videos.ClosedCaptions.ClosedCaptionTrackInfo fallback = downloader.ClosedCaptionTrackInfos.Where(k => k.Language.Code.ToString() == "en" && k.IsAutoGenerated).FirstOrDefault();
                    List<string> tries = new List<string>();
                    tries.AddRange(primary.Select(k => k.Url));
                    tries.Add(fallback?.Url ?? null);
                    tries.RemoveAll(k => k == null);

                    for (int i = 0; i < tries.Count; i++)
                    {
                        if (!File.Exists(capSrt))
                        {
                            try
                            {
                                if (!File.Exists(cap))
                                {
                                    DownloadFileFromURL(cap, tries[i]);
                                }
                                if (File.Exists(cap))
                                {
                                    SRTConvert.ConvertTTMLToSRT(cap, capSrt);
                                    //File.Delete(cap);
                                    if (File.Exists(capSrt))
                                    {
                                        fnlCC = capSrt;
                                        break;
                                    }
                                }
                            }
                            catch { }
                        }
                        else if (!File.Exists(capSrt))
                        {
                            try
                            {
                                SRTConvert.ConvertTTMLToSRT(cap, capSrt);
                                //File.Delete(cap);
                            }
                            catch { }
                        }
                    }
                }
            }
            else
            {
                fnlCC = capSrt;
            }
            if (File.Exists(fpVidSrc))
            {
                FileInfo fi = new FileInfo(fpVidSrc);
                if (fi.Length != bestVideo.Size.TotalBytes)
                {
                    fi.Delete();
                }
            }
            if (/*!test || test && */!File.Exists(fpVidSrc))
            {

                // Set up progress handler
                Progress<double> progressHandler = new Progress<double>(p => progress($"downloading {bestVideo} for {metadata}", p * 100));

                // Download to file
                await downloader._youtube.Videos.Streams.DownloadAsync(bestVideo, fpVidSrc, progressHandler);




                //VideoDownloader videoDownloader = new VideoDownloader(strat[0].media, fpVidSrc) { CookieJar = cookieJar };
                //    string q = strat[0].media.ToString();
                //    videoDownloader.DownloadProgressChanged += (sender, g) =>
                //    {
                //        if (!progress("Downloading video: " + q, g.ProgressPercentage))
                //        {
                //            videoDownloader.cancelExecution = true;
                //        }
                //    };
                //    if (!videoDownloader.Execute())
                //    {
                //        blacklist.Add(strat[0].media);
                //        if (File.Exists(fpVidSrc))
                //        {
                //            File.Delete(fpVidSrc);
                //        }
                //        if (videoDownloader.cancelExecution)
                //        {
                //            return false;
                //        }

                //        continue;
                //    }
                //    if (videoDownloader.cancelExecution)
                //    {
                //        return false;
                //    }
                //}

                if (!File.Exists(fpVidSrc))
                {
                    results.Success = false;
                    return results;
                }
                else if (bestVideo.Size.TotalBytes != new FileInfo(fpVidSrc).Length)
                {
                    File.Delete(fpVidSrc);
                    results.Success = false;
                    return results;
                }
            }

            string fpAudSrc = string.Empty;
            if (strat.Count > 1)
            {
                fpAudSrc = basePth + "audsrc" + AudioExtension(srcAudTyp);
                if (!File.Exists(fpAudSrc))
                {
                    // Set up progress handler
                    Progress<double> progressHandler2 = new Progress<double>(p => progress($"downloading {bestAudio} for {metadata}", p * 100));

                    // Download to file
                    await downloader._youtube.Videos.Streams.DownloadAsync(bestAudio, fpAudSrc, progressHandler2);


                    //VideoDownloader audioDownloader = new VideoDownloader(strat[1].media, fpAudSrc) { CookieJar = cookieJar };
                    //audioDownloader.DownloadProgressChanged += (sender, g) =>
                    //{
                    //    if (!progress("Downloading audio: " + strat[1].media.ToString(), g.ProgressPercentage))
                    //    {
                    //        audioDownloader.cancelExecution = true;
                    //    }
                    //};
                    //if (!audioDownloader.Execute())
                    //{
                    //    blacklist.Add(strat[1].media);
                    //    if (File.Exists(fpAudSrc))
                    //    {
                    //        File.Delete(fpAudSrc);
                    //    }
                    //    if (audioDownloader.cancelExecution)
                    //    {
                    //        return false;
                    //    }

                    //    continue;
                    //}
                    //if (audioDownloader.cancelExecution)
                    //{
                    //    return false;
                    //}

                    if (!File.Exists(fpAudSrc))
                    {
                        results.Success = false;
                        return results;
                    }
                }
            }

            FFMPEG(string.Format("-y -i \"{0}\" -vcodec copy -an \"{1}\"", fpVidSrc, vidExtr), (t, g) => { return progress("Extracting video: " + t, g); });
            if (!File.Exists(vidExtr))
            {
                results.Success = false;
                return results;
            }

            rm.FinalVideo = vidExtr;

            //if (strat[0].ConvertVideo)
            //{
            //    FFMPEG(string.Format("-y -i \"{0}\" -vcodec libx264 -an \"{1}\"", vidExtr, vidCvt), (t, g) => { return progress("Converting video: " + t, g); });
            //    //FFMPEG(string.Format("-i \"{0}\" -c:v libaom-av1 -crf 30 -b:v 0 -strict experimental -an \"{1}\"", vidExtr, vidCvt), (t, g) => { return progress("Converting video: " + t, g); }); //TOO DAMN SLOW!!!
            //    if (!File.Exists(vidCvt))
            //    {
            //        results.Success = false;
            //        return results;
            //    }

            //    rm.FinalVideo = vidCvt;
            //}

            //if (strat[0].KeepAudio)
            //{
            //    //audExtr = basePth + "extractedAud" + strat[0].media.AudioExtension;
            //    //FFMPEG(string.Format("-y -i \"{0}\" -vn -acodec copy \"{1}\"", fpVidSrc, audExtr), (t, g) => { return progress("Extracting audio: " + t, g); });
            //    //if (!File.Exists(audExtr))
            //    //{
            //    //    results.Success = false;
            //    //    return results;
            //    //}

            //    //rm.FinalAudio = audExtr;
            //}

            //if (strat[0].KeepAudio && strat[0].ConvertAudio)
            //{
            //    FFMPEG(string.Format("-y -i \"{0}\" -vn -c:a aac -strict experimental \"{1}\"", audExtr, audCvt), (t, g) => { return progress("Converting audio: " + t, g); });
            //    //FFMPEG(string.Format("-i \"{0}\" -vn -c:a libopus -b:a 160K \"{1}\"", audExtr, audCvt), (t, g) => { return progress("Converting audio: " + t, g); });
            //    if (!File.Exists(audCvt))
            //    {
            //        results.Success = false;
            //        return results;
            //    }

            //    rm.FinalAudio = audCvt;
            //}

            if (strat.Count > 1)
            {
                audExtr = basePth + "extractedAud" + AudioExtension(srcAudTyp);
                FFMPEG(string.Format("-y -i \"{0}\" -vn -acodec copy \"{1}\"", fpAudSrc, audExtr), (t, g) => { return progress("Extracting audio: " + t, g); });
                if (!File.Exists(audExtr))
                {
                    results.Success = false;
                    return results;
                }

                rm.FinalAudio = audExtr;

                if (strat[1].ConvertAudio)
                {
                    if (!rAudCvtFromAAC)
                    {
                        FFMPEG(string.Format("-y -i \"{0}\" -vn -c:a aac -strict experimental \"{1}\"", audExtr, audCvt), (t, g) => { return progress("Converting audio: " + t, g); });
                        //FFMPEG(string.Format("-i \"{0}\" -vn -c:a libopus -b:a 160K \"{1}\"", audExtr, audCvt), (t, g) => { return progress("Converting audio: " + t, g); });
                        if (!File.Exists(audCvt))
                        {
                            results.Success = false;
                            return results;
                        }

                        rm.FinalAudio = audCvt;
                    }
                    else
                    {
                        //FFMPEG(string.Format("-y -i \"{0}\" -vn -ar 44100 -ac 2 -b:a 192k \"{1}\"", audExtr, audCvt), (t, g) => { return progress("Converting audio: " + t, g); });
                        ////FFMPEG(string.Format("-i \"{0}\" -vn -c:a libopus -b:a 160K \"{1}\"", audExtr, audCvt), (t, g) => { return progress("Converting audio: " + t, g); });
                        //if (!File.Exists(audCvt))
                        //{
                        //    results.Success = false;
                        //    return results;
                        //}
                        //else if (new FileInfo(audCvt).Length < 4096)
                        //{
                        //    File.Delete(audCvt);
                        //    results.Success = false;
                        //    return results;
                        //}

                        //rm.FinalAudio = audCvt;
                    }
                }
            }

            string movflags = (Path.GetExtension(rm.FinalVideo) == ".mp4") ? $" -movflags faststart" : "";
            string capIncl = !string.IsNullOrWhiteSpace(fnlCC) ? ((File.Exists(fnlCC)) ? $" -f srt -i \"{capSrt}\" -disposition:s:0 default" : "") : string.Empty;



            string audioCodec = "";
            if (!rAudCvtFromAAC)
            {
                audioCodec = "-c:a copy";
            }

            if (Path.GetExtension(rm.FinalVideo) == ".mp4")
            {
                movflags = "";
                if (Path.GetExtension(rm.FinalAudio) != ".aac")
                {
                    audioCodec = "-c:a aac";
                }

            }

            // finally, combine the streams

            FFMPEG(string.Format($"-y -i \"{rm.FinalVideo}\" -i \"{rm.FinalAudio}\"{movflags}{capIncl} -c:v copy {audioCodec} \"{comb}\""), (t, g) => { return progress("Combining video and audio: " + t, g); });
            //FFMPEG(string.Format($"-y -i \"{rm.FinalVideo}\" -i \"{rm.FinalAudio}\"{movflags}{capIncl} -c:v copy -c:a copy -bsf:a aac_adtstoasc -strict experimental \"{comb}\""), (t, g) => { return progress("Combining video and audio: " + t, g); });

            if (!File.Exists(comb))
            {
                results.Success = false;
                return results;
            }
            else if (new FileInfo(comb).Length < 65536)
            {
                File.Delete(comb);
                results.Success = false;
                return results;
            }

            if (File.Exists(vidExtr))
            {
                File.Delete(vidExtr);
            }

            if (File.Exists(vidCvt))
            {
                File.Delete(vidCvt);
            }

            if (File.Exists(audExtr))
            {
                File.Delete(audExtr);
            }

            if (File.Exists(audCvt))
            {
                File.Delete(audCvt);
            }

            if (File.Exists(fpAudSrc))
            {
                File.Delete(fpAudSrc);
            }

            if (File.Exists(fnl))
            {
                File.Delete(fnl);
            }

            if (File.Exists(fpVidSrc))
            {
                File.Delete(fpVidSrc);
            }

            //if (File.Exists(cap))
            //{
            //    File.Delete(cap);
            //}
            //if (File.Exists(capSrt))
            //{
            //    File.Delete(capSrt);
            //}

            //if (Path.GetExtension(rm.FinalVideo) != ".mp4" && File.Exists(capSrt))
            //{
            //    File.Delete(capSrt);
            //}

            File.Move(comb, fnl);

            fpVidSrc = fnl;

            progress("Finished!", 100);
            results.fpVidSrc = fpVidSrc;
            if (!string.IsNullOrWhiteSpace(fnlCC))
            {
                results.fpSrt = Path.Combine(Path.GetDirectoryName(fnlCC), Path.GetFileNameWithoutExtension(fnlCC) + ".srt");
                results.fpVtt = Path.Combine(Path.GetDirectoryName(fnlCC), Path.GetFileNameWithoutExtension(fnlCC) + ".vtt");
            }
            results.Success = true;

            //results.fpMediaCoverArt = !string.IsNullOrWhiteSpace(fnlCC) ? fnlCC : string.Empty;
            return results;
            // }
            //return results;
        }
        public static string RunProcess(string workingDir, string fileName, string args, Func<string, double, bool> progress)
        {
            progress(string.Format("{0} {1}", fileName, args), 0);
            Process process = new Process();
            StringBuilder outputStringBuilder = new StringBuilder();
            try
            {
                process.StartInfo.WorkingDirectory = workingDir;
                process.StartInfo.FileName = fileName;
                process.StartInfo.Arguments = args;
                process.StartInfo.RedirectStandardError = true;
                process.StartInfo.RedirectStandardOutput = true;
                process.StartInfo.WindowStyle = ProcessWindowStyle.Hidden;
                process.StartInfo.CreateNoWindow = true;
                process.StartInfo.UseShellExecute = false;
                process.EnableRaisingEvents = false;
                process.OutputDataReceived += (sender, eventArgs) => outputStringBuilder.AppendLine(eventArgs.Data);
                process.ErrorDataReceived += (sender, eventArgs) => outputStringBuilder.AppendLine(eventArgs.Data);
                process.Start();
                process.BeginOutputReadLine();
                process.BeginErrorReadLine();
                process.WaitForExit();
                process.CancelErrorRead();
                process.CancelOutputRead();
                if (process.ExitCode != 0)
                {
                    string output = outputStringBuilder.ToString();
                    throw new Exception("Process exited with non-zero exit code of: " + process.ExitCode + Environment.NewLine + "Output from process: " + outputStringBuilder.ToString());
                }
            }
            finally
            {
                process.Close();
            }
            progress(string.Format("{0} {1}", fileName, args), 100);
            return outputStringBuilder.ToString();
        }
        public static void FFMPEG(string args, Func<string, double, bool> progress)
        {
            Process process = new Process();
            process.StartInfo.WorkingDirectory = Path.Combine(Environment.CurrentDirectory, "ffmpeg");
            process.StartInfo.FileName = "ffmpeg.exe";
            process.StartInfo.Arguments = args;
            progress(string.Format("{0} {1}", process.StartInfo.FileName, process.StartInfo.Arguments), 0);
            process.StartInfo.WindowStyle = ProcessWindowStyle.Hidden;
            process.StartInfo.CreateNoWindow = true;
            process.Start();
            process.PriorityClass = ProcessPriorityClass.BelowNormal;
            process.WaitForExit();// Waits here for the process to exit.
            progress(string.Format("{0} {1}", process.StartInfo.FileName, process.StartInfo.Arguments), 100);
        }
        public static void vidTranscodeLow(string inf, string ouf, Func<string, double, bool> progress)
        {
            Process process = new Process();
            process.StartInfo.WorkingDirectory = Path.Combine(Environment.CurrentDirectory, "ffmpeg");
            // Configure the process using the StartInfo properties.
            process.StartInfo.FileName = "ffmpeg.exe";
            process.StartInfo.Arguments = string.Format("-i \"{0}\" -acodec copy -profile:v baseline -vcodec libx264 -level:v 1.2 -vf scale=256:144 \"{1}\"", inf, ouf);
            progress(string.Format("{0} {1}", process.StartInfo.FileName, process.StartInfo.Arguments), 0);
            process.StartInfo.WindowStyle = ProcessWindowStyle.Hidden;
            process.StartInfo.CreateNoWindow = true;
            process.Start();
            process.PriorityClass = ProcessPriorityClass.BelowNormal;
            process.WaitForExit();// Waits here for the process to exit.
            progress(string.Format("{0} {1}", process.StartInfo.FileName, process.StartInfo.Arguments), 100);
        }

        internal static string GetVideoUrlFromId(string videoId)
        {
            string t = videoId.Trim();
            if (t.StartsWith("https://") || t.StartsWith("http://"))
            {
                return videoId;
            }

            return Constants.urlWatchUrl + videoId;
        }
        internal static string GetPlaylistUrlFromId(string playlistId)
        {
            string t = playlistId.Trim();
            if (t.StartsWith("https://") || t.StartsWith("http://"))
            {
                return playlistId;
            }

            return Constants.urlViewPlUrl + playlistId;
        }
        internal static async Task<DownloadResults> GetVideo(string dataFolder, string playlistName, string videoId, Func<string, double, bool> progress, CookieContainer cookieJar, DownloadResults results)
        {
            //var progress = new ProgressBar();
            string destFldr = DerivePath(dataFolder, playlistName);
            string videoUrl = GetVideoUrlFromId(videoId);
            if (!Directory.Exists(destFldr))
            {
                Directory.CreateDirectory(destFldr);
            }

            try
            {

                YTEGlobal.Instance.FireDownloadAttemptOuter(videoId);
                results = await Download(GetVideoUrlFromId(videoId), destFldr, progress, cookieJar, results);
                return results;
            }
            catch (Exception ex)
            {
                //progress.Dispose();
                Debug.WriteLine(ex.Message);
                //Console.WriteLine(ex.Message);
                YTEGlobal.Instance.FireDownloadException(ex);
                return new DownloadResults();
            }
        }
        internal static string DerivePath(string dataFolder, string playlistName)
        {
            return Path.Combine(dataFolder, playlistName);
        }
        internal static void ReLocate(SQLiteConnection db, string From, string To)
        {
            List<Vid> allvids = GetVideos(db);
            allvids.ToList().ForEach(k =>
            {
                if (k.FilePath.StartsWith(From) || k.FilePathThumb.StartsWith(From))
                {
                    if (k.FilePath.StartsWith(From))
                    {
                        k.FilePath = k.FilePath.Replace(From, To);
                    }

                    if (k.FilePathThumb.StartsWith(From))
                    {
                        k.FilePathThumb = k.FilePathThumb.Replace(From, To);
                    }

                    updateVideoData(db, k);
                }
            });
        }
        internal static string AppendToFilePath(string filePath, string appendage)
        {
            string fnwe = Path.GetFileNameWithoutExtension(filePath);
            string fldr = Path.GetDirectoryName(filePath);
            string ext = Path.GetExtension(filePath);
            return string.Format("{0}{1}{2}", Path.Combine(fldr, fnwe), appendage, ext);
        }
        internal static void BrandFilenames(SQLiteConnection db)
        {
            List<Vid> allvids = GetVideos(db);
            allvids.ToList().ForEach(k =>
            {
                string vidid = "";
                if (k.Url.StartsWith("http://") || k.Url.StartsWith("https://"))
                {
                    GetVideoIdFromUrl(k.Url, ref vidid);
                }
                else
                {
                    vidid = k.Url;
                }

                if (k.Downloaded)
                {
                    if (File.Exists(k.FilePath) && File.Exists(k.FilePathThumb))
                    {
                        bool g = false;
                        bool y = false;
                        if (!k.FilePath.Contains("[" + vidid + "]"))
                        {
                            string newFp = AppendToFilePath(k.FilePath, " [" + vidid + "]");
                            try { File.Move(k.FilePath, newFp); g = true; }
                            catch { }
                            if (g)
                            {
                                k.FilePath = newFp;
                            }
                        }
                        if (!k.FilePathThumb.Contains("[" + vidid + "]"))
                        {
                            string newFp = AppendToFilePath(k.FilePathThumb, " [" + vidid + "]");
                            try { File.Move(k.FilePathThumb, newFp); y = true; }
                            catch { }
                            if (y)
                            {
                                k.FilePathThumb = newFp;
                            }
                        }
                        if (g || y)
                        {
                            updateVideoData(db, k);
                        }
                    }
                }
            });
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
        internal static async Task<bool> GetVideo(string dataFolder, YoutubePlaylist k, string videoId, Vid v, Func<string, double, bool> progress, CookieContainer cookieJar)
        {
            DownloadResults results = new DownloadResults();
            results = await GetVideo(dataFolder, k.Name, videoId, progress, cookieJar, results);
            if (results.Success)
            {
                v.SetInfo(results.info);
                v.FilePathThumb = results.fpMediaCoverArt;
                v.FilePath = results.fpVidSrc;
                v.Downloaded = true;
                v.TimeDownloadedDT = DateTime.Now;// = (Int32)(DateTime.UtcNow.Subtract(new DateTime(1970, 1, 1))).TotalSeconds;

                string rawDescription = results.info.Description;
                v.Description = rawDescription.Replace("\r\n", "\n").Replace("\n", "<br/>\n");

                v.Url = GetVideoUrlFromId(videoId);
                v.UploadedDT = new DateTime(results.info.UploadDate.Ticks, DateTimeKind.Local);

                //if (v.UploadedDT > new DateTime(1980, 1, 1))
                //{
                //    SetTimesOnFiles(v);
                //}

                //try { v.Uploaded = int.Parse(info.Uploaded); }
                //catch { }
                //GetDescription(fpThumb, fpVid, videoId, v);

                return true;
            }
            return false;
        }
        internal static void GetDescription(string fpThumb, string fpVid, string vidId, Vid v)
        {
            try
            {
                using (HttpHelper.CookieAwareWebClient client = YTEGlobal.NewWebClient())
                {
                    byte[] byaDesc = client.DownloadData(GetVideoUrlFromId(vidId));
                    if (byaDesc.Length > 0)
                    {
                        HtmlDocument doc = new HtmlDocument();
                        doc.LoadHtml(Encoding.UTF8.GetString(byaDesc));
                        //doc.LoadHtml(desc);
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
            }
            catch { }
        }
        internal static void SetTimesOnFiles(Vid v)
        {
            try
            {
                if (File.Exists(v.FilePath))
                {
                    File.SetCreationTime(v.FilePath, v.UploadedDT);
                    File.SetLastWriteTime(v.FilePath, v.UploadedDT);
                    File.SetLastAccessTime(v.FilePath, DateTime.Now);
                }
            }
            catch { }
            try
            {
                if (File.Exists(v.FilePathThumb))
                {
                    File.SetCreationTime(v.FilePathThumb, v.UploadedDT);
                    File.SetLastWriteTime(v.FilePathThumb, v.UploadedDT);
                    File.SetLastAccessTime(v.FilePathThumb, DateTime.Now);
                }
            }
            catch { }
            try
            {

                if (File.Exists(v.FilePathSrt))
                {
                    File.SetCreationTime(v.FilePathSrt, v.UploadedDT);
                    File.SetLastWriteTime(v.FilePathSrt, v.UploadedDT);
                    File.SetLastAccessTime(v.FilePathSrt, DateTime.Now);
                }
            }
            catch { }
            try
            {
                if (File.Exists(v.FilePathVtt))
                {
                    File.SetCreationTime(v.FilePathVtt, v.UploadedDT);
                    File.SetLastWriteTime(v.FilePathVtt, v.UploadedDT);
                    File.SetLastAccessTime(v.FilePathVtt, DateTime.Now);
                }
            }
            catch { }

        }
        //internal static List<VideoDownloader> Downloads = new List<VideoDownloader>();
        //internal static void doMedia(string dataFolder, Vid media, SQLiteConnection db)
        //{
        //    try
        //    {
        //        Console.WriteLine(media.Url);
        //        //using (var progress = new ProgressBar())
        //        //{
        //        //video
        //        IEnumerable<Video> videoInfos = DownloadUrlResolver.GetDownloadUrls(media.Url);
        //        Video video = GetBestVideo(videoInfos);
        //        //Video video = videoInfos
        //        //.Where(k=>k.AudioBitrate)
        //        if (video.RequiresDecryption) DownloadUrlResolver.DecryptDownloadUrl(video);
        //        string mediaTitle = MakeValidFileName(video, media.Url);
        //        if (video.CoverArt != "")
        //        {
        //            var mcafe = Path.GetExtension(video.CoverArt);
        //            string mediaCoverArt = Path.Combine(dataFolder, mediaTitle + mcafe);
        //            try
        //            {
        //                using (var client = YTEGlobal.NewWebClient())
        //                {
        //                    client.DownloadFile(video.CoverArt, mediaCoverArt);
        //                }
        //            }
        //            catch { }
        //        }
        //        string tfp = Path.Combine(dataFolder, mediaTitle + video.VideoExtension);
        //        media.FilePath = tfp;
        //        media.Title = mediaTitle;
        //        updateVideoData(db, media);
        //        int a = Console.CursorLeft;
        //        Console.CursorTop--;
        //        Console.CursorLeft = 0;
        //        Console.Write(mediaTitle);
        //        Console.CursorTop++;
        //        Console.CursorLeft = a;
        //        if (!File.Exists(tfp))
        //        {
        //            var videoDownloader = new VideoDownloader(video, tfp);
        //            videoDownloader.DownloadProgressChanged += (sender, g) =>
        //            {
        //                //if (Console.KeyAvailable)
        //                //{
        //                //    var cin = Console.ReadKey();
        //                //    if (cin.Key == ConsoleKey.Spacebar)
        //                //    {
        //                //        media.Watched = true;
        //                //        updateVideoData(db, media);
        //                //        videoDownloader.cancelExecution = true;
        //                //    }
        //                //}
        //                //progress.Report(g.ProgressPercentage / 100);
        //            };
        //            videoDownloader.Execute();
        //            if (videoDownloader.cancelExecution) return;
        //            //audio
        //            if (video.AudioType == AudioType.Unknown)
        //            {
        //                Video bgtr = videoInfos
        //                     .OrderByDescending(info => info.AudioBitrate)
        //                     .First();
        //                Video video2 = videoInfos.Where(k => k.AudioBitrate == bgtr.AudioBitrate)
        //                    .OrderBy(k => k.Resolution)
        //                    .First();
        //                if (video2.RequiresDecryption)
        //                    DownloadUrlResolver.DecryptDownloadUrl(video2);
        //                string basePth = Path.Combine(dataFolder, mediaTitle);
        //                string tfp2 = basePth + "base" + video2.AudioExtension;
        //                string tfp3 = basePth + video2.AudioExtension;
        //                string finalof1 = basePth + video2.VideoExtension;
        //                string finalof2 = basePth + "combined" + video2.VideoExtension;
        //                var audioDownloader = new VideoDownloader(video2, tfp2);
        //                audioDownloader.DownloadProgressChanged += (sender, g) =>
        //                {
        //                    //if (Console.KeyAvailable)
        //                    //{
        //                    //    var cin = Console.ReadKey();
        //                    //    if (cin.Key == ConsoleKey.Spacebar)
        //                    //    {
        //                    //        media.Watched = true;
        //                    //        updateVideoData(db, media);
        //                    //        videoDownloader.cancelExecution = true;
        //                    //    }
        //                    //}
        //                    //progress.Report(g.ProgressPercentage / 100);
        //                };
        //                audioDownloader.Execute();
        //                if (videoDownloader.cancelExecution) return;
        //                ExtractAudio(tfp2, tfp3, (t, g) => { return true; });
        //                CombineAudioAndVideo(finalof1, tfp3, finalof2, (t, g) => { return true; });
        //                File.Delete(finalof1);
        //                File.Delete(tfp3);
        //                File.Delete(tfp2);
        //                File.Move(finalof2, finalof1);
        //            }
        //        }
        //        media.Downloaded = true;
        //        updateVideoData(db, media);
        //        //}
        //    }
        //    catch (Exception ex) { Console.WriteLine(ex.Message); }
        //}
        internal static Vid GetExistingData(string url, SQLiteConnection db)
        {
            Vid v = new Vid();
            List<Vid> t = GetExistingRows(url, db);
            if (t.Count() > 0)
            {
                return t.First();
            }

            return v;
        }
        internal static List<Vid> GetVideos(SQLiteConnection db, string where = "")
        {
            List<Vid> Vids = new List<Vid>();
            try
            {
                string sql = string.Format("select * from video" + where);
                SQLiteCommand command = new SQLiteCommand(sql, db);
                SQLiteDataReader reader = command.ExecuteReader();
                while (reader.Read())
                {
                    Vid v = new Vid
                    {
                        //v.Playlist = reader.SafeGetString("playlist");
                        Url = (string)reader["url"],
                        Title = (string)reader["title"],
                        Author = (string)reader["author"],
                        FilePath = (string)reader["filepath"],
                        FilePathThumb = (string)reader["filepaththumb"],
                        Keywords = (string)reader["keywords"],
                        Watched = (((long)reader["watched"]) == 0) ? false : true,
                        Downloaded = (((long)reader["downloaded"]) == 0) ? false : true,
                        TimeDownloaded = (long)reader["timedownloaded"],
                        Rating = (float)(double)reader["avg_rating"],
                        Uploaded = Convert.ToInt32((long)reader["uploaded"]),
                        Views = Convert.ToInt32((long)reader["view_count"]),
                        Length = Convert.ToInt32((long)reader["length_seconds"]),
                        Description = (string)reader["description"],
                        Id = Convert.ToInt32((long)reader["id"])
                    };
                    Vids.Add(v);
                }
            }
            catch (Exception) { }
            return Vids;
        }
        internal static List<PlaylistVidLookup> GetPlaylistVidLookups(SQLiteConnection db, string where = "")
        {
            List<PlaylistVidLookup> lists = new List<PlaylistVidLookup>();
            try
            {
                string sql = string.Format("select * from list_video_lookup" + where);
                SQLiteCommand command = new SQLiteCommand(sql, db);
                SQLiteDataReader reader = command.ExecuteReader();
                while (reader.Read())
                {
                    lists.Add(new PlaylistVidLookup((int)(long)reader["id"], (int)(long)reader["video_id"], (int)(long)reader["list_id"]));
                }
            }
            catch { }
            return lists;
        }
        internal static List<Vid> GetExistingRows(string url, SQLiteConnection db)
        {
            List<Vid> Vids = new List<Vid>();
            string sql = string.Format("select * from video where url like '%{0}%'", url);
            SQLiteCommand command = new SQLiteCommand(sql, db);
            SQLiteDataReader reader = command.ExecuteReader();
            while (reader.Read())
            {
                Vid v = new Vid
                {
                    Url = (string)reader["url"],
                    Title = (string)reader["title"],
                    Author = (string)reader["author"],
                    FilePath = (string)reader["filepath"],
                    FilePathThumb = (string)reader["filepaththumb"],
                    Keywords = (string)reader["keywords"],
                    Watched = (((long)reader["watched"]) == 0) ? false : true,
                    Downloaded = (((long)reader["downloaded"]) == 0) ? false : true,
                    TimeDownloaded = (long)reader["timedownloaded"],
                    Rating = (float)(double)reader["avg_rating"],
                    Uploaded = Convert.ToInt32((long)reader["uploaded"]),
                    Views = Convert.ToInt32((long)reader["view_count"]),
                    Length = Convert.ToInt32((long)reader["length_seconds"]),
                    Description = (string)reader["description"],
                    Id = Convert.ToInt32((long)reader["id"])
                };
                Vids.Add(v);
            }
            return Vids;
        }
        internal static List<Vid> VideoDownloaded(string id, SQLiteConnection db, bool checkforfile = true)
        {
            List<Vid> vids = GetExistingRows(id, db);
            if (checkforfile)
            {
                return vids.Where(k => k.Downloaded && File.Exists(k.FilePath)).ToList();
            }
            else
            {
                return vids.Where(k => k.Downloaded).ToList();
            }
        }
        internal static List<string> GetVideoRelatedFiles(string dataFolder, string url, ref List<string> files)
        {
            if (files == null || files.Count == 0)
            {
                files = Directory.GetFiles(dataFolder, "*.*", SearchOption.AllDirectories).ToList();
            }
            string vidid = "";
            if (url.StartsWith("http://") || url.StartsWith("https://"))
            {
                GetVideoIdFromUrl(url, ref vidid);
            }
            else
            {
                vidid = url;
            }

            return files.Where(k => k.Contains(" [" + vidid + "]")).ToList();
            //string m = foundthem.FirstOrDefault(k => (k.EndsWith(".mp4") || k.EndsWith(".mkv")) && !k.Contains("]vidsrc"));
            //return (foundthem.Count() > 0) ? null : m;
        }
        internal static Vid sanertize(Vid v)
        {
            v.Url = v.Url.Replace("'", "''");
            v.Title = v.Title.Replace("'", "''");
            v.Author = v.Author.Replace("'", "''");
            v.FilePath = v.FilePath.Replace("'", "''");
            v.FilePathThumb = v.FilePathThumb.Replace("'", "''");
            v.Keywords = v.Keywords.Replace("'", "''");
            v.Description = v.Description.Replace("'", "''");
            return v;
        }
        internal static void InsertListVideoLookup(SQLiteConnection db, PlaylistVidLookup plvl)
        {
            string sql = string.Format(@"insert into list_video_lookup (video_id,list_id) values ({0},{1})", plvl.VideoId, plvl.ListId);
            SQLiteCommand command = new SQLiteCommand(sql, db);
            command.ExecuteNonQuery();
        }
        internal static void updateVideoData(SQLiteConnection db, Vid v)
        {
            Vid t = GetExistingData(v.Url, db);
            v = sanertize(v);
            string sql = "";
            bool insert = false;
            if (t.Url != "")
            {
                sql = string.Format(
                    @"update video SET title = '{0}', filepath = '{1}', watched = {2}, downloaded = {3},
author = '{5}', timedownloaded = {6}, filepaththumb = '{7}', keywords = '{8}',
avg_rating = {9}, uploaded = {10}, view_count = {11}, length_seconds = {12}, description = '{13}'
where id = {14}",
                    v.Title, v._FilePath, (v.Watched) ? 1 : 0, (v.Downloaded) ? 1 : 0,
                    null, v.Author, v.TimeDownloaded, v._FilePathThumb, v.Keywords,
                    v.Rating, v.Uploaded, v.Views, v.Length, v.Description,
                    t.Id);
            }
            else
            {
                sql = string.Format(
                    @"insert into video (url,title,filepath,watched,downloaded,author,timedownloaded,
filepaththumb,keywords,avg_rating,uploaded,view_count,length_seconds,description
) values ('{0}','{1}','{2}',{3},{4},'{6}',{7},'{8}','{9}',{10},{11},{12},{13},'{14}')",
                    v.Url, v.Title, v._FilePath, (v.Watched) ? 1 : 0, (v.Downloaded) ? 1 : 0,
                    null, v.Author, v.TimeDownloaded, v._FilePathThumb, v.Keywords,
                    v.Rating, v.Uploaded, v.Views, v.Length, v.Description);
                insert = true;
            }
            SQLiteCommand command = new SQLiteCommand(sql, db);
            command.ExecuteNonQuery();
            if (insert)
            {
                v.Id = GetLastInsertedId(db);
            }
        }
        internal static int GetLastInsertedId(SQLiteConnection cnctn)
        {
            using (SQLiteCommand cmd = cnctn.CreateCommand())
            {
                cmd.CommandText = @"SELECT last_insert_rowid()";
                cmd.ExecuteNonQuery();
                int lastID = Convert.ToInt32(cmd.ExecuteScalar());
                return lastID;
            }
        }
        internal static Process playMedia(string inf1, GrabTube.ViewModels.Options options)
        {
            if (!File.Exists(inf1))
            {
                return null;
            }

            Process process = new Process();
            string swD3dfs = (options.D3dfs) ? " /d3dfs" : "";
            string swMon = " /monitor " + options.MonitorNumber.ToString();
            // Configure the process using the StartInfo properties.
            process.StartInfo.FileName = Constants.GetMPCPath();// @"C:\Program Files (x86)\K-Lite Codec Pack\MPC-HC64\mpc-hc64.exe";
            process.StartInfo.Arguments = string.Format("\"{0}\" /fullscreen /nofocus /play /close" + swMon + swD3dfs, inf1);
            process.StartInfo.WindowStyle = ProcessWindowStyle.Maximized;
            process.Start();
            return process;
            //process.WaitForExit();// Waits here for the process to exit.
        }
        internal static List<YoutubePlaylist> getPlaylists(string urlPlaylistList, ref bool cancelled, Func<string, double, bool> progress)
        {
            //Settings.AutoMoveMousePointerToTopLeft = false;
            //GTGlobal.BrowserGoTo(urlPlaylistList);
            //progress("Getting Playlists, Page 1", 0);
            //Thread.Sleep(1000);


            //List<string> lists = GetPages(urlPlaylistList, ref cancelled, progress, $"found {0} pages of links", -1);
            //if (cancelled)
            //{
            //    return new List<YoutubePlaylist>();
            //}

            //List<YoutubePlaylist> playlists = new List<YoutubePlaylist>();
            //HtmlDocument doc = new HtmlDocument();
            //doc.LoadHtml(GTGlobal.BrowserCurrentHTML);
            //foreach (HtmlNode link in doc.DocumentNode.SelectNodes("//a[@href]"))
            //{
            //    string link2 = link.GetAttributeValue("href", string.Empty);
            //    //Debug.WriteLine(link2);
            //    if (link2.Contains("/watch?"))
            //    {
            //        YoutubePlaylist list = new YoutubePlaylist();

            //        HtmlNode g = link.ParentNode.ParentNode;
            //        HtmlNodeCollection t = g.SelectNodes(".//a[@class='yt-uix-sessionlink yt-uix-tile-link  spf-link  yt-ui-ellipsis yt-ui-ellipsis-2']");
            //        list.Name = HttpUtility.HtmlDecode(t.FirstOrDefault().InnerText);
            //        list.Grab = (list.Name.ToLower() != "liked videos");
            //        HtmlNode e = g.SelectSingleNode(".//span[@class='formatted-video-count-label']");
            //        string u = e.InnerText.Trim();
            //        Match f = Regex.Match(u, "(\\d+)\\s.+");
            //        if (f.Success)
            //        {
            //            list.NumVideos = int.Parse(f.Groups[1].Value);
            //        }

            //        HtmlNodeCollection a = g.SelectNodes(".//ul[@class='yt-lockup-meta-info']");
            //        if (a != null)
            //        {
            //            foreach (HtmlNode mi in a)
            //            {
            //                list.MetaInfo.Add(mi.InnerText);
            //            }
            //        }

            //        HtmlNode h = g.SelectSingleNode(".//img");
            //        if (h != null)
            //        {
            //            list.UrlThumb = HttpUtility.HtmlDecode(h.GetAttributeValue("src", string.Empty));
            //        }

            //        list.Url = HttpUtility.HtmlDecode(link2);
            //        Match match = Regex.Match(list.Url, "list=([a-zA-Z0-9\\-_]+)");
            //        if (match.Success)
            //        {
            //            list.Url = match.Groups[1].Value;
            //        }

            //        playlists.Add(list);
            //    }
            //}
            //progress("Getting Playlists", 100);
            //return playlists;
            return null;
        }

        internal enum GetLibraryUrlResult
        {
            DocumentNotLoading,
            FoundLink,
            CouldNotFindLink,
            Unknown
        }
        internal static GetLibraryUrlResult GetLibraryUrl(ref YoutubePlaylist pl)
        {
            try
            {
                pl = null;
                if (!GTGlobal.BrowserGoTo(Constants.urlTube))
                {
                    return GetLibraryUrlResult.DocumentNotLoading;
                }

                HtmlDocument doc = new HtmlDocument();
                string source = GTGlobal.BrowserCurrentHTML;
                doc.LoadHtml(source);
                foreach (HtmlNode link in doc.DocumentNode.SelectNodes("//a[@href]"))
                {
                    HtmlAttribute url2 = link.Attributes["href"];
                    if (url2.Value.EndsWith("/playlists"))
                    {
                        pl = new YoutubePlaylist() { Url = url2.Value, Grab = false };
                        break;
                    }
                }
                if (pl == null)
                {
                    return GetLibraryUrlResult.CouldNotFindLink;
                }

                string z = "";

                string token1 = "\"user_display_name\":\"";
                string token2 = "\",\"";
                int i = source.IndexOf(token1);
                if (i != -1)
                {
                    int g = source.IndexOf(token2, i);
                    if (g != -1)
                    {
                        string r = source.Substring(i + token1.Length, (g - i) - token1.Length);
                        z = r + "'s library";
                    }
                }
                if (z == "")
                {
                    z = "library";
                }

                pl.Name = z;
                return GetLibraryUrlResult.FoundLink;
            }
            catch (Exception ex)
            {
                Console.WriteLine(ex.ToString());
            }
            return GetLibraryUrlResult.CouldNotFindLink;
        }
        //internal static void WaitForScrollFinished()
        //{
        //    string a = GTGlobal.BrowserEval("document.documentElement.scrollTop;");//position
        //    while (true)
        //    {
        //        Thread.Sleep(1000);
        //        string c = GTGlobal.BrowserEval("document.documentElement.scrollTop / (document.documentElement.scrollHeight - document.documentElement.clientHeight)");

        //        if (c == a)
        //        {
        //            return;
        //        }

        //        a = c;
        //    }
        //}
        internal static List<string> TubeScroll(ref bool cancelled, Func<string, double, bool> progress, string progressString, int pageLimit = -1)
        {
            List<string> documents = new List<string>();
            try
            {
                //if (!GTGlobal.BrowserWaitForIdle())
                //{
                //    return;
                //}
                HtmlDocument doc = null;
                GTGlobal.BrowserRunScript(@"

//(function() {
//    document.dsatas = [];

//    var cntDiv = document.createElement('div');
//cntDiv.name = 'dat9438134';
//cntDiv.id = 'dat9438134';
//    //var input = document.createElement('textarea');
    
//    //var oBody = document.getElementById('body');
//    //oBody.appendChild(cntDiv);
//    //cntDiv.appendChild(input);

//    document.body.appendChild(cntDiv);

///**
// * Convert a string to HTML entities
// */
//String.prototype.toHtmlEntities = function() {
//    return this.replace(/./gm, function(s) {
//        // return '&#' + s.charCodeAt(0) + ';';
//        return (s.match(/[a-z0-9\s]+/i)) ? s : '&#' + s.charCodeAt(0) + ';';
//    });
//};
//    var origOpen = XMLHttpRequest.prototype.open;
//    XMLHttpRequest.prototype.open = function() {
//        //console.log('request started!');
//        this.addEventListener('load', function() {
//            try {
////debugger;
//                if (this.status == 200){
//                    if (this.responseType == 'blob'){
//                        var reader = new FileReader();
//                        reader.onload = function() {
//                            document.dsatas.push(reader.result);
//                        }
//                        reader.readAsText(this.response);
//                    }
//                    else if (this.responseType == ''){
//                        document.dsatas.push(this.responseText);
//                    }
//                    else{
//                        debugger;
//                    }
//                    var allDats = '';
//                    for (var i = document.dsatas.length - 1; i > -1; i--)
//                    {
//                        allDats += document.dsatas[i];
//                        allDats += '\r\n';
//                    }
//                    var dc = allDats.toHtmlEntities();
//                    //console.log(dc);
//                    var cnnt = document.getElementById('dat9438134');
//                    cnnt.innerHTML = '<textarea>' + dc + '</textarea>';
//                }
//            } catch (error) {
//                console.error(error);
//            }
//        });
//        origOpen.apply(this, arguments);
//    };
//})();
//");


                GTGlobal.BrowserRunScript(@"
document.delItems = function(){ 
	var g = document.getElementsByTagName('ytd-video-renderer');
	for (var i = g.length - 1; i > -1; i--)
	{
		var p=g[i];
		p.parentNode.removeChild(p); 
	}
};");
                GTGlobal.BrowserRunScript(@"
document.noImg = function(){ 
	document.myImgs = document.getElementsByTagName('img');
	var f = document.lowerBnd;
	for (var i = document.myImgs.length - 1; i > -1; i--)
	{
		var p=document.myImgs[i];
		p.parentNode.removeChild(p); 
	}
	setTimeout(document.noImg, 100);
};");
                //GTGlobal.BrowserRunScript("document.noImg();");
                if (!GTGlobal.BrowserWaitForIdle())
                {
                    return documents;
                }
                //int page = 0;
                while (true)
                {
                    if (cancelled)
                    {
                        return documents;
                    }
                    GTGlobal.BrowserRunScript("document.getElementsByTagName('ytd-browse')[0].scrollIntoView(false);");
                    if (!GTGlobal.BrowserWaitForIdle())
                    {
                        break;
                    }
                    //page++; 
                    //if (pageLimit > -1 && page == pageLimit)
                    //{
                    //    break;
                    //}

                    doc = new HtmlDocument();
                    //WaitForScrollFinished();
                    documents.Add(GTGlobal.BrowserCurrentHTML);
                    Thread.Yield();
                    progress(string.Format(progressString, documents.Count), 0);
                    GTGlobal.BrowserRunScript("document.delItems();");
                    //GTGlobal.BrowserRunScript("document.getElementsByTagName('ytd-browse')[0].scrollIntoView(false);");
                    //break;
                    if (!GTGlobal.BrowserWaitForIdle())
                    {
                        return documents;
                    }
                    if (documents.Count > 1)
                    {
                        if (documents[^1] == documents[^2])
                        {
                            break;
                        }
                    }
                }
            }
            catch (Exception)
            {
                Debugger.Break();
                return documents;
            }
            finally
            {

            }
            return documents;
        }

        internal class VideoId
        {
            public string url { get; set; }
            public TimeSpan UploadedTimeOffset = TimeSpan.MaxValue;
        }

        private static List<string> GetPages(string url, ref bool cancelled, Func<string, double, bool> progress, string progressString, int pageLimit = -1)
        {
            List<string> pages = null;
            Settings.AutoMoveMousePointerToTopLeft = false;
            try
            {
                Settings.AutoMoveMousePointerToTopLeft = false;
                GTGlobal.BrowserGoTo(url);
                Thread.Sleep(1000);
                pages = TubeScroll(ref cancelled, progress, progressString, pageLimit);
                if (cancelled)
                {
                    return new List<string>();
                }
            }
            catch (Exception)
            {
                Debugger.Break();
                return new List<string>();
            }
            return pages;
        }

        internal static List<VideoId> getVideoIds(string url, ref bool cancelled, Func<string, double, bool> progress, string progressString, int pageLimit = -1)
        {
            List<string> pages = GetPages(url, ref cancelled, progress, progressString, -1);


            try
            {
                if (cancelled)
                {
                    return new List<VideoId>();
                }

                Thread.Sleep(500);
                try { GTGlobal.BrowserGoTo(Constants.blankPage); } catch { }
                List<VideoId> linkies = new List<VideoId>();
                foreach (string page in pages)
                {
                    HtmlDocument doc = new HtmlDocument();
                    doc.LoadHtml(page);

                    foreach (HtmlNode link in doc.DocumentNode.SelectNodes("//a[@href]"))
                    {
                        string link2 = HttpUtility.HtmlDecode(link.GetAttributeValue("href", string.Empty));
                        string vid = "";
                        if (GetVideoIdFromUrl(link2, ref vid))
                        {
                            try
                            {
                                VideoId vidid = new VideoId() { url = vid };
                                //grab exactly when it was posted, more recent = higher rez
                                string txt = link.InnerHtml;
                                if (!string.IsNullOrWhiteSpace(txt))
                                {
                                    Match mat = Regex.Match(txt, "(\\d+)\\s(\\w+)\\sago");
                                    Match mat2 = Regex.Match(txt, "just\\snow");
                                    if (mat.Success)
                                    {
                                        string number = mat.Groups[1].Value;
                                        string unit = mat.Groups[2].Value;
                                        vidid.UploadedTimeOffset = ParseFancyTime(number, unit);
                                        linkies.Add(vidid);
                                    }
                                    else if (mat2.Success)
                                    {
                                        vidid.UploadedTimeOffset = TimeSpan.Zero;
                                        linkies.Add(vidid);
                                    }
                                }
                            }
                            catch { }
                        }
                    }
                }
                progress("getting videos", 100);
                return linkies.GroupBy(k => k.url).Select(g => g.First()).ToList();
            }
            catch (Exception ex)
            {
                Console.WriteLine(ex.ToString());
                return new List<VideoId>();
            }
        }
        internal static TimeSpan ParseFancyTime(string number, string unit)
        {
            try
            {
                int r = int.Parse(number);
                switch (unit.ToLower())
                {
                    case "second":
                        return new TimeSpan(0, 0, r);
                    case "seconds":
                        return new TimeSpan(0, 0, r);
                    case "minute":
                        return new TimeSpan(0, r, 0);
                    case "minutes":
                        return new TimeSpan(0, r, 0);
                    case "hour":
                        return new TimeSpan(r, 0, 0);
                    case "hours":
                        return new TimeSpan(r, 0, 0);
                }
            }
            catch { }
            return TimeSpan.MaxValue;
        }
    }
    public class PlaylistVidLookup
    {
        public int Id { get; set; }
        public int VideoId { get; set; }
        public int ListId { get; set; }
        public PlaylistVidLookup() { }
        public PlaylistVidLookup(int Id, int VideoId, int ListId)
        {
            this.Id = Id;
            this.VideoId = VideoId;
            this.ListId = ListId;
        }
    }
    public class YoutubePlaylist : INotifyPropertyChanged
    {
        public override int GetHashCode()
        {
            return Id;
        }
        public override bool Equals(object obj)
        {
            if (obj.GetType() != typeof(YoutubePlaylist))
            {
                return false;
            }

            return Id == ((YoutubePlaylist)obj).Id;
        }
        public int Id { get; set; }
        public string Name { get; set; }
        public string Url { get; set; }
        public int _NumVideos = 0;
        public int NumVideos { get => _NumVideos; set { _NumVideos = value; OnNotifyPropertyChanged(); } }
        public List<string> MetaInfo { get; set; }
        public List<Vid> Videos { get; set; }
        public string UrlThumb { get; set; }
        private string _Status = string.Empty;
        public string Status { get => _Status; set { _Status = value; OnNotifyPropertyChanged(); } }
        public PlaylistType Type { get; set; }
        public bool Grab { get; set; }
        public YoutubePlaylist(int Id, string Name, string Url, int NumVideos, List<string> MetaInfo, string UrlThumb, bool grab)
        {
            Grab = grab;
            this.Id = Id;
            this.Name = Name;
            this.Url = Url;
            this.NumVideos = NumVideos;
            this.MetaInfo = MetaInfo;
            this.UrlThumb = UrlThumb;
        }
        public YoutubePlaylist()
        {
            Id = -1;
            Name = string.Empty;
            Url = string.Empty;
            NumVideos = 0;
            MetaInfo = new List<string>();
            UrlThumb = string.Empty;
            Status = string.Empty;
            Type = PlaylistType.Normal;
        }
        public override string ToString()
        {
            return string.Format("Playlist \"{0}\", Entries: {1}", Name, NumVideos, Status);
        }

        #region Events
        public event PropertyChangedEventHandler PropertyChanged;
        #endregion

        protected void OnNotifyPropertyChanged([CallerMemberName] string memberName = "")
        {
            if (PropertyChanged != null)
            {
                PropertyChanged(this, new PropertyChangedEventArgs(memberName));
            }
        }




    }

    public static class UnixTimestamp
    {
        public static DateTime FromSeconds(int timestamp)
        {
            DateTime dtDateTime = new DateTime(1970, 1, 1, 0, 0, 0, 0);
            return dtDateTime.AddSeconds(timestamp).ToLocalTime();
        }
        public static int FromDateTime(DateTime dateTime)
        {
            return (int)(dateTime.ToUniversalTime().Subtract(new DateTime(1970, 1, 1))).TotalSeconds;
        }
    }

    public class Vid : INotifyPropertyChanged
    {
        public override int GetHashCode()
        {
            return Id;
        }
        public override bool Equals(object obj)
        {
            if (obj.GetType() != typeof(Vid))
            {
                return false;
            }

            return Id == ((Vid)obj).Id;
        }
        public int Id { get; set; }
        public string Url { get; set; }
        public string Title { get; set; }
        public string _FilePath { get; set; }
        public string _FilePathThumb { get; set; }


        public string FilePathSrt => Path.Combine(Path.GetDirectoryName(FilePath), Path.GetFileNameWithoutExtension(FilePath) + ".srt");
        public string FilePathVtt => Path.Combine(Path.GetDirectoryName(FilePath), Path.GetFileNameWithoutExtension(FilePath) + ".vtt");

        public string FilePath
        {
            get
            {
                if (string.IsNullOrWhiteSpace(_FilePath))
                {
                    return _FilePath;
                }

                return Path.Combine(GTGlobal.Instance.GrabFolder, _FilePath);
            }
            set
            {
                if (string.IsNullOrWhiteSpace(value)) { _FilePath = value; return; }
                _FilePath = Path.Combine(new DirectoryInfo(Path.GetDirectoryName(value)).Name, Path.GetFileName(value));
            }
        }
        public string FilePathThumb
        {
            get
            {
                if (string.IsNullOrWhiteSpace(_FilePathThumb))
                {
                    return _FilePathThumb;
                }

                return Path.Combine(GTGlobal.Instance.GrabFolder, _FilePathThumb);
            }
            set
            {
                if (string.IsNullOrWhiteSpace(value)) { _FilePathThumb = value; return; }
                _FilePathThumb = Path.Combine(new DirectoryInfo(Path.GetDirectoryName(value)).Name, Path.GetFileName(value));
            }
        }

        public ImageSource ThumbImage
        {
            get
            {
                if (!string.IsNullOrWhiteSpace(FilePathThumb) && File.Exists(FilePathThumb))
                {
                    return Support.GetPic(FilePathThumb);
                }
                return null;
            }
        }
        public bool _Watched = false;
        public bool Watched { get => _Watched; set { _Watched = value; OnNotifyPropertyChanged(); } }
        public bool Downloaded { get; set; }
        public string Author { get; set; }
        public string Keywords { get; set; }
        public long TimeDownloaded { get; set; }
        public DateTime TimeDownloadedDT
        {
            get
            {
                System.DateTime dtDateTime = new System.DateTime(1970, 1, 1, 0, 0, 0, 0);
                return dtDateTime.AddSeconds(TimeDownloaded).ToLocalTime();
            }
            set => TimeDownloaded = (int)(value.ToUniversalTime().Subtract(new DateTime(1970, 1, 1))).TotalSeconds;
        }
        public float Rating { get; set; }
        public int Uploaded { get; set; }
        public DateTime UploadedDT
        {
            get
            {
                System.DateTime dtDateTime = new System.DateTime(1970, 1, 1, 0, 0, 0, 0);
                return dtDateTime.AddSeconds(Uploaded).ToLocalTime();
            }
            set => Uploaded = (int)(value.ToUniversalTime().Subtract(new DateTime(1970, 1, 1))).TotalSeconds;
        }
        //[Obsolete]
        //public string Playlist { get; set; }
        public int Views { get; set; }
        public int Length { get; set; }
        public TimeSpan LengthTS => new TimeSpan(0, 0, Length);
        public string Description { get; set; }
        public Vid()
        {
            Id = 0;
            //Playlist = string.Empty;
            Url = string.Empty;
            Title = string.Empty;
            FilePath = string.Empty;
            FilePathThumb = string.Empty;
            Watched = false;
            Downloaded = false;
            Author = string.Empty;
            Keywords = string.Empty;
            TimeDownloaded = 0;
            Rating = 0;
            Uploaded = 0;
            Views = 0;
            Length = 0;
            Description = string.Empty;
        }
        public void SetInfo(Video info)
        {
            Author = (string.IsNullOrWhiteSpace(info.Author)) ? "" : info.Author;
            Keywords = (info.Keywords.Count > 0) ? (string.IsNullOrWhiteSpace(info.Keywords.Aggregate((a, b) => a + "," + b)) ? "" : info.Keywords.Aggregate((a, b) => a + "," + b)) : "";
            Rating = (string.IsNullOrWhiteSpace(info.Engagement.AverageRating.ToString())) ? 0 : float.Parse(info.Engagement.AverageRating.ToString());
            Views = (string.IsNullOrWhiteSpace(info.Engagement.ViewCount.ToString())) ? 0 : int.Parse(info.Engagement.ViewCount.ToString());
            Length = (string.IsNullOrWhiteSpace(info.Duration.TotalSeconds.ToString())) ? 0 : int.Parse(info.Duration.TotalSeconds.ToString());
            Title = (string.IsNullOrWhiteSpace(info.Title)) ? "" : info.Title;
        }
        public override string ToString()
        {
            return string.Format("\"{1}\" - \"{2}\" [{0}]", Support.GetVideoIdFromUrl(Url), Author, Title);
        }
        public void SetInfoFromFilename(string filename)
        {
            string fn = Path.GetFileName(filename);
            Match match = Regex.Match(fn, "([^-]*){1}\\s-\\s(.+)\\s\\[(.+)\\]");
            if (match.Success)
            {
                Author = match.Groups[1].Value;
                Title = match.Groups[2].Value;
                Url = Support.GetVideoUrlFromId(match.Groups[3].Value);
            }
        }

        #region Events
        public event PropertyChangedEventHandler PropertyChanged;
        #endregion

        protected void OnNotifyPropertyChanged([CallerMemberName] string memberName = "")
        {
            if (PropertyChanged != null)
            {
                PropertyChanged(this, new PropertyChangedEventArgs(memberName));
            }
        }

        private static readonly string salt = "V3L2oBHsHszVnigZTvKjEc9hY742UXpZIC9";

        public bool Streamed { get; set; }
        private string _ExternalId = null;
        public string ExternalId
        {
            get
            {
                if (Url == null)
                {
                    return null;
                }

                if (_ExternalId != null)
                {
                    return _ExternalId;
                }

                MD5 md5 = MD5.Create();
                byte[] inputBytes = Encoding.ASCII.GetBytes(Url + salt);
                byte[] hash = md5.ComputeHash(inputBytes);
                StringBuilder sb = new StringBuilder();
                for (int i = 0; i < hash.Length; i++)
                {
                    sb.Append(hash[i].ToString("X2"));
                }

                string t = sb.ToString();
                _ExternalId = t;
                return t;
            }
        }

        public string FilePathByBitrate(Bitrate bitrate)
        {
            switch (bitrate)
            {
                case Bitrate.High:
                    return FilePath;
                case Bitrate.Low:
                    return Path.GetDirectoryName(FilePath) + "\\" + Path.GetFileNameWithoutExtension(FilePath) + ".low.mp4";
                    //case Bitrate.SoundOnly:
                    //    return Path.GetDirectoryName(FilePath) + Path.GetFileNameWithoutExtension(FilePath) + ".aac";
            }
            return string.Empty;
        }

        public void EnsureQuality(Bitrate bitrate)
        {
            if (!File.Exists(FilePath))
            {
                return;
            }

            string fp = FilePathByBitrate(bitrate);
            string fileLock = fp + ".lock";
            DateTime st = DateTime.Now;

            if (bitrate == Bitrate.Low)
            {
                lock (lockLow)
                {
                    if (!File.Exists(fp))
                    {
                        Support.vidTranscodeLow(FilePath, fp, (t, g) => { return true; });
                        File.SetCreationTime(fp, UploadedDT);
                        File.SetLastWriteTime(fp, UploadedDT);
                        File.SetLastAccessTime(fp, DateTime.Now);
                    }
                }
            }


        }
        public object lockLow = new object();
        //public object lockSoundOnly = new object();

    }
    public enum Bitrate
    {
        High,
        Low,
        //SoundOnly
    }
}
