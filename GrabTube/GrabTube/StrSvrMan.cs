using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.IO;
using System.Net.Sockets;
using System.Text;
using System.Web;
using System.Linq;
using Newtonsoft.Json;

namespace GrabTube
{
    internal class StrSvrMan
    {

        public YoutubePlaylist pl = null;
        private List<string> WatchedExternalIds = new List<string>();
        public void HandleRequest(Server.SocketServer.HttpRequest req)
        {
            switch (req.Path)
            {
                case "/":
                    serveFile(Constants.FileServer.Files.StreamingPage, req.NetworkStream);
                    break;
                case "/update":
                    var avail = new Availability();
                    var clientUpd = ParseUpdate(req.QueryString);
                    var curVid = pl.Videos.Where(k => !k.Streamed && k.ExternalId == clientUpd.ExternalId).FirstOrDefault();
                    if (curVid != null)
                        curVid.Streamed = true;
                    curVid = pl.Videos.Where(k => k.ExternalId == clientUpd.ExternalId).FirstOrDefault();
                    if (curVid != null)
                    {
                        if (!WatchedExternalIds.Contains(clientUpd.ExternalId))
                            WatchedExternalIds.Add(clientUpd.ExternalId);
                        avail.CurrentlyPlayingAuthor = curVid.Author;
                        avail.CurrentlyPlayingName = curVid.Title;
                        avail.CurrentlyPlayingDesc = curVid.Description;
                    }
                    avail.Choices = pl.Videos.Where(k => !WatchedExternalIds.Contains(k.ExternalId))
                         //.OrderByDescending(k => k.Uploaded)
                         .Take(5)
                         .Select(a => a.ExternalId).ToList();
                    serveContent(JsonConvert.SerializeObject(avail), req.NetworkStream);
                    break;
                case "/style.css":
                    serveFile(Constants.FileServer.Files.style, req.NetworkStream);
                    break;
                case "/jquery.min.js":
                    serveFile(Constants.FileServer.Files.Jquery, req.NetworkStream);
                    break;
                case "/app.js":
                    serveFile(Constants.FileServer.Files.AppJs, req.NetworkStream);
                    break;
                case "/stream.mp4":
                    var sr = ParseStreamRequest(req.QueryString);
                    var reqVid = pl.Videos.Where(k => k.ExternalId == sr.ExternalId).FirstOrDefault();
                    if (reqVid == null || !File.Exists(reqVid.FilePath))
                    {
                        var byaResp4 = Encoding.UTF8.GetBytes(@"HTTP/1.1 500 Server Error

");
                        req.NetworkStream.Write(byaResp4, 0, byaResp4.Length);
                        break;
                    }
                    using (var fs = File.Open(reqVid.FilePath, FileMode.Open, FileAccess.Read, FileShare.Read))
                    {
                        var byaResp2 = Encoding.UTF8.GetBytes(@"HTTP/1.1 200 OK
Content-Type: video/mp4
Content-Length: " + fs.Length.ToString() + @"

");
                        req.NetworkStream.Write(byaResp2, 0, byaResp2.Length);
                        while (fs.Position < fs.Length && req.Client.Connected)
                        {
                            byte[] buf = new byte[8192];
                            int a = fs.Read(buf, 0, 8192);
                            if (a > 0)
                            {
                                req.NetworkStream.Write(buf, 0, a);
                            }
                        }
                    }
                    break;
                default:
                    var byaResp3 = Encoding.UTF8.GetBytes(@"HTTP/1.1 404 Not Found

");
                    req.NetworkStream.Write(byaResp3, 0, byaResp3.Length);
                    break;
            }
        }
        private Dictionary<string, string> ParseQueryString(string queryStr)
        {
            return queryStr.Split('&')
                .Where(i => i.Contains("="))
                .Select(i => i.Trim().Split('='))
                .ToDictionary(i => i.First(), i => i.Last());
        }
        private StreamRequest ParseStreamRequest(string queryStr)
        {
            var x = ParseQueryString(queryStr);
            var cu = new StreamRequest();
            if (x.ContainsKey("vid"))
                cu.ExternalId = x["vid"];
            return cu;
        }
        private ClientUpdate ParseUpdate(string queryStr)
        {
            var x = ParseQueryString(queryStr);
            var cu = new ClientUpdate();
            if (x.ContainsKey("playing"))
                cu.Playing = x["playing"] == "true";
            if (x.ContainsKey("vid"))
                cu.ExternalId = x["vid"];
            return cu;
        }
        private class StreamRequest
        {
            public string ExternalId { get; set; }
        }
        private class ClientUpdate
        {
            public bool Playing { get; set; }
            public string ExternalId { get; set; }
        }
        public class Availability
        {
            public List<string> Choices = new List<string>();
            public string CurrentlyPlayingAuthor { get; set; }
            public string CurrentlyPlayingName { get; set; }
            public string CurrentlyPlayingDesc { get; set; }
        }
        private static Random rand = new Random();
        private static ConcurrentDictionary<string, StrSvrMan> Sessions = new ConcurrentDictionary<string, StrSvrMan>();
        public readonly string Name = string.Empty;
        public StrSvrMan(string Name)
        {
            this.Name = Name;
        }
        public static StrSvrMan GetSession(string sessionName)
        {
            if (Sessions.ContainsKey(sessionName))
                return Sessions[sessionName];
            return null;
        }
        private static readonly string sessionNameChars = "abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789";
        public static StrSvrMan GetSession()
        {
            string x = string.Empty;
            lock (rand)
            {
                for (int i = 0; i < 25; i++)
                    x += sessionNameChars[rand.Next(0, sessionNameChars.Length)];
            }
            if (Sessions.ContainsKey(x)) throw new Exception("randomness error");
            var newSess = new StrSvrMan(x);
            Sessions.AddOrUpdate(x, newSess, (a, b) => b);
            return newSess;
        }
        private static void serveContent(string content, NetworkStream ns, string contentType = "application/json")
        {
            var byaContent = Encoding.UTF8.GetBytes(content);
            var byaResp = Encoding.UTF8.GetBytes(@"HTTP/1.1 200 OK
Content-Type: " + contentType + @"
Content-Length: " + byaContent.Length + @"

" + content);
            ns.Write(byaResp, 0, byaResp.Length);
        }
        private static void serveFile(Constants.FileServer.Files whichFile, NetworkStream ns)
        {
            var byaResp = Encoding.UTF8.GetBytes(@"HTTP/1.1 200 OK
Content-Type: text/html
Content-Length: " + Constants.FileServer.GetFileBytes(whichFile).Length + @"

" + Constants.FileServer.GetFileString(whichFile));
            ns.Write(byaResp, 0, byaResp.Length);
        }
    }
}
