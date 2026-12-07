Imports atcData
Imports atcUtility
Imports MapWinUtility
Imports System.Xml

Public Class clsBatchUnitStation
    Public StationID As String
    'Public DataSource As atcTimeseriesRDB.atcTimeseriesRDB
    Public DataSource As atcTimeseriesSource
    Public BFInputs As atcDataAttributes = New atcDataAttributes() 'Batch File Inputs
    Public Message As String = ""
    Public NeedToDownloadData As Boolean = True
    Public StationDrainageArea As Double = -99
    Public StationDataFilename As String = ""
    Public SiteInfoDir As String = ""

    Private pStreamFlowData As atcTimeseries

    Public Property StreamFlowData() As atcTimeseries
        Get
            If DataSource IsNot Nothing Then
                Dim lArg As New atcDataAttributes
                lArg.Add("Constituent", "streamflow")
                Dim lGroup As atcTimeseriesGroup = GetTS(lArg)
                If lGroup Is Nothing OrElse lGroup.Count = 0 Then
                    lArg.Clear()
                    lArg.Add("Constituent", "FLOW")
                    lGroup = GetTS(lArg)
                End If
                If lGroup IsNot Nothing AndAlso lGroup.Count > 0 Then
                    pStreamFlowData = lGroup(0)
                Else
                    pStreamFlowData = Nothing
                End If
                Return pStreamFlowData
            Else
                Return Nothing
            End If
        End Get
        Set(ByVal value As atcTimeseries)
            pStreamFlowData = value
        End Set
    End Property

    Public Sub New()
    End Sub

    Public Sub New(ByVal aArgs As atcDataAttributes)
        If aArgs IsNot Nothing Then BFInputs = aArgs
    End Sub

    Public Function DoBaseFlowSeparation() As Boolean
        Dim lSuccess As Boolean = True

        If lSuccess Then
            Message = "SUCCESS"
        End If

        Return lSuccess
    End Function

    Private Property XML() As String
        Get
            If String.IsNullOrEmpty(StationID) Then Return ""
            Dim lXML As String = "<function name='GetNWISDailyDischarge'>" & vbCrLf
            lXML &= "<arguments>" & vbCrLf
            'lXML &= "<SaveWDM>" & WDMDownload & "</SaveWDM>"
            lXML &= "<SaveIn>" & SiteInfoDir & "</SaveIn>"
            lXML &= "<CacheFolder>C:\Basins\cache\</CacheFolder>"
            lXML &= "<stationid>" & StationID & "</stationid>" & vbCrLf
            lXML &= "<clip>False</clip>"
            lXML &= "<merge>False</merge>"
            lXML &= "<joinattributes>true</joinattributes>"
            lXML &= "</arguments>"
            lXML &= "</function>"
            Return lXML
        End Get
        Set(ByVal value As String)
        End Set
    End Property

    Public Sub DownloadData()
        'Logger.Status("LABEL TITLE BASINS Data Download")
        Dim lXML As String = XML()
        If String.IsNullOrEmpty(lXML) Then
            Message = "Error: Station is not set, no download."
            Return
        End If
        'Dim lResult As String = atcD4EMLauncher.Execute(XML())
        Dim lQuery As String = lXML
        Dim lResult As String = Nothing
        Dim lPathChar As String = IO.Path.DirectorySeparatorChar

        'pbd adding for new API here
        Dim lWaterToolboxExe As String = IO.Path.Combine(PathNameOnly(Reflection.Assembly.GetEntryAssembly.Location), "hydrologic_toolbox_data_retrieval_cli") & lPathChar & "hydrologic_toolbox_data_retrieval_cli.exe"
        If Not FileExists(lWaterToolboxExe) Then
            lWaterToolboxExe = FindFile("Please Locate hydrologic_toolbox_data_retrieval_cli.exe", "hydrologic_toolbox_data_retrieval_cli.exe")  'hard code for debug
        End If
        If IO.File.Exists(lWaterToolboxExe) Then
            If lWaterToolboxExe.ToLowerInvariant().EndsWith("hydrologic_toolbox_data_retrieval_cli.exe") Then
                'need code here to turn the XML query into the args needed for hydrologic_toolbox_data_retrieval_cli
                lQuery = " xml-compat --debug-log hydrologic_toolbox_data_retrieval_cli_debug.log --xml " & lQuery
                Dim lArgs As String = lQuery
                'do some string manipulations for compatibility
                lArgs = ReplaceString(lArgs, "<fun", """<fun")
                lArgs = ReplaceString(lArgs, "</function>", "</function>""")
                Dim lProcess As New System.Diagnostics.Process
                With lProcess.StartInfo
                    .FileName = lWaterToolboxExe
                    .WorkingDirectory = IO.Path.GetDirectoryName(lWaterToolboxExe)
                    .CreateNoWindow = True
                    .UseShellExecute = False
                    If Not String.IsNullOrEmpty(lArgs) Then .Arguments = lArgs
                    .RedirectStandardOutput = True
                    .RedirectStandardError = True
                    Dim q As New System.Text.StringBuilder
                    lProcess.Start()
                    Logger.Dbg(lArgs, "Debug")
                    q.Append(lProcess.StandardOutput.ReadToEnd())
                    While Not lProcess.HasExited
                        q.Append(lProcess.StandardOutput.ReadToEnd())
                    End While
                    lResult = q.ToString()
                    Logger.Dbg(lResult, "Debug")
                End With
            End If
        End If

        If lResult Is Nothing Then
            Message = "QueryResult:Nothing"
        Else
            Message = "QueryResult:" & lResult
            Dim lSilentSuccess As Boolean = lResult.ToLower.Contains("<success />")
            If lSilentSuccess Then
                lResult = lResult.Replace("<success />", "").Trim
                Message = "QueryResultTrimmed:" & lResult
            End If
            If lResult.Length = 0 Then
                If lSilentSuccess Then Message = "Download Complete"
            ElseIf lResult.Contains("<success>") Then
                'open it in the main program
            Else
                Message = atcUtility.ReadableFromXML(lResult)
            End If

            'Dim lBaseFilename As String = "NWIS_discharge_" & StationID & ".rdb" 
            Dim lBaseFilename As String = "discharge_" & StationID & ".csv"   'from new api
            'Dim lDataFilename As String = IO.Path.Combine(SiteInfoDir, "NWIS\" & lBaseFilename)
            Dim lDataFilename As String = IO.Path.Combine(SiteInfoDir, lBaseFilename)
            If IO.File.Exists(lDataFilename) Then
                StationDataFilename = lDataFilename
            Else
                StationDataFilename = ""
            End If

            If Not String.IsNullOrEmpty(StationDataFilename) Then
                If FileExt(StationDataFilename).ToLower = "rdb" Then
                    DataSource = New atcTimeseriesRDB.atcTimeseriesRDB()
                Else
                    DataSource = New atcTimeseriesCSV_USGS.atcTimeseriesCSV_USGS()
                End If

                If DataSource.Open(StationDataFilename) Then
                    NeedToDownloadData = False
                Else
                    DataSource.Clear()
                    DataSource = Nothing
                    NeedToDownloadData = True
                    StationDataFilename = ""
                End If
            End If

        End If
    End Sub

    Public Sub ReadData()
        If DataSource Is Nothing Then
            'DataSource = New atcTimeseriesRDB.atcTimeseriesRDB()
            DataSource = New atcTimeseriesSource
        Else
            DataSource.Clear()
        End If

        If DataSource.Open(StationDataFilename) Then
            NeedToDownloadData = False
        Else
            DataSource.Clear()
            DataSource = Nothing
            NeedToDownloadData = True
            StationDataFilename = ""
        End If
    End Sub
    Public Function GetTS(ByVal aFindThese As atcDataAttributes) As atcTimeseriesGroup
        'If DataSource Is Nothing OrElse aRDBFile <> StationDataFilename Then DataSource = New atcTimeseriesRDB.atcTimeseriesRDB()
        If aFindThese Is Nothing Then
            If DataSource IsNot Nothing Then
                Return DataSource.DataSets
            Else
                Return Nothing
            End If
        End If
        Dim lGroup As New atcTimeseriesGroup
        Dim lCons As String
        Dim lConsFind As String = aFindThese.GetValue("Constituent", "").ToString.ToLower()
        For Each lTS As atcTimeseries In DataSource.DataSets
            lCons = lTS.Attributes.GetValue("Constituent").ToString.ToLower()
            If lCons = lConsFind Then
                lGroup.Add(lTS)
            End If
        Next

        Return lGroup
    End Function

    Public Sub Clear()
        For Each lTs As atcTimeseries In DataSource.DataSets
            If lTs IsNot Nothing Then
                lTs.Clear()
                lTs = Nothing
            End If
        Next
        DataSource.Clear()
        DataSource = Nothing
        BFInputs.Clear()
    End Sub

End Class
