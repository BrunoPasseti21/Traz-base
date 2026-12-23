using System.Drawing;
using System.Text.Json;
using System.Windows.Forms;
using SupraKit.App;

namespace SupraKit.Tests;

[TestClass]
public sealed class ReminderTests
{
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
    public void ReminderLayoutsFitAtMinimumWidth()
    {
        var settings = new AppSettings { Reminders = [new Reminder { Name = "Reunião", Note = "📅 https://example.org", Days = [DayOfWeek.Monday] }] };
        foreach (float scale in new[] { 1f, 1.25f, 1.5f })
        {
            using var alert = MainForm.ReminderAlert(new Reminder { Name = "Reunião", Note = "🔔 https://example.org" }, 1440);
            foreach (var view in new[] { MainForm.ReminderEditor(settings), MainForm.ReminderPreferences(settings), alert.Controls[0] })
            {
                using var host = new Panel { Size = new Size(view.Parent == alert ? 380 : 620, view.Parent == alert ? 250 : 530) };
                NativeTextSmoothing.AttachTree(host);
                host.Controls.Add(view);
                host.CreateControl();
                if (view.Controls.OfType<MaskedTextBox>().Any()) view.Controls.OfType<ComboBox>().Single().SelectedIndex = 1;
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
