using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;

namespace GorevAsistani;

public partial class EditorWindow : Window
{
    private static readonly CultureInfo Tr = new("tr-TR");

    private static readonly (string Label, RepeatKind Kind)[] Repeats =
    {
        ("Tekrar yok", RepeatKind.None),
        ("Her gün", RepeatKind.Daily),
        ("Hafta içi her gün", RepeatKind.Weekdays),
        ("Her hafta", RepeatKind.Weekly),
        ("2 haftada bir", RepeatKind.BiWeekly),
        ("Her ay", RepeatKind.Monthly),
        ("Her yıl", RepeatKind.Yearly),
        ("Belirli gün aralığıyla", RepeatKind.EveryNDays)
    };

    private static readonly (string Label, int Minutes)[] Leads =
    {
        ("Tam zamanında", 0),
        ("5 dakika önce", 5),
        ("10 dakika önce", 10),
        ("30 dakika önce", 30),
        ("1 saat önce", 60),
        ("3 saat önce", 180),
        ("1 gün önce", 1440),
        ("2 gün önce", 2880),
        ("3 gün önce", 4320),
        ("1 hafta önce", 10080),
        ("2 hafta önce", 20160),
        ("1 ay önce", 43200)
    };

    private static readonly (string Label, int Hours)[] Nags =
    {
        ("Saatte bir", 1),
        ("3 saatte bir", 3),
        ("6 saatte bir", 6),
        ("12 saatte bir", 12),
        ("Günde bir", 24),
        ("2 günde bir", 48),
        ("3 günde bir", 72),
        ("Haftada bir", 168)
    };

    private readonly TaskItem _task;
    private readonly bool _isNew;
    private DateTime _date;
    private Pri _pri;
    private bool _ready;

    public EditorWindow(TaskItem task, bool isNew)
    {
        InitializeComponent();
        _task = task;
        _isNew = isNew;
        _date = task.Due.Date;

        TbHead.Text = isNew ? "Yeni görev" : "Görevi düzenle";
        BtnDelete.Visibility = isNew ? Visibility.Collapsed : Visibility.Visible;

        // Saat listesi
        var times = new List<string>();
        for (var h = 0; h < 24; h++)
            for (var m = 0; m < 60; m += 15)
                times.Add($"{h:00}:{m:00}");
        CbTime.ItemsSource = times;
        CbTime.Text = task.Due.ToString("HH:mm", Tr);

        CbCategory.ItemsSource = Store.Data.Settings.Categories
            .Concat(Store.Data.Tasks.Select(t => t.Category))
            .Where(s => !string.IsNullOrWhiteSpace(s))
            .Distinct(StringComparer.CurrentCultureIgnoreCase)
            .OrderBy(s => s, StringComparer.CurrentCulture)
            .ToList();
        CbCategory.Text = string.IsNullOrWhiteSpace(task.Category) ? "Genel" : task.Category;

        CbRepeat.ItemsSource = Repeats.Select(r => r.Label).ToList();
        CbRepeat.SelectedIndex = Math.Max(0, Array.FindIndex(Repeats, r => r.Kind == task.Repeat));
        TbRepeatN.Text = Math.Max(1, task.RepeatN).ToString();

        CbLead.ItemsSource = Leads.Select(l => l.Label).ToList();
        var li = Array.FindIndex(Leads, l => l.Minutes == task.LeadMinutes);
        CbLead.SelectedIndex = li >= 0 ? li : 0;

        CbNag.ItemsSource = Nags.Select(n => n.Label).ToList();
        var ni = Array.FindIndex(Nags, n => n.Hours == task.NagHours);
        CbNag.SelectedIndex = ni >= 0 ? ni : 4;

        TbTitleBox.Text = task.Title;
        TbNotes.Text = task.Notes;
        SwAllDay.IsChecked = task.AllDay;
        SwNag.IsChecked = task.Nag;
        RowNag.Visibility = task.Nag ? Visibility.Visible : Visibility.Collapsed;
        CbTime.IsEnabled = !task.AllDay;

        _pri = task.Priority;
        SyncPriority();

        MiniCal.Compact = true;
        MiniCal.Selected = _date;
        MiniCal.SetMonth(_date);
        MiniCal.DatePicked += d =>
        {
            _date = d;
            PopDate.IsOpen = false;
            SyncDate();
        };

        SyncDate();
        _ready = true;

        CbLead.SelectionChanged += (_, _) => SyncPreview();
        CbNag.SelectionChanged += (_, _) => SyncPreview();
        CbTime.SelectionChanged += (_, _) => SyncPreview();
        CbTime.LostFocus += (_, _) => SyncPreview();

        Loaded += (_, _) =>
        {
            TbTitleBox.Focus();
            TbTitleBox.CaretIndex = TbTitleBox.Text.Length;
        };
    }

    private void SyncDate()
    {
        var diff = (_date - DateTime.Today).Days;
        var extra = diff switch
        {
            0 => "  ·  bugün",
            1 => "  ·  yarın",
            -1 => "  ·  dün",
            > 1 and < 14 => $"  ·  {diff} gün sonra",
            < -1 => $"  ·  {-diff} gün önce",
            _ => ""
        };
        TbDate.Text = _date.ToString("d MMMM yyyy, dddd", Tr) + extra;
        SyncPreview();
    }

