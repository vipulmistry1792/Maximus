using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Input;
using Maximus.Auth.Core.Models;
using Maximus.Auth.Infrastructure;
using Maximus.Auth.Wpf.Common;

namespace Maximus.Auth.Wpf.ViewModels;

public sealed class UserItemViewModel : ViewModelBase
{
    private readonly UserAccount _account;

    public UserItemViewModel(UserAccount account)
    {
        _account = account;
    }

    public int UserId => _account.UserId;
    public string Username => _account.Username;
    public string DisplayName => _account.DisplayName ?? string.Empty;
    public int GroupId => _account.GroupId;
    public string GroupName => !string.IsNullOrWhiteSpace(_account.GroupName) ? _account.GroupName : $"Group {_account.GroupId}";
    public bool IsActive => _account.Is_Active == 0 && !_account.IsDeleted;
    public bool IsBlocked => _account.IsBlocked == 1;
    public bool IsSystemAccount => _account.IsBlocked == 3;
    public int FailedAttempts => _account.FailedLoginCount;
    public DateTime? LastLogin => _account.LastLoginDate;
    public DateTime? ExpiryDate => _account.PasswordExpiryDate;

    public string StatusText => IsSystemAccount ? "System" : (IsBlocked ? "Blocked" : (IsActive ? "Active" : "Inactive"));
    public string StatusColor => IsSystemAccount ? "#38BDF8" : (IsBlocked ? "#EF4444" : (IsActive ? "#10B981" : "#64748B"));

    public UserAccount Account => _account;
}

public sealed class GroupItemViewModel : ViewModelBase
{
    private readonly GroupPermission _group;

    public GroupItemViewModel(GroupPermission group)
    {
        _group = group;
    }

    public int GroupId => _group.GroupId;
    public string GroupName => _group.GroupName;
    public string Purpose => _group.Purpose ?? string.Empty;
    public int LoginTimeout => _group.LoginTimeout;
    public int LoginType => _group.LoginType;
    public bool Permission1 => _group.Permission1;
    public bool Permission2 => _group.Permission2;
    public bool Permission3 => _group.Permission3;
    public bool Permission4 => _group.Permission4;
    public bool Permission5 => _group.Permission5;
    public bool Permission6 => _group.Permission6;
    public bool IsActive => _group.IsActive;

    public string StatusText => IsActive ? "Active" : "Inactive";
    public string StatusColor => IsActive ? "#10B981" : "#64748B";

    public GroupPermission Group => _group;
}

public sealed class UserManagementViewModel : ViewModelBase
{
    private readonly IUserManagementService _userService;
    private readonly string _currentOperator;

    private int _selectedTabIndex = 0;
    private ObservableCollection<UserItemViewModel> _users = new();
    private ObservableCollection<GroupItemViewModel> _groups = new();
    private UserItemViewModel? _selectedUser;
    private GroupItemViewModel? _selectedGroup;
    private string _searchFilter = string.Empty;
    private bool _isLoading;
    private string _statusMessage = string.Empty;

    // Create User dialog fields
    private bool _isCreateUserDialogOpen;
    private string _newUsername = string.Empty;
    private string _newDisplayName = string.Empty;
    private string _newPassword = string.Empty;
    private int _newGroupId = 1;
    private bool _newRequirePasswordChange = true;
    private string _dialogErrorMessage = string.Empty;

    // Edit User dialog fields
    private bool _isEditUserDialogOpen;
    private int _editUserId;
    private string _editUsername = string.Empty;
    private string _editDisplayName = string.Empty;
    private int _editGroupId = 1;
    private bool _editIsActive = true;
    private bool _editIsBlocked = false;
    private bool _editForceChange = false;
    private string _editErrorMessage = string.Empty;

    // Reset password dialog fields
    private bool _isResetPasswordDialogOpen;
    private string _resetPasswordValue = string.Empty;
    private string _resetConfirmValue = string.Empty;
    private string _resetErrorMessage = string.Empty;

