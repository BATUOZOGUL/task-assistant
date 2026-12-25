using System.IO;
using Microsoft.Win32;

namespace GorevAsistani;

/// <summary>
/// Windows açılışında başlatma. Sadece kullanıcı hesabı altındaki Run anahtarını kullanır,
/// sistem ayarlarına dokunmaz ve tek tıkla geri alınır.
/// </summary>
public static class Autostart
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string ValueName = "GorevAsistani";

    public static string ExePath =>
        Environment.ProcessPath ?? Path.Combine(AppContext.BaseDirectory, "GorevAsistani.exe");

    public static bool IsEnabled
    {
        get
        {
            try
            {
                using var k = Registry.CurrentUser.OpenSubKey(RunKey);
                return k?.GetValue(ValueName) is string s && s.Contains("GorevAsistani", StringComparison.OrdinalIgnoreCase);
            }
            catch { return false; }
        }
    }

    public static bool Set(bool enabled)
    {
        try
        {
            using var k = Registry.CurrentUser.CreateSubKey(RunKey, true);
            if (k == null) return false;
            if (enabled)
                k.SetValue(ValueName, $"\"{ExePath}\" --tray");
            else
                k.DeleteValue(ValueName, false);
            return true;
        }
        catch (Exception ex)
        {
            Store.Log("Autostart hatası: " + ex.Message);
            return false;
        }
    }
}
