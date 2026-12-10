' ============================================================================
' WinCC VBScript: AutoLogout_Check.vbs
' Description: Scheduled WinCC Global Script (runs every 1 minute)
' Checks for user inactivity and automatically logs out operator.
' ============================================================================

Sub CheckAutoLogout()
    Dim bLoggedIn, dtLastActivity, nTimeoutMin, nDiffMin
    
    bLoggedIn = HMIRuntime.Tags("Is_Login").Read
    If bLoggedIn <> 1 Then Exit Sub
    
    dtLastActivity = HMIRuntime.Tags("LAST_ACTIVITY_TIME").Read
    If IsDate(dtLastActivity) = False Then Exit Sub
    
    nTimeoutMin = 15 ' Default 15 minutes, or read from SecuritySettings / CcsAuthControl
    nDiffMin = DateDiff("n", dtLastActivity, Now)
    
    If nDiffMin >= nTimeoutMin Then
        HMIRuntime.Trace "Auto-logout triggered due to inactivity (" & nDiffMin & " min)." & vbCrLf
        
        ' Perform Logout
        HMIRuntime.Tags("@CurrentUser").Write ""
        HMIRuntime.Tags("Is_Login").Write 0
        HMIRuntime.Tags("Group_Id").Write 0
        HMIRuntime.Tags("LOGOUT_TIME").Write Now
        HMIRuntime.Tags("LOGOUT_TYPE").Write "TIMEOUT"
        
        ' Log audit via CcsAuthControl if available
        On Error Resume Next
        Dim objAuth
        Set objAuth = CreateObject("CCS.Auth.WinCC.CcsAuthControl")
        If Not objAuth Is Nothing Then
            objAuth.Logout
            Set objAuth = Nothing
        End If
    End If
End Sub