    // Create Group dialog fields
    private bool _isCreateGroupDialogOpen;
    private string _newGroupName = string.Empty;
    private string _newGroupPurpose = string.Empty;
    private int _newGroupTimeout = 15;
    private bool _newGroupL1 = false;
    private bool _newGroupL2 = false;
    private bool _newGroupL3 = false;
    private bool _newGroupL4 = false;
    private bool _newGroupL5 = false;
    private bool _newGroupL6 = false;
    private string _groupDialogErrorMessage = string.Empty;

    // Edit Group dialog fields
    private bool _isEditGroupDialogOpen;
    private int _editTargetGroupId;
    private string _editGroupName = string.Empty;
    private string _editGroupPurpose = string.Empty;
    private int _editGroupTimeout = 15;
    private bool _editGroupL1 = false;
    private bool _editGroupL2 = false;
    private bool _editGroupL3 = false;
    private bool _editGroupL4 = false;
    private bool _editGroupL5 = false;
    private bool _editGroupL6 = false;
    private bool _editGroupIsActive = true;
    private string _editGroupErrorMessage = string.Empty;

    /// <summary>
    /// Event raised when group permissions (LEVEL_1..LEVEL_6 or timeouts) are updated in database.
    /// </summary>
    public event Action<GroupPermission>? GroupPermissionChanged;

    public UserManagementViewModel(IUserManagementService userService, string currentOperator)
    {
        _userService = userService ?? throw new ArgumentNullException(nameof(userService));
        _currentOperator = string.IsNullOrWhiteSpace(currentOperator) ? Environment.UserName : currentOperator;

        // User Commands
        RefreshCommand = new AsyncRelayCommand(LoadDataAsync);
        OpenCreateUserCommand = new RelayCommand(OpenCreateUserDialog);
        SaveCreateUserCommand = new AsyncRelayCommand(ExecuteCreateUserAsync);
        CancelCreateUserCommand = new RelayCommand(() => IsCreateUserDialogOpen = false);

        OpenEditUserCommand = new RelayCommand(OpenEditUserDialog, () => SelectedUser != null && !SelectedUser.IsSystemAccount);
        SaveEditUserCommand = new AsyncRelayCommand(ExecuteEditUserAsync);
        CancelEditUserCommand = new RelayCommand(() => IsEditUserDialogOpen = false);

        DeleteUserCommand = new AsyncRelayCommand(ExecuteDeleteUserAsync, () => SelectedUser != null && !SelectedUser.IsSystemAccount);

        ToggleBlockCommand = new AsyncRelayCommand(ExecuteToggleBlockAsync, () => SelectedUser != null && !SelectedUser.IsSystemAccount);
        ToggleActiveCommand = new AsyncRelayCommand(ExecuteToggleActiveAsync, () => SelectedUser != null && !SelectedUser.IsSystemAccount);

        OpenResetPasswordCommand = new RelayCommand(OpenResetPasswordDialog, () => SelectedUser != null && !SelectedUser.IsSystemAccount);
        SaveResetPasswordCommand = new AsyncRelayCommand(ExecuteResetPasswordAsync);
        CancelResetPasswordCommand = new RelayCommand(() => IsResetPasswordDialogOpen = false);

        // Group Commands
        OpenCreateGroupCommand = new RelayCommand(OpenCreateGroupDialog);
        SaveCreateGroupCommand = new AsyncRelayCommand(ExecuteCreateGroupAsync);
        CancelCreateGroupCommand = new RelayCommand(() => IsCreateGroupDialogOpen = false);

        OpenEditGroupCommand = new RelayCommand(OpenEditGroupDialog, () => SelectedGroup != null);
        SaveEditGroupCommand = new AsyncRelayCommand(ExecuteEditGroupAsync);
        CancelEditGroupCommand = new RelayCommand(() => IsEditGroupDialogOpen = false);

        DeleteGroupCommand = new AsyncRelayCommand(ExecuteDeleteGroupAsync, () => SelectedGroup != null);
    }

