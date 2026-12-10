using System.Xml.Linq;
using SupraKit.App;

namespace SupraKit.Tests;

[TestClass]
public sealed class WindowsStartupTests
{
    [TestMethod]
    public void DeletingAnAbsentTaskDoesNotFailStartupConfiguration()
    {
        dynamic service = Activator.CreateInstance(Type.GetTypeFromProgID("Schedule.Service", true)!)!;
        object? folder = null;
        try
        {
            service.Connect();
            folder = service.GetFolder(@"\");
            WindowsStartup.DeleteIfPresent(folder, $"SupraKit-Test-Absent-{Guid.NewGuid():N}");
        }
        finally
        {
            if (folder is not null) System.Runtime.InteropServices.Marshal.FinalReleaseComObject(folder);
            System.Runtime.InteropServices.Marshal.FinalReleaseComObject((object)service);
        }
    }

    [TestMethod]
    public void WindowsTaskSchedulerAcceptsTheTaskDefinitionWithoutRegisteringIt()
    {
        dynamic service = Activator.CreateInstance(Type.GetTypeFromProgID("Schedule.Service", true)!)!;
        object? definition = null;
        try
        {
            service.Connect();
            definition = service.NewTask(0);
            dynamic task = definition;
            using var identity = System.Security.Principal.WindowsIdentity.GetCurrent();
            task.XmlText = WindowsStartup.BuildTaskXml(@"C:\Program Files\SupraKit\SupraKit.exe", identity.User!.Value);
            Assert.AreEqual(@"C:\Program Files\SupraKit\SupraKit.exe", (string)task.Actions.Item(1).Path);
        }
        finally
        {
            if (definition is not null) System.Runtime.InteropServices.Marshal.FinalReleaseComObject(definition);
            System.Runtime.InteropServices.Marshal.FinalReleaseComObject((object)service);
        }
    }

    [TestMethod]
    public void TaskRunsElevatedInTheCurrentUsersInteractiveSession()
    {
        var xml = XDocument.Parse(WindowsStartup.BuildTaskXml(@"C:\Program Files\SupraKit\SupraKit.exe", "S-1-5-21-123"));
        XNamespace ns = "http://schemas.microsoft.com/windows/2004/02/mit/task";
        var trigger = xml.Descendants(ns + "LogonTrigger").Single();
        var principal = xml.Descendants(ns + "Principal").Single();
        Assert.AreEqual("S-1-5-21-123", trigger.Element(ns + "UserId")!.Value);
        Assert.AreEqual("S-1-5-21-123", principal.Element(ns + "UserId")!.Value);
        Assert.AreEqual("InteractiveToken", principal.Element(ns + "LogonType")!.Value);
        Assert.AreEqual("HighestAvailable", principal.Element(ns + "RunLevel")!.Value);
    }

    [TestMethod]
    public void TaskAllowsBatteryAndUnlimitedRuntimeAndPreservesExecutablePath()
    {
        const string exe = @"C:\Program Files\Supra & Kit\SupraKit.exe";
        var xml = XDocument.Parse(WindowsStartup.BuildTaskXml(exe, "S-1-5-21-123"));
        XNamespace ns = "http://schemas.microsoft.com/windows/2004/02/mit/task";
        string Value(string name) => xml.Descendants(ns + name).Single().Value;
        Assert.AreEqual("false", Value("DisallowStartIfOnBatteries"));
        Assert.AreEqual("false", Value("StopIfGoingOnBatteries"));
        Assert.AreEqual("PT0S", Value("ExecutionTimeLimit"));
        Assert.AreEqual("IgnoreNew", Value("MultipleInstancesPolicy"));
        Assert.AreEqual(exe, Value("Command"));
        Assert.AreEqual(Path.GetDirectoryName(exe), Value("WorkingDirectory"));
    }
}
