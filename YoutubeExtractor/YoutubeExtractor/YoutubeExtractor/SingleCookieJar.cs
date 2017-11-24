using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Text;

namespace YoutubeExtractor
{
    public sealed class SingleCookieJar
    {
        static readonly SingleCookieJar instance = new SingleCookieJar();

        // Explicit static constructor to tell C# compiler
        // not to mark type as beforefieldinit
        static SingleCookieJar()
        {
        }

        SingleCookieJar()
        {
        }

        public static SingleCookieJar Instance
        {
            get
            {
                return instance;
            }
        }
        public string CookieString = null;
        public void GiveCookies(WebHeaderCollection col)
        {
            //string[] arrCookie;
            string[] allcookies = CookieString.Split(';');
            for (int i = 0; i < allcookies.Length; i++)
            {
                //arrCookie = allcookies[i].Split('=');
                //var g = allcookies[i].IndexOf('=');
                //var key = allcookies[i].Substring(0, g);
                //var value = allcookies[i].Substring(g + 1, allcookies[i].Length - g - 1);

                col.Add(HttpRequestHeader.Cookie, allcookies[i]); 

                //Cookie TCookie = new Cookie();
                //TCookie.Name = arrCookie[0].Trim().ToString();
                //TCookie.Value = arrCookie[1].Trim().ToString();
                //TCookie.Domain = Domain;
                //Cc.Add(TCookie);
            }
        }
        public CookieContainer CookieJar = null;
    }
}
