using System.Drawing;
using System.Globalization;
using System.Windows.Markup;
using System.Windows;
using System.Windows.Forms;
using System.Windows.Threading;
using Microsoft.Win32;
using Application = System.Windows.Application;

namespace GorevAsistani;

public partial class App : Application
{
    private static Mutex? _mutex;
    private static EventWaitHandle? _showSignal;

    public static NotifyIcon? Tray { get; private set; }
    public static MainWindow? MainWin { get; private set; }

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        // Tarihler, gün/ay adları Türkçe olsun
        var tr = new CultureInfo("tr-TR");
        CultureInfo.DefaultThreadCurrentCulture = tr;
        CultureInfo.DefaultThreadCurrentUICulture = tr;
        Thread.CurrentThread.CurrentCulture = tr;
        FrameworkElement.LanguageProperty.OverrideMetadata(
            typeof(FrameworkElement),
            new FrameworkPropertyMetadata(XmlLanguage.GetLanguage(tr.IetfLanguageTag)));

        // --- Tek örnek: ikinci kez açılırsa, açık olanı öne getir ---
        _mutex = new Mutex(true, @"Local\GorevAsistani_SingleInstance", out var isNew);
        if (!isNew)
        {
            try
            {
                EventWaitHandle.OpenExisting(@"Local\GorevAsistani_Show").Set();
            }
            catch { }
            // Bu kopya hiçbir şey yüklemedi; OnExit'in kaydetme adımına hiç uğramadan çıksın
            Environment.Exit(0);
            return;
        }

        _showSignal = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\GorevAsistani_Show");
        var waiter = new Thread(() =>
        {
            while (true)
            {
                _showSignal.WaitOne();
                Dispatcher.Invoke(ShowMainWindow);
            }
        })
        { IsBackground = true };
        waiter.Start();

        DispatcherUnhandledException += (_, args) =>
        {
            Store.Log("Beklenmeyen hata: " + args.Exception);
            args.Handled = true;
        };

        Store.Load();
        SeedFirstRun();

        BuildTray();

        Reminders.CatchUp();
        Reminders.Start();

        SystemEvents.PowerModeChanged += OnPowerModeChanged;
        SystemEvents.SessionSwitch += OnSessionSwitch;
        SystemEvents.TimeChanged += (_, _) => Reminders.Tick();

        // Windows açılışında --tray ile geliriz; kullanıcı "tepsiye gizlen"i kapattıysa pencere açılsın
        var startHidden = e.Args.Any(a => a.Equals("--tray", StringComparison.OrdinalIgnoreCase))
                          && Store.Data.Settings.StartMinimized;
        if (!startHidden) ShowMainWindow();

