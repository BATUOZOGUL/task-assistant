using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;

namespace GorevAsistani;

public readonly record struct DayInfo(int Total, int Done, int Overdue, bool Urgent);

/// <summary>
/// Ay takvimi. Ana ekranda görev noktalarıyla, tarih seçicide sade haliyle kullanılır.
/// </summary>
public class MonthGrid : UserControl
{
    private static readonly CultureInfo Tr = new("tr-TR");
    private static readonly string[] DayNames = { "Pzt", "Sal", "Çar", "Per", "Cum", "Cmt", "Paz" };

    private readonly Grid _cells = new();
    private readonly Grid _root = new();

    public DateTime Month { get; private set; } = new(DateTime.Today.Year, DateTime.Today.Month, 1);
    public DateTime? Selected { get; set; }
    public bool Compact { get; set; }
    public Func<DateTime, DayInfo>? InfoProvider { get; set; }

    public event Action<DateTime>? DatePicked;
    public event Action? MonthChanged;

    public MonthGrid()
    {
        Focusable = false;
        _root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });   // başlık
        _root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });   // gün adları
        _root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }); // günler
        Content = _root;
    }

    public void SetMonth(DateTime anyDayInMonth)
    {
        Month = new DateTime(anyDayInMonth.Year, anyDayInMonth.Month, 1);
        Rebuild();
    }

    public void Shift(int months)
    {
        Month = Month.AddMonths(months);
        Rebuild();
        MonthChanged?.Invoke();
    }

    private static SolidColorBrush B(string key) => (SolidColorBrush)Application.Current.Resources[key];

    public void Rebuild()
    {
        _root.Children.Clear();
        _cells.Children.Clear();
        _cells.RowDefinitions.Clear();
        _cells.ColumnDefinitions.Clear();

        // ---- Başlık satırı ----
        var head = new Grid { Margin = new Thickness(2, 0, 2, Compact ? 8 : 14) };
        head.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        head.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        // Her yeniden çizimde yeni bir başlık — eskisi hâlâ önceki Grid'in çocuğu olurdu
        var title = new TextBlock
        {
            Text = Tr.TextInfo.ToTitleCase(Month.ToString("MMMM yyyy", Tr)),
            FontFamily = (FontFamily)Application.Current.Resources["UiFont"],
            FontSize = Compact ? 14 : 18,
            FontWeight = FontWeights.SemiBold,
            Foreground = B("Text"),
            VerticalAlignment = VerticalAlignment.Center
        };
        head.Children.Add(title);

        var navs = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        navs.Children.Add(NavButton("IcLeft", () => Shift(-1)));
        if (!Compact)
        {
            var today = new Button
            {
                Content = "Bugün",
                Style = (Style)Application.Current.Resources["Ghost"],
                Height = 32,
                Padding = new Thickness(12, 0, 12, 0),
                Margin = new Thickness(6, 0, 6, 0),
                FontSize = 12
            };
            today.Click += (_, _) => { SetMonth(DateTime.Today); Selected = DateTime.Today; Rebuild(); DatePickedSafe(DateTime.Today); MonthChanged?.Invoke(); };
            navs.Children.Add(today);
        }
        navs.Children.Add(NavButton("IcRight", () => Shift(1)));
        Grid.SetColumn(navs, 1);
        head.Children.Add(navs);
        Grid.SetRow(head, 0);
        _root.Children.Add(head);

        // ---- Gün adları ----
        var names = new Grid { Margin = new Thickness(0, 0, 0, Compact ? 2 : 6) };
        for (var i = 0; i < 7; i++) names.ColumnDefinitions.Add(new ColumnDefinition());
        for (var i = 0; i < 7; i++)
        {
            var tb = new TextBlock
            {
                Text = DayNames[i],
                FontSize = Compact ? 10.5 : 11.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = i >= 5 ? B("TextFaint") : B("TextDim"),
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 0, 0, 4)
            };
            Grid.SetColumn(tb, i);
            names.Children.Add(tb);
        }
        Grid.SetRow(names, 1);
        _root.Children.Add(names);

        // ---- Günler ----
        for (var i = 0; i < 7; i++) _cells.ColumnDefinitions.Add(new ColumnDefinition());

        var firstDow = ((int)Month.DayOfWeek + 6) % 7;   // Pazartesi = 0
        var start = Month.AddDays(-firstDow);
        var weeks = (int)Math.Ceiling((firstDow + DateTime.DaysInMonth(Month.Year, Month.Month)) / 7.0);

        for (var r = 0; r < weeks; r++)
            _cells.RowDefinitions.Add(new RowDefinition { Height = Compact ? GridLength.Auto : new GridLength(1, GridUnitType.Star) });

        for (var r = 0; r < weeks; r++)
        {
            for (var c = 0; c < 7; c++)
            {
                var day = start.AddDays(r * 7 + c);
                var cell = BuildCell(day);
                Grid.SetRow(cell, r);
                Grid.SetColumn(cell, c);
                _cells.Children.Add(cell);
            }
        }

        Grid.SetRow(_cells, 2);
        _cells.VerticalAlignment = Compact ? VerticalAlignment.Top : VerticalAlignment.Stretch;
        _root.Children.Add(_cells);
    }

    private Button NavButton(string iconKey, Action action)
    {
        var path = new System.Windows.Shapes.Path
        {
            Style = (Style)Application.Current.Resources["IcoSmall"],
            Data = (Geometry)Application.Current.Resources[iconKey],
            Stroke = B("TextDim")
        };
        var b = new Button
        {
            Content = path,
            Style = (Style)Application.Current.Resources["IconBtn"],
            Width = 30,
            Height = 30
        };
        b.Click += (_, _) => action();
        return b;
    }

    private void DatePickedSafe(DateTime d) => DatePicked?.Invoke(d);

    private UIElement BuildCell(DateTime day)
    {
        var inMonth = day.Month == Month.Month;
        var isToday = day.Date == DateTime.Today;
        var isSelected = Selected.HasValue && Selected.Value.Date == day.Date;
        var weekend = day.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday;

        var border = new Border
        {
            CornerRadius = new CornerRadius(Compact ? 8 : 10),
            Margin = new Thickness(Compact ? 1.5 : 3),
            MinHeight = Compact ? 32 : 58,
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(1),
            BorderBrush = Brushes.Transparent,
            Cursor = Cursors.Hand,
            Padding = new Thickness(Compact ? 0 : 6)
        };

        if (isSelected)
        {
            border.Background = B("AccentSoft");
            border.BorderBrush = B("Accent");
        }
        else if (isToday)
        {
            border.Background = (SolidColorBrush)new BrushConverter().ConvertFrom("#FF1B2029")!;
            border.BorderBrush = (SolidColorBrush)new BrushConverter().ConvertFrom("#553ECF8E")!;
        }
        else if (inMonth)
        {
            border.Background = (SolidColorBrush)new BrushConverter().ConvertFrom("#FF141821")!;
        }

        var stack = new StackPanel { VerticalAlignment = Compact ? VerticalAlignment.Center : VerticalAlignment.Top };

        var num = new TextBlock
        {
            Text = day.Day.ToString(),
            FontSize = Compact ? 12 : 13.5,
            FontWeight = isToday || isSelected ? FontWeights.Bold : FontWeights.Normal,
            HorizontalAlignment = Compact ? HorizontalAlignment.Center : HorizontalAlignment.Left,
            Foreground = !inMonth ? B("TextFaint")
                       : isSelected ? B("Accent")
                       : isToday ? B("Green")
                       : weekend ? B("TextDim")
                       : B("Text")
        };
        if (!inMonth) num.Opacity = 0.45;
        stack.Children.Add(num);

        if (!Compact)
        {
            var info = InfoProvider?.Invoke(day.Date) ?? default;
            if (info.Total > 0)
            {
                var dots = new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    Margin = new Thickness(0, 5, 0, 0),
                    HorizontalAlignment = HorizontalAlignment.Left
                };

                var show = Math.Min(info.Total, 4);
                for (var i = 0; i < show; i++)
                {
                    Brush fill = info.Overdue > i ? B("Red")
                               : info.Urgent && i == 0 ? B("Amber")
                               : info.Done >= info.Total ? B("Green")
                               : B("Accent");
                    dots.Children.Add(new Ellipse
                    {
                        Width = 5.5,
                        Height = 5.5,
                        Fill = fill,
                        Margin = new Thickness(0, 0, 3, 0),
                        Opacity = inMonth ? 1 : 0.4
                    });
                }
                if (info.Total > 4)
                {
                    dots.Children.Add(new TextBlock
                    {
                        Text = "+" + (info.Total - 4),
                        FontSize = 9.5,
                        Foreground = B("TextFaint"),
                        VerticalAlignment = VerticalAlignment.Center
                    });
                }
                stack.Children.Add(dots);
            }
        }
        else
        {
            var info = InfoProvider?.Invoke(day.Date) ?? default;
            if (info.Total > 0)
            {
                stack.Children.Add(new Ellipse
                {
                    Width = 4,
                    Height = 4,
                    Fill = info.Overdue > 0 ? B("Red") : B("Accent"),
                    Margin = new Thickness(0, 2, 0, 0),
                    HorizontalAlignment = HorizontalAlignment.Center
                });
            }
        }

        border.Child = stack;

        var hoverBg = (SolidColorBrush)new BrushConverter().ConvertFrom("#FF202634")!;
        var normalBg = border.Background;
        border.MouseEnter += (_, _) => { if (!isSelected) border.Background = hoverBg; };
        border.MouseLeave += (_, _) => { if (!isSelected) border.Background = normalBg; };
        border.MouseLeftButtonUp += (_, _) =>
        {
            Selected = day.Date;
            if (day.Month != Month.Month) Month = new DateTime(day.Year, day.Month, 1);
            Rebuild();
            DatePickedSafe(day.Date);
        };

        return border;
    }
}
