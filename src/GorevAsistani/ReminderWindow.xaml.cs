using System.Globalization;
using System.Media;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace GorevAsistani;

/// <summary>Pop-up içindeki bir satır.</summary>
public class ReminderRow
{
    private static readonly CultureInfo Tr = new("tr-TR");

    public TaskItem Task { get; }

    public ReminderRow(TaskItem t)
    {
        Task = t;
        var now = DateTime.Now;

        Title = t.Title;
        Notes = t.Notes ?? "";
        NotesVis = string.IsNullOrWhiteSpace(Notes) ? Visibility.Collapsed : Visibility.Visible;
        CatText = string.IsNullOrWhiteSpace(t.Category) ? "Genel" : t.Category;

        RepeatText = t.RepeatText;
        RepeatVis = t.IsRecurring ? Visibility.Visible : Visibility.Collapsed;

        Accent = t.Priority switch
        {
            Pri.Urgent => Br("Red"),
            Pri.Important => Br("Amber"),
            _ => Br("Accent")
        };

        if (t.Due > now)
        {
            var left = t.Due - now;
            var txt = left.TotalDays >= 1 ? $"{(int)left.TotalDays} gün sonra"
                    : left.TotalHours >= 1 ? $"{(int)left.TotalHours} saat sonra"
                    : $"{Math.Max(1, (int)left.TotalMinutes)} dakika sonra";
            WhenText = t.Due.ToString("d MMM HH:mm", Tr) + " · " + txt;
            WhenFg = Br("Accent");
            WhenBg = Br("AccentSoft");
        }
        else
        {
            var late = now - t.Due;
            var txt = late.TotalDays >= 1 ? $"{(int)late.TotalDays} gün gecikti"
                    : late.TotalHours >= 1 ? $"{(int)late.TotalHours} saat gecikti"
                    : late.TotalMinutes >= 2 ? $"{(int)late.TotalMinutes} dk gecikti"
                    : "Şimdi";
            WhenText = (t.AllDay ? t.Due.ToString("d MMM", Tr) : t.Due.ToString("d MMM HH:mm", Tr)) + " · " + txt;
            var fresh = late.TotalMinutes < 2;
            WhenFg = fresh ? Br("Green") : Br("Red");
            WhenBg = fresh ? Br("GreenSoft") : Br("RedSoft");
        }

        // İlk iki erteleme süresi doğrudan düğme olur, kalanlar "…" menüsüne girer
        var opts = Store.Data.Settings.SnoozeOptions;
        Quick1Min = opts.Count > 0 ? opts[0] : 15;
        Quick1 = TaskOps.SnoozeLabel(Quick1Min);
        Quick1Vis = opts.Count > 0 ? Visibility.Visible : Visibility.Collapsed;

        Quick2Min = opts.Count > 1 ? opts[1] : 0;
        Quick2 = opts.Count > 1 ? TaskOps.SnoozeLabel(Quick2Min) : "";
        Quick2Vis = opts.Count > 1 ? Visibility.Visible : Visibility.Collapsed;
    }

    public string Quick1 { get; }
    public int Quick1Min { get; }
    public Visibility Quick1Vis { get; }
    public string Quick2 { get; }
    public int Quick2Min { get; }
    public Visibility Quick2Vis { get; }

    public string Title { get; }
    public string Notes { get; }
    public Visibility NotesVis { get; }
    public string CatText { get; }
    public string RepeatText { get; }
    public Visibility RepeatVis { get; }
    public Brush Accent { get; }
    public string WhenText { get; }
    public Brush WhenFg { get; }
    public Brush WhenBg { get; }

    private static Brush Br(string key) => (Brush)Application.Current.Resources[key];
}

public partial class ReminderWindow : Window
{
    private readonly List<ReminderRow> _rows = new();

    public ReminderWindow(List<TaskItem> tasks)
    {
        InitializeComponent();
        ShowActivated = Store.Data.Settings.FocusPopup;
        foreach (var t in tasks) _rows.Add(new ReminderRow(t));
        Bind();
    }

    public void ShowPopup()
    {
        Show();
        Place();
        Animate();

        if (Store.Data.Settings.Sound)
        {
            try { SystemSounds.Exclamation.Play(); } catch { }
        }

        if (Store.Data.Settings.FocusPopup)
        {
            Activate();
            Topmost = true;
        }
        Native.Flash(this);
    }