        // Açılıştaki ilk tarama biraz gecikmeli — pencere yerleşsin
        var kick = new DispatcherTimer { Interval = TimeSpan.FromSeconds(startHidden ? 4 : 2) };
        kick.Tick += (_, _) => { kick.Stop(); Reminders.Tick(); };
        kick.Start();
    }

    private void OnPowerModeChanged(object sender, PowerModeChangedEventArgs e)
    {
        if (e.Mode != PowerModes.Resume) return;
        // Uykudan dönüş: biraz bekleyip kaçırılanları göster
        var t = new DispatcherTimer { Interval = TimeSpan.FromSeconds(6) };
        t.Tick += (_, _) => { t.Stop(); Reminders.CatchUp(); Reminders.Tick(); };
        t.Start();
    }

    private void OnSessionSwitch(object sender, SessionSwitchEventArgs e)
    {
        if (e.Reason is SessionSwitchReason.SessionUnlock or SessionSwitchReason.SessionLogon)
        {
            var t = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };
            t.Tick += (_, _) => { t.Stop(); Reminders.CatchUp(); Reminders.Tick(); };
            t.Start();
        }
    }

    public static void ShowMainWindow()
    {
        if (MainWin is null || !MainWin.IsLoaded)
        {
            MainWin = new MainWindow();
            MainWin.Show();
        }
        else
        {
            MainWin.Show();
        }

        if (MainWin.WindowState == WindowState.Minimized)
            MainWin.WindowState = WindowState.Normal;

        MainWin.Activate();
        MainWin.Topmost = true;
        MainWin.Topmost = false;
        MainWin.Focus();
    }

    private void BuildTray()
    {
        Icon icon;
        try
        {
            var sri = GetResourceStream(new Uri("pack://application:,,,/app.ico"));
            icon = new Icon(sri!.Stream);
        }
        catch
        {
            icon = SystemIcons.Application;
        }

        var menu = new ContextMenuStrip
        {
            BackColor = ColorTranslator.FromHtml("#171B24"),
            ForeColor = ColorTranslator.FromHtml("#E7E9EF"),
            RenderMode = ToolStripRenderMode.Professional,
            ShowImageMargin = false,
            Renderer = new DarkRenderer()
        };

        var miOpen = new ToolStripMenuItem("Görev Asistanı'nı aç");
        miOpen.Font = new Font(miOpen.Font, System.Drawing.FontStyle.Bold);
        miOpen.Click += (_, _) => ShowMainWindow();

        var miNew = new ToolStripMenuItem("Yeni görev…");
        miNew.Click += (_, _) =>
        {
            ShowMainWindow();
            MainWin?.OpenEditor(null);
        };

        var miPending = new ToolStripMenuItem("Bekleyen hatırlatmalar");
        miPending.Click += (_, _) => Reminders.ShowPending();

        var miExit = new ToolStripMenuItem("Çıkış");
        miExit.Click += (_, _) =>
        {
            Store.SaveNow();
            Tray!.Visible = false;
            Shutdown();
        };

        menu.Items.AddRange(new ToolStripItem[]
        {
            miOpen, miNew, miPending, new ToolStripSeparator(), miExit
        });

        Tray = new NotifyIcon
        {
            Icon = icon,
            Text = "Görev Asistanı",
            Visible = true,
            ContextMenuStrip = menu
        };
        Tray.DoubleClick += (_, _) => ShowMainWindow();
        Tray.BalloonTipClicked += (_, _) => ShowMainWindow();
    }

    private static void SeedFirstRun()
    {
        if (Store.Data.Settings.SeededDemo || Store.Data.Tasks.Count > 0) return;
        Store.Data.Settings.SeededDemo = true;

        var today = DateTime.Today;
        Store.Data.Tasks.Add(new TaskItem
        {
            Title = "Görev Asistanı'na hoş geldin 👋",
            Notes = "Sol alttaki + ile görev ekle. Bir görev 'Yaptım' demeden asla kapanmaz;\n" +
                    "vakti geldiğinde ekranın sağ altında pop-up olarak çıkar.\n" +
                    "Bilgisayar o saatte kapalıysa, açtığın anda karşına gelir.",
            Due = DateTime.Now.AddMinutes(1),
            Category = "Genel",
            Priority = Pri.Normal
        });
        Store.Data.Tasks.Add(new TaskItem
        {
            Title = "Örnek: uzun vadeli iş (ara hatırlatmalı)",
            Notes = "Bu görev teslime 7 gün kala hatırlatmaya başlar ve bitene kadar günde bir dürter.",
            Due = today.AddDays(14).AddHours(17),
            Category = "İş",
            Priority = Pri.Important,
            LeadMinutes = 7 * 24 * 60,
            Nag = true,
            NagHours = 24
        });
        Store.Data.Tasks.Add(new TaskItem
        {
            Title = "Örnek: her hafta tekrar eden iş",
            Due = today.AddDays(1).AddHours(10),
            Category = "Kişisel",
            Repeat = RepeatKind.Weekly
        });
        Store.SaveNow();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        try
        {
            Store.SaveNow();
            if (Tray is not null) { Tray.Visible = false; Tray.Dispose(); }
            SystemEvents.PowerModeChanged -= OnPowerModeChanged;
            SystemEvents.SessionSwitch -= OnSessionSwitch;
        }
        catch { }
        base.OnExit(e);
    }
}

/// <summary>Tepsi menüsünü koyu temaya uyduran basit renderer.</summary>
internal sealed class DarkRenderer : ToolStripProfessionalRenderer
{
    public DarkRenderer() : base(new DarkColors()) { }

    protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
    {
        e.TextColor = ColorTranslator.FromHtml("#E7E9EF");
        base.OnRenderItemText(e);
    }

    private sealed class DarkColors : ProfessionalColorTable
    {
        private static readonly Color Bg = ColorTranslator.FromHtml("#171B24");
        private static readonly Color Hover = ColorTranslator.FromHtml("#262D3C");
        private static readonly Color Border = ColorTranslator.FromHtml("#272C38");

        public override Color ToolStripDropDownBackground => Bg;
        public override Color MenuItemSelected => Hover;
        public override Color MenuItemSelectedGradientBegin => Hover;
        public override Color MenuItemSelectedGradientEnd => Hover;
        public override Color MenuItemBorder => Hover;
        public override Color MenuBorder => Border;
        public override Color ImageMarginGradientBegin => Bg;
        public override Color ImageMarginGradientMiddle => Bg;
        public override Color ImageMarginGradientEnd => Bg;
        public override Color SeparatorDark => Border;
        public override Color SeparatorLight => Border;
    }
}
