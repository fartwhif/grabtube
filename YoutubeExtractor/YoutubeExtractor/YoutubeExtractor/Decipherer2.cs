using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace YoutubeExtractor
{
    /// <summary>
    /// from https://github.com/Tyrrrz/YoutubeExplode
    /// </summary>
    internal class Decipherer2
    {
        public static PlayerSource GetVideoPlayerSource(string htmlPlayerVersion)
        {

            // Original code credit:
            // https://github.com/flagbug/YoutubeExtractor/blob/3106efa1063994fd19c0e967793315f6962b2d3c/YoutubeExtractor/YoutubeExtractor/Decipherer.cs
            // No copyright, MIT license

            // Try to resolve from cache first
            //PlayerSource playerSource = null;//_playerSourceCache.GetOrDefault(sourceUrl);

            string altUrl = string.Format("http://s.ytimg.com/yts/jsbin/player-{0}.js", htmlPlayerVersion);
            string jsUrl = $"https://www.youtube.com/yts/jsbin/player_ias-{htmlPlayerVersion}.js";

            string sourceRaw = string.Empty;
            try
            {
                sourceRaw = HttpHelper.DownloadString(jsUrl);
            }
            catch (System.Net.WebException wex)
            {
                if (wex.Response!= null && wex.Response is System.Net.HttpWebResponse)
                {
                    if (((System.Net.HttpWebResponse)wex.Response).StatusCode == System.Net.HttpStatusCode.NotFound)
                    {
                        try
                        {
                            sourceRaw = HttpHelper.DownloadString(altUrl);
                        }
                        catch
                        {
                            throw;
                        }
                    }
                }
                //if (wex.Status == System.Net.WebExceptionStatus.)
            }
            catch (Exception ex)
            {
                throw;
            }


            // Get player source code
            //var sourceRaw = await _httpClient.GetStringAsync(sourceUrl).ConfigureAwait(false);

            // Find the name of the function that handles deciphering
            var entryPoint = Regex.Match(sourceRaw, @"\""signature"",\s?([a-zA-Z0-9\$]+)\(").Groups[1].Value;

     

            if (string.IsNullOrWhiteSpace(entryPoint))
            {
                // https://github.com/flagbug/YoutubeExtractor/issues/315#issuecomment-419720815
                string functNamePattern = @"(\w+)\s*=\s*function\(\s*(\w+)\s*\)\s*{\s*\2\s*=\s*\2\.split\(\""\""\)\s*;(.+)return\s*\2\.join\(\""\""\)\s*}\s*;";
                var entryPoint2 = Regex.Match(sourceRaw, functNamePattern).Groups[1].Value;
                if (!string.IsNullOrWhiteSpace(entryPoint2))
                    entryPoint = entryPoint2;
            }

            if (string.IsNullOrWhiteSpace(entryPoint))
                throw new Exception("Could not find the entry function for signature deciphering.");

            // Find the body of the function
            var entryPointPattern = @"(?!h\.)" + Regex.Escape(entryPoint) + @"=function\(\w+\)\{(.*?)\}";
            var entryPointBody = Regex.Match(sourceRaw, entryPointPattern, RegexOptions.Singleline).Groups[1].Value;
            if (string.IsNullOrWhiteSpace(entryPointBody))
                throw new Exception("Could not find the signature decipherer function body.");
            var entryPointLines = entryPointBody.Split(new string[] { ";" }, StringSplitOptions.RemoveEmptyEntries).ToArray();

            // Identify cipher functions
            string reverseFuncName = null;
            string sliceFuncName = null;
            string charSwapFuncName = null;
            var operations = new List<ICipherOperation>();

            // Analyze the function body to determine the names of cipher functions
            foreach (var line in entryPointLines)
            {
                // Break when all functions are found
                if (!string.IsNullOrWhiteSpace(reverseFuncName) && !string.IsNullOrWhiteSpace(sliceFuncName) && !string.IsNullOrWhiteSpace(charSwapFuncName))
                    break;

                // Get the function called on this line
                var calledFuncName = Regex.Match(line, @"\w+\.(\w+)\(").Groups[1].Value;
                if (string.IsNullOrWhiteSpace(calledFuncName))
                    continue;

                // Find cipher function names
                if (Regex.IsMatch(sourceRaw, $@"{Regex.Escape(calledFuncName)}:\bfunction\b\(\w+\)"))
                {
                    reverseFuncName = calledFuncName;
                }
                else if (Regex.IsMatch(sourceRaw,
                    $@"{Regex.Escape(calledFuncName)}:\bfunction\b\([a],b\).(\breturn\b)?.?\w+\."))
                {
                    sliceFuncName = calledFuncName;
                }
                else if (Regex.IsMatch(sourceRaw,
                    $@"{Regex.Escape(calledFuncName)}:\bfunction\b\(\w+\,\w\).\bvar\b.\bc=a\b"))
                {
                    charSwapFuncName = calledFuncName;
                }
            }

            // Analyze the function body again to determine the operation set and order
            foreach (var line in entryPointLines)
            {
                // Get the function called on this line
                var calledFuncName = Regex.Match(line, @"\w+\.(\w+)\(").Groups[1].Value;
                if (string.IsNullOrWhiteSpace(calledFuncName))
                    continue;

                // Swap operation
                if (calledFuncName == charSwapFuncName)
                {
                    var index = int.Parse(Regex.Match(line, @"\(\w+,(\d+)\)").Groups[1].Value);
                    operations.Add(new SwapCipherOperation(index));
                }
                // Slice operation
                else if (calledFuncName == sliceFuncName)
                {
                    var index = int.Parse(Regex.Match(line, @"\(\w+,(\d+)\)").Groups[1].Value);
                    operations.Add(new SliceCipherOperation(index));
                }
                // Reverse operation
                else if (calledFuncName == reverseFuncName)
                {
                    operations.Add(new ReverseCipherOperation());
                }
            }

            return new PlayerSource(operations);
        }
        internal class ReverseCipherOperation : ICipherOperation
        {
            public string Decipher(string input)
            {

                var sb = new StringBuilder(input.Length);

                for (var i = input.Length - 1; i >= 0; i--)
                    sb.Append(input[i]);

                return sb.ToString();
            }
        }
        internal class SwapCipherOperation : ICipherOperation
        {
            private readonly int _index;

            public SwapCipherOperation(int index)
            {
                _index = index;
            }

            public string Decipher(string input)
            {
                var sb = new StringBuilder(input)
                {
                    [0] = input[_index],
                    [_index] = input[0]
                };
                return sb.ToString();
            }
        }
        internal class SliceCipherOperation : ICipherOperation
        {
            private readonly int _index;

            public SliceCipherOperation(int index)
            {
                _index = index;
            }

            public string Decipher(string input)
            {
                return input.Substring(_index);
            }
        }
        internal interface ICipherOperation
        {
            string Decipher(string input);
        }
        internal class PlayerSource
        {
            public IReadOnlyList<ICipherOperation> CipherOperations { get; }

            public PlayerSource(IReadOnlyList<ICipherOperation> cipherOperations)
            {
                CipherOperations = cipherOperations;
            }

            public string Decipher(string input)
            {
                foreach (var operation in CipherOperations)
                    input = operation.Decipher(input);
                return input;
            }
        }
    }
}
