using System.Windows;
using System.Windows.Threading;

namespace GorevAsistani;

/// <summary>Görev üzerinde yapılan işlemler — tek yerden, ki tekrar mantığı bir tane olsun.</summary>
public static class TaskOps
{
    /// <summary>"Yaptım". Tekrarlı görev ise bir sonraki tarihe atlar, tek seferlikse kapanır.</summary>
    public static void Complete(TaskItem t)
    {
        if (t.IsRecurring)
        {
            t.History.Add(DateTime.Now);
            t.Due = t.NextOccurrence(t.Due);
            t.Done = false;
            t.DoneAt = null;
        }
        else
        {
            t.Done = true;
            t.DoneAt = DateTime.Now;
        }
        t.SnoozeUntil = null;
        t.LastNotified = null;
        Store.SaveSoon();
    }

    public static void Reopen(TaskItem t)
    {
        t.Done = false;
        t.DoneAt = null;
        t.SnoozeUntil = null;
        t.LastNotified = null;
        Store.SaveSoon();
    }

    /// <summary>Hatırlatmayı erteler. Süre hiçbir zaman 1 saati aşmaz.</summary>
    public static void Snooze(TaskItem t, int minutes)
    {
        var m = Math.Clamp(minutes, 1, AppSettings.MaxSnoozeMinutes);
        t.SnoozeUntil = DateTime.Now.AddMinutes(m);
        t.LastNotified = DateTime.Now;
        Store.SaveSoon();
    }

    /// <summary>Uygulama içindeki "hepsini ertele" düğmesinin süresi.</summary>
    public const int BulkSnoozeHours = 7;

    /// <summary>
    /// Toplu erteleme — pop-up'taki 1 saatlik üst sınır buraya uygulanmaz,
    /// çünkü bu düğmeye ancak uygulamanın içinden bilerek basılır.
    /// </summary>
    public static int SnoozeAllOverdue(int hours)
    {
        var now = DateTime.Now;
        var until = now.AddHours(hours);

        var hit = Store.Data.Tasks.Where(t => !t.Done && t.Due < now).ToList();
        foreach (var t in hit)
        {
            t.SnoozeUntil = until;
            t.LastNotified = now;
        }

        if (hit.Count > 0) Store.SaveNow();
        return hit.Count;
    }

    /// <summary>"15 dk" / "1 saat" gibi kısa etiket.</summary>
    public static string SnoozeLabel(int minutes) => minutes >= 60 ? "1 saat" : minutes + " dk";

    /// <summary>Görevi çöp kutusuna taşır. Kalıcı silme sadece çöp boşaltılınca olur.</summary>
    public static void Delete(TaskItem t)
    {
        Store.Data.Tasks.RemoveAll(x => x.Id == t.Id);

        t.DeletedAt = DateTime.Now;
        Store.Data.Trash.RemoveAll(x => x.Id == t.Id);
        Store.Data.Trash.Insert(0, t);
        // Çöp kutusu hiç budanmaz: silinen her görev geri getirilebilir.
        Store.SaveNow();
    }

    /// <summary>Çöpteki en son silinen görevi geri getirir.</summary>
    public static TaskItem? RestoreLast()
    {
        if (Store.Data.Trash.Count == 0) return null;
        var t = Store.Data.Trash[0];
        Store.Data.Trash.RemoveAt(0);
        t.DeletedAt = null;
        Store.Data.Tasks.Add(t);
        Store.SaveNow();
        return t;
    }
}

/// <summary>
/// Hatırlatma motoru. 15 saniyede bir kontrol eder; uyku/kilit dönüşlerinde de tetiklenir,
/// böylece bilgisayar kapalıyken geçen hatırlatmalar açılır açılmaz karşınıza çıkar.
/// </summary>
public static class Reminders
{
    private static DispatcherTimer? _timer;
    private static ReminderWindow? _window;

    public static void Start()
    {
        _timer = new DispatcherTimer(DispatcherPriority.Background)
        {
            Interval = TimeSpan.FromSeconds(15)
        };
        _timer.Tick += (_, _) => Tick();
        _timer.Start();
    }

    /// <summary>
    /// Uygulama açılışında / uykudan dönüşte: uzun süredir bildirilmemiş görevleri
    /// "yeniden bildirilebilir" yapar. Erteleme aktifse ona dokunmaz.
    /// </summary>
    public static void CatchUp()
    {
        var now = DateTime.Now;
        foreach (var t in Store.Data.Tasks)
        {
            if (t.Done) continue;
            if (t.SnoozeUntil is DateTime s && now < s) continue;
            if (t.LastNotified is DateTime ln && (now - ln).TotalHours >= 4)
                t.LastNotified = null;
        }
    }

    public static void Tick()
    {
        try
        {
            var now = DateTime.Now;
            var due = Store.Data.Tasks
                .Where(t => ShouldFire(t, now))
                .OrderBy(t => t.Due)
                .ToList();

            if (due.Count == 0) return;

            foreach (var t in due) t.LastNotified = now;
            Store.SaveSoon();
            Popup(due);
        }
        catch (Exception ex)
        {
            Store.Log("Tick hatası: " + ex);
        }
    }

    public static bool ShouldFire(TaskItem t, DateTime now)
    {
        if (t.Done) return false;
        if (t.SnoozeUntil is DateTime s && now < s) return false;
        if (now < t.FireStart) return false;

        // Erteleme süresi doldu, henüz yeniden bildirilmedi
        if (t.SnoozeUntil is DateTime s2 && (t.LastNotified is null || t.LastNotified < s2))
            return true;

        if (t.LastNotified is null) return true;

        // Uzun vadeli iş: bitene kadar aralıklarla dürt
        if (t.Nag && (now - t.LastNotified.Value).TotalHours >= Math.Max(1, t.NagHours))
            return true;

        // Ön uyarı yapılmıştı, şimdi asıl saat geldi
        if (!t.Nag && t.LastNotified < t.Due && now >= t.Due)
            return true;

        return false;
    }

    public static void Popup(List<TaskItem> tasks)
    {
        if (tasks.Count == 0) return;

        if (_window is { IsLoaded: true })
        {
            _window.AddTasks(tasks);
            _window.Bump();
            return;
        }

        _window = new ReminderWindow(tasks);
        _window.Closed += (_, _) => _window = null;
        _window.ShowPopup();
    }

    /// <summary>Tepsi menüsünden "bekleyenleri göster" için.</summary>
    public static void ShowPending()
    {
        var now = DateTime.Now;
        var pending = Store.Data.Tasks
            .Where(t => !t.Done && now >= t.FireStart)
            .OrderBy(t => t.Due)
            .ToList();

        if (pending.Count == 0)
        {
            App.Tray?.ShowBalloonTip(3000, "Görev Asistanı", "Şu an bekleyen bir hatırlatma yok.",
                System.Windows.Forms.ToolTipIcon.Info);
            return;
        }
        Popup(pending);
    }
}
