using System.Diagnostics;
using System.Media;
using System.Globalization;

namespace SupraKit.App;

internal sealed partial class MainForm
{
    private Control _reminderView = null!;
    private Form? _activeAlert;
    private readonly HashSet<Reminder> _failedNotifications = [];
    private readonly System.Windows.Forms.Timer _reminderClock = new() { Interval = 1000 };

    private Control BuildReminderView()
    {
        var page = new Panel { Dock = DockStyle.Fill, Padding = new Padding(26, 10, 26, 10) };
        var header = BuildHeader("Lembrete", "Os avisos funcionam com o SupraKit aberto, inclusive na bandeja.");
        header.Dock = DockStyle.Top;
        header.Height = 96;
        page.Controls.Add(ReminderEditor(_settings));
        page.Controls.Add(header);
        _reminderClock.Tick += (_, _) => CheckReminders();
        HandleCreated += (_, _) => _reminderClock.Start();
        if (IsHandleCreated) _reminderClock.Start();
        Disposed += (_, _) =>
        {
            _reminderClock.Dispose();
            _activeAlert?.Dispose();
        };
        return page;
    }

    private static TableLayoutPanel ReminderPanel() => new()
    {
        Dock = DockStyle.Fill, AutoScroll = true, ColumnCount = 1,
        ColumnStyles = { new ColumnStyle(SizeType.Percent, 100) },
        Padding = new Padding(16), BackColor = Surface, Font = UiTypography.Body(10)
    };

    private static SmoothLabel Caption(string text) => new()
    {
        Text = text, AutoSize = true, Font = UiTypography.BodySemibold(10), Margin = new Padding(3, 8, 3, 2)
    };

    private static RoundedButton ReminderButton(string text, Action click)
    {
        var button = new RoundedButton
        {
            Text = text, Font = UiTypography.BodySemibold(10), Size = new Size(134, 36),
            FlatStyle = FlatStyle.Flat, BackColor = Color.FromArgb(31, 111, 235), ForeColor = Color.White
        };
        button.Click += (_, _) => click();
        return button;
    }

