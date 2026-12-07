Imports atcUtility
Imports MapWinUtility
Imports atcData
Imports System.Xml

Public Class clsBatchUtil

    'Public Shared WDMDownload As String = ""
    Public Shared SiteInfoDir As String = ""
    Public StationList As atcCollection 'of Station IDs as strings

    Private Shared Property XML(ByVal aStationList As atcCollection, Optional ByVal Args As atcDataAttributes = Nothing) As String
        Get
            Dim lGetNewest As Boolean = False
            If Args IsNot Nothing Then
                lGetNewest = Args.GetValue("GetNewest", False)
            End If
            Dim lCacheBehavior As String = ""
            If lGetNewest Then
                lCacheBehavior = "<GetEvenIfCached>" & lGetNewest & "</GetEvenIfCached>" & vbCrLf
            End If
            Dim lCacheFolder As String = "C:\Basins\cache\"
            If Args IsNot Nothing Then
                lCacheFolder = Args.GetValue("CacheFolder", lCacheFolder)
            End If
            Dim lXML As String = "<function name='GetNWISDailyDischarge'>" & vbCrLf
            lXML &= "<arguments>" & vbCrLf
            'lXML &= "<SaveWDM>" & WDMDownload & "</SaveWDM>"
            lXML &= "<SaveIn>" & SiteInfoDir & "</SaveIn>"
            lXML &= "<CacheFolder>" & lCacheFolder & "</CacheFolder>"
            'lXML &= "<CacheFolder>C:\dev\Basins40\cache\</CacheFolder>"
            If Not String.IsNullOrEmpty(lCacheBehavior) Then
                lXML &= lCacheBehavior & vbCrLf
            End If
            For Each lStation As String In aStationList
                lXML &= "<stationid>" & lStation & "</stationid>" & vbCrLf
            Next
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

    Public Shared Sub DownloadData(ByVal aStationList As atcCollection, Optional ByVal Args As atcDataAttributes = Nothing)
        System.Windows.Forms.Cursor.Current = System.Windows.Forms.Cursors.WaitCursor
        Logger.Status("SHOW")
        Logger.Status("Downloading with hydrologic_toolbox_data_retrieval_cli.exe")
        Dim lQuery As String = XML(aStationList, Args)
        'Dim lResult As String = atcD4EMLauncher.Execute(lQuery)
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
            Logger.Dbg("QueryResult:Nothing")
        Else
            Logger.Dbg("QueryResult:" & lResult)
            Dim lSilentSuccess As Boolean = lResult.ToLower.Contains("<success />")
            If lSilentSuccess Then
                lResult = lResult.Replace("<success />", "").Trim
                Logger.Dbg("QueryResultTrimmed:" & lResult)
            End If
            If lResult.Length = 0 Then
                If lSilentSuccess Then Logger.Msg("Download Complete", "Data Download")
            ElseIf lResult.Contains("<success>") Then
                If lResult.Contains("type=""CSV""") Then
                    lResult = lResult.Replace("type=""CSV""", "type=""USGS CSV""")
                End If
            Else
                Logger.Msg(atcUtility.ReadableFromXML(lResult), "Data Download")
            End If
        End If
        Logger.Status("HIDE")
        System.Windows.Forms.Cursor.Current = System.Windows.Forms.Cursors.Default
    End Sub

    Public Shared Function ReadTSFromRDB(ByVal aRDBFile As String, Optional ByVal aFindThese As atcDataAttributes = Nothing) As atcTimeseriesGroup
        Dim lRDBReader As New atcTimeseriesRDB.atcTimeseriesRDB()
        Dim lGroup As atcTimeseriesGroup = Nothing
        If lRDBReader.Open(aRDBFile) Then
            lGroup = New atcTimeseriesGroup()
            Dim lConsFind As String = aFindThese.GetValue("Constituent", "").ToString().ToLower()
            Dim lArrNames() As String
            If Not String.IsNullOrEmpty(lConsFind) Then
                lArrNames = lConsFind.Split(",")
                Dim lCons As String
                For Each lTS As atcTimeseries In lRDBReader.DataSets
                    lCons = lTS.Attributes.GetValue("Constituent").ToString
                    For Each lName As String In lArrNames
                        lName = lName.Trim()
                        If Not String.IsNullOrEmpty(lName) AndAlso String.Compare(lCons, lName, True) = 0 Then
                            lGroup.Add(lTS.Clone)
                            Exit For
                        End If
                    Next
                Next
            End If
        End If
        lRDBReader.Clear()
        lRDBReader = Nothing
        Return lGroup
    End Function

    Public Shared Function ReadTSFromCSV(ByVal aCSVFile As String, Optional ByVal aFindThese As atcDataAttributes = Nothing) As atcTimeseriesGroup
        Dim lCSVReader As New atcTimeseriesCSV_USGS.atcTimeseriesCSV_USGS()
        Dim lGroup As atcTimeseriesGroup = Nothing
        Try
            If lCSVReader.Open(aCSVFile) Then
                lGroup = New atcTimeseriesGroup()
                Dim lConsFind As String = aFindThese.GetValue("Constituent", "").ToString().ToLower()
                Dim lArrNames() As String
                If Not String.IsNullOrEmpty(lConsFind) Then
                    lArrNames = lConsFind.Split(",")
                    Dim lCons As String
                    For Each lTS As atcTimeseries In lCSVReader.DataSets
                        lCons = lTS.Attributes.GetValue("Constituent").ToString
                        For Each lName As String In lArrNames
                            lName = lName.Trim()
                            If Not String.IsNullOrEmpty(lName) AndAlso String.Compare(lCons, lName, True) = 0 Then
                                lGroup.Add(lTS.Clone)
                                Exit For
                            End If
                        Next
                    Next
                End If
            End If
        Catch ex As Exception
            'Logger.Dbg("Exception:" & ex.Message & vbCrLf &
            '           "Traceback:" & ex.StackTrace & vbCrLf &
            '           "Specification:'" & aSpecification & "'" & vbCrLf &
            '           "SpecificationNew:" & aNewSource.Specification & vbCrLf &
            '           "Source Name:" & aNewSource.Name)
            Logger.Msg("Problem reading data from specified file: " & aCSVFile)
        End Try
        lCSVReader.Clear()
        lCSVReader = Nothing
        Return lGroup
    End Function

    Public Shared Function BuildStationsInfo(ByVal aDataGroup As atcTimeseriesGroup) As ArrayList
        Dim lStationsInfo As New atcUtility.atcCollection()
        Dim lStationInfo As String = ""
        Dim loc As String
        Dim lDA As String
        Dim lFrom As String
        For Each lTser As atcTimeseries In aDataGroup
            With lTser.Attributes
                loc = .GetValue("Location")
                lDA = .GetValue("Drainage Area", "")
                lFrom = .GetValue("History 1")
                If Not String.IsNullOrEmpty(lFrom) Then
                    lFrom = lFrom.Substring("read from ".Length)
                End If

                lStationInfo = "Station" & vbTab & loc & "," & lDA & "," & lFrom
                If Not lStationsInfo.Keys.Contains(loc) Then
                    lStationsInfo.Add(loc, lStationInfo)
                End If
            End With
        Next
        Return lStationsInfo
    End Function
End Class