    public int SelectedTabIndex
    {
        get => _selectedTabIndex;
        set
        {
            if (SetProperty(ref _selectedTabIndex, value))
            {
                OnPropertyChanged(nameof(IsUserTabSelected));
                OnPropertyChanged(nameof(IsGroupTabSelected));
            }
        }
    }

    public bool IsUserTabSelected
    {
        get => _selectedTabIndex == 0;
        set
        {
            if (value)
            {
                _selectedTabIndex = 0;
                OnPropertyChanged();
                OnPropertyChanged(nameof(IsGroupTabSelected));
            }
        }
    }

    public bool IsGroupTabSelected
    {
        get => _selectedTabIndex == 1;
        set
        {
            if (value)
            {
                _selectedTabIndex = 1;
                OnPropertyChanged();
                OnPropertyChanged(nameof(IsUserTabSelected));
            }
        }
    }

    public ObservableCollection<UserItemViewModel> Users
    {
        get => _users;
        private set => SetProperty(ref _users, value);
    }

    public ObservableCollection<GroupItemViewModel> Groups
    {
        get => _groups;
        private set => SetProperty(ref _groups, value);
    }

    public UserItemViewModel? SelectedUser
    {
        get => _selectedUser;
        set
        {
            if (SetProperty(ref _selectedUser, value))
            {
                ((RelayCommand)OpenEditUserCommand).RaiseCanExecuteChanged();
                ((AsyncRelayCommand)DeleteUserCommand).RaiseCanExecuteChanged();
                ((AsyncRelayCommand)ToggleBlockCommand).RaiseCanExecuteChanged();
                ((AsyncRelayCommand)ToggleActiveCommand).RaiseCanExecuteChanged();
                ((RelayCommand)OpenResetPasswordCommand).RaiseCanExecuteChanged();
            }
        }
    }

    public GroupItemViewModel? SelectedGroup
    {
        get => _selectedGroup;
        set
        {
            if (SetProperty(ref _selectedGroup, value))
            {
                ((RelayCommand)OpenEditGroupCommand).RaiseCanExecuteChanged();
                ((AsyncRelayCommand)DeleteGroupCommand).RaiseCanExecuteChanged();
            }
        }
    }

    public string SearchFilter
    {
        get => _searchFilter;
        set
        {
            if (SetProperty(ref _searchFilter, value))
            {
                _ = LoadUsersAsync();
            }
        }
    }

    public bool IsLoading
    {
        get => _isLoading;
        private set => SetProperty(ref _isLoading, value);
    }

    public string StatusMessage
    {
        get => _statusMessage;
        private set => SetProperty(ref _statusMessage, value);
    }

    // Create User Dialog Properties
    public bool IsCreateUserDialogOpen
    {
        get => _isCreateUserDialogOpen;
        set => SetProperty(ref _isCreateUserDialogOpen, value);
    }

    public string NewUsername
    {
        get => _newUsername;
        set => SetProperty(ref _newUsername, value);
    }

    public string NewDisplayName
    {
        get => _newDisplayName;
        set => SetProperty(ref _newDisplayName, value);
    }

    public string NewPassword
    {
        get => _newPassword;
        set => SetProperty(ref _newPassword, value);
    }

    public int NewGroupId
    {
        get => _newGroupId;
        set => SetProperty(ref _newGroupId, value);
    }

    public bool NewRequirePasswordChange
    {
        get => _newRequirePasswordChange;
        set => SetProperty(ref _newRequirePasswordChange, value);
    }

    public string DialogErrorMessage
    {
        get => _dialogErrorMessage;
        set => SetProperty(ref _dialogErrorMessage, value);
    }

    // Edit User Dialog Properties
    public bool IsEditUserDialogOpen
    {
        get => _isEditUserDialogOpen;
        set => SetProperty(ref _isEditUserDialogOpen, value);
    }

