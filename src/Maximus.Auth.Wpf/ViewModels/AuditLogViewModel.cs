using System;
using System.Collections.ObjectModel;
using System.Threading.Tasks;
using System.Windows.Input;
using Maximus.Auth.Core.Models;
using Maximus.Auth.Infrastructure;
using Maximus.Auth.Wpf.Common;

namespace Maximus.Auth.Wpf.ViewModels;

public sealed class AuditLogViewModel : ViewModelBase
{
    private readonly IAuditLoggerService _auditService;
    private DateTime _fromDate = DateTime.Today.AddDays(-7);
    private DateTime _toDate = DateTime.Today.AddDays(1);
    private string _filterUsername = string.Empty;
    private string _filterAction = string.Empty;
    private ObservableCollection<AuditLogEntry> _logs = new();
    private bool _isLoading;
    private string _statusMessage = string.Empty;

    public AuditLogViewModel(IAuditLoggerService auditService)
    {
        _auditService = auditService ?? throw new ArgumentNullException(nameof(auditService));
        QueryCommand = new AsyncRelayCommand(LoadLogsAsync);
    }

    public DateTime FromDate
    {
        get => _fromDate;
        set => SetProperty(ref _fromDate, value);
    }

    public DateTime ToDate
    {
        get => _toDate;
        set => SetProperty(ref _toDate, value);
    }

    public string FilterUsername
    {
        get => _filterUsername;
        set => SetProperty(ref _filterUsername, value);
    }

    public string FilterAction
    {
        get => _filterAction;
        set => SetProperty(ref _filterAction, value);
    }

    public ObservableCollection<AuditLogEntry> Logs
    {
        get => _logs;
        private set => SetProperty(ref _logs, value);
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

    public ICommand QueryCommand { get; }

    public async Task LoadLogsAsync()
    {
        IsLoading = true;
        try
        {
            var results = await _auditService.GetAuditLogsAsync(
                FromDate,
                ToDate,
                string.IsNullOrWhiteSpace(FilterUsername) ? null : FilterUsername.Trim(),
                string.IsNullOrWhiteSpace(FilterAction) ? null : FilterAction.Trim()).ConfigureAwait(true);

            Logs = new ObservableCollection<AuditLogEntry>(results);
            StatusMessage = $"{Logs.Count} audit records found between {FromDate:dd-MMM-yyyy} and {ToDate:dd-MMM-yyyy}.";
        }
        catch (Exception ex)
        {
            StatusMessage = $"Error retrieving audit logs: {ex.Message}";
        }
        finally
        {
            IsLoading = false;
        }
    }
}

