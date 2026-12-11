using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using DevExpress.XtraEditors;
using Maximus.AI.Agent;
using Maximus.Core.Security;
using Maximus.Reporting.Engine.Security;

namespace Maximus.Reporting.Universal.Desktop.UI;

/// <summary>
/// Embedded DevExpress AI Chat Panel bound to the in-process <see cref="AutonomousAiAgentService"/>
/// with conversation history, execution traces, confirmation dialogs, and cancellation support.
/// </summary>
public sealed class AiAssistantPanel : XtraUserControl
{
    private readonly AutonomousAiAgentService _agent;
    private readonly AgentToolRegistry _registry;
    private readonly SecurityPrincipal _principal;
    private readonly TenantContext? _tenant;

    private MemoEdit _transcript = null!;
    private TextEdit _promptInput = null!;
    private SimpleButton _sendBtn = null!;
    private SimpleButton _cancelBtn = null!;
    private LabelControl _statusLbl = null!;
    private CancellationTokenSource? _activeCts;

    public string? ConversationId { get; private set; }

    public AiAssistantPanel(
        AutonomousAiAgentService agent,
        AgentToolRegistry registry,
        SecurityPrincipal? principal = null,
        TenantContext? tenant = null)
    {
        _agent = agent ?? throw new ArgumentNullException(nameof(agent));
        _registry = registry ?? throw new ArgumentNullException(nameof(registry));
        var user = string.IsNullOrWhiteSpace(Environment.UserName) ? "desktop-operator" : Environment.UserName;
        _principal = principal ?? new SecurityPrincipal(user, user, new[] { CcsRoles.Engineer }, IsAuthenticated: true);
        _tenant = tenant;

        Dock = DockStyle.Fill;
        BuildControls();
    }

    private void BuildControls()
    {
        var header = new PanelControl { Dock = DockStyle.Top, Height = 42 };
        _statusLbl = new LabelControl
        {
            Text = $"Maximus AI Assistant | User: {_principal.UserName} ({string.Join(", ", _principal.Roles)}) — Advisory & RBAC-enforced",
            Left = 10,
            Top = 13,
            AutoSizeMode = LabelAutoSizeMode.Default
        };

        var capsBtn = new SimpleButton { Text = "Authorized Tools", Width = 125, Top = 8, Left = 680 };
        capsBtn.Click += (_, _) => ShowAuthorizedTools();
        header.Controls.AddRange(new Control[] { _statusLbl, capsBtn });

        _transcript = new MemoEdit
        {
            Dock = DockStyle.Fill,
            ReadOnly = true
        };
        _transcript.Properties.ScrollBars = ScrollBars.Vertical;
        _transcript.Properties.Appearance.Font = new Font("Consolas", 9.5f);
        _transcript.Text = "Ready. Ask to search reports, query records, compute OEE, check Digital Twin live state, verify audit chain, or create a confirmed logbook entry.\r\n\r\n";

        var footer = new PanelControl { Dock = DockStyle.Bottom, Height = 46 };
        _promptInput = new TextEdit { Left = 10, Top = 10, Width = 620, Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Top };
        _promptInput.Properties.NullValuePrompt = "Type an instruction (e.g., 'Find batch reports' or 'Verify audit chain')...";
        _promptInput.KeyDown += async (_, e) =>
        {
            if (e.KeyCode == Keys.Enter && !e.Shift)
            {
                e.SuppressKeyPress = true;
                await SendFromInputAsync();
            }
        };

        _sendBtn = new SimpleButton { Text = "Send", Width = 90, Left = 640, Top = 9, Anchor = AnchorStyles.Right | AnchorStyles.Top };
        _sendBtn.Click += async (_, _) => await SendFromInputAsync();

        _cancelBtn = new SimpleButton { Text = "Stop", Width = 80, Left = 736, Top = 9, Enabled = false, Anchor = AnchorStyles.Right | AnchorStyles.Top };
        _cancelBtn.Click += (_, _) => _activeCts?.Cancel();

        footer.Controls.AddRange(new Control[] { _promptInput, _sendBtn, _cancelBtn });

        Controls.Add(_transcript);
        Controls.Add(footer);
        Controls.Add(header);
    }

    private void ShowAuthorizedTools()
    {
        var evaluator = new AgentPermissionEvaluator();
        var tools = _registry.GetAuthorizedDefinitions(_principal, evaluator);
        var lines = tools.Select(t => $"- {t.Name} [{t.Module}] {(t.RequiresConfirmation ? "(Requires Confirmation)" : "")}");
        AppendLine("SYSTEM", $"Authorized tools ({tools.Count}):\r\n{string.Join("\r\n", lines)}");
    }

    private async Task SendFromInputAsync()
    {
        var text = _promptInput.Text?.Trim();
        if (string.IsNullOrWhiteSpace(text)) return;
        _promptInput.Text = string.Empty;
        await SendInstructionAsync(text);
    }

    public async Task<AgentRunResult> SendInstructionAsync(string instruction)
    {
        AppendLine("YOU", instruction);
        _sendBtn.Enabled = false;
        _cancelBtn.Enabled = true;
        _statusLbl.Text = "Executing autonomous pipeline...";

        _activeCts?.Dispose();
        _activeCts = new CancellationTokenSource();

        try
        {
            var result = await _agent.RunAsync(new AgentRunRequest
            {
                Instruction = instruction,
                Principal = _principal,
                Tenant = _tenant,
                ConversationId = ConversationId
            }, _activeCts.Token);

            ConversationId = result.ConversationId;
            RenderResult(result);

            if (result.Status == AgentExecutionStatus.AwaitingConfirmation && result.PendingConfirmation != null)
            {
                var confirm = XtraMessageBox.Show(
                    this,
                    result.PendingConfirmation.HumanSummary + "\r\n\r\nDo you want to confirm and execute this operation?",
                    "Confirm AI Operation",
                    MessageBoxButtons.YesNo,
                    MessageBoxIcon.Warning);

                if (confirm == DialogResult.Yes)
                {
                    var confirmed = await _agent.ConfirmAsync(result.PendingConfirmation.Token, _principal, _activeCts.Token);
                    RenderResult(confirmed);
                    return confirmed;
                }

                AppendLine("SYSTEM", "Confirmation declined by user.");
            }

            return result;
        }
        finally
        {
            _sendBtn.Enabled = true;
            _cancelBtn.Enabled = false;
            _statusLbl.Text = $"Maximus AI Assistant | User: {_principal.UserName}";
        }
    }

    private void RenderResult(AgentRunResult res)
    {
        var traces = res.ExecutedSteps.Count > 0
            ? "\r\n  Steps: " + string.Join(" -> ", res.ExecutedSteps.Select(s => $"{s.ToolName}({s.AuthorizationOutcome})"))
            : string.Empty;
        AppendLine($"AGENT [{res.Status} · {res.DetectedModule}]", $"{res.Message}{traces}");
    }

    private void AppendLine(string speaker, string message)
    {
        _transcript.AppendText($"[{DateTime.Now:HH:mm:ss}] {speaker}: {message}\r\n\r\n");
    }
}
