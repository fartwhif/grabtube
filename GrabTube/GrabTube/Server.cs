using HttpMachine;
using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web;

namespace GrabTube
{
    internal class Server : IDisposable
    {
        public void Dispose()
        {
            server.ContinueListen = false;
            server.server.Stop();
        }
        public string FilePath = string.Empty;
        SocketServer server = null;
        public bool Playing = true;
        private class ClientUpdate
        {
            public bool Playing { get; set; }
        }
        private ClientUpdate ParseUpdate(string queryStr)
        {
            var cu = new ClientUpdate();
            NameValueCollection data = HttpUtility.ParseQueryString(queryStr);
            foreach (String s in data.AllKeys)
            {
                if (s == "playing")
                    Playing = (data[s] == "true");
            }
            return cu;
        }
        public class Availability
        {
            public bool MoreAvailable { get; set; }
            public bool Reset { get; set; }
        }
        public bool Reset = false;
        public void Listen(Func<bool> nextAvailableGetter, Action donePlaying)
        {
            //string fp = "E:\\from youtube\\Watch later\\Wretched - CRAZY AL PRESENTS_ CRAZY AL_S CHRISTMAS DEALS [IpMhunIqEe8].mp4";
            server = new SocketServer();
            //server.onLogMessage += (what) => { Console.WriteLine(what); };
            server.RequestHandler = (req) =>
            {
                try
                {
                    switch (req.Path)
                    {
                        case "/":
                            serveFile(Constants.FileServer.Files.StreamingPage, req.NetworkStream);
                            break;
                        case "/update":
                            ParseUpdate(req.QueryString);
                            var avail = new Availability() { MoreAvailable = nextAvailableGetter() };
                            if (Reset)
                            {
                                Reset = false;
                                avail.Reset = true;
                            }
                            serveContent(JsonConvert.SerializeObject(avail), req.NetworkStream);
                            break;
                        case "/jquery.min.js":
                            serveFile(Constants.FileServer.Files.Jquery, req.NetworkStream);
                            break;
                        case "/app.js":
                            serveFile(Constants.FileServer.Files.AppJs, req.NetworkStream);
                            break;
                        case "/stream.mp4":
                            if (!File.Exists(FilePath))
                            {
                                var byaResp4 = Encoding.UTF8.GetBytes(@"HTTP/1.1 500 Server Error

");
                                req.NetworkStream.Write(byaResp4, 0, byaResp4.Length);
                                break;
                            }
                            using (var fs = File.Open(FilePath, FileMode.Open, FileAccess.Read, FileShare.Read))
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
                    if (req.Client.Connected)
                        req.NetworkStream.Dispose();
                }
                catch (Exception ex)
                {
                    if (req.Client.Connected)
                        try { req.NetworkStream.Close(); }
                        catch { }
                    //Console.WriteLine(ex.Message);
                }
            };
            server.Listen();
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
        class SocketServer
        {
            public Action<HttpRequest> RequestHandler = null;
            public delegate void logDelegate(string what);
            public event logDelegate onLogMessage;
            private void log(string what)
            {
                if (onLogMessage != null)
                    onLogMessage(what);
            }
            public bool ContinueListen = true;
            public TcpListener server = null;
            public void Listen()
            {

                try
                {
                    server = new TcpListener(IPAddress.Parse("0.0.0.0"), 80);
                    server.Start();

                }
                catch (Exception ex)
                {
                    log(ex.Message);
                    return;
                }
                new Thread((r) =>
                {
                    try
                    {
                        TcpListener srvr = (TcpListener)r;
                        while (ContinueListen)
                        {
                            DoBeginAcceptTcpClient(server);
                        }
                    }
                    catch (Exception ex)
                    {
                        log(ex.Message);
                    }
                }).Start(server);
            }
            // Thread signal.
            public ManualResetEvent tcpClientConnected = new ManualResetEvent(false);
            // Accept one client connection asynchronously.
            public void DoBeginAcceptTcpClient(TcpListener listener)
            {
                try
                {
                    // Set the event to nonsignaled state.
                    tcpClientConnected.Reset();
                    // Start to listen for connections from a client.
                    //Console.WriteLine("Waiting for a connection...");
                    // Accept the connection. 
                    // BeginAcceptSocket() creates the accepted socket.
                    listener.BeginAcceptTcpClient(
                        new AsyncCallback(DoAcceptTcpClientCallback),
                        listener);
                    // Wait until a connection is made and processed before 
                    // continuing.
                    tcpClientConnected.WaitOne();
                }
                catch (Exception ex)
                {
                    log(ex.Message);
                }
            }
            // Process the client connection.
            public void DoAcceptTcpClientCallback(IAsyncResult ar)
            {
                // Get the listener that handles the client request.
                TcpListener listener = (TcpListener)ar.AsyncState;
                // End the operation and display the received data on 
                // the console.
                TcpClient client = listener.EndAcceptTcpClient(ar);
                new Thread((r) =>
                {
                    try
                    {
                        parlay((TcpClient)r);
                    }
                    catch (Exception ex)
                    {
                        if (client.Connected)
                            try { client.Close(); }
                            catch { }
                        log(ex.Message);
                    }
                }).Start(client);
                // Process the connection here. (Add the client to a
                // server table, read data, etc.)
                //Console.WriteLine("Client connected completed");
                // Signal the calling thread to continue.
                tcpClientConnected.Set();
            }
            private void parlay(TcpClient clnt)
            {
                using (var clientStream = clnt.GetStream())
                {
                    string strBuffer = string.Empty;
                    List<byte> buffer = new List<byte>();
                    byte[] q = new byte[8192];
                    MyHttpParser parserDele = new MyHttpParser((req) =>
                    {
                        if (RequestHandler != null)
                        {
                            req.NetworkStream = clientStream;
                            req.Client = clnt;
                            RequestHandler(req);
                        }
                    });
                    HttpMachine.HttpParser parser = new HttpMachine.HttpParser(parserDele);
                    while (clnt.Connected)
                    {
                        while (clnt.Connected && clientStream.DataAvailable)
                        {
                            int p = clientStream.Read(q, 0, 8192);
                            parser.Execute(new ArraySegment<byte>(q.Take(p).ToArray()));
                        }
                        Thread.Sleep(100);
                    }
                }
            }
            public class HttpRequest
            {
                public Dictionary<string, string> Headers = new Dictionary<string, string>();
                public string CurrentHeader = string.Empty;
                public string Method = string.Empty;
                public string Uri = string.Empty;
                public string QueryString = string.Empty;
                public string Path = string.Empty;
                public List<string> Fragments = new List<string>();
                public NetworkStream NetworkStream = null;
                public TcpClient Client = null;
            }
            public class MyHttpParser : IHttpRequestParserDelegate
            {
                public MyHttpParser(Action<HttpRequest> RequestHandler)
                    : base()
                {
                    this.RequestHandler = RequestHandler;
                }
                Action<HttpRequest> RequestHandler = null;
                HttpRequest request = new HttpRequest();
                public void OnBody(HttpParser parser, ArraySegment<byte> data)
                {
                }
                public void OnHeaderName(HttpParser parser, string name)
                {
                    if (!string.IsNullOrWhiteSpace(name))
                    {
                        request.Method = name;
                        request.Headers[name] = string.Empty;
                    }
                }
                public void OnHeadersEnd(HttpParser parser)
                {
                }
                public void OnHeaderValue(HttpParser parser, string value)
                {
                    if (!string.IsNullOrWhiteSpace(request.Method) && request.Headers.ContainsKey(request.Method))
                        request.Headers[request.Method] = value;
                }
                public void OnMessageBegin(HttpParser parser)
                {
                }
                public void OnMessageEnd(HttpParser parser)
                {
                    if (RequestHandler != null)
                        RequestHandler(this.request);
                }
                public void OnFragment(HttpParser parser, string fragment)
                {
                    request.Fragments.Add(fragment);
                }
                public void OnMethod(HttpParser parser, string method)
                {
                    request.Method = method;
                }
                public void OnPath(HttpParser parser, string path)
                {
                    request.Path = path;
                }
                public void OnQueryString(HttpParser parser, string queryString)
                {
                    request.QueryString = queryString;
                }
                public void OnRequestUri(HttpParser parser, string requestUri)
                {
                    request.Uri = requestUri;
                }
            }
        }
    }
}