    public string EditUsername
    {
        get => _editUsername;
        set => SetProperty(ref _editUsername, value);
    }

    public string EditDisplayName
    {
        get => _editDisplayName;
        set => SetProperty(ref _editDisplayName, value);
    }

    public int EditGroupId
    {
        get => _editGroupId;
        set => SetProperty(ref _editGroupId, value);
    }

    public bool EditIsActive
    {
        get => _editIsActive;
        set => SetProperty(ref _editIsActive, value);
    }

    public bool EditIsBlocked
    {
        get => _editIsBlocked;
        set => SetProperty(ref _editIsBlocked, value);
    }

    public bool EditForceChange
    {
        get => _editForceChange;
        set => SetProperty(ref _editForceChange, value);
    }

    public string EditErrorMessage
    {
        get => _editErrorMessage;
        set => SetProperty(ref _editErrorMessage, value);
    }

    // Reset Password Dialog Properties
    public bool IsResetPasswordDialogOpen
    {
        get => _isResetPasswordDialogOpen;
        set => SetProperty(ref _isResetPasswordDialogOpen, value);
    }

    public string ResetPasswordValue
    {
        get => _resetPasswordValue;
        set => SetProperty(ref _resetPasswordValue, value);
    }

    public string ResetConfirmValue
    {
        get => _resetConfirmValue;
        set => SetProperty(ref _resetConfirmValue, value);
    }

    public string ResetErrorMessage
    {
        get => _resetErrorMessage;
        set => SetProperty(ref _resetErrorMessage, value);
    }

    // Create Group Dialog Properties
    public bool IsCreateGroupDialogOpen
    {
        get => _isCreateGroupDialogOpen;
        set => SetProperty(ref _isCreateGroupDialogOpen, value);
    }

    public string NewGroupName
    {
        get => _newGroupName;
        set => SetProperty(ref _newGroupName, value);
    }

    public string NewGroupPurpose
    {
        get => _newGroupPurpose;
        set => SetProperty(ref _newGroupPurpose, value);
    }

    public int NewGroupTimeout
    {
        get => _newGroupTimeout;
        set => SetProperty(ref _newGroupTimeout, value);
    }

    public bool NewGroupL1 { get => _newGroupL1; set => SetProperty(ref _newGroupL1, value); }
    public bool NewGroupL2 { get => _newGroupL2; set => SetProperty(ref _newGroupL2, value); }
    public bool NewGroupL3 { get => _newGroupL3; set => SetProperty(ref _newGroupL3, value); }
    public bool NewGroupL4 { get => _newGroupL4; set => SetProperty(ref _newGroupL4, value); }
    public bool NewGroupL5 { get => _newGroupL5; set => SetProperty(ref _newGroupL5, value); }
    public bool NewGroupL6 { get => _newGroupL6; set => SetProperty(ref _newGroupL6, value); }

    public string GroupDialogErrorMessage
    {
        get => _groupDialogErrorMessage;
        set => SetProperty(ref _groupDialogErrorMessage, value);
    }

    // Edit Group Dialog Properties
    public bool IsEditGroupDialogOpen
    {
        get => _isEditGroupDialogOpen;
        set => SetProperty(ref _isEditGroupDialogOpen, value);
    }

    public string EditGroupName
    {
        get => _editGroupName;
        set => SetProperty(ref _editGroupName, value);
    }

    public string EditGroupPurpose
    {
        get => _editGroupPurpose;
        set => SetProperty(ref _editGroupPurpose, value);
    }

    public int EditGroupTimeout
    {
        get => _editGroupTimeout;
        set => SetProperty(ref _editGroupTimeout, value);
    }

