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

    internal static string ReminderXml(Reminder item, int minutes, int sound, bool custom = false)
    {
        minutes = Math.Clamp(minutes, 1, 1440);
        var alarm = Math.Clamp(sound, 0, 9) + 1;
        var suffix = alarm == 1 ? "" : alarm.ToString(System.Globalization.CultureInfo.InvariantCulture);
        var choices = string.Concat(new[] { minutes, 5, 10, 15, 30 }.Distinct().Order()
            .Select(value => $"<selection id=\"{value}\" content=\"{value} min\"/>"));
        var audio = custom ? "<audio silent=\"true\"/>"
            : $"<audio src=\"ms-winsoundevent:Notification.Looping.Alarm{suffix}\" loop=\"{(item.Loop ? "true" : "false")}\"/>";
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
                <action activationType="{(custom ? "foreground" : "system")}" arguments="snooze" hint-inputId="minutes" content="Soneca"/>
                <action activationType="{(custom ? "foreground" : "system")}" arguments="dismiss" content="Dispensar"/>
              </actions>
              {audio}
            </toast>
            """;
    }

    internal static bool TryShowReminder(Reminder item, int minutes, int sound, Action open, Action failed,
        Action<int>? snooze = null, Action? stop = null)
    {
        try
        {
            var notifier = ToastNotificationManager.CreateToastNotifier(AppUserModelId);
            if (notifier.Setting != NotificationSetting.Enabled) return false;
            var xml = new XmlDocument();
            xml.LoadXml(ReminderXml(item, minutes, sound, snooze != null));
            var toast = new ToastNotification(xml);
            toast.Activated += (_, args) =>
            {
                stop?.Invoke();
                if (stop != null && args is ToastActivatedEventArgs { Arguments: "dismiss" }) return;
                if (snooze != null && args is ToastActivatedEventArgs { Arguments: "snooze" } activation)
                {
                    var selected = activation.UserInput.TryGetValue("minutes", out var value)
                        && int.TryParse(value as string, out int delay) ? delay : minutes;
                    snooze(Math.Clamp(selected, 1, 1440));
                }
                else open();
            };
            if (stop != null) toast.Dismissed += (_, _) => stop();
            toast.Failed += (_, args) =>
            {
                stop?.Invoke();
                AppLogger.Error("Lembrete", args.ErrorCode.Message, args.ErrorCode);
                failed();
            };
            notifier.Show(toast);
            return true;
        }
        catch (Exception ex)
        {
            AppLogger.Error("Lembrete", ex.Message, ex);
            return false;
        }
    }
}
