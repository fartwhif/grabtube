using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Text.RegularExpressions;
using Newtonsoft.Json.Linq;
using System.Diagnostics;
using System.Xml;
using HtmlAgilityPack;
using System.Text;
using System.Threading.Tasks;
using System.Globalization;
using YoutubeExplode;

namespace YoutubeExtractor
{
    /// <summary>
    /// Provides a method to get the download link of a YouTube video.
    /// </summary>
    public static class DownloadUrlResolver
    {
        private const string RateBypassFlag = "ratebypass";
        private const string SignatureQuery = "signature";

        /// <summary>
        /// Decrypts the signature in the <see cref="VideoInfo.DownloadUrl" /> property and sets it
        /// to the decrypted URL. Use this method, if you have decryptSignature in the <see
        /// cref="GetDownloadUrls" /> method set to false.
        /// </summary>
        /// <param name="videoInfo">The video info which's downlaod URL should be decrypted.</param>
        /// <exception cref="YoutubeParseException">
        /// There was an error while deciphering the signature.
        /// </exception>
        public static void DecryptDownloadUrl(VideoInfo videoInfo)
        {
            IDictionary<string, string> queries = HttpHelper.ParseQueryString(videoInfo.DownloadUrl);

            if (queries.ContainsKey(SignatureQuery))
            {
                string encryptedSignature = queries[SignatureQuery];

                string decrypted;

                if (string.IsNullOrEmpty(encryptedSignature))
                {
                    var exx = new Exception("got a blank signature from: " + videoInfo.DownloadUrl);
                    YTEGlobal.Instance.FireDownloadException(exx);
                    throw exx;
                }

                try
                {
                    decrypted = GetDecipheredSignature2(videoInfo.HtmlPlayerVersion, encryptedSignature);
                }

                catch (Exception ex)
                {
                    throw new YoutubeParseException("Could not decipher signature", ex);
                }

                videoInfo.DownloadUrl = HttpHelper.ReplaceQueryStringParameter(videoInfo.DownloadUrl, SignatureQuery, decrypted);
                videoInfo.RequiresDecryption = false;
            }
        }

