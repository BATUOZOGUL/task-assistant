using System.Globalization;
using System.Windows;
using System.Windows.Media;

namespace GorevAsistani;

/// <summary>Listede bir tarih başlığı.</summary>
public class GroupHeader
{
    public string Text { get; init; } = "";
    public string CountText { get; init; } = "";
    public Brush Fg { get; init; } = Brushes.Gray;
}

/// <summary>Bir görevin ekranda görünen hâli. Liste her yenilendiğinde baştan üretilir.</summary>
public class TaskRow
{
    public static readonly CultureInfo Tr = new("tr-TR");

    public TaskItem Task { get; }

    public TaskRow(TaskItem t)
    {
        Task = t;
        var now = DateTime.Now;

        Title = t.Title;
        Done = t.Done;
        Notes = (t.Notes ?? "").Replace("\r", "").Replace("\n", "  ");
        NotesVis = string.IsNullOrWhiteSpace(t.Notes) ? Visibility.Collapsed : Visibility.Visible;

        TitleBrush = t.Done ? Br("TextFaint") : Br("Text");
        Deco = t.Done ? TextDecorations.Strikethrough : null;

        StripeBrush = t.Priority switch
        {
            Pri.Urgent => Br("Red"),
            Pri.Important => Br("Amber"),
            _ => Br("Accent")
        };
        if (t.Done) StripeBrush = Br("Green");

        TimeText = t.AllDay ? "Tüm gün" : t.Due.ToString("HH:mm", Tr);
        var soon = !t.Done && !t.AllDay && t.Due > now && (t.Due - now).TotalMinutes <= 120;
        TimeFg = t.IsOverdue ? Br("Red") : soon ? Br("Amber") : Br("TextDim");
        TimeBg = t.IsOverdue ? Br("RedSoft") : soon ? Br("AmberSoft") : Br("Input");

        CatText = string.IsNullOrWhiteSpace(t.Category) ? "Genel" : t.Category;

        RepeatText = t.RepeatText;
        RepeatVis = t.IsRecurring ? Visibility.Visible : Visibility.Collapsed;

        NagText = "Hatırlat: " + NagLabel(t.NagHours);
        NagVis = t.Nag ? Visibility.Visible : Visibility.Collapsed;

        LeadText = LeadLabel(t.LeadMinutes) + " önce uyar";
        LeadVis = t.LeadMinutes > 0 ? Visibility.Visible : Visibility.Collapsed;

        (StateText, StateFg, StateBg, StateVis) = BuildState(t, now);

        PriorityText = t.Priority switch
        {
            Pri.Urgent => "Acil",
            Pri.Important => "Önemli",
            _ => ""
        };
        PriorityVis = t.Priority == Pri.Normal ? Visibility.Collapsed : Visibility.Visible;
        PriorityFg = t.Priority == Pri.Urgent ? Br("Red") : Br("Amber");
        PriorityBg = t.Priority == Pri.Urgent ? Br("RedSoft") : Br("AmberSoft");

        Tip = BuildTip(t);
    }

    public string Title { get; }
    public Brush TitleBrush { get; }
    public TextDecorationCollection? Deco { get; }
    public bool Done { get; }
    public string Notes { get; }
    public Visibility NotesVis { get; }
    public Brush StripeBrush { get; }

    public string TimeText { get; }
    public Brush TimeFg { get; }
    public Brush TimeBg { get; }

    public string CatText { get; }

    public string RepeatText { get; }
    public Visibility RepeatVis { get; }
    public string NagText { get; }
    public Visibility NagVis { get; }
    public string LeadText { get; }
    public Visibility LeadVis { get; }

    public string StateText { get; }
    public Brush StateFg { get; }
    public Brush StateBg { get; }
    public Visibility StateVis { get; }

    public string PriorityText { get; }
    public Visibility PriorityVis { get; }
    public Brush PriorityFg { get; }
    public Brush PriorityBg { get; }

    public string Tip { get; }

    private static Brush Br(string key) => (Brush)Application.Current.Resources[key];

    private static (string, Brush, Brush, Visibility) BuildState(TaskItem t, DateTime now)
    {
        if (t.Done)
        {
            var txt = t.DoneAt is DateTime d
                ? d.ToString("d MMM HH:mm", Tr) + " tamamlandı"
                : "Tamamlandı";
            return (txt, Br("Green"), Br("GreenSoft"), Visibility.Visible);
        }

        if (t.SnoozeUntil is DateTime s && s > now)
        {
            var when = s.Date == DateTime.Today ? s.ToString("HH:mm", Tr) : s.ToString("d MMM HH:mm", Tr);
            return (when + "'a ertelendi", Br("Amber"), Br("AmberSoft"), Visibility.Visible);
        }

        if (t.IsOverdue)
        {
            var late = now - t.Due;
            string txt;
            if (late.TotalDays >= 1) txt = $"{(int)late.TotalDays} gün gecikti";
            else if (late.TotalHours >= 1) txt = $"{(int)late.TotalHours} saat gecikti";
            else txt = "Zamanı geçti";
            return (txt, Br("Red"), Br("RedSoft"), Visibility.Visible);
        }

        return ("", Br("TextDim"), Br("Input"), Visibility.Collapsed);
    }

    private static string BuildTip(TaskItem t)
    {
        var lines = new List<string> { t.Due.ToString("dddd, d MMMM yyyy", Tr) + (t.AllDay ? "" : " · " + t.Due.ToString("HH:mm", Tr)) };
        if (t.LeadMinutes > 0) lines.Add("İlk uyarı: " + LeadLabel(t.LeadMinutes) + " önce");
        if (t.Nag) lines.Add("Bitene kadar " + NagLabel(t.NagHours) + " hatırlatılır");
        if (t.IsRecurring) lines.Add("Tekrar: " + t.RepeatText);
        if (!string.IsNullOrWhiteSpace(t.Notes)) lines.Add("");
        if (!string.IsNullOrWhiteSpace(t.Notes)) lines.Add(t.Notes);
        return string.Join("\n", lines);
    }

    public static string LeadLabel(int minutes) => minutes switch
    {
        0 => "tam zamanında",
        < 60 => minutes + " dakika",
        < 1440 => (minutes / 60) + " saat",
        < 10080 => (minutes / 1440) + " gün",
        _ => (minutes / 10080) + " hafta"
    };

    public static string NagLabel(int hours) => hours switch
    {
        1 => "saatte bir",
        < 24 => hours + " saatte bir",
        24 => "günde bir",
        48 => "2 günde bir",
        72 => "3 günde bir",
        168 => "haftada bir",
        _ => (hours / 24) + " günde bir"
    };

    /// <summary>"Bugün · 22 Eylül Pazartesi" gibi grup başlığı metni.</summary>
    public static string DayHeader(DateTime d)
    {
        var diff = (d.Date - DateTime.Today).Days;
        var pretty = d.ToString("d MMMM dddd", Tr);
        return diff switch
        {
            0 => "Bugün · " + pretty,
            1 => "Yarın · " + pretty,
            -1 => "Dün · " + pretty,
            < 0 => pretty,
            < 7 => pretty,
            _ => pretty
        };
    }
}
