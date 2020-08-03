using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Input;

namespace GrabTube.ViewModels
{
    public partial class MainWindowPresenter : Presenter
    {
        bool CanSingleGrab { get { return !Busy; } } RelayCommand _SingleGrabCommand; public ICommand SingleGrabCommand { get { if (_SingleGrabCommand == null) { _SingleGrabCommand = new RelayCommand(param => this.SingleGrabStart(), param => this.CanSingleGrab); } return _SingleGrabCommand; } }
        bool CanSetGrabFolder { get { return true; } } RelayCommand _SetGrabFolderCommand; public ICommand SetGrabFolderCommand { get { if (_SetGrabFolderCommand == null) { _SetGrabFolderCommand = new RelayCommand(param => this.SetGrabFolder(false), param => this.CanSetGrabFolder); } return _SetGrabFolderCommand; } }
        bool CanLogin { get { return !Busy; } } RelayCommand _LoginCommand; public ICommand LoginCommand { get { if (_LoginCommand == null) { _LoginCommand = new RelayCommand(param => this.Login(), param => this.CanLogin); } return _LoginCommand; } }
        bool CanAddList { get { return true; } } RelayCommand _AddListCommand; public ICommand AddListCommand { get { if (_AddListCommand == null) { _AddListCommand = new RelayCommand(param => this.UpdateList(), param => this.CanAddList); } return _AddListCommand; } }
        bool CanDeleteList { get { return null != win.lvLists.SelectedItem; } } RelayCommand _DeleteListCommand; public ICommand DeleteListCommand { get { if (_DeleteListCommand == null) { _DeleteListCommand = new RelayCommand(param => this.DeleteList(), param => this.CanDeleteList); } return _DeleteListCommand; } }
        bool CanStart { get { return !Busy; } } RelayCommand _StartCommand; public ICommand StartCommand { get { if (_StartCommand == null) { _StartCommand = new RelayCommand(param => this.Start(), param => this.CanStart); } return _StartCommand; } }
        bool CanGatherLists { get { return !Busy; } } RelayCommand _GatherListsCommand; public ICommand GatherListsCommand { get { if (_GatherListsCommand == null) { _GatherListsCommand = new RelayCommand(param => this.UpdateLibraryAndLists(), param => this.CanGatherLists); } return _GatherListsCommand; } }
        bool CanCancel { get { return Busy; } } RelayCommand _CancelCommand; public ICommand CancelCommand { get { if (_CancelCommand == null) { _CancelCommand = new RelayCommand(param => this.Cancel(), param => this.CanCancel); } return _CancelCommand; } }
        bool CanExit { get { return true; } } RelayCommand _ExitCommand; public ICommand ExitCommand { get { if (_ExitCommand == null) { _ExitCommand = new RelayCommand(param => this.Exit(), param => this.CanExit); } return _ExitCommand; } }
        bool CanImportDatabase { get { return !Busy; } } RelayCommand _ImportDatabaseCommand; public ICommand ImportDatabaseCommand { get { if (_ImportDatabaseCommand == null) { _ImportDatabaseCommand = new RelayCommand(param => this.ImportDatabase(), param => this.CanImportDatabase); } return _ImportDatabaseCommand; } }
        //bool CanUpdateData { get { return !Busy; } } RelayCommand _UpdateDataCommand; public ICommand UpdateDataCommand { get { if (_UpdateDataCommand == null) { _UpdateDataCommand = new RelayCommand(param => this.UpdateData(), param => this.CanUpdateData); } return _UpdateDataCommand; } }
        bool CanExportDatabase { get { return !Busy; } } RelayCommand _ExportDatabaseCommand; public ICommand ExportDatabaseCommand { get { if (_ExportDatabaseCommand == null) { _ExportDatabaseCommand = new RelayCommand(param => this.ExportDatabase(), param => this.CanExportDatabase); } return _ExportDatabaseCommand; } }
        bool CanAbout { get { return true; } } RelayCommand _AboutCommand; public ICommand AboutCommand { get { if (_AboutCommand == null) { _AboutCommand = new RelayCommand(param => this.About(), param => this.CanAbout); } return _AboutCommand; } }
        bool Canimpmine { get { return true; } } RelayCommand _impmineCommand; public ICommand impmineCommand { get { if (_impmineCommand == null) { _impmineCommand = new RelayCommand(param => this.impmine(), param => this.Canimpmine); } return _impmineCommand; } }
        bool CanSearch { get { return true; } } RelayCommand _SearchCommand; public ICommand SearchCommand { get { if (_SearchCommand == null) { _SearchCommand = new RelayCommand(param => this.Search((string)param), param => this.CanSearch); } return _SearchCommand; } }
        bool CanFeedWatch { get { return !Busy; } } RelayCommand _FeedWatchCommand; public ICommand FeedWatchCommand { get { if (_FeedWatchCommand == null) { _FeedWatchCommand = new RelayCommand(param => this.FeedWatchStart(), param => this.CanFeedWatch); } return _FeedWatchCommand; } }
        bool CanOptions { get { return true; } } RelayCommand _OptionsCommand; public ICommand OptionsCommand { get { if (_OptionsCommand == null) { _OptionsCommand = new RelayCommand(param => this.Options(), param => this.CanOptions); } return _OptionsCommand; } }
        bool CanFeedWatchServer { get { return !Busy; } } RelayCommand _FeedWatchServerCommand; public ICommand FeedWatchServerCommand { get { if (_FeedWatchServerCommand == null) { _FeedWatchServerCommand = new RelayCommand(param => this.FeedWatchServerStart(), param => this.CanFeedWatchServer); } return _FeedWatchServerCommand; } }
        bool CanCheckForMissingOrDamagedVideos { get { return !Busy; } } RelayCommand _CheckForMissingOrDamagedVideosCommand; public ICommand CheckForMissingOrDamagedVideosCommand { get { if (_CheckForMissingOrDamagedVideosCommand == null) { _CheckForMissingOrDamagedVideosCommand = new RelayCommand(param => this.CheckForMissingOrDamagedVideos(), param => this.CanCheckForMissingOrDamagedVideos); } return _CheckForMissingOrDamagedVideosCommand; } }
        //bool CanGetMissingMetadata { get { return !Busy; } } RelayCommand _GetMissingMetadataCommand; public ICommand GetMissingMetadataCommand { get { if (_GetMissingMetadataCommand == null) { _GetMissingMetadataCommand = new RelayCommand(param => this.GetMissingMetadata(), param => this.CanGetMissingMetadata); } return _GetMissingMetadataCommand; } }
    }
}
