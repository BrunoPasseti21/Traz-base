using System.Diagnostics;
using System.Media;
using System.Globalization;

namespace SupraKit.App;

internal sealed partial class MainForm
{
    private Control _reminderView = null!;
    private Form? _activeAlert;
    private readonly Dictionary<Reminder, ReminderAudio> _playing = new();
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
            foreach (var audio in _playing.Values) audio.Dispose();
            _playing.Clear();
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

    private sealed class ReminderTimeBox : MaskedTextBox
    {
        public ReminderTimeBox() : base("00:00") { }

        protected override void WndProc(ref Message m)
        {
            const int wmChar = 0x0102;
            if (m.Msg == wmChar && char.IsAsciiDigit((char)m.WParam))
            {
                char digit = (char)m.WParam;
                var text = MaskedTextProvider!.ToDisplayString();
                if (SelectionStart == 0 && digit == '2' && text[1] is >= '4' and <= '9')
                {
                    Text = SelectionLength > 2 ? "2_:__" : "2_" + text[2..];
                    Select(1, 0);
                    return;
                }
                if (SelectionStart switch
                {
                    0 => digit > '2',
                    1 => text[0] == '2' && digit > '3',
                    2 or 3 => digit > '5',
                    _ => false
                }) return;
            }
            base.WndProc(ref m);
        }
    }

