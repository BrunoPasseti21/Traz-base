using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Xml.Linq;

namespace SupraKit.App;

internal static class WindowsStartup
{
    internal static string BuildTaskXml(string executablePath, string userSid)
    {
        XNamespace ns = "http://schemas.microsoft.com/windows/2004/02/mit/task";
        XElement Element(string name, object value) => new(ns + name, value);
        return new XDocument(new XElement(ns + "Task", new XAttribute("version", "1.2"),
            Element("Triggers", Element("LogonTrigger", new object[] {
                Element("Enabled", "true"), Element("UserId", userSid) })),
            Element("Principals", new XElement(ns + "Principal", new XAttribute("id", "Author"),
                Element("UserId", userSid), Element("LogonType", "InteractiveToken"),
                Element("RunLevel", "HighestAvailable"))),
            Element("Settings", new object[] {
                Element("MultipleInstancesPolicy", "IgnoreNew"),
                Element("DisallowStartIfOnBatteries", "false"),
                Element("StopIfGoingOnBatteries", "false"),
                Element("StartWhenAvailable", "true"),
                Element("ExecutionTimeLimit", "PT0S") }),
            new XElement(ns + "Actions", new XAttribute("Context", "Author"),
                Element("Exec", new object[] { Element("Command", executablePath),
                    Element("WorkingDirectory", Path.GetDirectoryName(executablePath)!) })))).ToString();
    }

    internal static void SetEnabled(bool enabled, string executablePath)
    {
        // A API COM informa falhas por exceção e permite remover tarefas ausentes sem
        // depender de mensagens do schtasks, que variam com o idioma do Windows.
        dynamic service = Activator.CreateInstance(Type.GetTypeFromProgID("Schedule.Service", throwOnError: true)!)!;
        object? folderObject = null;
        object? registeredTask = null;
        try
        {
            service.Connect();
            folderObject = service.GetFolder(@"\");
            dynamic folder = folderObject;
            if (enabled)
            {
                using var identity = WindowsIdentity.GetCurrent();
                var sid = identity.User?.Value ?? throw new InvalidOperationException("Não foi possível identificar o usuário do Windows.");
                // TASK_CREATE_OR_UPDATE = 6; TASK_LOGON_INTERACTIVE_TOKEN = 3.
                registeredTask = folder.RegisterTask("SupraKit", BuildTaskXml(executablePath, sid), 6, sid, null, 3, null);
            }
            else
            {
                DeleteIfPresent(folder, "SupraKit");
            }
            try { DeleteIfPresent(folder, "TrazBase"); }
            catch (COMException ex) { AppLogger.Error("Inicialização com o Windows", "Falha ao remover tarefa legada", ex); }
        }
        finally
        {
            if (registeredTask is not null) Marshal.FinalReleaseComObject(registeredTask);
            if (folderObject is not null) Marshal.FinalReleaseComObject(folderObject);
            Marshal.FinalReleaseComObject((object)service);
        }
    }

    internal static void DeleteIfPresent(dynamic folder, string name)
    {
        try { folder.DeleteTask(name, 0); }
        // O interop pode traduzir HRESULT_FROM_WIN32(ERROR_FILE_NOT_FOUND)
        // para FileNotFoundException em vez de COMException.
        catch (Exception ex) when (ex.HResult == unchecked((int)0x80070002)) { }
    }
}
