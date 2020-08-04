namespace GrabTube
{
    //   public class VideoInfo
    //   {
    //       public static VideoInfo FromExplodeMuxed(MuxedStreamInfo inf)
    //       {
    //           VideoInfo vi = new VideoInfo();
    //           vi.ExplodeMuxObj = inf;
    //           switch (inf.AudioEncoding)
    //           {
    //               case YoutubeExplode.Videos.Streams.Models.MediaStreams.AudioEncoding.Aac:
    //                   vi.AudioType = AudioType.Aac;
    //                   break;
    //               case YoutubeExplode.Models.MediaStreams.AudioEncoding.Opus:
    //                   vi.AudioType = AudioType.Opus;
    //                   break;
    //               case YoutubeExplode.Models.MediaStreams.AudioEncoding.Vorbis:
    //                   vi.AudioType = AudioType.Vorbis;
    //                   break;
    //           }
    //           switch (inf.VideoEncoding)
    //           {
    //               case YoutubeExplode.Models.MediaStreams.VideoEncoding.Av1:
    //                   vi.VideoType = VideoType.Av1;
    //                   break;
    //               case YoutubeExplode.Models.MediaStreams.VideoEncoding.H264:
    //                   vi.VideoType = VideoType.H264;
    //                   break;
    //               case YoutubeExplode.Models.MediaStreams.VideoEncoding.Mp4V:
    //                   vi.VideoType = VideoType.Mp4;
    //                   break;
    //               case YoutubeExplode.Models.MediaStreams.VideoEncoding.Vp8:
    //                   vi.VideoType = VideoType.Vp8;
    //                   break;
    //               case YoutubeExplode.Models.MediaStreams.VideoEncoding.Vp9:
    //                   vi.VideoType = VideoType.Vp9;
    //                   break;
    //           }
    //           var match = Regex.Match(inf.VideoQualityLabel, "(\\d+)");
    //           if (match.Success)
    //           {
    //               vi.Resolution = int.Parse(match.Groups[1].Value);
    //           }
    //           vi.FileSize = inf.Size;
    //           vi.DownloadUrl = inf.Url;
    //           return vi;
    //       }
    //       public static VideoInfo FromExplodeAud(IAudioStreamInfo inf)
    //       {
    //           VideoInfo vi = new VideoInfo();
    //           vi.ExplodeAudObj = inf;
    //           switch (inf.AudioEncoding)
    //           {
    //               case YoutubeExplode.Models.MediaStreams.AudioEncoding.Aac:
    //                   vi.AudioType = AudioType.Aac;
    //                   break;
    //               case YoutubeExplode.Models.MediaStreams.AudioEncoding.Opus:
    //                   vi.AudioType = AudioType.Opus;
    //                   break;
    //               case YoutubeExplode.Models.MediaStreams.AudioEncoding.Vorbis:
    //                   vi.AudioType = AudioType.Vorbis;
    //                   break;
    //           }
    //           vi.AudioBitrate = (int)inf.Bitrate;
    //           vi.FileSize = inf.Size;
    //           vi.DownloadUrl = inf.Url;
    //           return vi;
    //       }
    //       public static VideoInfo FromExplodeVid(IVideoStreamInfo inf)
    //       {
    //           VideoInfo vi = new VideoInfo();
    //           vi.ExplodeVidObj = inf;

    //           switch (inf.VideoCodec)
    //           {
    //               case "YoutubeExplode.Models.MediaStreams.VideoEncoding.Av1":
    //                   vi.VideoType = VideoType.Av1;
    //                   break;
    //               case YoutubeExplode.Models.MediaStreams.VideoEncoding.H264:
    //                   vi.VideoType = VideoType.H264;
    //                   break;
    //               case YoutubeExplode.Models.MediaStreams.VideoEncoding.Mp4V:
    //                   vi.VideoType = VideoType.Mp4;
    //                   break;
    //               case YoutubeExplode.Models.MediaStreams.VideoEncoding.Vp8:
    //                   vi.VideoType = VideoType.Vp8;
    //                   break;
    //               case YoutubeExplode.Models.MediaStreams.VideoEncoding.Vp9:
    //                   vi.VideoType = VideoType.Vp9;
    //                   break;
    //           }
    //           vi.FrameRate = inf.Framerate;
    //           var match = Regex.Match(inf.VideoQualityLabel, "(\\d+)");
    //           if (match.Success)
    //           {
    //               vi.Resolution = int.Parse(match.Groups[1].Value);
    //           }
    //           vi.FileSize = inf.Size;
    //           vi.DownloadUrl = inf.Url;
    //           return vi;
    //       }
    //       public YoutubeExplode.Models.Video ExplodeVideo { get; set; }
    //       public YoutubeExplode.Models.Channel ExplodeChannel { get; set; }
    //       public IReadOnlyList<YoutubeExplode.Models.ClosedCaptions.ClosedCaptionTrackInfo> ExplodeCC { get; set; }
    //       public YoutubeExplode.Models.MediaStreams.MuxedStreamInfo ExplodeMuxObj { get; set; }
    //       public YoutubeExplode.Models.MediaStreams.AudioStreamInfo ExplodeAudObj { get; set; }
    //       public YoutubeExplode.Models.MediaStreams.VideoStreamInfo ExplodeVidObj { get; set; }

    //       public VideoInfo() { }
    //       internal static IEnumerable<VideoInfo> Defaults = new List<VideoInfo>
    //       {
    ///* Non-adaptive */
    //           new VideoInfo(5, videoType.Flash, 240, false, AudioType.Mp3, 64, AdaptiveType.None),
    //           new VideoInfo(6, VideoType.Flash, 270, false, AudioType.Mp3, 64, AdaptiveType.None),
    //           new VideoInfo(13, VideoType.Mobile, 0, false, AudioType.Aac, 0, AdaptiveType.None),
    //           new VideoInfo(17, VideoType.Mobile, 144, false, AudioType.Aac, 24, AdaptiveType.None),
    //           new VideoInfo(18, VideoType.Mp4, 360, false, AudioType.Aac, 96, AdaptiveType.None),
    //           new VideoInfo(22, VideoType.Mp4, 720, false, AudioType.Aac, 192, AdaptiveType.None),
    //           new VideoInfo(34, VideoType.Flash, 360, false, AudioType.Aac, 128, AdaptiveType.None),
    //           new VideoInfo(35, VideoType.Flash, 480, false, AudioType.Aac, 128, AdaptiveType.None),
    //           new VideoInfo(36, VideoType.Mobile, 240, false, AudioType.Aac, 38, AdaptiveType.None),
    //           new VideoInfo(37, VideoType.Mp4, 1080, false, AudioType.Aac, 192, AdaptiveType.None),
    //           new VideoInfo(38, VideoType.Mp4, 3072, false, AudioType.Aac, 192, AdaptiveType.None),
    //           new VideoInfo(43, VideoType.WebM, 360, false, AudioType.Vorbis, 128, AdaptiveType.None),
    //           new VideoInfo(44, VideoType.WebM, 480, false, AudioType.Vorbis, 128, AdaptiveType.None),
    //           new VideoInfo(45, VideoType.WebM, 720, false, AudioType.Vorbis, 192, AdaptiveType.None),
    //           new VideoInfo(46, VideoType.WebM, 1080, false, AudioType.Vorbis, 192, AdaptiveType.None),

    //           /* 3d */
    //           new VideoInfo(82, VideoType.Mp4, 360, true, AudioType.Aac, 96, AdaptiveType.None),
    //           new VideoInfo(83, VideoType.Mp4, 240, true, AudioType.Aac, 96, AdaptiveType.None),
    //           new VideoInfo(84, VideoType.Mp4, 720, true, AudioType.Aac, 152, AdaptiveType.None),
    //           new VideoInfo(85, VideoType.Mp4, 520, true, AudioType.Aac, 152, AdaptiveType.None),
    //           new VideoInfo(100, VideoType.WebM, 360, true, AudioType.Vorbis, 128, AdaptiveType.None),
    //           new VideoInfo(101, VideoType.WebM, 360, true, AudioType.Vorbis, 192, AdaptiveType.None),
    //           new VideoInfo(102, VideoType.WebM, 720, true, AudioType.Vorbis, 192, AdaptiveType.None),

    //           /* Adaptive (aka DASH) - Video */
    //           new VideoInfo(133, VideoType.Mp4, 240, false, AudioType.Unknown, 0, AdaptiveType.Video),
    //           new VideoInfo(134, VideoType.Mp4, 360, false, AudioType.Unknown, 0, AdaptiveType.Video),
    //           new VideoInfo(135, VideoType.Mp4, 480, false, AudioType.Unknown, 0, AdaptiveType.Video),
    //           new VideoInfo(136, VideoType.Mp4, 720, false, AudioType.Unknown, 0, AdaptiveType.Video),
    //           new VideoInfo(137, VideoType.Mp4, 1080, false, AudioType.Unknown, 0, AdaptiveType.Video),
    //           new VideoInfo(138, VideoType.Mp4, 2160, false, AudioType.Unknown, 0, AdaptiveType.Video),
    //           new VideoInfo(160, VideoType.Mp4, 144, false, AudioType.Unknown, 0, AdaptiveType.Video),
    //           new VideoInfo(242, VideoType.WebM, 240, false, AudioType.Unknown, 0, AdaptiveType.Video),
    //           new VideoInfo(243, VideoType.WebM, 360, false, AudioType.Unknown, 0, AdaptiveType.Video),
    //           new VideoInfo(244, VideoType.WebM, 480, false, AudioType.Unknown, 0, AdaptiveType.Video),
    //           new VideoInfo(247, VideoType.WebM, 720, false, AudioType.Unknown, 0, AdaptiveType.Video),
    //           new VideoInfo(248, VideoType.WebM, 1080, false, AudioType.Unknown, 0, AdaptiveType.Video),
    //           new VideoInfo(264, VideoType.Mp4, 1440, false, AudioType.Unknown, 0, AdaptiveType.Video),
    //           new VideoInfo(271, VideoType.WebM, 1440, false, AudioType.Unknown, 0, AdaptiveType.Video),
    //           new VideoInfo(272, VideoType.WebM, 2160, false, AudioType.Unknown, 0, AdaptiveType.Video),
    //           new VideoInfo(278, VideoType.WebM, 144, false, AudioType.Unknown, 0, AdaptiveType.Video),
    //           new VideoInfo(302, VideoType.WebM, 720, false, AudioType.Unknown, 0, AdaptiveType.Video, 60),
    //           new VideoInfo(303, VideoType.WebM, 1080, false, AudioType.Unknown, 0, AdaptiveType.Video, 60),
    //           new VideoInfo(308, VideoType.WebM, 1440, false, AudioType.Unknown, 0, AdaptiveType.Video, 60),
    //           new VideoInfo(313, VideoType.WebM, 2160, false, AudioType.Unknown, 0, AdaptiveType.Video),
    //           new VideoInfo(315, VideoType.WebM, 2160, false, AudioType.Unknown, 0, AdaptiveType.Video, 60),
    //           new VideoInfo(298, VideoType.Mp4, 720, false, AudioType.Unknown, 0, AdaptiveType.Video, 60),
    //           new VideoInfo(299, VideoType.Mp4, 1080, false, AudioType.Unknown, 0, AdaptiveType.Video, 60),
    //           new VideoInfo(266, VideoType.Mp4, 2160, false, AudioType.Unknown, 0, AdaptiveType.Video),

    //           /* Adaptive (aka DASH) - Audio */
    //           new VideoInfo(139, VideoType.Mp4, 0, false, AudioType.Aac, 48, AdaptiveType.Audio),
    //           new VideoInfo(140, VideoType.Mp4, 0, false, AudioType.Aac, 128, AdaptiveType.Audio),
    //           new VideoInfo(141, VideoType.Mp4, 0, false, AudioType.Aac, 256, AdaptiveType.Audio),
    //           new VideoInfo(171, VideoType.WebM, 0, false, AudioType.Vorbis, 128, AdaptiveType.Audio),
    //           new VideoInfo(172, VideoType.WebM, 0, false, AudioType.Vorbis, 192, AdaptiveType.Audio),
    //           new VideoInfo(249, VideoType.WebM, 0, false, AudioType.Opus, 50, AdaptiveType.Audio),
    //           new VideoInfo(250, VideoType.WebM, 0, false, AudioType.Opus, 70, AdaptiveType.Audio),
    //           new VideoInfo(251, VideoType.WebM, 0, false, AudioType.Opus, 160, AdaptiveType.Audio),
    //       };

    //       internal VideoInfo(int formatCode)
    //           : this(formatCode, VideoType.Unknown, 0, false, AudioType.Unknown, 0, AdaptiveType.None, 0)
    //       { }

    //       internal VideoInfo(VideoInfo info)
    //           : this(info.FormatCode, info.VideoType, info.Resolution, info.Is3D, info.AudioType, info.AudioBitrate, info.AdaptiveType, info.FrameRate)
    //       { }

    //       private VideoInfo(int formatCode, VideoType videoType, int resolution, bool is3D, AudioType audioType, int audioBitrate, AdaptiveType adaptiveType)
    //           : this(formatCode, videoType, resolution, is3D, audioType, audioBitrate, adaptiveType, 0)
    //       { }

    //       private VideoInfo(int formatCode, VideoType videoType, int resolution, bool is3D, AudioType audioType, int audioBitrate, AdaptiveType adaptiveType, int frameRate)
    //       {
    //           this.FormatCode = formatCode;
    //           this.VideoType = videoType;
    //           this.Resolution = resolution;
    //           this.Is3D = is3D;
    //           this.AudioType = audioType;
    //           this.AudioBitrate = audioBitrate;
    //           this.AdaptiveType = adaptiveType;
    //           this.FrameRate = frameRate;
    //       }


    //       public string Keywords { get; set; }
    //       public string AvgRating { get; set; }
    //       public string Uploaded { get; set; }
    //       public string Views { get; set; }
    //       public string Length { get; set; }
    //       public string Likes { get; set; }
    //       public string Dislikes { get; set; }

    //       /// <summary>
    //       /// Gets the size of the stream in bytes.
    //       /// </summary>
    //       public long FileSize { get; internal set; }


    //       /// <summary>
    //       /// Gets an enum indicating whether the format is adaptive or not.
    //       /// </summary>
    //       /// <value>
    //       /// <c>AdaptiveType.Audio</c> or <c>AdaptiveType.Video</c> if the format is adaptive;
    //       /// otherwise, <c>AdaptiveType.None</c>.
    //       /// </value>
    //       public AdaptiveType AdaptiveType { get; set; }

    //       /// <summary>
    //       /// The approximate audio bitrate in kbit/s.
    //       /// </summary>
    //       /// <value>The approximate audio bitrate in kbit/s, or 0 if the bitrate is unknown.</value>
    //       public int AudioBitrate { get; set; }

    //       /// <summary>
    //       /// Gets the audio extension.
    //       /// </summary>
    //       /// <value>The audio extension, or <c>null</c> if the audio extension is unknown.</value>
    //       public string AudioExtension
    //       {
    //           get
    //           {
    //               switch (this.AudioType)
    //               {
    //                   case AudioType.Aac:
    //                       return ".aac";
    //                   case AudioType.Mp3:
    //                       return ".mp3";
    //                   case AudioType.Vorbis:
    //                       return ".ogg";
    //                   case AudioType.Opus:
    //                       return ".opus";
    //               }

    //               return null;
    //           }
    //       }

    //       /// <summary>
    //       /// Gets the audio type (encoding).
    //       /// </summary>
    //       public AudioType AudioType { get; set; } = AudioType.None;

    //       /// <summary>
    //       /// Gets a value indicating whether the audio of this video can be extracted by YoutubeExtractor.
    //       /// </summary>
    //       /// <value>
    //       /// <c>true</c> if the audio of this video can be extracted by YoutubeExtractor; otherwise, <c>false</c>.
    //       /// </value>
    //       public bool CanExtractAudio
    //       {
    //           get { return this.VideoType == VideoType.Flash; }
    //       }

    //       /// <summary>
    //       /// Gets the download URL.
    //       /// </summary>
    //       public string DownloadUrl { get; set; }

    //       /// <summary>
    //       /// Gets the format code, that is used by YouTube internally to differentiate between
    //       /// quality profiles.
    //       /// </summary>
    //       public int FormatCode { get; set; }

    //       public bool Is3D { get; set; }

    //       /// <summary>
    //       /// Gets a value indicating whether this video info requires a signature decryption before
    //       /// the download URL can be used.
    //       ///
    //       /// This can be achieved with the <see cref="DownloadUrlResolver.DecryptDownloadUrl"/>
    //       /// </summary>
    //       public bool RequiresDecryption { get; set; }

    //       /// <summary>
    //       /// Gets the resolution of the video.
    //       /// </summary>
    //       /// <value>The resolution of the video, or 0 if the resolution is unkown.</value>
    //       public int Resolution { get; set; }

    //       /// <summary>
    //       /// The frame rate of the video, usually 60 or 0 for unspecified.
    //       /// </summary>
    //       public int FrameRate { get; internal set; }

    //       /// <summary>
    //       /// Gets the video title.
    //       /// </summary>
    //       public string Title { get; set; }

    //       /// <summary>
    //       /// Gets the video author.
    //       /// </summary>
    //       public string Author { get; set; }

    //       /// <summary>
    //       /// Gets the URL for the cover art.
    //       /// </summary>
    //       public string CoverArt { get; set; }

    //       /// <summary>
    //       /// Gets the video extension.
    //       /// </summary>
    //       /// <value>The video extension, or <c>null</c> if the video extension is unknown.</value>
    //       public string VideoExtension
    //       {
    //           get
    //           {
    //               switch (this.VideoType)
    //               {
    //                   case VideoType.Av1:
    //                       return ".mkv";

    //                   case VideoType.H264:
    //                       return ".mp4";

    //                   case VideoType.Vp8:
    //                       return ".mkv";

    //                   case VideoType.Vp9:
    //                       return ".mkv";

    //                   case VideoType.Unknown:
    //                       return ".mkv";

    //                   case VideoType.Mp4:
    //                       return ".mp4";

    //                   case VideoType.Mobile:
    //                       return ".3gp";

    //                   case VideoType.Flash:
    //                       return ".flv";

    //                   case VideoType.WebM:
    //                       return ".webm";
    //               }

    //               return null;
    //           }
    //       }

    //       /// <summary>
    //       /// Gets the video type (container).
    //       /// </summary>
    //       public VideoType VideoType { get; set; } = VideoType.None;

    //       /// <summary>
    //       /// We use this in the <see cref="DownloadUrlResolver.DecryptDownloadUrl" /> method to
    //       /// decrypt the signature
    //       /// </summary>
    //       /// <returns></returns>
    //       internal string HtmlPlayerVersion { get; set; }

    //       public override string ToString()
    //       {
    //           string frames = (FrameRate != 0) ? ", " + FrameRate.ToString() + " FPS" : "";
    //           var audbr = (AudioBitrate > 0) ? $", Bitrate: {AudioBitrate}" : "";
    //           var aud = (this.AudioType == AudioType.None && AudioBitrate == 0) ? "" : $", Audio: {AudioType}{audbr}";
    //           var vid = VideoType != VideoType.None ? $"{this.VideoExtension}, Video: {VideoType}, Resolution: {Resolution}p{frames}" : "";
    //           return string.Format($"{Author} - {this.Title}{vid}{aud}");
    //       }
    //   }
}