using System.Drawing;
using System.Text.Json;
using System.Windows.Forms;
using SupraKit.App;

namespace SupraKit.Tests;

[TestClass]
public sealed class ReminderTests
{
    [TestMethod]
    [DataRow(17, 37, 0)]
    [DataRow(17, 38, 1)]
    [DataRow(19, 0, 1)]
    public void NoDaysTriggersOnlyAtNextOccurrence(int hour, int minute, int offset)
    {
        var now = new DateTimeOffset(2026, 12, 31, hour, minute, 15, TimeSpan.FromHours(-3));
        var due = now.AddDays(offset).AddHours(17 - hour).AddMinutes(38 - minute).AddSeconds(-15);
        var item = new Reminder();
        item.ConfigureSchedule(new TimeOnly(17, 38), [], null, now.DateTime);
        Assert.IsFalse(item.Check(due.AddSeconds(-1)));
        Assert.IsTrue(item.Check(due));
        item.Pending = false;
        var copy = JsonSerializer.Deserialize<Reminder>(JsonSerializer.Serialize(item))!;
        Assert.IsFalse(copy.Check(due.AddSeconds(1)));
        Assert.IsFalse(copy.Check(due.AddDays(1)));
        var edited = new Reminder();
        edited.ConfigureSchedule(item.Time, [], copy, due.DateTime);
        Assert.IsFalse(edited.Check(due.AddDays(7)));
    }

    [TestMethod]
    public void RemovingWeekdaysSchedulesOnceAfterPreviousWeeklyAlert()
    {
        var now = DateTimeOffset.Now;
        var old = new Reminder { Days = [now.DayOfWeek], LastTrigger = DateOnly.FromDateTime(now.Date), Time = new(9, 0) };
        var item = new Reminder();
        item.ConfigureSchedule(old.Time, [], old, now.DateTime);
        Assert.IsTrue(item.Check(now.AddDays(1)));
        Assert.IsFalse(item.Check(now.AddDays(2)));
    }

    [TestMethod]
    public void WeeklyScheduleFiresOnceAndSnoozeSurvivesRestart()
    {
        var now = new DateTimeOffset(2026, 12, 21, 23, 59, 0, TimeSpan.FromHours(-3));
        var item = new Reminder { Name = "Teste", Note = "🔔 https://example.org", Time = new(23, 59), Days = [DayOfWeek.Monday] };
        Assert.IsFalse(item.Check(now.AddMinutes(-1)));
        Assert.IsTrue(item.Check(now));
        item.Pending = false;
        item.SnoozeUtc = now.UtcDateTime.AddMinutes(5);
        var copy = JsonSerializer.Deserialize<Reminder>(JsonSerializer.Serialize(item))!;
        Assert.AreEqual(item.Note, copy.Note);
        Assert.IsFalse(copy.Check(now.AddSeconds(30)));
        Assert.IsTrue(copy.Check(now.AddMinutes(5)));
        Assert.IsNull(copy.SnoozeUtc);
        Assert.IsFalse(copy.Check(now.AddDays(1)));
        Assert.IsTrue(copy.Check(now.AddDays(7)));
    }

    [STATestMethod]
    public void ReminderTimeLimitsHoursAndMinutesDuringEditing()
    {
        using var panel = MainForm.ReminderEditor(new AppSettings());
        panel.CreateControl();
        var time = panel.Controls.OfType<MaskedTextBox>().Single();
        time.Text = "18:52";
        foreach (var invalid in new[] { "18:92", "23:60", "24:00", "99:99" })
        {
            time.SelectAll();
            time.SelectedText = invalid;
            Assert.AreEqual("18:52", time.Text);
        }
        void TypeDigits(string digits)
        {
            foreach (char digit in digits)
            {
                SendMessage(time.Handle, 0x0102, (IntPtr)digit, IntPtr.Zero);
            }
        }
        time.Select(3, 0);
        TypeDigits("9");
        Assert.AreEqual("18:52", time.Text);
        time.Select(0, 0);
        TypeDigits("2359");
        Assert.AreEqual("23:59", time.Text);
        time.Text = "18:52";
        time.SelectAll();
        TypeDigits("2359");
        Assert.AreEqual("23:59", time.Text);
        time.Select(1, 0);
        TypeDigits("4");
        Assert.AreEqual("23:59", time.Text);
        time.SelectAll();
        TypeDigits("0000");
        Assert.AreEqual("00:00", time.Text);
    }

