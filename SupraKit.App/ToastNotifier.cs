using System.Runtime.InteropServices;
using System.Security;
using Windows.Data.Xml.Dom;
using Windows.UI.Notifications;

namespace SupraKit.App;

/// <summary>
/// Toast do Windows (Central de Notificações) com a marca "SupraKit".
/// O ícone/nome exibido vêm do atalho do menu Iniciar com o AppUserModelID
/// <see cref="AppUserModelId"/> criado pelo instalador.
/// Em ambientes sem o atalho (ex.: rodando de uma pasta de desenvolvimento),
/// o toast ainda funciona, apenas sem o nome/ícone do app.
/// </summary>
internal static class ToastNotifier
{
    internal const string AppUserModelId = "BrunoPasseti.SupraKit";

    internal enum NotificationSound
    {
        /// <summary>Som de informação leve (padrão para avisos do dia a dia).</summary>
        Info,
        /// <summary>Som de conclusão com sucesso.</summary>
        Success,
        /// <summary>Som de alerta para falhas.</summary>
        Error,
        /// <summary>Sem som.</summary>
        Silent
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode, SetLastError = false)]
    private static extern int SetCurrentProcessExplicitAppUserModelID(string appId);

    /// <summary>Registra o AUMID do processo. Deve ser chamada no início do programa, antes de qualquer toast.</summary>
    internal static void Initialize()
    {
        try { _ = SetCurrentProcessExplicitAppUserModelID(AppUserModelId); }
        catch { /* best-effort: toast continua disponível, apenas sem a marca */ }
    }

    /// <summary>
    /// Mostra um toast do Windows com som: sucesso, falha ou informação (eventos sonoros
    /// internos do Windows, sem arquivos extras). Retorna false se algo falhar (o chamador
    /// decide o fallback; nunca lança).
    /// </summary>
    internal static bool TryShow(string title, string body, Action? onActivated, NotificationSound sound = NotificationSound.Info)
    {
        try
        {
            var safeTitle = SecurityElement.Escape(title ?? "") ?? "";
            var safeBody = SecurityElement.Escape(
                (body ?? "").Replace("\r\n", " · ").Replace('\n', ' ').Replace('\r', ' ')) ?? "";
            var audio = sound switch
            {
                NotificationSound.Silent => "<audio silent=\"true\"/>",
                NotificationSound.Success => "<audio src=\"ms-winsoundevent:Notification.Default\"/>",
                NotificationSound.Error => "<audio src=\"ms-winsoundevent:Notification.Alarm\"/>",
                _ => "<audio src=\"ms-winsoundevent:Notification.IM\"/>"
            };
            var xml = new XmlDocument();
            xml.LoadXml(
                $"<toast><visual><binding template=\"ToastGeneric\">" +
                $"<text>{safeTitle}</text><text>{safeBody}</text>" +
                $"</binding></visual>{audio}</toast>");
            var toast = new ToastNotification(xml);
            if (onActivated is not null)
            {
                toast.Activated += (_, _) =>
                {
                    try { onActivated(); } catch { /* o clique no toast nunca deve derrubar o app */ }
                };
            }
            ToastNotificationManager.CreateToastNotifier(AppUserModelId).Show(toast);
            return true;
        }
        catch
        {
            return false;
        }
    }

    internal static string ReminderXml(Reminder item, int minutes)
    {
        minutes = Math.Clamp(minutes, 1, 1440);
        var choices = string.Concat(new[] { minutes, 5, 10, 15, 30 }.Distinct().Order()
            .Select(value => $"<selection id=\"{value}\" content=\"{value} min\"/>"));
        return $"""
            <toast scenario="{(item.Loop ? "alarm" : "reminder")}" duration="long">
              <visual>
                <binding template="ToastGeneric">
                  <text>{SecurityElement.Escape(item.Name)}</text>
                  <text>{SecurityElement.Escape(item.Note)}</text>
                </binding>
              </visual>
              <actions>
                <input id="minutes" type="selection" defaultInput="{minutes}">{choices}</input>
                <action activationType="foreground" arguments="snooze" hint-inputId="minutes" content="Soneca"/>
                <action activationType="foreground" arguments="dismiss" content="Dispensar"/>
              </actions>
              <audio silent="true"/>
            </toast>
            """;
    }

    internal static Action? TryShowReminder(Reminder item, int minutes, Action open, Action<int?> close)
    {
        try
        {
            var notifier = ToastNotificationManager.CreateToastNotifier(AppUserModelId);
            if (notifier.Setting != NotificationSetting.Enabled) return null;
            var xml = new XmlDocument();
            xml.LoadXml(ReminderXml(item, minutes));
            var toast = new ToastNotification(xml) { Tag = Guid.NewGuid().ToString("N")[..16], Group = "Reminders" };
            toast.Activated += (_, args) =>
            {
                if (args is ToastActivatedEventArgs { Arguments: "dismiss" }) close(null);
                else if (args is ToastActivatedEventArgs { Arguments: "snooze" } activation)
                {
                    var selected = activation.UserInput.TryGetValue("minutes", out var value)
                        && int.TryParse(value as string, out int delay) ? delay : minutes;
                    close(Math.Clamp(selected, 1, 1440));
                }
                else open();
            };
            toast.Failed += (_, args) => AppLogger.Error("Lembrete", args.ErrorCode.Message, args.ErrorCode);
            notifier.Show(toast);
            return () =>
            {
                try
                {
                    notifier.Hide(toast);
                    ToastNotificationManager.History.Remove(toast.Tag, toast.Group, AppUserModelId);
                }
                catch (Exception ex) { AppLogger.Error("Lembrete", ex.Message, ex); }
            };
        }
        catch (Exception ex)
        {
            AppLogger.Error("Lembrete", ex.Message, ex);
            return null;
        }
    }
}