    public bool EditGroupL1 { get => _editGroupL1; set => SetProperty(ref _editGroupL1, value); }
    public bool EditGroupL2 { get => _editGroupL2; set => SetProperty(ref _editGroupL2, value); }
    public bool EditGroupL3 { get => _editGroupL3; set => SetProperty(ref _editGroupL3, value); }
    public bool EditGroupL4 { get => _editGroupL4; set => SetProperty(ref _editGroupL4, value); }
    public bool EditGroupL5 { get => _editGroupL5; set => SetProperty(ref _editGroupL5, value); }
    public bool EditGroupL6 { get => _editGroupL6; set => SetProperty(ref _editGroupL6, value); }
    public bool EditGroupIsActive { get => _editGroupIsActive; set => SetProperty(ref _editGroupIsActive, value); }

    public string EditGroupErrorMessage
    {
        get => _editGroupErrorMessage;
        set => SetProperty(ref _editGroupErrorMessage, value);
    }

    // User Commands
    public ICommand RefreshCommand { get; }
    public ICommand OpenCreateUserCommand { get; }
    public ICommand SaveCreateUserCommand { get; }
    public ICommand CancelCreateUserCommand { get; }

    public ICommand OpenEditUserCommand { get; }
    public ICommand SaveEditUserCommand { get; }
    public ICommand CancelEditUserCommand { get; }

    public ICommand DeleteUserCommand { get; }
    public ICommand ToggleBlockCommand { get; }
    public ICommand ToggleActiveCommand { get; }

    public ICommand OpenResetPasswordCommand { get; }
    public ICommand SaveResetPasswordCommand { get; }
    public ICommand CancelResetPasswordCommand { get; }

    // Group Commands
    public ICommand OpenCreateGroupCommand { get; }
    public ICommand SaveCreateGroupCommand { get; }
    public ICommand CancelCreateGroupCommand { get; }

    public ICommand OpenEditGroupCommand { get; }
    public ICommand SaveEditGroupCommand { get; }
    public ICommand CancelEditGroupCommand { get; }

    public ICommand DeleteGroupCommand { get; }

    public async Task LoadDataAsync()
    {
        await Task.WhenAll(LoadUsersAsync(), LoadGroupsAsync()).ConfigureAwait(true);
    }

    public async Task LoadUsersAsync()
    {
        IsLoading = true;
        try
        {
            var list = await _userService.GetUsersAsync(SearchFilter).ConfigureAwait(true);
            Users = new ObservableCollection<UserItemViewModel>(list.Select(u => new UserItemViewModel(u)));
            StatusMessage = $"{Users.Count} user(s) and {Groups.Count} group(s) loaded.";
        }
        catch (Exception ex)
        {
            StatusMessage = $"Error loading users: {ex.Message}";
        }
        finally
        {
            IsLoading = false;
        }
    }

    public async Task LoadGroupsAsync()
    {
        try
        {
            var list = await _userService.GetGroupsAsync().ConfigureAwait(true);
            Groups = new ObservableCollection<GroupItemViewModel>(list.Select(g => new GroupItemViewModel(g)));
        }
        catch (Exception ex)
        {
            StatusMessage = $"Error loading groups: {ex.Message}";
        }
    }

    private void OpenCreateUserDialog()
    {
        NewUsername = string.Empty;
        NewDisplayName = string.Empty;
        NewPassword = string.Empty;
        NewGroupId = Groups.FirstOrDefault()?.GroupId ?? 1;
        NewRequirePasswordChange = true;
        DialogErrorMessage = string.Empty;
        IsCreateUserDialogOpen = true;
    }

    private async Task ExecuteCreateUserAsync()
    {
        DialogErrorMessage = string.Empty;
        var station = Environment.MachineName;
        var result = await _userService.CreateUserAsync(
            NewUsername,
            NewDisplayName,
            NewPassword,
            NewGroupId,
            NewRequirePasswordChange,
            _currentOperator,
            station).ConfigureAwait(true);

        if (!result.Success)
        {
            DialogErrorMessage = result.Message;
            return;
        }

        IsCreateUserDialogOpen = false;
        await LoadUsersAsync().ConfigureAwait(true);
    }

