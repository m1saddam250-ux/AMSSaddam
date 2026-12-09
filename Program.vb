Imports System
Imports System.Windows.Forms

Namespace CreativeAccountant
    Friend Module Program
        <STAThread>
        Sub Main()
            ApplicationConfiguration.Initialize()
            Application.Run(New DashboardForm())
        End Sub
    End Module
End Namespace