    [System.Runtime.InteropServices.DllImport("user32.dll", EntryPoint = "SendMessageW")]
    private static extern IntPtr SendMessage(IntPtr handle, int message, IntPtr wParam, IntPtr lParam);

    [STATestMethod]
    public void FirstAlarmAndEverySnoozeShowBothSurfaces()
    {
        var now = DateTimeOffset.Now;
        var item = new Reminder { Name = "Reunião", Note = "📅 Receba", OnceAt = now.DateTime };
        for (int round = 0; round < 3; round++)
        {
            Assert.IsTrue(item.Check(now));
            int minutes = item.SnoozeMinutes ?? 5;
            using var form = MainForm.ReminderAlert(item);
            form.StartPosition = FormStartPosition.Manual;
            form.Location = new Point(-10000, -10000);
            form.ShowInTaskbar = false;
            Action<int?>? close = null;
            bool hidden = false;
            MainForm.BindReminderNotification(form, item, minutes, (shown, interval, open, finish) =>
            {
                Assert.AreSame(item, shown);
                Assert.AreEqual(round == 0 ? 5 : 10, interval);
                close = finish;
                return () => hidden = true;
            }, action => action(), () => { });
            form.Show();
            Application.DoEvents();
            Assert.IsTrue(form.Visible && form.TopMost);
            Assert.IsNotNull(close);
            if (round == 1)
            {
                var ok = form.Controls[0].Controls.OfType<FlowLayoutPanel>().Single().Controls.OfType<Button>().Single();
                Assert.AreEqual("OK", ok.Text);
                ok.PerformClick();
                Assert.IsTrue(form.IsDisposed);
                Assert.IsFalse(hidden);
            }
            close(round < 2 ? 10 : null);
            Application.DoEvents();
            Assert.IsTrue(hidden && form.IsDisposed);
            Assert.IsFalse(item.Pending);
            if (round < 2)
            {
                Assert.IsNotNull(item.SnoozeUtc);
                now = new DateTimeOffset(item.SnoozeUtc.Value).ToLocalTime();
            }
        }
        Assert.IsNull(item.SnoozeUtc);
    }

    [STATestMethod]
    public void RepeatedSnoozeRestoresMessageAndDelayUntilDismissed()
    {
        var now = new DateTimeOffset(2026, 12, 31, 23, 59, 0, TimeSpan.FromHours(-3));
        var item = new Reminder { Name = "Reunião", Note = "🔔 Receba\nhttps://example.org", OnceAt = now.DateTime };
        Assert.IsTrue(item.Check(now));
        Assert.IsTrue(item.Pending);
        for (int i = 0; i < 3; i++)
        {
            item.Snooze(now, 7);
            now = now.AddMinutes(7);
            Assert.IsFalse(item.Check(now.AddSeconds(-1)));
            Assert.IsTrue(item.Check(now));
            item = JsonSerializer.Deserialize<Reminder>(JsonSerializer.Serialize(item))!;
            Assert.IsTrue(item.Pending);
            Assert.AreEqual(7, item.SnoozeMinutes);
            using var form = MainForm.ReminderAlert(item);
            form.StartPosition = FormStartPosition.Manual;
            form.Location = new Point(-10000, -10000);
            form.ShowInTaskbar = false;
            form.Show();
            var panel = form.Controls[0];
            Assert.AreEqual(item.Name, panel.Controls.OfType<Label>().Single().Text);
            Assert.AreEqual(item.Note, panel.Controls.OfType<RichTextBox>().Single().Text);
            var actions = panel.Controls.OfType<FlowLayoutPanel>().Single();
            Assert.IsTrue(actions.Bottom <= panel.ClientSize.Height);
            var button = actions.Controls.OfType<Button>().Single();
            Assert.AreEqual("OK", button.Text);
            button.PerformClick();
            Assert.IsTrue(form.IsDisposed);
        }
        Assert.IsFalse(item.Check(now.AddMinutes(7)));
        Assert.IsFalse(item.Check(now.AddDays(1)));
    }

