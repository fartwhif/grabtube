using HttpMachine;
using Newtonsoft.Json;
using System;
using System.Collections.Concurrent;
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

        SocketServer server = null;
        YoutubePlaylist pl = null;
        private static Dictionary<string, string> GetCookies(Server.SocketServer.HttpRequest req)
        {
            if (req.Headers.ContainsKey("Cookie"))
            {
                return req.Headers["Cookie"].Split(';')
                    .Where(i => i.Contains("="))
                    .Select(i => i.Trim().Split('='))
                    .ToDictionary(i => i.First(), i => i.Last());
            }
            return new Dictionary<string, string>();
        }
        public void Listen(YoutubePlaylist pl)
        {
            this.pl = pl;
            server = new SocketServer();
            //server.onLogMessage += (what) => { Console.WriteLine(what); };
            server.RequestHandler = (req) =>
            {
                try
                {
                    var cookies = GetCookies(req);
                    if (!cookies.ContainsKey("session") || StrSvrMan.GetSession(cookies["session"]) == null)
                    {
                        var newSess = StrSvrMan.GetSession();
                        newSess.pl = this.pl;
                        var sessset = Encoding.UTF8.GetBytes(@"HTTP/1.1 200 OK
Set-Cookie: session=" + newSess.Name + @";path=/
Location: /

");
                        req.NetworkStream.Write(sessset, 0, sessset.Length);
                    }
                    else
                        StrSvrMan.GetSession(cookies["session"]).HandleRequest(req);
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

        public class SocketServer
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
