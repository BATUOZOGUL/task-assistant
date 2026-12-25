using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace GorevAsistani;

public partial class MainWindow : Window
{
    private enum View { Today, Upcoming, Overdue, All, Calendar, Done, Settings }

    private static readonly CultureInfo Tr = new("tr-TR");

    private View _view = View.Today;
    private string? _cat;
    private string _search = "";
    private DateTime _selectedDay = DateTime.Today;
    private DateTime _lastDay = DateTime.Today;
    private bool _building;
    private bool _warnedTray;
    private DispatcherTimer? _tick;

    public MainWindow()
    {
        InitializeComponent();

        Cal.InfoProvider = DayInfoFor;
        Cal.DatePicked += d => { _selectedDay = d; RefreshDayPanel(); };
        Cal.MonthChanged += () => { };
        Cal.Selected = DateTime.Today;
        Cal.SetMonth(DateTime.Today);

        Store.Changed += OnStoreChanged;

        Loaded += (_, _) =>
        {
            LoadSettingsUi();
            Refresh();
            TbSearch.Focus();
            Keyboard.ClearFocus();
        };

        _tick = new DispatcherTimer { Interval = TimeSpan.FromSeconds(30) };
        _tick.Tick += (_, _) =>
        {
            UpdateClock();
            if (DateTime.Today != _lastDay) { _lastDay = DateTime.Today; Refresh(); }
            else if (_view is View.Today or View.Overdue) Refresh();
        };
        _tick.Start();
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        Native.ApplyModernChrome(this, tryMica: false);
    }

    protected override void OnStateChanged(EventArgs e)
    {
        base.OnStateChanged(e);
        var max = WindowState == WindowState.Maximized;
        Root.Margin = max ? new Thickness(8) : new Thickness(0);
        MaxIcon.Data = (Geometry)FindResource(max ? "IcRestore" : "IcMax");
        if (WindowState == WindowState.Minimized) ScheduleTrim();
    }

    protected override void OnClosing(System.ComponentModel.CancelEventArgs e)
    {
        // Kapatma düğmesi uygulamayı sonlandırmaz — tepside çalışmaya devam eder,
        // yoksa hatırlatmalar gelmez. Tamamen kapatmak için tepsi menüsündeki Çıkış.
        e.Cancel = true;
        Hide();
        ScheduleTrim();
        if (!_warnedTray)
        {
            _warnedTray = true;
            App.Tray?.ShowBalloonTip(4000, "Görev Asistanı arka planda",
                "Hatırlatmalar çalışmaya devam ediyor. Tamamen kapatmak için tepsi simgesine sağ tıkla → Çıkış.",
                System.Windows.Forms.ToolTipIcon.Info);
        }
    }