    [TestMethod]
    public void CustomAudioUsesSilentNotificationAndAppSnooze()
    {
        var xml = new Windows.Data.Xml.Dom.XmlDocument();
        xml.LoadXml(ToastNotifier.ReminderXml(new Reminder { Name = "Teste", Loop = true }, 17));
        Assert.IsNotNull(xml.SelectSingleNode("//audio[@silent='true' and not(@src)]"));
        Assert.IsNotNull(xml.SelectSingleNode("//action[@activationType='foreground' and @arguments='snooze']"));
        Assert.IsFalse(ReminderAudio.Available("https://example.org/test.mp3"));
        Assert.IsFalse(ReminderAudio.Available(typeof(MainForm).Assembly.Location));
        Assert.IsFalse(ReminderAudio.Available(Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".wav")));
    }

    [TestMethod]
    public void WindowsReminderUsesAppActionsAndDoesNotDuplicateAudio()
    {
        var item = new Reminder { Name = "Reunião & café", Note = "🔔 <receba> https://example.org/?a=1&b=2", Loop = true };
        var xml = new Windows.Data.Xml.Dom.XmlDocument();
        xml.LoadXml(ToastNotifier.ReminderXml(item, 17));
        Assert.AreEqual(item.Name, xml.SelectSingleNode("//text[1]").InnerText);
        Assert.AreEqual(item.Note, xml.SelectSingleNode("//text[2]").InnerText);
        Assert.AreEqual("17", xml.SelectSingleNode("//input/@defaultInput").NodeValue);
        Assert.IsNotNull(xml.SelectSingleNode("//selection[@id='17']"));
        Assert.IsNotNull(xml.SelectSingleNode("//action[@activationType='foreground' and @arguments='snooze' and @hint-inputId='minutes']"));
        Assert.IsNotNull(xml.SelectSingleNode("//action[@activationType='foreground' and @arguments='dismiss']"));
        Assert.IsNotNull(xml.SelectSingleNode("//audio[@silent='true' and not(@src)]"));
        item.Loop = false;
        xml.LoadXml(ToastNotifier.ReminderXml(item, 5));
        Assert.IsNotNull(xml.SelectSingleNode("//audio[@silent='true' and not(@src)]"));
        Assert.AreEqual(1u, xml.SelectNodes("//selection[@id='5']").Length);
    }

    [STATestMethod]
    public void AlertFitsContentAndKeepsActionsVisible()
    {
        int last = 0;
        foreach (string text in new[] { "", "Olá", "🔔 Receba\nhttps://example.org/" + new string('a', 85), new string('x', 8000) })
        {
            using var form = MainForm.ReminderAlert(new Reminder { Name = "Avisar o Laerte", Note = text });
            Assert.AreEqual(FormStartPosition.Manual, form.StartPosition);
            Assert.AreEqual(Screen.PrimaryScreen?.WorkingArea.Location ?? Point.Empty, form.Location);
            form.Opacity = 0;
            form.ShowInTaskbar = false;
            form.Show();
            Assert.IsTrue(Screen.FromControl(form).Primary);
            Assert.IsTrue(form.TopMost);
            Assert.IsNotNull(form.Icon);
            var panel = form.Controls[0];
            var buttons = panel.Controls.OfType<FlowLayoutPanel>().Single();
            Assert.IsTrue(form.ClientSize.Height > last, $"{last} -> {form.ClientSize}");
            last = form.ClientSize.Height;
            Assert.AreEqual(panel.ClientSize.Height - panel.Padding.Bottom, buttons.Bottom);
        }
    }

    [STATestMethod]
    public void ReminderAlertUsesContrastingThemeColors()
    {
        var previous = ThemeState.IsDark;
        try
        {
            foreach (bool dark in new[] { true, false })
            {
                ThemeState.IsDark = dark;
                using var form = MainForm.ReminderAlert(new Reminder { Name = "Reunião", Note = "🔔 Receba\nhttps://example.org/?agenda=1&dia=2" });
                var panel = form.Controls[0];
                var title = panel.Controls.OfType<Label>().Single();
                var note = panel.Controls.OfType<RichTextBox>().Single();
                Assert.AreEqual(dark, panel.BackColor.GetBrightness() < 0.5f);
                Assert.AreNotEqual(dark, title.ForeColor.GetBrightness() < 0.5f);
                Assert.AreEqual(dark, note.BackColor.GetBrightness() < 0.5f);
                Assert.AreNotEqual(dark, note.ForeColor.GetBrightness() < 0.5f);
            }
        }
        finally { ThemeState.IsDark = previous; }
    }

    [STATestMethod]
    public void ReminderLayoutsFitAtMinimumWidth()
    {
        var settings = new AppSettings { Reminders = [new Reminder { Name = "Reunião", Note = "📅 https://example.org", Days = [DayOfWeek.Monday] }] };
        foreach (float scale in new[] { 1f, 1.25f, 1.5f })
        {
            using var alert = MainForm.ReminderAlert(new Reminder { Name = "Reunião", Note = "🔔 https://example.org" });
            foreach (var view in new[] { MainForm.ReminderEditor(settings), MainForm.ReminderPreferences(settings), alert.Controls[0] })
            {
                using var host = new Panel { Size = new Size(view.Parent == alert ? 380 : 620, view.Parent == alert ? 250 : 530) };
                NativeTextSmoothing.AttachTree(host);
                host.Controls.Add(view);
                host.CreateControl();
                if (view.Controls.OfType<NumericUpDown>().Any()) view.Controls.OfType<ComboBox>().Single().SelectedIndex = 10;
                if (view.Controls.OfType<MaskedTextBox>().Any())
                {
                    var days = view.Controls.OfType<FlowLayoutPanel>().SelectMany(row => row.Controls.OfType<ThemedCheckBox>()).ToArray();
                    Assert.HasCount(7, days);
                    Assert.IsFalse(days.Any(day => day.Checked));
                    view.Controls.OfType<ComboBox>().Single().SelectedIndex = 1;
                    Assert.IsTrue(days[(int)DayOfWeek.Monday].Checked);
                }
                host.Scale(new SizeF(scale, scale));
                foreach (Control field in view.Controls)
                {
                    field.Font = new Font(field.Font.FontFamily, field.Font.Size * scale, field.Font.Style);
                    if (field is FlowLayoutPanel)
                        foreach (Control button in field.Controls.OfType<Button>())
                            button.Font = new Font(button.Font.FontFamily, button.Font.Size * scale, button.Font.Style);
                }
                view.PerformLayout();
                host.PerformLayout();
                using var bitmap = new Bitmap(host.Width, host.Height);
                host.DrawToBitmap(bitmap, host.ClientRectangle);
                Verify(view);
                if (view.Controls.OfType<NumericUpDown>().Any())
                {
                    var sounds = view.Controls.OfType<ComboBox>().Single();
                    Assert.AreEqual("Som personalizado", sounds.Text);
                    Assert.IsTrue(view.Controls.OfType<TextBox>().Single().Visible);
                    foreach (string sound in sounds.Items)
                    {
                        int required = TextRenderer.MeasureText(sound, sounds.Font).Width + SystemInformation.VerticalScrollBarWidth;
                        Assert.IsTrue(sounds.Width >= required && sounds.DropDownWidth >= required, sound);
                    }
                }
                if (view.Controls.OfType<MaskedTextBox>().SingleOrDefault() is { } time)
                {
                    Assert.AreEqual("00:00", time.Text);
                    Assert.IsTrue(view.Controls.OfType<Label>().Any(label => label.Text == "Observação"));
                    var checks = view.Controls.OfType<FlowLayoutPanel>().SelectMany(row => row.Controls.OfType<ThemedCheckBox>())
                        .Concat(view.Controls.OfType<ThemedCheckBox>()).ToArray();
                    Assert.HasCount(8, checks);
                    foreach (var check in checks) Assert.AreEqual(Color.Transparent, check.BackColor);
                    var previous = ThemeState.IsDark;
                    try
                    {
                        foreach (bool dark in new[] { false, true })
                        {
                            ThemeState.IsDark = dark;
                            view.BackColor = dark ? Color.FromArgb(24, 30, 40) : Color.FromArgb(244, 247, 251);
                            MainForm.ApplyReminderInputTheme(time, dark);
                            host.DrawToBitmap(bitmap, host.ClientRectangle);
                            Assert.AreEqual(dark, time.BackColor.GetBrightness() < 0.5f);
                            foreach (var check in checks)
                            {
                                var corner = host.PointToClient(check.PointToScreen(new Point(0, 0)));
                                Assert.AreEqual(view.BackColor.ToArgb(), bitmap.GetPixel(corner.X, corner.Y).ToArgb());
                            }
                        }
                    }
                    finally { ThemeState.IsDark = previous; }
                }
            }
        }
    }

    private static void Verify(Control parent)
    {
        foreach (Control field in parent.Controls)
        {
            if (field is ThemedRichTextBox note) Assert.IsTrue(note.SmoothTextRendering);
            else if (field is TextBoxBase or ComboBox) TextSmoothingTests.AssertSmooth(field);
            Assert.IsTrue(field.Right <= parent.ClientSize.Width, $"{field} {field.Bounds} {parent.ClientSize}");
            foreach (Control other in parent.Controls)
                if (field != other) Assert.IsFalse(field.Bounds.IntersectsWith(other.Bounds), $"{field} {field.Bounds} {other} {other.Bounds}");
            if (field is FlowLayoutPanel or NumericUpDown) Verify(field);
        }
    }
}