    public void AddTasks(List<TaskItem> tasks)
    {
        foreach (var t in tasks)
        {
            if (_rows.Any(r => r.Task.Id == t.Id)) continue;
            _rows.Add(new ReminderRow(t));
        }
        Bind();
    }

    public void Bump()
    {
        Place();
        Animate();
        if (Store.Data.Settings.Sound)
        {
            try { SystemSounds.Exclamation.Play(); } catch { }
        }
        Native.Flash(this);
    }

    private void Place()
    {
        UpdateLayout();
        var wa = SystemParameters.WorkArea;
        Left = wa.Right - Width;
        Top = Math.Max(wa.Top, wa.Bottom - ActualHeight);
    }

    private void Animate()
    {
        Slide.BeginAnimation(System.Windows.Media.TranslateTransform.YProperty,
            new DoubleAnimation(26, 0, TimeSpan.FromMilliseconds(240))
            { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } });

        Shell.BeginAnimation(OpacityProperty,
            new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(220)));
    }

    private void Bind()
    {
        Host.ItemsSource = null;
        Host.ItemsSource = _rows;

        var n = _rows.Count;
        TbHead.Text = n == 1 ? "Hatırlatma" : $"{n} hatırlatma";
        TbSub.Text = DateTime.Now.ToString("d MMMM, HH:mm", new CultureInfo("tr-TR"));
        BtnAll.Visibility = n > 1 ? Visibility.Visible : Visibility.Collapsed;
        TbFoot.Text = "Kapatırsan görev bitmiş sayılmaz — "
                    + TaskOps.SnoozeLabel(Store.Data.Settings.DefaultSnoozeMinutes) + " ertelenir.";

        Dispatcher.BeginInvoke(new Action(Place), System.Windows.Threading.DispatcherPriority.Loaded);
    }

    private static ReminderRow? RowOf(object sender) =>
        (sender as FrameworkElement)?.Tag as ReminderRow;

    private void Remove(ReminderRow row)
    {
        _rows.Remove(row);
        if (_rows.Count == 0) { Close(); return; }
        Bind();
    }

    // ===== düğmeler =====

    private void Btn_Done(object sender, RoutedEventArgs e)
    {
        var row = RowOf(sender);
        if (row is null) return;
        TaskOps.Complete(row.Task);
        Remove(row);
    }

    private void Btn_Quick1(object sender, RoutedEventArgs e)
    {
        var row = RowOf(sender);
        if (row is not null) Snooze(row, row.Quick1Min);
    }

    private void Btn_Quick2(object sender, RoutedEventArgs e)
    {
        var row = RowOf(sender);
        if (row is not null) Snooze(row, row.Quick2Min);
    }

    private void Snooze(ReminderRow? row, int minutes)
    {
        if (row is null) return;
        TaskOps.Snooze(row.Task, minutes);
        Remove(row);
    }

    private void Btn_More(object sender, RoutedEventArgs e)
    {
        var row = RowOf(sender);
        if (row is null || sender is not FrameworkElement fe) return;

        var menu = new ContextMenu { PlacementTarget = fe, Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom };

        void Add(string header, Action act)
        {
            var mi = new MenuItem { Header = header };
            mi.Click += (_, _) => act();
            menu.Items.Add(mi);
        }

        var rest = Store.Data.Settings.SnoozeOptions.Skip(2).ToList();
        foreach (var m in rest)
            Add(TaskOps.SnoozeLabel(m) + " ertele", () => Snooze(row, m));

        if (rest.Count > 0) menu.Items.Add(new Separator());
        Add("Görevi düzenle…", () =>
        {
            var task = row.Task;
            Remove(row);
            App.ShowMainWindow();
            App.MainWin?.OpenEditor(task);
        });

        menu.IsOpen = true;
    }

    private void Btn_OpenApp(object sender, RoutedEventArgs e)
    {
        App.ShowMainWindow();
    }

    private void Btn_CloseAll(object sender, RoutedEventArgs e) => Close();

    private void Drag(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton == MouseButton.Left) DragMove();
    }

    protected override void OnClosing(System.ComponentModel.CancelEventArgs e)
    {
        // Kalanları ertele — hiçbir görev "yaptım" denmeden kapanmaz.
        var mins = Store.Data.Settings.DefaultSnoozeMinutes;
        foreach (var r in _rows.ToList())
            TaskOps.Snooze(r.Task, mins);
        _rows.Clear();
        base.OnClosing(e);
        Dispatcher.BeginInvoke(new Action(Native.TrimMemory),
            System.Windows.Threading.DispatcherPriority.ApplicationIdle);
    }
}
