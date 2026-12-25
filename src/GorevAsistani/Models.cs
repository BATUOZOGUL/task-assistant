using System.Text.Json.Serialization;

namespace GorevAsistani;

public enum RepeatKind
{
    None = 0,
    Daily = 1,
    Weekdays = 2,
    Weekly = 3,
    BiWeekly = 4,
    Monthly = 5,
    Yearly = 6,
    EveryNDays = 7
}

public enum Pri
{
    Normal = 0,
    Important = 1,
    Urgent = 2
}

public class TaskItem
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Title { get; set; } = "";
    public string Notes { get; set; } = "";

    /// <summary>Görevin zamanı. AllDay ise saat kısmı 09:00 kabul edilir.</summary>
    public DateTime Due { get; set; } = DateTime.Today.AddHours(9);
    public bool AllDay { get; set; }

    public Pri Priority { get; set; } = Pri.Normal;
    public string Category { get; set; } = "Genel";

    public bool Done { get; set; }
    public DateTime? DoneAt { get; set; }

    public RepeatKind Repeat { get; set; } = RepeatKind.None;
    public int RepeatN { get; set; } = 3;

    /// <summary>Kaç dakika öncesinden hatırlatmaya başlasın (uzun vadeli işler için gün/hafta cinsinden de olabilir).</summary>
    public int LeadMinutes { get; set; }

    /// <summary>Uzun vadeli iş: bitene kadar aralıklarla tekrar hatırlat.</summary>
    public bool Nag { get; set; }
    public int NagHours { get; set; } = 24;

    public DateTime? SnoozeUntil { get; set; }
    public DateTime? LastNotified { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.Now;
    public DateTime? DeletedAt { get; set; }
    public List<DateTime> History { get; set; } = new();

    [JsonIgnore]
    public DateTime FireStart => Due.AddMinutes(-LeadMinutes);

    [JsonIgnore]
    public bool IsOverdue => !Done && DateTime.Now > Due;

    [JsonIgnore]
    public bool IsRecurring => Repeat != RepeatKind.None;

    public TaskItem Clone()
    {
        var c = (TaskItem)MemberwiseClone();
        c.History = new List<DateTime>(History);
        return c;
    }

    /// <summary>Bir sonraki tekrar tarihini hesaplar; geçmişte kalmaması için ileri sarar.</summary>
    public DateTime NextOccurrence(DateTime from)
    {
        var d = from;
        var guard = 0;
        do
        {
            d = Repeat switch
            {
                RepeatKind.Daily => d.AddDays(1),
                RepeatKind.Weekdays => NextWeekday(d),
                RepeatKind.Weekly => d.AddDays(7),
                RepeatKind.BiWeekly => d.AddDays(14),
                RepeatKind.Monthly => d.AddMonths(1),
                RepeatKind.Yearly => d.AddYears(1),
                RepeatKind.EveryNDays => d.AddDays(Math.Max(1, RepeatN)),
                _ => d.AddDays(1)
            };
            guard++;
        }
        while (d <= DateTime.Now && guard < 2000);
        return d;
    }

    private static DateTime NextWeekday(DateTime d)
    {
        do { d = d.AddDays(1); }
        while (d.DayOfWeek == DayOfWeek.Saturday || d.DayOfWeek == DayOfWeek.Sunday);
        return d;
    }

    [JsonIgnore]
    public string RepeatText => Repeat switch
    {
        RepeatKind.Daily => "Her gün",
        RepeatKind.Weekdays => "Hafta içi",
        RepeatKind.Weekly => "Her hafta",
        RepeatKind.BiWeekly => "2 haftada bir",
        RepeatKind.Monthly => "Her ay",
        RepeatKind.Yearly => "Her yıl",
        RepeatKind.EveryNDays => $"{Math.Max(1, RepeatN)} günde bir",
        _ => ""
    };
}

public class AppSettings
{
    /// <summary>Bir hatırlatma en fazla bu kadar ertelenebilir.</summary>
    public const int MaxSnoozeMinutes = 60;

    public bool StartMinimized { get; set; } = true;
    public bool Sound { get; set; } = true;
    public bool FocusPopup { get; set; } = true;

    /// <summary>Pop-up'ta çıkacak erteleme süreleri (dakika). Kullanıcı Ayarlar'dan belirler.</summary>
    public List<int> SnoozeOptions { get; set; } = new() { 5, 15, 30, 60 };

    /// <summary>Pop-up X ile kapatılınca uygulanan süre.</summary>
    public int DefaultSnoozeMinutes { get; set; } = 15;

    public List<string> Categories { get; set; } = new() { "Genel", "İş", "Kişisel", "Sağlık", "Finans", "Ev" };
    public bool SeededDemo { get; set; }

    /// <summary>Kaydedilmiş veriyi güvenli sınırlara çeker (eski dosyalarda 1 saati aşan süreler olabilir).</summary>
    public void Normalize()
    {
        SnoozeOptions = SnoozeOptions
            .Where(m => m is >= 1 and <= MaxSnoozeMinutes)
            .Distinct()
            .OrderBy(m => m)
            .ToList();

        if (SnoozeOptions.Count == 0) SnoozeOptions.Add(15);

        if (DefaultSnoozeMinutes > MaxSnoozeMinutes) DefaultSnoozeMinutes = MaxSnoozeMinutes;
        if (!SnoozeOptions.Contains(DefaultSnoozeMinutes))
            DefaultSnoozeMinutes = SnoozeOptions[0];

        if (Categories.Count == 0) Categories.Add("Genel");
    }
}

public class AppData
{
    public int Schema { get; set; } = 1;
    public List<TaskItem> Tasks { get; set; } = new();

    /// <summary>Silinen görevler burada durur — kalıcı silme ancak çöp boşaltılınca olur.</summary>
    public List<TaskItem> Trash { get; set; } = new();

    public AppSettings Settings { get; set; } = new();
}