    private static FlowLayoutPanel ReminderRow(params Control[] controls)
    {
        var row = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Top, Margin = Padding.Empty };
        row.Controls.AddRange(controls);
        return row;
    }

    internal static void ApplyReminderInputTheme(Control field, bool dark)
    {
        field.BackColor = dark ? Color.FromArgb(43, 53, 69) : Color.FromArgb(249, 251, 254);
        field.ForeColor = dark ? Color.FromArgb(232, 237, 245) : Ink;
    }

    internal static Control ReminderEditor(AppSettings settings)
    {
        var panel = ReminderPanel();
        var list = new ComboBox { Dock = DockStyle.Top, DropDownStyle = ComboBoxStyle.DropDownList };
        var name = new TextBox { Dock = DockStyle.Top, MaxLength = 100 };
        var note = ReminderNote();
        var time = new MaskedTextBox("00:00")
        {
            Culture = CultureInfo.InvariantCulture, Width = 100, TextAlign = HorizontalAlignment.Center,
            InsertKeyMode = InsertKeyMode.Overwrite, AccessibleName = "Horário"
        };
        bool ReadTime(out TimeOnly value) =>
            TimeOnly.TryParseExact(time.Text, "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out value);
        time.KeyDown += (_, e) =>
        {
            if (e.KeyCode is not (Keys.Up or Keys.Down) || !ReadTime(out var value)) return;
            int step = e.KeyCode == Keys.Up ? 1 : -1;
            bool hours = time.SelectionStart < 3;
            time.Text = (hours ? value.AddHours(step) : value.AddMinutes(step)).ToString("HH:mm", CultureInfo.InvariantCulture);
            time.Select(hours ? 0 : 3, 2);
            e.SuppressKeyPress = true;
        };
        var days = new[] { "Dom", "Seg", "Ter", "Qua", "Qui", "Sex", "Sáb" }
            .Select(day => new ThemedCheckBox { BackColor = Color.Transparent, Text = day, AutoSize = true }).ToArray();
        var loop = new ThemedCheckBox { BackColor = Color.Transparent, Text = "Som contínuo até dispensar ou usar a soneca", AutoSize = true };
        var remove = ReminderButton("Excluir", Delete);
        void LoadSelection()
        {
            var item = list.SelectedItem as Reminder;
            name.Text = item?.Name ?? "";
            note.Text = item?.Note ?? "";
            time.Text = (item?.Time ?? new TimeOnly(9, 0)).ToString("HH:mm", CultureInfo.InvariantCulture);
            for (int i = 0; i < days.Length; i++)
                days[i].Checked = item?.Days.Contains((DayOfWeek)i) ?? false;
            loop.Checked = item?.Loop ?? false;
            remove.Visible = item != null;
        }
        list.SelectedIndexChanged += (_, _) => LoadSelection();
        void Reload(Reminder? selected)
        {
            list.Items.Clear();
            list.Items.Add("Novo lembrete");
            foreach (var reminder in settings.Reminders.OrderBy(r => r.Time)) list.Items.Add(reminder);
            list.SelectedIndex = selected == null ? 0 : list.Items.IndexOf(selected);
        }
        bool IsPending(Reminder item)
        {
            if (!item.Pending) return false;
            MessageBox.Show(panel, "Dispense o alerta antes de alterar este lembrete.", "Lembrete");
            return true;
        }
        void Delete()
        {
            if (list.SelectedItem is not Reminder item || IsPending(item) ||
                MessageBox.Show(panel, $"Excluir “{item.Name}”?", "Lembrete", MessageBoxButtons.YesNo) != DialogResult.Yes) return;
            settings.Reminders.Remove(item);
            if (!SaveReminders(settings, panel)) { settings.Reminders.Add(item); return; }
            Reload(null);
        }
        void Save()
        {
            var repeat = Enum.GetValues<DayOfWeek>().Where(day => days[(int)day].Checked).ToArray();
            if (string.IsNullOrWhiteSpace(name.Text))
            {
                MessageBox.Show(panel, "Informe um nome para o lembrete.", "Lembrete");
                return;
            }
            var old = list.SelectedItem as Reminder;
            if (old != null && IsPending(old)) return;
            if (!ReadTime(out var scheduled))
            {
                MessageBox.Show(panel, "Informe um horário válido entre 00:00 e 23:59.", "Lembrete");
                time.Focus();
                time.SelectAll();
                return;
            }
            var item = new Reminder
            {
                Name = name.Text.Trim(), Note = note.Text, Loop = loop.Checked
            };
            item.ConfigureSchedule(scheduled, repeat, old, DateTime.Now);
            if (old != null) settings.Reminders.Remove(old);
            settings.Reminders.Add(item);
            if (!SaveReminders(settings, panel))
            {
                settings.Reminders.Remove(item);
                if (old != null) settings.Reminders.Add(old);
                return;
            }
            Reload(item);
        }
        Reload(null);
        panel.Controls.AddRange([Caption("Lembretes salvos"), list, Caption("Nome"), name,
            Caption("Observação"), note,
            Caption("Horário"), time, Caption("Repetir nos dias (sem seleção, toca uma vez)"), ReminderRow(days), loop,
            ReminderRow(ReminderButton("Salvar", Save), ReminderButton("Novo", () => { list.SelectedIndex = 0; LoadSelection(); }), remove)]);
        return panel;
    }

    private static RichTextBox ReminderNote()
    {
        var note = new ThemedRichTextBox { SmoothTextRendering = true, Dock = DockStyle.Top, Height = 100, DetectUrls = true, BorderStyle = BorderStyle.FixedSingle };
        note.LinkClicked += (_, e) =>
        {
            if (!Uri.TryCreate(e.LinkText, UriKind.Absolute, out var url) || url.Scheme is not ("http" or "https")) return;
            try { Process.Start(new ProcessStartInfo(url.AbsoluteUri) { UseShellExecute = true }); }
            catch (Exception ex) { MessageBox.Show(note, ex.Message, "Abrir link"); }
        };
        return note;
    }

    private static bool SaveReminders(AppSettings settings, Control owner)
    {
        try { settings.Save(); return true; }
        catch (Exception ex)
        {
            MessageBox.Show(owner, "Não foi possível salvar. " + ex.Message, "Lembrete");
            return false;
        }
    }

    private TabPage BuildReminderSettings()
    {
        var tab = new TabPage("Lembretes") { BackColor = Surface };
        tab.Controls.Add(ReminderPreferences(_settings, () => _activeAlert != null));
        return tab;
    }

    internal static Control ReminderPreferences(AppSettings settings, Func<bool>? alertOpen = null)
    {
        var panel = ReminderPanel();
        var minutes = new NumericUpDown { Minimum = 1, Maximum = 1440, Value = Math.Clamp(settings.SnoozeMinutes, 1, 1440), Width = 130 };
        var sounds = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 240, Margin = new Padding(3, 3, 3, 14) };
        for (int i = 1; i <= 10; i++) sounds.Items.Add($"Alarme do Windows {i:00}");
        void FitSoundNames()
        {
            var longest = sounds.Items.Cast<string>().Max(name => TextRenderer.MeasureText(name, sounds.Font).Width);
            var width = longest + SystemInformation.VerticalScrollBarWidth + sounds.LogicalToDeviceUnits(16);
            sounds.MinimumSize = new Size(width, 0);
            sounds.DropDownWidth = Math.Max(sounds.Width, width);
        }
        sounds.FontChanged += (_, _) => FitSoundNames();
        sounds.DpiChangedAfterParent += (_, _) => FitSoundNames();
        sounds.HandleCreated += (_, _) => FitSoundNames();
        sounds.SelectedIndex = Math.Clamp(settings.ReminderSound, 0, 9);
        var preview = new SoundPlayer();
        panel.Disposed += (_, _) => preview.Dispose();
        panel.Controls.AddRange([Caption("Soneca em minutos (1 a 1440)"), minutes, Caption("Som do lembrete"),
            sounds, ReminderRow(ReminderButton("Ouvir", () =>
            {
                if (alertOpen?.Invoke() != true) PlayAlarm(preview, sounds.SelectedIndex, false);
            }),
                ReminderButton("Salvar", () =>
                {
                    var previous = (settings.SnoozeMinutes, settings.ReminderSound);
                    settings.SnoozeMinutes = (int)minutes.Value;
                    settings.ReminderSound = sounds.SelectedIndex;
                    if (SaveReminders(settings, panel)) MessageBox.Show(panel, "Preferências salvas.", "Lembretes");
                    else (settings.SnoozeMinutes, settings.ReminderSound) = previous;
                }))]);
        return panel;
    }

    private static void PlayAlarm(SoundPlayer player, int sound, bool loop)
    {
        try
        {
            player.SoundLocation = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),
                "Media", $"Alarm{sound + 1:00}.wav");
            player.Load();
            if (loop) player.PlayLooping(); else player.Play();
        }
        catch (Exception ex)
        {
            AppLogger.Error("Lembrete", ex.Message, ex);
            SystemSounds.Exclamation.Play();
        }
    }

    private void CheckReminders()
    {
        var now = DateTimeOffset.Now;
        bool changed = false;
        foreach (var reminder in _settings.Reminders) changed |= reminder.Check(now);
        var minutes = Math.Clamp(_settings.SnoozeMinutes, 1, 1440);
        foreach (var reminder in _settings.Reminders.Where(r => r.Pending && !_failedNotifications.Contains(r)))
        {
            if (ToastNotifier.TryShowReminder(reminder, minutes, _settings.ReminderSound,
                () => DispatchReminder(() => ReminderAlert(reminder, minutes, details: true).Show()),
                () => DispatchReminder(() =>
                {
                    if (!_settings.Reminders.Contains(reminder)) return;
                    reminder.Pending = true;
                    _failedNotifications.Add(reminder);
                    SaveReminders(_settings, this);
                })))
            {
                reminder.Pending = false;
                changed = true;
            }
            else _failedNotifications.Add(reminder);
        }
        if (changed) SaveReminders(_settings, this);
        if (_activeAlert != null || _failedNotifications.FirstOrDefault() is not { } item) return;
        var alert = _activeAlert = ReminderAlert(item, minutes);
        var player = new SoundPlayer();
        alert.FormClosed += (_, _) =>
        {
            player.Stop();
            player.Dispose();
            _failedNotifications.Remove(item);
            item.Pending = false;
            if (alert.DialogResult == DialogResult.Retry) item.SnoozeUtc = DateTime.UtcNow.AddMinutes(minutes);
            SaveReminders(_settings, this);
            _activeAlert = null;
        };
        alert.Shown += (_, _) => PlayAlarm(player, _settings.ReminderSound, item.Loop);
        alert.Show();
    }

    private void DispatchReminder(Action callback)
    {
        try
        {
            if (IsHandleCreated && !IsDisposed) BeginInvoke(callback);
        }
        catch (InvalidOperationException) when (Disposing || IsDisposed || !IsHandleCreated) { }
    }

    internal static Form ReminderAlert(Reminder item, int minutes, bool details = false)
    {
        var alert = new DpiScaledForm
        {
            Text = "Lembrete • SupraKit", TopMost = !details, StartPosition = FormStartPosition.CenterScreen,
            ClientSize = new Size(480, 290), MinimumSize = new Size(410, 300), MaximizeBox = false
        };
        NativeTextSmoothing.AttachTree(alert);
        var panel = ReminderPanel();
        var note = ReminderNote();
        note.ReadOnly = true;
        note.Text = item.Note;
        var dark = ThemeState.IsDark;
        alert.HandleCreated += (_, _) => ApplyTitleBarTheme(alert.Handle, dark);
        alert.BackColor = panel.BackColor = dark ? Color.FromArgb(24, 30, 40) : Color.White;
        ApplyReminderInputTheme(note, dark);
        var title = Caption(item.Name);
        title.ForeColor = dark ? Color.FromArgb(232, 237, 245) : Ink;
        title.MaximumSize = new Size(320, 0);
        title.UseMnemonic = false;
        panel.Controls.AddRange([title, note, details ? ReminderRow(ReminderButton("Fechar", alert.Close)) : ReminderRow(
            ReminderButton($"Soneca {minutes} min", () => { alert.DialogResult = DialogResult.Retry; alert.Close(); }),
            ReminderButton("Dispensar", alert.Close))]);
        alert.Controls.Add(panel);
        return alert;
    }
}
