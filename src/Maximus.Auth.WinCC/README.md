# Maximus.Auth.WinCC — Siemens WinCC Authentication & Password Management Control

Industrial .NET-based User Authentication and Password Management Control designed for seamless integration into Siemens WinCC SCADA applications (WinCC Classic V7.x / V8.x and WinCC Professional).

---

## 1. Architecture Overview

- **Embedded WinCC UserControl**: Windows Forms UserControl (`CcsAuthControl`) hosting modern WPF touch-friendly views via `ElementHost`.
- **COM Interop**: Registered via `Register-WinCC-Control.bat` (`RegAsm.exe /codebase /tlb`) to expose ProgID `Maximus.Auth.WinCC.CcsAuthControl` directly to WinCC Graphics Designer and VBScript.
- **Security & Cryptography**: Transparent migration from legacy SHA-1 to PBKDF2-HMAC-SHA256 (100,000 iterations, 32-byte cryptographically secure salt).
- **Configuration Hierarchy**: Standard `Maximus.Auth.WinCC.ini` with auto-resolution order matching `Maximus.Reporting.WinCC`.
- **21 CFR Part 11 Audit Trail**: All authentication events, password updates, and administrative overrides are committed to `dbo.AuditLog` via `dbo.usp_LogAudit`.

---

## 2. Configuration (`Maximus.Auth.WinCC.ini`)

Place `Maximus.Auth.WinCC.ini` in the control directory or the WinCC project root:

```ini
[Database]
ConnectionString = Server=localhost;Database=CCS_720;Integrated Security=True;TrustServerCertificate=True;
CommandTimeoutSeconds = 30

[WinCC]
Station = CCS720SERVER
AutoLogoutMinutes = 15
SyncWinCcTags = true

[Security]
DefaultGroupId = 1
RequireCurrentPasswordOnChange = true
```

---

## 3. Registration in WinCC

1. Open PowerShell or Command Prompt as **Administrator**.
2. Run `Register-WinCC-Control.bat`:
   ```cmd
   cd D:\Maximus_Fixed_170826 (4)\Maximus\src\Maximus.Auth.WinCC\bin\Release
   Register-WinCC-Control.bat
   ```
3. Open **WinCC Graphics Designer**:
   - In the Object Palette, select **.NET Controls** -> **Add/Remove Controls**.
   - Check `CcsAuthControl`.
   - Drag and drop `CcsAuthControl` onto any PDL picture (e.g., `@Login.pdl`).

---

## 4. WinCC VBScript Integration

### Authenticate via VBScript (`LOGIN_CHECK`)

```vbscript
Dim objAuth, nStatus
Set objAuth = CreateObject("Maximus.Auth.WinCC.CcsAuthControl")
nStatus = objAuth.LoginCheck("operator1", "Password#123")

Select Case nStatus
    Case 1 ' Success
        MsgBox "Welcome, " & objAuth.CurrentDisplayName
    Case 2 ' Password change required
        objAuth.ShowChangePasswordDialog "operator1"
    Case 3 ' Account locked / blocked
        MsgBox "Account is locked: " & objAuth.LastErrorMessage
    Case 4 ' Invalid credentials
        MsgBox "Invalid username or password"
End Select
Set objAuth = Nothing
```

### Open Dialogs from WinCC Ribbon / Buttons

```vbscript
' Open Modern Login Dialog
objAuth.ShowLoginDialog

' Open User Management
objAuth.ShowUserManagementDialog

' Open Security Policy Settings
objAuth.ShowSecuritySettingsDialog

' Open Audit Log Viewer
objAuth.ShowAuditLogDialog

' Log Out
objAuth.Logout
```

---

## 5. WinCC Internal Tag Synchronization

When `SyncWinCcTags = true`, `CcsAuthControl` automatically updates internal SCADA tags:

| WinCC Tag | Type | Description |
|---|---|---|
| `@CurrentUser` | Text tag 16-bit | Active operator username |
| `Is_Login` | Binary tag | 1 when logged in, 0 on logout |
| `Group_Id` | Signed 16-bit | User permission group |
| `LOGIN_TIME` | Text / DateTime | Timestamp of successful login |
| `LAST_ACTIVITY_TIME` | Text / DateTime | Updated on operator interaction |
| `LOGOUT_TIME` | Text / DateTime | Timestamp of session termination |
| `LOGOUT_TYPE` | Text tag | "USER" or "TIMEOUT" |

