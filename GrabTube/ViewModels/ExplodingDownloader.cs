using Microsoft.Win32;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using YoutubeExplode;
using YoutubeExplode.Channels;
using YoutubeExplode.Videos;
using YoutubeExplode.Videos.ClosedCaptions;
using YoutubeExplode.Videos.Streams;

namespace GrabTube.ViewModels
{
    public class ExplodingDownloader : ViewModelBase
    {
        public readonly YoutubeClient _youtube;

        private bool _isBusy;
        private string? _query;
        private Video? _video;
        private Channel? _channel;
        private IReadOnlyList<MuxedStreamInfo>? _muxedStreamInfos;
        private IReadOnlyList<AudioOnlyStreamInfo>? _audioOnlyStreamInfos;
        private IReadOnlyList<VideoOnlyStreamInfo>? _videoOnlyStreamInfos;
        private IReadOnlyList<ClosedCaptionTrackInfo>? _closedCaptionTrackInfos;
        private double _progress;
        private bool _isProgressIndeterminate;

        public bool IsBusy
        {
            get => _isBusy;
            private set
            {
                Set(ref _isBusy, value);
                //PullDataCommand.RaiseCanExecuteChanged();
                DownloadStreamCommand.RaiseCanExecuteChanged();
            }
        }

        public string? Query
        {
            get => _query;
            set => Set(ref _query, value);//PullDataCommand.RaiseCanExecuteChanged();
        }

        public Video? Video
        {
            get => _video;
            private set
            {
                Set(ref _video, value);
                RaisePropertyChanged(nameof(IsDataAvailable));
            }
        }

        public Channel? Channel
        {
            get => _channel;
            private set
            {
                Set(ref _channel, value);
                RaisePropertyChanged(nameof(IsDataAvailable));
            }
        }

        public IReadOnlyList<MuxedStreamInfo>? MuxedStreamInfos
        {
            get => _muxedStreamInfos;
            private set
            {
                Set(ref _muxedStreamInfos, value);
                RaisePropertyChanged(nameof(IsDataAvailable));
            }
        }

        public IReadOnlyList<AudioOnlyStreamInfo>? AudioOnlyStreamInfos
        {
            get => _audioOnlyStreamInfos;
            private set
            {
                Set(ref _audioOnlyStreamInfos, value);
                RaisePropertyChanged(nameof(IsDataAvailable));
            }
        }

        public IReadOnlyList<VideoOnlyStreamInfo>? VideoOnlyStreamInfos
        {
            get => _videoOnlyStreamInfos;
            private set
            {
                Set(ref _videoOnlyStreamInfos, value);
                RaisePropertyChanged(nameof(IsDataAvailable));
            }
        }

        public IReadOnlyList<ClosedCaptionTrackInfo>? ClosedCaptionTrackInfos
        {
            get => _closedCaptionTrackInfos;
            private set
            {
                Set(ref _closedCaptionTrackInfos, value);
                RaisePropertyChanged(nameof(IsDataAvailable));
            }
        }

        public bool IsDataAvailable =>
            Video != null && Channel != null &&
            MuxedStreamInfos != null &&
            AudioOnlyStreamInfos != null &&
            VideoOnlyStreamInfos != null &&
            ClosedCaptionTrackInfos != null;

        public double Progress
        {
            get => _progress;
            private set => Set(ref _progress, value);
        }

        public bool IsProgressIndeterminate
        {
            get => _isProgressIndeterminate;
            private set => Set(ref _isProgressIndeterminate, value);
        }

        // Commands
        //public RelayCommand2 PullDataCommand { get; }
        public RelayCommand2<IStreamInfo> DownloadStreamCommand { get; }
        public RelayCommand2<ClosedCaptionTrackInfo> DownloadClosedCaptionTrackCommand { get; }

