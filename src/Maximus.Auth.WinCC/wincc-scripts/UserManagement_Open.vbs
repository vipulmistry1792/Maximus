' ============================================================================
' WinCC VBScript: UserManagement_Open.vbs
' Description: Opens User Administration Dialog from WinCC screen button
' ============================================================================

Sub OnUserAdminButtonClick()
    Dim nGroup
    nGroup = HMIRuntime.Tags("Group_Id").Read
    
    ' Restrict to Administrator / Supervisor group (e.g. Group 1 or 2)
    If nGroup > 2 Then
        MsgBox "Access Denied: Administrator rights required for User Management.", vbExclamation, "Security"
        Exit Sub
    End If
    
    On Error Resume Next
    Dim objAuth
    Set objAuth = CreateObject("CCS.Auth.WinCC.CcsAuthControl")
    If Err.Number = 0 And Not objAuth Is Nothing Then
        objAuth.ShowUserManagementDialog
        Set objAuth = Nothing
    Else
        MsgBox "Could not instantiate CcsAuthControl: " & Err.Description, vbCritical, "Error"
    End If
End Sub