    private void SyncPriority()
    {
        PrNormal.IsChecked = _pri == Pri.Normal;
        PrImportant.IsChecked = _pri == Pri.Important;
        PrUrgent.IsChecked = _pri == Pri.Urgent;
    }

    private void SyncPreview()
    {
        if (!_ready) return;

        var due = _date + ParseTime();
        var lead = Leads[Math.Max(0, CbLead.SelectedIndex)].Minutes;
        var first = due.AddMinutes(-lead);

        var parts = new List<string>();
        parts.Add(SwAllDay.IsChecked == true
            ? $"Görev tarihi: {due:d MMMM yyyy}"
            : $"Görev zamanı: {due:d MMMM yyyy, HH:mm}");

        parts.Add(lead == 0
            ? "İlk pop-up tam o anda çıkar."
            : $"İlk pop-up {first:d MMMM HH:mm} tarihinde çıkar ({TaskRow.LeadLabel(lead)} önce).");

        if (SwNag.IsChecked == true)
            parts.Add($"Sonra tamamlanana kadar {TaskRow.NagLabel(Nags[Math.Max(0, CbNag.SelectedIndex)].Hours)} tekrarlanır.");

        if (first < DateTime.Now)
            parts.Add("Bu zaman geçmişte — kaydeder etmez hatırlatma gelecek.");

        TbPreview.Text = string.Join("  ", parts);
    }

    private TimeSpan ParseTime()
    {
        if (SwAllDay.IsChecked == true) return TimeSpan.FromHours(9);
        var text = (CbTime.Text ?? "").Trim().Replace('.', ':');
        if (TimeSpan.TryParse(text, Tr, out var ts) && ts < TimeSpan.FromDays(1)) return ts;
        if (int.TryParse(text, out var hour) && hour is >= 0 and <= 23) return TimeSpan.FromHours(hour);
        return _task.Due.TimeOfDay;
    }

    // ===== olaylar =====

    private void Drag(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton == MouseButton.Left) DragMove();
    }

    private void Btn_Date(object sender, RoutedEventArgs e)
    {
        MiniCal.Selected = _date;
        MiniCal.SetMonth(_date);
        PopDate.IsOpen = true;
    }

    private void Quick_Date(object sender, RoutedEventArgs e)
    {
        if (sender is Button b && int.TryParse(b.Tag?.ToString(), out var days))
        {
            _date = DateTime.Today.AddDays(days);
            MiniCal.Selected = _date;
            MiniCal.SetMonth(_date);
            SyncDate();
        }
    }

    private void Sw_AllDay(object sender, RoutedEventArgs e)
    {
        CbTime.IsEnabled = SwAllDay.IsChecked != true;
        SyncPreview();
    }

    private void Sw_Nag(object sender, RoutedEventArgs e)
    {
        RowNag.Visibility = SwNag.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
        SyncPreview();
    }

    private void Pri_Click(object sender, RoutedEventArgs e)
    {
        if (sender is ToggleButton tb && int.TryParse(tb.Tag?.ToString(), out var v))
            _pri = (Pri)v;
        SyncPriority();
    }

    private void Cb_Repeat(object sender, SelectionChangedEventArgs e)
    {
        var kind = Repeats[Math.Max(0, CbRepeat.SelectedIndex)].Kind;
        RowRepeatN.Visibility = kind == RepeatKind.EveryNDays ? Visibility.Visible : Visibility.Collapsed;
        SyncPreview();
    }

    private void Btn_Cancel(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
        Close();
    }

    private void Btn_Delete(object sender, RoutedEventArgs e)
    {
        if (!Confirm.Ask(this, "Görev silinsin mi?", _task.Title, "Sil", danger: true)) return;
        TaskOps.Delete(_task);
        DialogResult = false;
        Close();
    }

    private void Btn_Save(object sender, RoutedEventArgs e)
    {
        var title = (TbTitleBox.Text ?? "").Trim();
        if (title.Length == 0)
        {
            Confirm.Info(this, "Başlık gerekli", "Göreve kısa bir başlık yaz, yoksa listede ne olduğunu anlamak zor olur.");
            TbTitleBox.Focus();
            return;
        }

        _task.Title = title;
        _task.Notes = (TbNotes.Text ?? "").Trim();
        _task.AllDay = SwAllDay.IsChecked == true;
        _task.Due = _date + ParseTime();
        _task.Priority = _pri;

        var cat = (CbCategory.Text ?? "").Trim();
        _task.Category = cat.Length == 0 ? "Genel" : cat;

        _task.Repeat = Repeats[Math.Max(0, CbRepeat.SelectedIndex)].Kind;
        if (int.TryParse(TbRepeatN.Text, out var n) && n > 0) _task.RepeatN = n;

        _task.LeadMinutes = Leads[Math.Max(0, CbLead.SelectedIndex)].Minutes;
        _task.Nag = SwNag.IsChecked == true;
        _task.NagHours = Nags[Math.Max(0, CbNag.SelectedIndex)].Hours;

        // Zaman değiştiyse hatırlatma geçmişini sıfırla ki yeni zamana göre çalışsın
        _task.SnoozeUntil = null;
        _task.LastNotified = null;
        if (_isNew) { _task.Done = false; _task.DoneAt = null; }

        DialogResult = true;
        Close();
    }

    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            if (PopDate.IsOpen) { PopDate.IsOpen = false; e.Handled = true; return; }
            DialogResult = false;
            Close();
            e.Handled = true;
        }
        base.OnPreviewKeyDown(e);
    }
}