    private void OpenEditUserDialog()
    {
        if (SelectedUser == null) return;
        _editUserId = SelectedUser.UserId;
        EditUsername = SelectedUser.Username;
        EditDisplayName = SelectedUser.DisplayName;
        EditGroupId = SelectedUser.GroupId;
        EditIsActive = SelectedUser.IsActive;
        EditIsBlocked = SelectedUser.IsBlocked;
        EditForceChange = SelectedUser.Account.IsNew == 1 || SelectedUser.Account.IsNew == 3;
        EditErrorMessage = string.Empty;
        IsEditUserDialogOpen = true;
    }

    private async Task ExecuteEditUserAsync()
    {
        EditErrorMessage = string.Empty;
        var station = Environment.MachineName;

        var result = await _userService.UpdateUserAsync(
            _editUserId,
            EditDisplayName,
            EditGroupId,
            EditIsActive,
            EditIsBlocked,
            EditForceChange,
            _currentOperator,
            station).ConfigureAwait(true);

        if (!result.Success)
        {
            EditErrorMessage = result.Message;
            return;
        }

        IsEditUserDialogOpen = false;
        await LoadUsersAsync().ConfigureAwait(true);
    }

    private async Task ExecuteDeleteUserAsync()
    {
        if (SelectedUser == null) return;
        var station = Environment.MachineName;

        var result = await _userService.DeleteUserAsync(
            SelectedUser.UserId,
            SelectedUser.Username,
            _currentOperator,
            station).ConfigureAwait(true);

        StatusMessage = result.Message;
        if (result.Success)
        {
            await LoadUsersAsync().ConfigureAwait(true);
        }
    }

    private async Task ExecuteToggleBlockAsync()
    {
        if (SelectedUser == null) return;
        var targetBlocked = !SelectedUser.IsBlocked;
        var station = Environment.MachineName;
        var result = await _userService.ToggleBlockUserAsync(
            SelectedUser.UserId,
            SelectedUser.Username,
            targetBlocked,
            _currentOperator,
            station).ConfigureAwait(true);

        if (result.Success)
        {
            await LoadUsersAsync().ConfigureAwait(true);
        }
        else
        {
            StatusMessage = result.Message;
        }
    }

    private async Task ExecuteToggleActiveAsync()
    {
        if (SelectedUser == null) return;
        var targetActive = !SelectedUser.IsActive;
        var station = Environment.MachineName;
        var result = await _userService.ToggleActiveUserAsync(
            SelectedUser.UserId,
            SelectedUser.Username,
            targetActive,
            _currentOperator,
            station).ConfigureAwait(true);

        if (result.Success)
        {
            await LoadUsersAsync().ConfigureAwait(true);
        }
        else
        {
            StatusMessage = result.Message;
        }
    }

    private void OpenResetPasswordDialog()
    {
        if (SelectedUser == null) return;
        ResetPasswordValue = string.Empty;
        ResetConfirmValue = string.Empty;
        ResetErrorMessage = string.Empty;
        IsResetPasswordDialogOpen = true;
    }

    private async Task ExecuteResetPasswordAsync()
    {
        if (SelectedUser == null) return;
        ResetErrorMessage = string.Empty;
        var station = Environment.MachineName;

        var result = await _userService.ResetPasswordAsync(
            SelectedUser.UserId,
            SelectedUser.Username,
            ResetPasswordValue,
            ResetConfirmValue,
            _currentOperator,
            station).ConfigureAwait(true);

        if (!result.Success)
        {
            ResetErrorMessage = result.Message;
            return;
        }

        IsResetPasswordDialogOpen = false;
        StatusMessage = $"Password reset for user '{SelectedUser.Username}'.";
        await LoadUsersAsync().ConfigureAwait(true);
    }