    /// <summary>Gizlendikten kısa süre sonra belleği serbest bırak.</summary>
    private void ScheduleTrim()
    {
        var t = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };
        t.Tick += (_, _) => { t.Stop(); Native.TrimMemory(); };
        t.Start();
    }

    private void OnStoreChanged() => Dispatcher.BeginInvoke(new Action(() => Refresh()), DispatcherPriority.Background);

    // ======================= YENİLEME =======================

    public void Refresh()
    {
        if (_building) return;
        _building = true;
        try
        {
            var offset = PanelList.VerticalOffset;

            PanelList.Visibility = _view is View.Calendar or View.Settings ? Visibility.Collapsed : Visibility.Visible;
            PanelCal.Visibility = _view == View.Calendar ? Visibility.Visible : Visibility.Collapsed;
            PanelSettings.Visibility = _view == View.Settings ? Visibility.Visible : Visibility.Collapsed;

            UpdateClock();
            BuildCategories();
            UpdateStats();

            switch (_view)
            {
                case View.Settings:
                    TbTitle.Text = "Ayarlar";
                    TbSub.Text = "Uygulamanın davranışı ve verilerin";
                    RefreshSettingsInfo();
                    return;

                case View.Calendar:
                    TbTitle.Text = "Takvim";
                    TbSub.Text = "Bir güne tıkla, o günün görevlerini sağda gör";
                    Cal.Rebuild();
                    RefreshDayPanel();
                    return;
            }

            var items = BuildList();
            RowsHost.ItemsSource = items;

            var hasRows = items.Any(i => i is TaskRow);
            EmptyBox.Visibility = hasRows ? Visibility.Collapsed : Visibility.Visible;
            if (!hasRows) SetEmptyText();

            Dispatcher.BeginInvoke(new Action(() => PanelList.ScrollToVerticalOffset(offset)),
                DispatcherPriority.Loaded);
        }
        finally
        {
            _building = false;
        }
    }

    private IEnumerable<TaskItem> Filtered()
    {
        IEnumerable<TaskItem> q = Store.Data.Tasks;

        if (!string.IsNullOrWhiteSpace(_search))
        {
            var s = _search.Trim();
            q = q.Where(t =>
                t.Title.Contains(s, StringComparison.CurrentCultureIgnoreCase) ||
                (t.Notes ?? "").Contains(s, StringComparison.CurrentCultureIgnoreCase) ||
                (t.Category ?? "").Contains(s, StringComparison.CurrentCultureIgnoreCase));
        }

        if (_cat is not null)
            q = q.Where(t => string.Equals(t.Category, _cat, StringComparison.CurrentCultureIgnoreCase));

        return q;
    }

    private List<object> BuildList()
    {
        var today = DateTime.Today;
        var now = DateTime.Now;
        var items = new List<object>();
        var src = Filtered().ToList();

        switch (_view)
        {
            case View.Today:
            {
                TbTitle.Text = "Bugün";
                TbSub.Text = today.ToString("d MMMM yyyy, dddd", Tr);

                var overdue = src.Where(t => !t.Done && t.Due.Date < today).OrderBy(t => t.Due).ToList();
                AddGroup(items, "GECİKMİŞ", overdue, Br("Red"));

                var todays = src.Where(t => !t.Done && t.Due.Date == today).OrderBy(t => t.Due).ToList();
                AddGroup(items, "BUGÜN", todays, Br("Accent"));

                var doneToday = src.Where(t => t.Done && t.DoneAt?.Date == today)
                                   .OrderByDescending(t => t.DoneAt).ToList();
                AddGroup(items, "BUGÜN TAMAMLANAN", doneToday, Br("Green"));
                break;
            }

            case View.Upcoming:
            {
                TbTitle.Text = "Yaklaşan";
                TbSub.Text = "Bugünden sonraki tüm görevler";
                var list = src.Where(t => !t.Done && t.Due.Date > today).OrderBy(t => t.Due).ToList();
                GroupByDate(items, list);
                break;
            }

            case View.Overdue:
            {
                TbTitle.Text = "Gecikmiş";
                TbSub.Text = "Zamanı geçmiş ama hâlâ tamamlanmamış işler";
                var list = src.Where(t => !t.Done && t.Due < now).OrderBy(t => t.Due).ToList();
                GroupByDate(items, list);
                break;
            }

            case View.All:
            {
                TbTitle.Text = "Tüm görevler";
                var open = src.Count(t => !t.Done);
                TbSub.Text = $"{open} açık görev";
                var list = src.Where(t => !t.Done).OrderBy(t => t.Due).ToList();
                GroupByDate(items, list);
                break;
            }

            case View.Done:
            {
                TbTitle.Text = "Tamamlananlar";
                var list = src.Where(t => t.Done).OrderByDescending(t => t.DoneAt ?? t.Due).ToList();
                TbSub.Text = $"{list.Count} tamamlanmış görev";
                foreach (var g in list.GroupBy(t => (t.DoneAt ?? t.Due).Date).OrderByDescending(g => g.Key))
                {
                    items.Add(new GroupHeader
                    {
                        Text = TaskRow.DayHeader(g.Key).ToUpper(Tr),
                        CountText = g.Count() + " görev",
                        Fg = Br("Green")
                    });
                    items.AddRange(g.Select(t => new TaskRow(t)));
                }
                break;
            }
        }

        if (!string.IsNullOrWhiteSpace(_search))
            TbSub.Text = $"“{_search.Trim()}” için sonuçlar";
        else if (_cat is not null)
            TbSub.Text += "  ·  " + _cat;

        return items;
    }

    private void AddGroup(List<object> items, string title, List<TaskItem> list, Brush fg)
    {
        if (list.Count == 0) return;
        items.Add(new GroupHeader { Text = title, CountText = list.Count + " görev", Fg = fg });
        items.AddRange(list.Select(t => new TaskRow(t)));
    }

    private void GroupByDate(List<object> items, List<TaskItem> list)
    {
        var today = DateTime.Today;
        foreach (var g in list.GroupBy(t => t.Due.Date).OrderBy(g => g.Key))
        {
            var fg = g.Key < today ? Br("Red") : g.Key == today ? Br("Accent") : Br("TextDim");
            items.Add(new GroupHeader
            {
                Text = TaskRow.DayHeader(g.Key).ToUpper(Tr),
                CountText = g.Count() + " görev",
                Fg = fg
            });
            items.AddRange(g.OrderBy(t => t.Due).Select(t => new TaskRow(t)));
        }
    }

    private void SetEmptyText()
    {
        (TbEmpty.Text, TbEmptySub.Text) = _view switch
        {
            View.Today when string.IsNullOrWhiteSpace(_search)
                => ("Bugün için her şey tamam", "Gecikmiş işin de yok. Keyfine bak."),
            View.Overdue => ("Gecikmiş iş yok", "Hepsi zamanında ilerliyor."),
            View.Done => ("Henüz tamamlanan yok", "Bir görevin yanındaki daireye tıklayınca buraya düşer."),
            View.Upcoming => ("Yaklaşan görev yok", "İleri tarihli bir şey planlamak ister misin?"),
            _ when !string.IsNullOrWhiteSpace(_search)
                => ("Sonuç bulunamadı", "Farklı bir kelime dene."),
            _ => ("Burada görev yok", "Sol üstteki “Yeni görev” ile başla.")
        };
    }

    private static Brush Br(string key) => (Brush)Application.Current.Resources[key];

    private void UpdateClock() => TbClock.Text = DateTime.Now.ToString("d MMMM, HH:mm", Tr);

    private void UpdateStats()
    {
        var today = DateTime.Today;
        var todays = Store.Data.Tasks.Where(t => t.Due.Date == today || (t.Done && t.DoneAt?.Date == today)).ToList();
        var done = todays.Count(t => t.Done);
        var total = todays.Count;
        var overdue = Store.Data.Tasks.Count(t => !t.Done && t.Due < DateTime.Now);

        var pct = total == 0 ? 0d : (double)done / total;
        BarFill.Width = new GridLength(pct, GridUnitType.Star);
        BarRest.Width = new GridLength(1 - pct, GridUnitType.Star);
        TbStatPct.Text = total == 0 ? "—" : (int)Math.Round(pct * 100) + "%";

        BtnSnoozeAll.IsEnabled = overdue > 0;
        TbSnoozeAll.Text = overdue > 0
            ? $"{overdue} gecikmiş işi {TaskOps.BulkSnoozeHours} saat ertele"
            : "Gecikmiş iş yok";
        BtnSnoozeAll.ToolTip = overdue > 0
            ? $"Zamanı geçmiş {overdue} görevin hatırlatmasını {TaskOps.BulkSnoozeHours} saat sonraya atar."
              + Environment.NewLine + "Hiçbiri tamamlanmış sayılmaz, hiçbiri silinmez."
            : "Şu an zamanı geçmiş görev yok.";

        TbStatText.Text = total == 0
            ? (overdue > 0 ? $"{overdue} gecikmiş iş var" : "Bugün planlı iş yok")
            : overdue > 0
                ? $"{done}/{total} bitti · {overdue} gecikmiş"
                : $"{done}/{total} bitti";
    }

    private void BuildCategories()
    {
        CatPanel.Children.Clear();

        var names = Store.Data.Tasks.Select(t => string.IsNullOrWhiteSpace(t.Category) ? "Genel" : t.Category)
            .Concat(Store.Data.Settings.Categories)
            .Distinct(StringComparer.CurrentCultureIgnoreCase)
            .OrderBy(x => x, StringComparer.CurrentCulture)
            .ToList();

        CatPanel.Children.Add(CatButton(null, "Tümü",
            Store.Data.Tasks.Count(t => !t.Done)));

        foreach (var n in names)
            CatPanel.Children.Add(CatButton(n, n,
                Store.Data.Tasks.Count(t => !t.Done && string.Equals(t.Category, n, StringComparison.CurrentCultureIgnoreCase))));
    }

    private static readonly Geometry DotGeo = Geometry.Parse("M10,10 m-3.2,0 a3.2,3.2 0 1,0 6.4,0 a3.2,3.2 0 1,0 -6.4,0");

    private RadioButton CatButton(string? key, string label, int count)
    {
        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var t = new TextBlock { Text = label, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };
        grid.Children.Add(t);

        var c = new TextBlock
        {
            Text = count > 0 ? count.ToString() : "",
            FontSize = 11.5,
            Foreground = Br("TextFaint"),
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(8, 0, 4, 0)
        };
        Grid.SetColumn(c, 1);
        grid.Children.Add(c);

        var rb = new RadioButton
        {
            GroupName = "cat",
            Style = (Style)FindResource("NavBtn"),
            Tag = DotGeo,
            Content = grid,
            IsChecked = string.Equals(_cat, key, StringComparison.CurrentCultureIgnoreCase),
            Height = 34
        };
        rb.Checked += (_, _) =>
        {
            if (_building) return;
            _cat = key;
            if (_view is View.Calendar or View.Settings) { _view = View.All; NavAll.IsChecked = true; }
            Refresh();
        };
        return rb;
    }

    // ======================= TAKVİM =======================

    private DayInfo DayInfoFor(DateTime day)
    {
        var list = Filtered().Where(t => t.Due.Date == day.Date).ToList();
        if (list.Count == 0) return default;
        return new DayInfo(
            list.Count,
            list.Count(t => t.Done),
            list.Count(t => t.IsOverdue),
            list.Any(t => !t.Done && t.Priority == Pri.Urgent));
    }

    private void RefreshDayPanel()
    {
        TbDayTitle.Text = _selectedDay.ToString("d MMMM dddd", Tr);
        var list = Filtered().Where(t => t.Due.Date == _selectedDay.Date)
            .OrderBy(t => t.Done).ThenBy(t => t.Due).ToList();

        DayRows.ItemsSource = list.Select(t => new TaskRow(t)).ToList();
        TbDaySub.Text = list.Count == 0
            ? "Bu güne planlanmış iş yok"
            : $"{list.Count} görev · {list.Count(t => t.Done)} tamamlandı";
    }

    // ======================= OLAYLAR =======================

    private void Nav_Checked(object sender, RoutedEventArgs e)
    {
        if (!IsLoaded) return;
        _view = sender switch
        {
            _ when ReferenceEquals(sender, NavToday) => View.Today,
            _ when ReferenceEquals(sender, NavUpcoming) => View.Upcoming,
            _ when ReferenceEquals(sender, NavOverdue) => View.Overdue,
            _ when ReferenceEquals(sender, NavAll) => View.All,
            _ when ReferenceEquals(sender, NavCalendar) => View.Calendar,
            _ when ReferenceEquals(sender, NavDone) => View.Done,
            _ => View.Settings
        };
        Refresh();
    }

    private void Search_Changed(object sender, TextChangedEventArgs e)
    {
        _search = TbSearch.Text;
        if (_view is View.Calendar or View.Settings && !string.IsNullOrWhiteSpace(_search))
        {
            _view = View.All;
            NavAll.IsChecked = true;
            return;
        }
        Refresh();
    }

    private static TaskRow? RowOf(object sender)
    {
        if (sender is not FrameworkElement fe) return null;
        return fe.Tag as TaskRow ?? fe.DataContext as TaskRow;
    }

    private void Check_Click(object sender, RoutedEventArgs e)
    {
        var row = RowOf(sender);
        if (row is null) return;
        if (row.Task.Done) TaskOps.Reopen(row.Task);
        else TaskOps.Complete(row.Task);
        Refresh();
    }

    private void Card_Click(object sender, MouseButtonEventArgs e)
    {
        // Onay dairesi veya ikon butonuna tıklandıysa kart açılmasın
        var src = e.OriginalSource as DependencyObject;
        while (src is not null && src is not Border)
        {
            if (src is ButtonBase) return;
            src = VisualTreeHelper.GetParent(src);
        }
        var row = RowOf(sender);
        if (row is not null) OpenEditor(row.Task);
    }

    private void Mi_Edit(object sender, RoutedEventArgs e)
    {
        var row = RowOf(sender);
        if (row is not null) OpenEditor(row.Task);
    }

    private void Mi_Toggle(object sender, RoutedEventArgs e) => Check_Click(sender, e);

    private void Mi_Today(object sender, RoutedEventArgs e) => Move(RowOf(sender), DateTime.Today);
    private void Mi_Tomorrow(object sender, RoutedEventArgs e) => Move(RowOf(sender), DateTime.Today.AddDays(1));
    private void Mi_NextWeek(object sender, RoutedEventArgs e) => Move(RowOf(sender), DateTime.Today.AddDays(7));

    private void Move(TaskRow? row, DateTime day)
    {
        if (row is null) return;
        var t = row.Task;
        t.Due = day.Date + t.Due.TimeOfDay;
        t.SnoozeUntil = null;
        t.LastNotified = null;
        Store.SaveSoon();
        Refresh();
    }

    private void Mi_Duplicate(object sender, RoutedEventArgs e)
    {
        var row = RowOf(sender);
        if (row is null) return;
        var c = row.Task.Clone();
        c.Id = Guid.NewGuid();
        c.Title = row.Task.Title + " (kopya)";
        c.Done = false;
        c.DoneAt = null;
        c.SnoozeUntil = null;
        c.LastNotified = null;
        c.History.Clear();
        c.CreatedAt = DateTime.Now;
        Store.Data.Tasks.Add(c);
        Store.SaveSoon();
        Refresh();
    }

    private void Mi_Delete(object sender, RoutedEventArgs e)
    {
        var row = RowOf(sender);
        if (row is null) return;
        var msg = row.Task.Title + Environment.NewLine + Environment.NewLine
                + "Çöp kutusuna taşınır; Ayarlar → Veri'den geri alabilirsin.";
        if (!Confirm.Ask(this, "Görev silinsin mi?", msg, "Sil", danger: true)) return;
        TaskOps.Delete(row.Task);
        Refresh();
    }

    /// <summary>Gecikmiş her görevi tek tıkla 7 saat sonraya erteler.</summary>
    private void Btn_SnoozeAll(object sender, RoutedEventArgs e)
    {
        var n = TaskOps.SnoozeAllOverdue(TaskOps.BulkSnoozeHours);
        Refresh();

        if (n == 0) return;
        var until = DateTime.Now.AddHours(TaskOps.BulkSnoozeHours);
        App.Tray?.ShowBalloonTip(3500, "Ertelendi",
            $"{n} gecikmiş görev {until:HH:mm}'a ertelendi. Hiçbiri silinmedi.",
            System.Windows.Forms.ToolTipIcon.Info);
    }

    private void Btn_New(object sender, RoutedEventArgs e) => OpenEditor(null);

    private void Btn_AddOnDay(object sender, RoutedEventArgs e) => OpenEditor(null, _selectedDay);

    public void OpenEditor(TaskItem? task, DateTime? day = null)
    {
        if (!IsVisible) Show();

        var isNew = task is null;
        var work = task?.Clone() ?? new TaskItem
        {
            Due = (day ?? DateTime.Today) + DefaultTimeFor(day ?? DateTime.Today),
            Category = _cat ?? "Genel"
        };

        var dlg = new EditorWindow(work, isNew) { Owner = this };
        if (dlg.ShowDialog() != true) return;

        if (isNew)
        {
            Store.Data.Tasks.Add(work);
        }
        else
        {
            var idx = Store.Data.Tasks.FindIndex(x => x.Id == work.Id);
            if (idx >= 0) Store.Data.Tasks[idx] = work;
            else Store.Data.Tasks.Add(work);
        }

        if (!string.IsNullOrWhiteSpace(work.Category) &&
            !Store.Data.Settings.Categories.Contains(work.Category, StringComparer.CurrentCultureIgnoreCase))
            Store.Data.Settings.Categories.Add(work.Category);

        Store.SaveNow();
        Refresh();
    }

    private static TimeSpan DefaultTimeFor(DateTime day)
    {
        if (day.Date != DateTime.Today) return TimeSpan.FromHours(9);
        var next = DateTime.Now.AddMinutes(30);
        var rounded = new DateTime(next.Year, next.Month, next.Day, next.Hour, next.Minute < 30 ? 30 : 0, 0);
        if (next.Minute >= 30) rounded = rounded.AddHours(1);
        return rounded.TimeOfDay;
    }

    // ======================= PENCERE DÜĞMELERİ =======================

    private void Btn_Min(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;

    private void Btn_Max(object sender, RoutedEventArgs e) =>
        WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;

    private void Btn_Close(object sender, RoutedEventArgs e) => Close();

    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        var ctrl = Keyboard.Modifiers.HasFlag(ModifierKeys.Control);
        if (ctrl && e.Key == Key.N) { OpenEditor(null); e.Handled = true; }
        else if (ctrl && e.Key == Key.F) { TbSearch.Focus(); TbSearch.SelectAll(); e.Handled = true; }
        else if (e.Key == Key.Escape)
        {
            if (TbSearch.IsKeyboardFocusWithin && TbSearch.Text.Length > 0) { TbSearch.Clear(); }
            else Close();
            e.Handled = true;
        }
        base.OnPreviewKeyDown(e);
    }

    // ======================= AYARLAR =======================

    /// <summary>Çipte hazır çıkan süreler; kullanıcı buna kendi değerini de ekleyebilir.</summary>
    private static readonly int[] SnoozePresets = { 1, 2, 3, 5, 10, 15, 20, 30, 45, 60 };

    private void LoadSettingsUi()
    {
        _building = true;
        SwAutostart.IsChecked = Autostart.IsEnabled;
        SwMinimized.IsChecked = Store.Data.Settings.StartMinimized;
        SwSound.IsChecked = Store.Data.Settings.Sound;
        SwFocus.IsChecked = Store.Data.Settings.FocusPopup;
        BuildSnoozeUi();
        _building = false;
    }

    private void BuildSnoozeUi()
    {
        var s = Store.Data.Settings;

        SnoozeChips.Children.Clear();
        foreach (var v in SnoozePresets.Concat(s.SnoozeOptions).Distinct().OrderBy(v => v))
        {
            var chip = new ToggleButton
            {
                Style = (Style)FindResource("Chip"),
                Content = TaskOps.SnoozeLabel(v),
                Tag = v,
                IsChecked = s.SnoozeOptions.Contains(v),
                Height = 32,
                FontSize = 12,
                Padding = new Thickness(13, 0, 13, 0),
                Margin = new Thickness(0, 0, 7, 7)
            };
            chip.Click += Snooze_Chip;
            SnoozeChips.Children.Add(chip);
        }

        var wasBuilding = _building;
        _building = true;
        CbSnooze.ItemsSource = s.SnoozeOptions.Select(TaskOps.SnoozeLabel).ToList();
        CbSnooze.SelectedIndex = Math.Max(0, s.SnoozeOptions.IndexOf(s.DefaultSnoozeMinutes));
        _building = wasBuilding;
    }

    private void Snooze_Chip(object sender, RoutedEventArgs e)
    {
        if (sender is not ToggleButton tb || tb.Tag is not int v) return;
        var s = Store.Data.Settings;

        if (tb.IsChecked == true)
        {
            if (!s.SnoozeOptions.Contains(v)) s.SnoozeOptions.Add(v);
        }
        else
        {
            if (s.SnoozeOptions.Count <= 1)
            {
                tb.IsChecked = true;
                Confirm.Info(this, "En az bir süre kalmalı",
                    "Pop-up'ta erteleme düğmesi hiç olmazsa bir tane olmalı, yoksa sadece “Yaptım” seçeneğin kalır.");
                return;
            }
            s.SnoozeOptions.Remove(v);
        }

        s.Normalize();
        Store.SaveNow();
        BuildSnoozeUi();
    }

    private void Btn_AddSnooze(object sender, RoutedEventArgs e) => AddCustomSnooze();

    private void Custom_Key(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter) return;
        AddCustomSnooze();
        e.Handled = true;
    }

    private void AddCustomSnooze()
    {
        var text = (TbCustomSnooze.Text ?? "").Trim();
        if (!int.TryParse(text, out var m) || m < 1 || m > AppSettings.MaxSnoozeMinutes)
        {
            Confirm.Info(this, "Geçersiz süre",
                $"1 ile {AppSettings.MaxSnoozeMinutes} dakika arasında bir sayı yaz. Bir hatırlatma 1 saatten fazla ertelenemez.");
            TbCustomSnooze.Focus();
            TbCustomSnooze.SelectAll();
            return;
        }

        var s = Store.Data.Settings;
        if (!s.SnoozeOptions.Contains(m)) s.SnoozeOptions.Add(m);
        s.Normalize();
        Store.SaveNow();
        TbCustomSnooze.Clear();
        BuildSnoozeUi();
    }

    private void Sw_Autostart(object sender, RoutedEventArgs e)
    {
        var want = SwAutostart.IsChecked == true;
        if (!Autostart.Set(want))
        {
            SwAutostart.IsChecked = !want;
            Confirm.Info(this, "Ayar kaydedilemedi",
                "Windows başlangıç kaydına yazılamadı. Uygulamayı yeniden başlatıp tekrar dene.");
        }
    }

    private void Sw_Setting(object sender, RoutedEventArgs e)
    {
        if (_building) return;
        Store.Data.Settings.StartMinimized = SwMinimized.IsChecked == true;
        Store.Data.Settings.Sound = SwSound.IsChecked == true;
        Store.Data.Settings.FocusPopup = SwFocus.IsChecked == true;
        Store.SaveNow();
    }

    private void Cb_Snooze(object sender, SelectionChangedEventArgs e)
    {
        if (_building) return;
        var s = Store.Data.Settings;
        if (CbSnooze.SelectedIndex < 0 || CbSnooze.SelectedIndex >= s.SnoozeOptions.Count) return;
        s.DefaultSnoozeMinutes = s.SnoozeOptions[CbSnooze.SelectedIndex];
        Store.SaveNow();
    }

    private void RefreshSettingsInfo()
    {
        SwAutostart.IsChecked = Autostart.IsEnabled;
        TbDataPath.Text = "Görevlerin şurada saklanıyor:\n" + Store.FilePath;
        var open = Store.Data.Tasks.Count(t => !t.Done);
        var done = Store.Data.Tasks.Count(t => t.Done);
        long size = 0;
        try { if (File.Exists(Store.FilePath)) size = new FileInfo(Store.FilePath).Length; } catch { }
        TbDataStat.Text = $"{open} açık, {done} tamamlanmış görev · {size / 1024.0:0.0} KB";

        var backups = 0;
        try
        {
            if (Directory.Exists(Store.BackupsFolder))
                backups = Directory.GetFiles(Store.BackupsFolder, "data-*.json").Length;
        }
        catch { }

        var trash = Store.Data.Trash.Count;
        BtnRestore.IsEnabled = trash > 0;
        TbTrash.Text = trash == 0
            ? $"Çöp kutusu boş · her gün otomatik yedek alınıyor ({backups} gün saklı)"
            : $"Çöp kutusunda {trash} silinmiş görev duruyor (en son: “{Trim(Store.Data.Trash[0].Title)}”) · "
              + $"her gün otomatik yedek alınıyor ({backups} gün saklı)";
    }

    private static string Trim(string s) => s.Length <= 40 ? s : s[..38] + "…";

    private void Btn_RestoreLast(object sender, RoutedEventArgs e)
    {
        var t = TaskOps.RestoreLast();
        if (t is null)
        {
            Confirm.Info(this, "Çöp kutusu boş", "Geri alınacak silinmiş görev yok.");
            return;
        }
        Refresh();
        Confirm.Info(this, "Geri alındı", $"“{t.Title}” listeye geri kondu.");
    }

    private void Btn_OpenFolder(object sender, RoutedEventArgs e)
    {
        try { Process.Start(new ProcessStartInfo("explorer.exe", $"\"{Store.Folder}\"") { UseShellExecute = true }); }
        catch (Exception ex) { Store.Log("Klasör açılamadı: " + ex.Message); }
    }

    private void Btn_Backup(object sender, RoutedEventArgs e)
    {
        try
        {
            Store.SaveNow();
            var dst = Path.Combine(Store.Folder, $"yedek-{DateTime.Now:yyyy-MM-dd-HHmm}.json");
            File.Copy(Store.FilePath, dst, true);
            Confirm.Info(this, "Yedek alındı", dst);
        }
        catch (Exception ex)
        {
            Confirm.Info(this, "Yedek alınamadı", ex.Message);
        }
    }

    private void Btn_ClearDone(object sender, RoutedEventArgs e)
    {
        var n = Store.Data.Tasks.Count(t => t.Done);
        if (n == 0) { Confirm.Info(this, "Temizlenecek bir şey yok", "Tamamlanmış görev bulunmuyor."); return; }
        if (!Confirm.Ask(this, "Tamamlananlar listeden kaldırılsın mı?",
                $"{n} tamamlanmış görev çöp kutusuna taşınacak. İstersen oradan geri alabilirsin.", "Kaldır", danger: true)) return;

        foreach (var t in Store.Data.Tasks.Where(t => t.Done).ToList())
            TaskOps.Delete(t);
        Refresh();
    }
}