        public ExplodingDownloader(YoutubeClient client)
        {
            _youtube = client;
            //_youtube = new YoutubeClient();

            // Commands
            //PullDataCommand = new RelayCommand2(PullData,
            //    () => !IsBusy && !string.IsNullOrWhiteSpace(Query));
            DownloadStreamCommand = new RelayCommand2<IStreamInfo>(DownloadStream,
                _ => !IsBusy);
            DownloadClosedCaptionTrackCommand = new RelayCommand2<ClosedCaptionTrackInfo>(
                DownloadClosedCaptionTrack, _ => !IsBusy);
        }

        private static string SanitizeFileName(string fileName)
        {
            foreach (char invalidChar in Path.GetInvalidFileNameChars())
            {
                fileName = fileName.Replace(invalidChar, '_');
            }

            return fileName;
        }

        private static string? PromptSaveFilePath(string defaultFileName, string filter)
        {
            SaveFileDialog dialog = new SaveFileDialog
            {
                FileName = defaultFileName,
                Filter = filter,
                AddExtension = true,
                DefaultExt = Path.GetExtension(defaultFileName) ?? ""
            };
            return dialog.ShowDialog() == true ? dialog.FileName : null;
        }

        public async Task PullData()
        {
            try
            {
                // Enter busy state
                IsBusy = true;
                IsProgressIndeterminate = true;

                // Reset data
                Video = null;
                Channel = null;
                MuxedStreamInfos = null;
                AudioOnlyStreamInfos = null;
                VideoOnlyStreamInfos = null;
                ClosedCaptionTrackInfos = null;

                // Normalize video id
                VideoId videoId = new VideoId(Query!);

                // Get data
                StreamManifest streamManifest = await _youtube.Videos.Streams.GetManifestAsync(videoId);
                ClosedCaptionManifest trackManifest = await _youtube.Videos.ClosedCaptions.GetManifestAsync(videoId);

                Video = await _youtube.Videos.GetAsync(videoId);
                Channel = await _youtube.Channels.GetByVideoAsync(videoId);
                MuxedStreamInfos = streamManifest.GetMuxed().ToArray();
                AudioOnlyStreamInfos = streamManifest.GetAudioOnly().ToArray();
                VideoOnlyStreamInfos = streamManifest.GetVideoOnly().ToArray();
                ClosedCaptionTrackInfos = trackManifest.Tracks;
            }
            finally
            {
                // Exit busy state
                IsBusy = false;
                IsProgressIndeterminate = false;
            }
        }

        public async void DownloadStream(IStreamInfo streamInfo)
        {
            try
            {
                // Enter busy state
                IsBusy = true;
                Progress = 0;

                // Generate default file name
                string defaultFileName = SanitizeFileName($"{Video!.Title}.{streamInfo.Container.Name}");

                // Prompt file path
                string filePath = PromptSaveFilePath(defaultFileName,
                    $"{streamInfo.Container.Name} files|*.{streamInfo.Container.Name}|All Files|*.*");

                if (string.IsNullOrWhiteSpace(filePath))
                {
                    return;
                }

                // Set up progress handler
                Progress<double> progressHandler = new Progress<double>(p => Progress = p);

                // Download to file
                await _youtube.Videos.Streams.DownloadAsync(streamInfo, filePath, progressHandler);
            }
            finally
            {
                // Exit busy state
                IsBusy = false;
                Progress = 0;
            }
        }

        public async void DownloadClosedCaptionTrack(ClosedCaptionTrackInfo trackInfo)
        {
            try
            {
                // Enter busy state
                IsBusy = true;
                Progress = 0;

                // Generate default file name
                string defaultFileName = SanitizeFileName($"{Video!.Title}.{trackInfo.Language.Name}.srt");

                // Prompt file path
                string filePath = PromptSaveFilePath(defaultFileName, "SRT Files|*.srt|All Files|*.*");
                if (string.IsNullOrWhiteSpace(filePath))
                {
                    return;
                }

                // Set up progress handler
                Progress<double> progressHandler = new Progress<double>(p => Progress = p);

                // Download to file
                await _youtube.Videos.ClosedCaptions.DownloadAsync(trackInfo, filePath, progressHandler);
            }
            finally
            {
                // Exit busy state
                IsBusy = false;
                Progress = 0;
            }
        }
    }
}
