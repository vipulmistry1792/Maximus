' ============================================================================
' WinCC VBScript: LOGIN_CHECK.vbs
' Description: Authenticates user credentials using CcsAuthControl or stored procedure
' Returns:
'   1 = Success
'   2 = Password expired / change required
'   3 = Account blocked or locked
'   4 = Invalid credentials / inactive account
' ============================================================================

Function AuthenticateUser(strUsername, strPassword)
    Dim objAuth, nStatus
    On Error Resume Next
    
    ' Option A: Using registered COM control CcsAuthControl
    Set objAuth = CreateObject("CCS.Auth.WinCC.CcsAuthControl")
    If Err.Number = 0 And Not objAuth Is Nothing Then
        nStatus = objAuth.LoginCheck(strUsername, strPassword)
        AuthenticateUser = nStatus
        Set objAuth = Nothing
        Exit Function
    End If
    
    ' Option B: Direct fallback via SQL Server Stored Procedure dbo.LOGIN_CHECK
    Err.Clear
    Dim objConn, objCmd, strConn
    strConn = "Provider=SQLOLEDB;Data Source=localhost;Initial Catalog=CCS_720;Integrated Security=SSPI;"
    
    Set objConn = CreateObject("ADODB.Connection")
    objConn.Open strConn
    
    If Err.Number <> 0 Then
        HMIRuntime.Trace "SQL Connection failed: " & Err.Description & vbCrLf
        AuthenticateUser = 4
        Exit Function
    End If
    
    Set objCmd = CreateObject("ADODB.Command")
    Set objCmd.ActiveConnection = objConn
    objCmd.CommandType = 4 ' adCmdStoredProc
    objCmd.CommandText = "dbo.LOGIN_CHECK"
    
    objCmd.Parameters.Append objCmd.CreateParameter("@ReturnValue", 3, 4) ' adInteger, adParamReturnValue
    objCmd.Parameters.Append objCmd.CreateParameter("@Username", 200, 1, 50, strUsername)
    objCmd.Parameters.Append objCmd.CreateParameter("@Password", 200, 1, 255, strPassword)
    
    objCmd.Execute
    nStatus = objCmd.Parameters("@ReturnValue").Value
    
    objConn.Close
    Set objCmd = Nothing
    Set objConn = Nothing
    
    AuthenticateUser = nStatus
End Function

Sub OnLoginButtonClick()
    Dim strUser, strPass, nResult
    strUser = HMIRuntime.Tags("txt_Username").Read
    strPass = HMIRuntime.Tags("txt_Password").Read
    
    nResult = AuthenticateUser(strUser, strPass)
    
    Select Case nResult
        Case 1
            HMIRuntime.Tags("@CurrentUser").Write strUser
            HMIRuntime.Tags("Is_Login").Write 1
            HMIRuntime.Tags("LOGIN_TIME").Write Now
            HMIRuntime.Tags("LAST_ACTIVITY_TIME").Write Now
            MsgBox "Login Successful!", vbInformation, "SCADA Security"
            
        Case 2
            MsgBox "Password has expired or first-time login. Please change your password.", vbExclamation, "Change Password Required"
            ' Open Change Password Dialog
            Dim objAuth
            Set objAuth = CreateObject("CCS.Auth.WinCC.CcsAuthControl")
            If Not objAuth Is Nothing Then
                objAuth.ShowChangePasswordDialog strUser
                Set objAuth = Nothing
            End If
            
        Case 3
            MsgBox "Account is blocked or temporarily locked due to failed attempts. Please contact Administrator.", vbCritical, "Account Locked"
            
        Case 4
            MsgBox "Invalid username or password, or account is deactivated.", vbCritical, "Authentication Failed"
            
        Case Else
            MsgBox "Authentication service error. Status: " & nResult, vbCritical, "Error"
    End Select
End Sub