        public static string GetVideoIdFromUrl(string videoUrl)
        {
            var vidid = "";
            if (GetVideoIdFromUrl(videoUrl, ref vidid))
                return vidid;
            else return null;
        }
        public static bool GetVideoIdFromUrl(string videoUrl, ref string VideoId)
        {
            VideoId = null;
            var link2 = videoUrl.Trim();
            //if (link2.Contains("/watch?"))
            //{
            var match = Regex.Match(link2, "\\/watch\\?v=([a-zA-Z0-9\\-_]+)");
            if (match.Success)
            { VideoId = match.Groups[1].Value; return true; }
            else
            {
                var match2 = Regex.Match(link2, "v=([a-zA-Z0-9\\-_]+)");
                if (match2.Success)
                { VideoId = match2.Groups[1].Value; return true; }
                else
                {
                    var match3 = Regex.Match(link2, "/([a-zA-Z0-9-_]+)$");
                    if (match3.Success)
                    { VideoId = match3.Groups[1].Value; return true; }
                    else return false;
                }
            }
            //}
            return false;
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

        /// <summary>
        /// Gets a list of <see cref="VideoInfo" />s for the specified URL.
        /// </summary>
        /// <param name="videoUrl">The URL of the YouTube video.</param>
        /// <param name="decryptSignature">
        /// A value indicating whether the video signatures should be decrypted or not. Decrypting
        /// consists of a HTTP request for each <see cref="VideoInfo" />, so you may want to set
        /// this to false and call <see cref="DecryptDownloadUrl" /> on your selected <see
        /// cref="VideoInfo" /> later.
        /// </param>
        /// <returns>A list of <see cref="VideoInfo" />s that can be used to download the video.</returns>
        /// <exception cref="ArgumentNullException">
        /// The <paramref name="videoUrl" /> parameter is <c>null</c>.
        /// </exception>
        /// <exception cref="ArgumentException">
        /// The <paramref name="videoUrl" /> parameter is not a valid YouTube URL.
        /// </exception>
        /// <exception cref="VideoNotAvailableException">The video is not available.</exception>
        /// <exception cref="WebException">
        /// An error occurred while downloading the YouTube page html.
        /// </exception>
        /// <exception cref="YoutubeParseException">The Youtube page could not be parsed.</exception>
        public static IEnumerable<VideoInfo> GetDownloadUrls(string videoUrl, bool decryptSignature = true)
        {
            if (videoUrl == null)
                throw new ArgumentNullException("videoUrl");

            bool isYoutubeUrl = TryNormalizeYoutubeUrl(videoUrl, out videoUrl);

            if (!isYoutubeUrl)
            {
                throw new ArgumentException("URL is not a valid youtube URL!");
            }

            try
            {
                YoutubeClient ytc = YTEGlobal.ExplodeClient;
                string videoId = GetVideoIdFromUrl(videoUrl);
                try
                {


                    YoutubeExplode.Models.Video Video = ytc.GetVideoAsync(videoId).Result;
                    YoutubeExplode.Models.Channel Channel = null;
                    //try { Channel = ytc.GetVideoAuthorChannelAsync(videoId).Result; } catch { }
                    YoutubeExplode.Models.MediaStreams.MediaStreamInfoSet MediaStreamInfos = ytc.GetVideoMediaStreamInfosAsync(videoId).Result;
                    IReadOnlyList<YoutubeExplode.Models.ClosedCaptions.ClosedCaptionTrackInfo> ClosedCaptionTrackInfos = null;
                    try { ClosedCaptionTrackInfos = ytc.GetVideoClosedCaptionTrackInfosAsync(videoId).Result; } catch { }


                    List<VideoInfo> infoz = new List<VideoInfo>();

                    for (int i = 0; i < MediaStreamInfos.Video.Count; i++)
                    {
                        YoutubeExplode.Models.MediaStreams.VideoStreamInfo inf = MediaStreamInfos.Video[i];
                        infoz.Add(VideoInfo.FromExplodeVid(inf));
                    }
                    for (int i = 0; i < MediaStreamInfos.Audio.Count; i++)
                    {
                        YoutubeExplode.Models.MediaStreams.AudioStreamInfo inf = MediaStreamInfos.Audio[i];
                        infoz.Add(VideoInfo.FromExplodeAud(inf));
                    }
                    for (int i = 0; i < MediaStreamInfos.Muxed.Count; i++)
                    {
                        YoutubeExplode.Models.MediaStreams.MuxedStreamInfo inf = MediaStreamInfos.Muxed[i];
                        infoz.Add(VideoInfo.FromExplodeMuxed(inf));
                    }

                    infoz.ForEach(k =>
                    {
                        k.Title = Video.Title;
                        k.Author = Video.Author;
                        k.CoverArt = Video.Thumbnails.MaxResUrl ?? Video.Thumbnails.HighResUrl;
                        k.Keywords = Video.Keywords.DefaultIfEmpty("").Aggregate(( a , b ) => a + "," + b );
                        k.AvgRating = Video.Statistics.AverageRating.ToString();
                        k.Uploaded = UnixTimestamp.FromDateTime(Video.UploadDate.LocalDateTime).ToString();
                        k.Views = Video.Statistics.ViewCount.ToString();
                        k.Likes = Video.Statistics.LikeCount.ToString();
                        k.Dislikes = Video.Statistics.DislikeCount.ToString();
                        k.Length = Video.Duration.TotalSeconds.ToString();
                        k.ExplodeCC = ClosedCaptionTrackInfos;
                        k.ExplodeChannel = Channel;
                        k.ExplodeVideo = Video;
                    });
                    return infoz;
                }
                catch { }

                var json = LoadJson(videoUrl);

                string videoTitle = GetVideoTitle(json);

                string videoAuthor = GetVideoAuthor(json);
                string videoKeywords = GetKeywords(json);
                string videoAvgRating = GetAvgRating(json);
                string videoUploaded = GetUploaded(json);
                string videoViews = GetViews(json);
                string videoLength = GetLength(json);
                string dashManifestUrl = GetDashManifest(json);
                string htmlPlayerVersion = GetHtml5PlayerVersion(json);
                string urlCoverArt = GetVideoURLCoverArt(json);

                IEnumerable<ExtractionInfo> downloadUrls = ExtractDownloadUrls(json);

                List<VideoInfo> infos = GetVideoInfos(downloadUrls).ToList();

                infos.ForEach(k =>
                {
                    k.Title = videoTitle;
                    //k.RequiresDecryption = requiresDecryption;
                    //k.FileSize = fileSize;
                    k.Author = videoAuthor;
                    k.CoverArt = urlCoverArt;
                    k.Keywords = videoKeywords;
                    k.AvgRating = videoAvgRating;
                    k.Uploaded = videoUploaded;
                    k.Views = videoViews;
                    k.Length = videoLength;
                });

         


                // Query dash manifest URL for additional formats
                if (!string.IsNullOrEmpty(dashManifestUrl))
                {
                    string signature = ExtractSignatureFromManifest(dashManifestUrl);
                    if (!string.IsNullOrEmpty(signature))
                    {
                        string decrypt = GetDecipheredSignature(signature, htmlPlayerVersion);
                        dashManifestUrl = dashManifestUrl.Replace(signature, decrypt).Replace("/s/", "/signature/");
                    }
                    ParseDashManifest(dashManifestUrl, infos);
                    infos.ForEach(k =>
                    {
                        k.Title = videoTitle;
                        k.Author = videoAuthor;
                        k.CoverArt = urlCoverArt;
                        k.Keywords = videoKeywords;
                        k.AvgRating = videoAvgRating;
                        k.Uploaded = videoUploaded;
                        k.Views = videoViews;
                        k.Length = videoLength;
                    });
                }

                foreach (VideoInfo info in infos)
                {
                    info.HtmlPlayerVersion = htmlPlayerVersion;

                    if (decryptSignature && info.RequiresDecryption)
                    {
                        DecryptDownloadUrl(info);
                    }
                }

                return infos;
            }

            catch (Exception ex)
            {
                if (ex is WebException || ex is VideoNotAvailableException)
                {
                    throw;
                }

                ThrowYoutubeParseException(ex, videoUrl);
            }

            return null; // Will never happen, but the compiler requires it
        }
        private static void ParseDashManifest(string dashManifestUrl, List<VideoInfo> previousFormats)
        {
            string pageSource = HttpHelper.DownloadString(dashManifestUrl);

            XmlDocument doc = new XmlDocument();
            XmlNamespaceManager docNamespace = new XmlNamespaceManager(doc.NameTable);
            docNamespace.AddNamespace("urn", "urn:mpeg:DASH:schema:MPD:2011");
            docNamespace.AddNamespace("yd", "http://youtube.com/yt/2012/10/10");
            doc.LoadXml(pageSource);
            XmlNodeList ManifestList = doc.SelectNodes("//urn:Representation", docNamespace);
            foreach (XmlElement item in ManifestList)
            {
                int FormatCode = int.Parse(item.GetAttribute("id"));
                XmlNode BaseUrl = item.GetElementsByTagName("BaseURL").Item(0);
                VideoInfo info = GetSingleVideoInfo(FormatCode, BaseUrl.InnerText);
                if (item.HasAttribute("height"))
                    info.Resolution = int.Parse(item.GetAttribute("height"));
                if (item.HasAttribute("frameRate"))
                    info.FrameRate = int.Parse(item.GetAttribute("frameRate"));

                VideoInfo DeleteItem = previousFormats.SingleOrDefault(v => v.FormatCode == FormatCode);
                if (DeleteItem != null)
                    previousFormats.Remove(DeleteItem);
                previousFormats.Add(info);
            }
        }
        public static VideoInfo GetSingleVideoInfo(int formatCode, string queryUrl)
        {
            var Params = HttpHelper.ParseQueryString(queryUrl);

            VideoInfo info = VideoInfo.Defaults.SingleOrDefault(videoInfo => videoInfo.FormatCode == formatCode);

            if (info != null)
            {
                long fileSize = Params.ContainsKey("clen") ? long.Parse(Params["clen"]) : 0;
                info = new VideoInfo(info)
                {
                    DownloadUrl = queryUrl
                };
            }
            else
            {
                info = new VideoInfo(formatCode)
                {
                    DownloadUrl = queryUrl
                };
            }

            return info;
        }
        /// <summary>
        /// Extracts the signature from the DASH Manifest which is located after /s/.
        /// </summary>
        /// <param name="manifestUrl">The DASH Manifest URL to extract from.</param>
        /// <returns>The extracted signature.</returns>
        private static string ExtractSignatureFromManifest(string manifestUrl)
        {
            string[] Params = manifestUrl.Split('/');
            for (int i = 0; i < Params.Length; i++)
            {
                if (Params[i] == "s" && i < Params.Length - 1)
                    return Params[i + 1];
            }
            return string.Empty;
        }
#if PORTABLE

        public static System.Threading.Tasks.Task<IEnumerable<VideoInfo>> GetDownloadUrlsAsync(string videoUrl, bool decryptSignature = true)
        {
            return System.Threading.Tasks.Task.Run(() => GetDownloadUrls(videoUrl, decryptSignature));
        }

#endif

        /// <summary>
        /// Normalizes the given YouTube URL to the format http://youtube.com/watch?v={youtube-id}
        /// and returns whether the normalization was successful or not.
        /// </summary>
        /// <param name="url">The YouTube URL to normalize.</param>
        /// <param name="normalizedUrl">The normalized YouTube URL.</param>
        /// <returns>
        /// <c>true</c>, if the normalization was successful; <c>false</c>, if the URL is invalid.
        /// </returns>
        public static bool TryNormalizeYoutubeUrl(string url, out string normalizedUrl)
        {
            var proto = "http";
            if (url.StartsWith("https")) proto = "https";
            url = url.Trim();

            url = url.Replace("youtu.be/", "youtube.com/watch?v=");
            url = url.Replace("www.youtube", "youtube");
            url = url.Replace("youtube.com/embed/", "youtube.com/watch?v=");

            if (url.Contains("/v/"))
            {
                url = "http://youtube.com" + new Uri(url).AbsolutePath.Replace("/v/", "/watch?v=");
            }

            url = url.Replace("/watch#", "/watch?");

            IDictionary<string, string> query = HttpHelper.ParseQueryString(url);

            string v;

            if (!query.TryGetValue("v", out v))
            {
                normalizedUrl = null;
                return false;
            }

            normalizedUrl = proto + "://youtube.com/watch?v=" + v;

            return true;
        }
        private static IEnumerable<ExtractionInfo> ExtractDownloadUrls(JObject json)
        {
            StreamMapType mapType = StreamMapType.Traditional;
            string strMap = GetStreamMap(json, out mapType);
            List<string> urls = new List<string>();
            if (mapType == StreamMapType.Traditional)
            {
                string[] splitByUrls = strMap.Split(',');
                string[] adaptiveFmtSplitByUrls = GetAdaptiveStreamMap(json).Split(',');
                splitByUrls = splitByUrls.Concat(adaptiveFmtSplitByUrls).ToArray();
                urls.AddRange(splitByUrls);
            }
            else if (mapType == StreamMapType.PlayerResponse)
            {
                JObject streamingDatas = JObject.Parse(strMap);
                List<ExtractionInfo> infos = new List<ExtractionInfo>();

                foreach (KeyValuePair<string, JToken> sd in streamingDatas)
                {
                    if (sd.Key == "adaptiveFormats" || sd.Key == "formats")
                    {
                        foreach (JToken fmt in sd.Value)
                        {
                            string url = fmt["url"].ToString();
                            urls.Add(url);
                            //bool enc = url.Contains("&sig=");
                            //yield return new ExtractionInfo() { RequiresDecryption = enc, Uri = new Uri(url) };
                        }
                    }
                }
            }
            foreach (string s in urls)
            {
                if (string.IsNullOrWhiteSpace(s)) continue;
                IDictionary<string, string> queries = HttpHelper.ParseQueryString(s);
                string url;

                bool requiresDecryption = false;

                if (queries.ContainsKey("url"))
                {
                    if (queries.ContainsKey("s") || queries.ContainsKey("sig"))
                    {
                        requiresDecryption = queries.ContainsKey("s");
                        string signature = queries.ContainsKey("s") ? queries["s"] : queries["sig"];

                        url = string.Format("{0}&{1}={2}", queries["url"], SignatureQuery, signature);

                        string fallbackHost = queries.ContainsKey("fallback_host") ? "&fallback_host=" + queries["fallback_host"] : String.Empty;

                        url += fallbackHost;
                    }
                    else
                    {
                        url = queries["url"];
                    }
                }
                else url = s;

                url = HttpHelper.UrlDecode(url);
                url = HttpHelper.UrlDecode(url);

                IDictionary<string, string> parameters = HttpHelper.ParseQueryString(url);
                if (!parameters.ContainsKey(RateBypassFlag))
                    url += string.Format("&{0}={1}", RateBypassFlag, "yes");

                yield return new ExtractionInfo { RequiresDecryption = requiresDecryption, Uri = new Uri(url) };
            }
           
        }

        private static string GetAdaptiveStreamMap(JObject json)
        {
            JToken streamMap = json["args"]["adaptive_fmts"];

            // bugfix: adaptive_fmts is missing in some videos, use url_encoded_fmt_stream_map instead
            if (streamMap == null)
            {
                streamMap = json["args"]["url_encoded_fmt_stream_map"];
            }

            return streamMap.ToString();
        }

        private static string GetDecipheredSignature2(string htmlPlayerVersion, string signature)
        {
            if (YTEGlobal.PlayerSources.ContainsKey(htmlPlayerVersion))
                return YTEGlobal.PlayerSources[htmlPlayerVersion].Decipher(signature);
            else
            {
                var src = Decipherer2.GetVideoPlayerSource(htmlPlayerVersion);
                YTEGlobal.PlayerSources[htmlPlayerVersion] = src;
                return YTEGlobal.PlayerSources[htmlPlayerVersion].Decipher(signature);
            }
        }




        private static string GetDecipheredSignature(string htmlPlayerVersion, string signature)
        {
            return Decipherer.DecipherWithVersion(signature, htmlPlayerVersion);
        }

        private static string GetHtml5PlayerVersion(JObject json)
        {
            var regex = new Regex(@"player-(.+?).js");
            var regex2 = new Regex(@"player_ias-(.+?).js");

            string js = json["assets"]["js"].ToString();
            if (regex.Match(js).Success)
                return regex.Match(js).Result("$1");
            else if (regex2.Match(js).Success)
                return regex2.Match(js).Result("$1");
            else return string.Empty;
        }
        //private static string GetHtml5PlayerVersion(JObject json)
        //{
        //    var regex = new Regex(@"player-(.+?).js");

        //    string js = json["assets"]["js"].ToString();

        //    return regex.Match(js).Result("$1");
        //}

        internal enum StreamMapType
        {
            Traditional,
            PlayerResponse
        }
        private static JToken GetPlayerResponse(JObject json)
        {
            string strPlayerResponse = json["args"]["player_response"].ToString();

            JObject objPlayerResponse = JObject.Parse(strPlayerResponse);

            return objPlayerResponse;
        }
        private static string GetStreamMap(JObject json, out StreamMapType mapType)
        {
            JToken streamMap = json["args"]["url_encoded_fmt_stream_map"];

            if (streamMap == null)
            {
                JToken playerResp = GetPlayerResponse(json);
                if (playerResp != null)
                {
                    var sd = playerResp["streamingData"];
                    if (sd != null)
                    {
                        mapType = StreamMapType.PlayerResponse;
                        return sd.ToString();
                    }
                }
            }

            string streamMapString = streamMap == null ? null : streamMap.ToString();

            if (streamMapString == null || streamMapString.Contains("been+removed"))
            {
                throw new VideoNotAvailableException("Video is removed or has an age restriction.");
            }
            mapType = StreamMapType.Traditional;
            return streamMapString;
        }

        private static IEnumerable<VideoInfo> GetVideoInfos(IEnumerable<ExtractionInfo> extractionInfos)
        {


            var downLoadInfos = new List<VideoInfo>();

            foreach (ExtractionInfo extractionInfo in extractionInfos)
            {
                string itag = HttpHelper.ParseQueryString(extractionInfo.Uri.Query)["itag"];

                int formatCode = int.Parse(itag);

                VideoInfo info = VideoInfo.Defaults.SingleOrDefault(videoInfo => videoInfo.FormatCode == formatCode);

                if (info != null)
                {
                    info = new VideoInfo(info)
                    {
                        RequiresDecryption = extractionInfo.RequiresDecryption,
                        DownloadUrl = extractionInfo.Uri.ToString()
                    };
                }

                else
                {
                    info = new VideoInfo(formatCode)
                    {
                        RequiresDecryption = extractionInfo.RequiresDecryption,
                        DownloadUrl = extractionInfo.Uri.ToString()
                    };
                }

                downLoadInfos.Add(info);
            }

            return downLoadInfos;
        }

        private static string GetVideoURLCoverArt(JObject json)
        {
            JToken ca = json["args"]["iurlsd"];
            if (ca != null) return ca.ToString();

            JToken ca2 = json["args"]["thumbnail_url"];
            if (ca2 != null) return ca2.ToString();


            JToken newCa = json["args"]["player_response"];
            if (newCa == null) return string.Empty;

            var p = newCa.ToString();
            newCa = JObject.Parse(p);

            ca = newCa["videoDetails"];
            if (ca == null) return string.Empty;

            ca = ca["thumbnail"];
            if (ca == null) return string.Empty;

            ca = ca["thumbnails"];
            if (ca == null) return string.Empty;

            var thumbs = ca.Select(k => new { url = k["url"].ToString(), height = int.Parse(k["height"].ToString()), width = int.Parse(k["width"].ToString()) });

            if (thumbs.Any())
            {
                thumbs = thumbs.OrderByDescending(k => k.width + k.height);
                var url = thumbs.First().url;

                int lastparam = url.LastIndexOf("&");
                if (lastparam < 0) return url;
                return url.Substring(0, lastparam);
            }

            return String.Empty;
        }

        private static string GetKeywords(JObject json)
        {
            JToken ca = json["args"]["keywords"];
            if (ca != null) return ca.ToString();

            JToken newCa = json["args"]["player_response"];
            if (newCa == null) return string.Empty;

            var p = newCa.ToString();
            newCa = JObject.Parse(p);

            ca = newCa["videoDetails"];
            if (ca == null) return string.Empty;

            ca = ca["keywords"];
            if (ca == null) return string.Empty;

            return ca.Select(k=>k.ToString()).Aggregate((a, b) => a + "," + b);
        }
        private static string GetAvgRating(JObject json)
        {
            JToken ca = json["args"]["avg_rating"];
            if (ca != null) return ca.ToString();

            JToken newCa = json["args"]["player_response"];
            if (newCa == null) return string.Empty;

            var p = newCa.ToString();
            newCa = JObject.Parse(p);

            ca = newCa["videoDetails"];
            if (ca == null) return string.Empty;

            ca = ca["averageRating"];
            if (ca == null) return string.Empty;

            return ca.ToString();
        }
        private static string GetUploaded(JObject json)
        {
            JToken ca = json["args"]["timestamp"];
            if (ca != null)
            {
                return ca.ToString();
            }
            JToken playerResp = GetPlayerResponse(json);
            if (playerResp != null)
            {
                JToken mf = playerResp["microformat"];
                if (mf != null)
                {
                    JToken mfr = mf["playerMicroformatRenderer"];
                    if (mfr != null)
                    {
                        string strUploadDate = string.Empty;
                        strUploadDate = mfr["uploadDate"].ToString();
                        if (string.IsNullOrWhiteSpace(strUploadDate))
                        {
                            strUploadDate = mfr["publishDate"].ToString();
                        }

                        if (!string.IsNullOrWhiteSpace(strUploadDate))
                        {
                            DateTime dtUpl = DateTime.MinValue;
                            if (DateTime.TryParseExact(strUploadDate, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.AssumeLocal, out dtUpl))//2020-01-05
                            {
                                int unixTimestamp = (Int32)(dtUpl.ToUniversalTime().Subtract(new DateTime(1970, 1, 1))).TotalSeconds;
                                return unixTimestamp.ToString();
                            }
                        }
                    }
                }
            }
            return string.Empty;
        }

        private static string GetDashManifest(JObject json)
        {
            JToken manifest = json["args"]["dashmpd"];
            if (manifest != null) return manifest.ToString();

            return string.Empty;
        }

        private static JToken GetNewVideoDetails(JObject json)
        {
            JToken g = json["args"];
            if (g == null)
            {
                return null;
            }
            JToken q = g["player_response"];
            if (q == null)
            {
                return null;
            }
            string p = q.ToString();
            q = JObject.Parse(p);
            JToken ca = q["videoDetails"];
            return ca;
        }

        private static string GetViews(JObject json)
        {
            JToken ca = json["args"]["view_count"];
            if (ca != null) return ca.ToString();

             return GetVideoDetail(json, "viewCount");
        }
        private static string GetLength(JObject json)
        {
            JToken ca = json["args"]["length_seconds"];
            if (ca != null) return ca.ToString();

            return GetVideoDetail(json, "lengthSeconds");
        }

        private static string GetVideoDetail(JObject json, string key)
        {
            JToken h = json["args"][key];
            if (h != null) return h.ToString();

            var p = GetNewVideoDetails(json);
            if (p == null) return string.Empty;

            p = p[key];
            if (p == null) return string.Empty;
            return p.ToString();
        }

        private static string GetVideoAuthor(JObject json)
        {
            return GetVideoDetail(json, "author");
        }

        private static string GetVideoTitle(JObject json)
        {
            return GetVideoDetail(json, "title");
        }

        private static bool IsVideoUnavailable(string pageSource, out string why)
        {
            bool unavailable = false;

            if (pageSource.Replace(" ", "").Contains("<divid=\"player-unavailable\"class=\"player-widthplayer-heightplayer-unavailable\">")) unavailable = true;
            //const string unavailableContainer = "<div id=\"player-unavailable\"";
            //if (pageSource.Contains(unavailableContainer)) unavailable = true;

            if (unavailable)
            {
                why = FindOutWhyUnavailable(pageSource);
            }
            else
            {
                why = string.Empty;
            }

            return unavailable;
        }

        private static string FindOutWhyUnavailable(string pageSource)
        {
            string why = string.Empty;
            List<string> whys = new List<string>();
            var doc = new HtmlDocument();
            doc.LoadHtml(pageSource);
            var elems = doc.DocumentNode.SelectNodes("//div[@id='player-unavailable']");
            if (elems != null)
            {
                var descNode = elems.First();
                var message = descNode.SelectSingleNode("//*[@id='unavailable-message']");
                if (message != null && !string.IsNullOrWhiteSpace(message.InnerHtml)) whys.Add(HttpHelper.HtmlDecode(message.InnerHtml).Trim());
                var submessage = descNode.SelectSingleNode("//*[@id='unavailable-submessage']");
                if (submessage != null && !string.IsNullOrWhiteSpace(submessage.InnerHtml))
                {
                    var h = HttpHelper.HtmlDecode(submessage.InnerHtml).Trim();
                    if (h != "Sorry about that.")
                        whys.Add(h);
                }
                why = (whys.Count > 0) ? whys.Aggregate((a, b) => a + "; " + b) : string.Empty;
            }
            return why;
        }

        private static JObject LoadJson(string url)
        {
            string pageSource = HttpHelper.DownloadString(url);

            string json = string.Empty;
            string why = string.Empty;
            if (IsVideoUnavailable(pageSource, out why))
            {
                if (!TryExtractJson(pageSource, out json))
                    throw new VideoNotAvailableException(why);
                else
                {

                }
            }
            else if (!TryExtractJson(pageSource, out json))
                throw new YoutubeParseException($"unable to extract json from youtube video webpage: {url}", null);

            return JObject.Parse(json);
        }

        private static bool TryExtractJson(string pageSource, out string json)
        {
            try
            {
                var dataRegex = new Regex(@"ytplayer\.config\s*=\s*(\{.+?\});", RegexOptions.Multiline);
                json = dataRegex.Match(pageSource).Result("$1");
                return true;
            }
            catch
            {
                json = null;
                return false;
            }
        }
        
        private static void ThrowYoutubeParseException(Exception innerException, string videoUrl)
        {
            throw new YoutubeParseException("Could not parse the Youtube page for URL " + videoUrl + "\n" +
                                            "This may be due to a change of the Youtube page structure.\n" +
                                            "Please report this bug at www.github.com/flagbug/YoutubeExtractor/issues", innerException);
        }

        private class ExtractionInfo
        {
            public bool RequiresDecryption { get; set; }

            public Uri Uri { get; set; }
        }
    }
}