    internal static Control ReminderEditor(AppSettings settings)
    {
        var panel = ReminderPanel();
        var list = new ComboBox { Dock = DockStyle.Top, DropDownStyle = ComboBoxStyle.DropDownList };
        var name = new TextBox { Dock = DockStyle.Top, MaxLength = 100 };
        var note = ReminderNote();
        var time = new ReminderTimeBox()
        {
            Culture = CultureInfo.InvariantCulture, Width = 100, TextAlign = HorizontalAlignment.Center,
            InsertKeyMode = InsertKeyMode.Overwrite, AccessibleName = "Horário",
            AsciiOnly = true, RejectInputOnFirstFailure = true
        };
        string lastTime = time.MaskedTextProvider!.ToDisplayString();
        time.TextChanged += (_, _) =>
        {
            var text = time.MaskedTextProvider!.ToDisplayString();
            if (text[0] is >= '3' and <= '9' || text[0] == '2' && text[1] is >= '4' and <= '9'
                || text[3] is >= '6' and <= '9')
            {
                int position = time.SelectionStart;
                time.Text = lastTime;
                time.Select(position, 0);
                return;
            }
            lastTime = text;
        };
        time.KeyPress += (_, e) =>
        {
            if (!char.IsAsciiDigit(e.KeyChar)) return;
            int position = time.SelectionStart;
            if (position == 0 && e.KeyChar == '2' && lastTime[1] is >= '4' and <= '9' && time.SelectionLength < 2)
                time.Select(0, 2);
            e.Handled = position switch
            {
                0 => e.KeyChar > '2',
                1 => lastTime[0] == '2' && e.KeyChar > '3',
                2 or 3 => e.KeyChar > '5',
                _ => false
            };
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
        tab.Controls.Add(ReminderPreferences(_settings, () => _activeAlert != null || _playing.Count > 0));
        return tab;
    }

    internal static Control ReminderPreferences(AppSettings settings, Func<bool>? alertOpen = null)
    {
        var panel = ReminderPanel();
        var minutes = new NumericUpDown { Minimum = 1, Maximum = 1440, Value = Math.Clamp(settings.SnoozeMinutes, 1, 1440), Width = 130 };
        var sounds = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 240, Margin = new Padding(3, 3, 3, 14) };
        for (int i = 1; i <= 10; i++) sounds.Items.Add($"Alarme do Windows {i:00}");
        int custom = sounds.Items.Add("Som personalizado");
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
        var file = new TextBox { ReadOnly = true, Dock = DockStyle.Top, Text = settings.ReminderSoundFile, AccessibleName = "Arquivo de áudio" };
        var preview = new SoundPlayer();
        var customPreview = new ReminderAudio();
        void StopPreview()
        {
            customPreview.Dispose();
            if (alertOpen?.Invoke() != true && !string.IsNullOrEmpty(preview.SoundLocation)) preview.Stop();
        }
        var browse = ReminderButton("Escolher arquivo", () =>
        {
            using var dialog = new OpenFileDialog
            {
                Title = "Escolha o som do lembrete",
                Filter = "Áudio (*.mp3, *.wav, *.m4a, *.flac)|*.mp3;*.wav;*.m4a;*.flac",
                RestoreDirectory = true
            };
            if (dialog.ShowDialog(panel) != DialogResult.OK) return;
            StopPreview();
            file.Text = dialog.FileName;
            file.SelectionStart = file.TextLength;
            file.ScrollToCaret();
        });
        browse.Width = 168;
        bool Valid()
        {
            if (sounds.SelectedIndex != custom || ReminderAudio.Available(file.Text)) return true;
            MessageBox.Show(panel, "Escolha um arquivo local MP3, WAV, M4A ou FLAC disponível.", "Lembretes");
            return false;
        }
        sounds.SelectedIndexChanged += (_, _) =>
        {
            StopPreview();
            file.Visible = browse.Visible = sounds.SelectedIndex == custom;
        };
        sounds.SelectedIndex = Math.Clamp(settings.ReminderSound, 0, custom);
        panel.VisibleChanged += (_, _) => { if (!panel.Visible) StopPreview(); };
        panel.Disposed += (_, _) => { customPreview.Dispose(); preview.Dispose(); };
        void Listen()
        {
            if (alertOpen?.Invoke() == true || !Valid()) return;
            StopPreview();
            if (sounds.SelectedIndex != custom) PlayAlarm(preview, sounds.SelectedIndex, false);
            else customPreview.Play(file.Text, false, () =>
            {
                if (panel.IsHandleCreated) panel.BeginInvoke(() =>
                    MessageBox.Show(panel, "Não foi possível reproduzir o arquivo selecionado.", "Lembretes"));
            });
        }
        void Save()
        {
            if (!Valid()) return;
            StopPreview();
            var previous = (settings.SnoozeMinutes, settings.ReminderSound, settings.ReminderSoundFile);
            settings.SnoozeMinutes = (int)minutes.Value;
            settings.ReminderSound = sounds.SelectedIndex;
            settings.ReminderSoundFile = file.Text;
            if (SaveReminders(settings, panel)) MessageBox.Show(panel, "Preferências salvas.", "Lembretes");
            else (settings.SnoozeMinutes, settings.ReminderSound, settings.ReminderSoundFile) = previous;
        }
        panel.Controls.AddRange([Caption("Soneca em minutos (1 a 1440)"), minutes, Caption("Som do lembrete"),
            sounds, file, browse, ReminderRow(ReminderButton("Ouvir", Listen), ReminderButton("Parar", StopPreview),
                ReminderButton("Salvar", Save))]);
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

    private string? CustomSound => _settings.ReminderSound == 10 && ReminderAudio.Available(_settings.ReminderSoundFile)
        ? _settings.ReminderSoundFile : null;

    private void CheckReminders()
    {
        var now = DateTimeOffset.Now;
        bool changed = false;
        foreach (var reminder in _settings.Reminders) changed |= reminder.Check(now);
        var minutes = Math.Clamp(_settings.SnoozeMinutes, 1, 1440);
        foreach (var reminder in _settings.Reminders.Where(r => r.Pending && !r.ShowWindow))
        {
            var path = CustomSound;
            var audio = path == null ? null : new ReminderAudio();
            void Stop() => DispatchReminder(() =>
            {
                if (_playing.TryGetValue(reminder, out var current) && current == audio)
                {
                    _playing.Remove(reminder);
                    current.Dispose();
                }
            });
            void Snooze(int delay) => DispatchReminder(() =>
            {
                if (!_settings.Reminders.Contains(reminder)) return;
                reminder.Snooze(DateTimeOffset.Now, delay);
                SaveReminders(_settings, this);
            });
            if (ToastNotifier.TryShowReminder(reminder, minutes, Math.Clamp(_settings.ReminderSound, 0, 9),
                () => DispatchReminder(() => ReminderAlert(reminder, minutes, details: true).Show()),
                () => DispatchReminder(() =>
                {
                    if (!_settings.Reminders.Contains(reminder)) return;
                    reminder.Pending = true;
                    reminder.ShowWindow = true;
                    SaveReminders(_settings, this);
                }), Snooze, audio == null ? null : Stop))
            {
                if (audio != null)
                {
                    if (_playing.Remove(reminder, out var old)) old.Dispose();
                    _playing.Add(reminder, audio);
                    audio.Play(path!, reminder.Loop, () =>
                    {
                        Stop();
                        SystemSounds.Exclamation.Play();
                    }, Stop);
                }
                reminder.Pending = false;
                changed = true;
            }
            else reminder.ShowWindow = true;
        }
        if (changed) SaveReminders(_settings, this);
        if (_activeAlert != null || _settings.Reminders.FirstOrDefault(r => r.Pending && r.ShowWindow) is not { } item) return;
        var delay = item.SnoozeMinutes ?? minutes;
        var alert = _activeAlert = ReminderAlert(item, delay);
        var player = new SoundPlayer();
        var local = new ReminderAudio();
        alert.FormClosed += (_, _) =>
        {
            local.Dispose();
            player.Stop();
            player.Dispose();
            item.ShowWindow = false;
            item.Pending = false;
            if (alert.DialogResult == DialogResult.Retry) item.Snooze(DateTimeOffset.Now, delay);
            SaveReminders(_settings, this);
            _activeAlert = null;
        };
        alert.Shown += (_, _) =>
        {
            if (CustomSound is { } path)
                local.Play(path, item.Loop, () => DispatchReminder(() =>
                {
                    if (!alert.IsDisposed) PlayAlarm(player, 0, item.Loop);
                }));
            else PlayAlarm(player, Math.Clamp(_settings.ReminderSound, 0, 9), item.Loop);
        };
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
        var icon = new Icon(Path.Combine(AppContext.BaseDirectory, "Imagens", "icone", "icone_supra.ico"));
        var alert = new DpiScaledForm
        {
            Text = "Lembrete • SupraKit", Icon = icon, TopMost = true, StartPosition = FormStartPosition.CenterScreen,
            ClientSize = new Size(480, 220), FormBorderStyle = FormBorderStyle.FixedSingle, MaximizeBox = false
        };
        alert.Disposed += (_, _) => icon.Dispose();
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
        title.Margin = new Padding(3, 0, 3, 4);
        title.UseMnemonic = false;
        var actions = details ? ReminderRow(ReminderButton("Fechar", alert.Close)) : ReminderRow(
            ReminderButton($"Soneca {minutes} min", () => { alert.DialogResult = DialogResult.Retry; alert.Close(); }),
            ReminderButton("Dispensar", alert.Close));
        panel.AutoScroll = false;
        panel.RowCount = 3;
        panel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        panel.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        panel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        note.Dock = DockStyle.Fill;
        note.Visible = !string.IsNullOrWhiteSpace(item.Note);
        panel.Controls.Add(title, 0, 0);
        panel.Controls.Add(note, 0, 1);
        panel.Controls.Add(actions, 0, 2);
        alert.Controls.Add(panel);

        void Fit()
        {
            var workingArea = Screen.FromControl(alert).WorkingArea;
            int width = Math.Min(alert.LogicalToDeviceUnits(480), workingArea.Width - (alert.Width - alert.ClientSize.Width));
            int innerWidth = width - panel.Padding.Horizontal;
            title.MaximumSize = new Size(innerWidth - title.Margin.Horizontal, 0);
            int fixedHeight = panel.Padding.Vertical + title.PreferredHeight + title.Margin.Vertical
                + actions.GetPreferredSize(new Size(innerWidth, 0)).Height;
            int noteHeight = 0;
            if (!string.IsNullOrWhiteSpace(item.Note))
            {
                note.Width = innerWidth - note.Margin.Horizontal;
                int lines = note.GetLineFromCharIndex(note.TextLength) + 1;
                noteHeight = lines * note.Font.Height + alert.LogicalToDeviceUnits(12) + note.Margin.Vertical;
            }
            int limit = Math.Max(fixedHeight, workingArea.Height * 3 / 4);
            alert.ClientSize = new Size(width, Math.Min(fixedHeight + noteHeight, limit));
        }
        alert.Load += (_, _) => Fit();
        alert.DpiChanged += (_, _) => alert.BeginInvoke(Fit);
        alert.Shown += (_, _) =>
        {
            alert.BringToFront();
            alert.Activate();
        };
        return alert;
    }
}
