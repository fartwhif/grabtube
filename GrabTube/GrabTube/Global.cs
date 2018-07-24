using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace GrabTube
{
    public sealed class Global
    {
        private static readonly Lazy<Global> lazy =
            new Lazy<Global>(() => new Global());

        public static Global Instance { get { return lazy.Value; } }

        private Global()
        {
            GrabFolder = string.Empty;
        }
        public string GrabFolder { get; set; }
    }
}