    // Group Management Actions
    private void OpenCreateGroupDialog()
    {
        NewGroupName = string.Empty;
        NewGroupPurpose = string.Empty;
        NewGroupTimeout = 15;
        NewGroupL1 = true;
        NewGroupL2 = false;
        NewGroupL3 = false;
        NewGroupL4 = false;
        NewGroupL5 = false;
        NewGroupL6 = false;
        GroupDialogErrorMessage = string.Empty;
        IsCreateGroupDialogOpen = true;
    }

    private async Task ExecuteCreateGroupAsync()
    {
        GroupDialogErrorMessage = string.Empty;
        var station = Environment.MachineName;

        var grp = new GroupPermission
        {
            GroupName = NewGroupName.Trim(),
            Purpose = NewGroupPurpose.Trim(),
            LoginTimeout = NewGroupTimeout,
            LoginType = 1,
            Permission1 = NewGroupL1,
            Permission2 = NewGroupL2,
            Permission3 = NewGroupL3,
            Permission4 = NewGroupL4,
            Permission5 = NewGroupL5,
            Permission6 = NewGroupL6,
            Is_Active = 0
        };

        var result = await _userService.CreateGroupAsync(grp, _currentOperator, station).ConfigureAwait(true);
        if (!result.Success)
        {
            GroupDialogErrorMessage = result.Message;
            return;
        }

        IsCreateGroupDialogOpen = false;
        await LoadGroupsAsync().ConfigureAwait(true);
    }

    private void OpenEditGroupDialog()
    {
        if (SelectedGroup == null) return;
        _editTargetGroupId = SelectedGroup.GroupId;
        EditGroupName = SelectedGroup.GroupName;
        EditGroupPurpose = SelectedGroup.Purpose;
        EditGroupTimeout = SelectedGroup.LoginTimeout;
        EditGroupL1 = SelectedGroup.Permission1;
        EditGroupL2 = SelectedGroup.Permission2;
        EditGroupL3 = SelectedGroup.Permission3;
        EditGroupL4 = SelectedGroup.Permission4;
        EditGroupL5 = SelectedGroup.Permission5;
        EditGroupL6 = SelectedGroup.Permission6;
        EditGroupIsActive = SelectedGroup.IsActive;
        EditGroupErrorMessage = string.Empty;
        IsEditGroupDialogOpen = true;
    }

    private async Task ExecuteEditGroupAsync()
    {
        EditGroupErrorMessage = string.Empty;
        var station = Environment.MachineName;

        var grp = new GroupPermission
        {
            GroupId = _editTargetGroupId,
            GroupName = EditGroupName.Trim(),
            Purpose = EditGroupPurpose.Trim(),
            LoginTimeout = EditGroupTimeout,
            LoginType = 1,
            Permission1 = EditGroupL1,
            Permission2 = EditGroupL2,
            Permission3 = EditGroupL3,
            Permission4 = EditGroupL4,
            Permission5 = EditGroupL5,
            Permission6 = EditGroupL6,
            Is_Active = EditGroupIsActive ? 0 : 1
        };

        var result = await _userService.UpdateGroupAsync(grp, _currentOperator, station).ConfigureAwait(true);
        if (!result.Success)
        {
            EditGroupErrorMessage = result.Message;
            return;
        }

        GroupPermissionChanged?.Invoke(grp);
        IsEditGroupDialogOpen = false;
        await LoadGroupsAsync().ConfigureAwait(true);
        await LoadUsersAsync().ConfigureAwait(true); // Refresh user list in case group names changed
    }

    private async Task ExecuteDeleteGroupAsync()
    {
        if (SelectedGroup == null) return;
        var station = Environment.MachineName;

        var result = await _userService.DeleteGroupAsync(
            SelectedGroup.GroupId,
            SelectedGroup.GroupName,
            _currentOperator,
            station).ConfigureAwait(true);

        StatusMessage = result.Message;
        if (result.Success)
        {
            await LoadGroupsAsync().ConfigureAwait(true);
        }
    }
}
