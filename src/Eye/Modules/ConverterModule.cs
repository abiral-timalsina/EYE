using System.Globalization;
using System.Net.Http;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using Notchify.Core;
using static Notchify.Views.ViewKit;

namespace Notchify.Modules;

public sealed class RateCache
{
    public DateTime FetchedUtc { get; set; }
    public Dictionary<string, double> Rates { get; set; } = new();
}

public sealed record UnitDef(string Name, double Factor);

/// <summary>Units and currency converter. Nepali rupee is the default target. Rates come from open.er-api.com once a day and are cached for offline use.</summary>
public sealed class ConverterModule : NotchModule
{
    public override string Id => "converter";
    public override string Title => "Converter";
    public override string ShortTitle => "Convert";
    public override string Glyph => "\uE8EF";
    public override string Description => "Units and currency. Nepali rupee by default. Rates update once a day and are kept for offline use.";

    private const string CacheName = "converter-rates";
    private static readonly HttpClient Http = CreateHttp();
    private static RateCache _cache = new();
    private static bool _fetching;
    private static string _status = "";
    private static event Action? RatesChanged;

    private static readonly string[] Categories = { "Currency", "Length", "Mass", "Data", "Volume", "Speed", "Time" };
    private static readonly string[] Favorites = { "NPR", "USD", "EUR", "GBP", "INR", "AUD", "CAD", "JPY", "CNY", "AED", "SAR", "QAR", "MYR", "KRW" };

    private static readonly Dictionary<string, (string From, string To)> Defaults = new()
    {
        ["Currency"] = ("USD", "NPR"),
        ["Length"] = ("km", "mi"),
        ["Mass"] = ("kg", "lb"),
        ["Data"] = ("GB", "MB"),
        ["Volume"] = ("l", "gal"),
        ["Speed"] = ("km/h", "mph"),
        ["Time"] = ("h", "min"),
    };

    // Factor = how many base units (metre, kilogram, byte, litre, m/s, second) one of this unit is.
    private static readonly Dictionary<string, UnitDef[]> Units = new()
    {
        ["Length"] = new[] { new UnitDef("mm", 0.001), new UnitDef("cm", 0.01), new UnitDef("m", 1), new UnitDef("km", 1000), new UnitDef("in", 0.0254), new UnitDef("ft", 0.3048), new UnitDef("yd", 0.9144), new UnitDef("mi", 1609.344) },
        ["Mass"] = new[] { new UnitDef("mg", 0.000001), new UnitDef("g", 0.001), new UnitDef("kg", 1), new UnitDef("t", 1000), new UnitDef("oz", 0.028349523125), new UnitDef("lb", 0.45359237) },
        ["Data"] = new[] { new UnitDef("bit", 0.125), new UnitDef("B", 1), new UnitDef("KB", 1024), new UnitDef("MB", 1048576), new UnitDef("GB", 1073741824), new UnitDef("TB", 1099511627776) },
        ["Volume"] = new[] { new UnitDef("ml", 0.001), new UnitDef("l", 1), new UnitDef("tsp", 0.00492892159375), new UnitDef("tbsp", 0.01478676478125), new UnitDef("fl oz", 0.0295735295625), new UnitDef("cup", 0.2365882365), new UnitDef("gal", 3.785411784) },
        ["Speed"] = new[] { new UnitDef("m/s", 1), new UnitDef("km/h", 0.2777777777778), new UnitDef("mph", 0.44704), new UnitDef("knot", 0.5144444444444), new UnitDef("ft/s", 0.3048) },
        ["Time"] = new[] { new UnitDef("ms", 0.001), new UnitDef("s", 1), new UnitDef("min", 60), new UnitDef("h", 3600), new UnitDef("day", 86400), new UnitDef("week", 604800) },
    };

    private static HttpClient CreateHttp()
    {
        var c = new HttpClient { Timeout = TimeSpan.FromSeconds(10) };
        c.DefaultRequestHeaders.UserAgent.ParseAdd("NotchApp/1.0");
        return c;
    }

    protected override void Start()
    {
        _cache = JsonStore.Load<RateCache>(CacheName) ?? new RateCache();
        _cache.Rates ??= new Dictionary<string, double>();
        // One fetch per half day is plenty: the service only updates daily.
        if (_cache.Rates.Count == 0 || DateTime.UtcNow - _cache.FetchedUtc > TimeSpan.FromHours(12))
            _ = RefreshRatesAsync();
    }

    private static async Task RefreshRatesAsync()
    {
        if (_fetching) return;
        _fetching = true;
        _status = "Updating rates…";
        RatesChanged?.Invoke();
        try
        {
            var json = await Http.GetStringAsync("https://open.er-api.com/v6/latest/USD");
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            if (root.GetProperty("result").GetString() != "success") throw new Exception("rate service did not return success");
            var rates = new Dictionary<string, double>();
            foreach (var p in root.GetProperty("rates").EnumerateObject())
                if (p.Value.ValueKind == JsonValueKind.Number) rates[p.Name] = p.Value.GetDouble();
            if (rates.Count > 0)
            {
                _cache = new RateCache { FetchedUtc = DateTime.UtcNow, Rates = rates };
                JsonStore.Save(CacheName, _cache);
                _status = "";
            }
        }
        catch (Exception ex)
        {
            Log.Info("converter rates: " + ex.Message);
            _status = _cache.Rates.Count > 0 ? "Offline, using saved rates" : "No rates yet, check your connection";
        }
        finally
        {
            _fetching = false;
            RatesChanged?.Invoke();
        }
    }

    private static List<string> UnitNames(string category)
    {
        if (category != "Currency") return Units[category].Select(u => u.Name).ToList();
        var codes = _cache.Rates.Keys.ToList();
        var names = new List<string>();
        foreach (var f in Favorites) if (codes.Contains(f)) names.Add(f);
        foreach (var c in codes.OrderBy(x => x, StringComparer.Ordinal)) if (!names.Contains(c)) names.Add(c);
        return names;
    }

    private static bool TryConvert(string category, double amount, string fromName, string toName, out double result)
    {
        result = 0;
        if (category == "Currency")
        {
            // Rates are "units of this currency per 1 USD".
            if (!_cache.Rates.TryGetValue(fromName, out var rf) || !_cache.Rates.TryGetValue(toName, out var rt) || rf == 0) return false;
            result = amount / rf * rt;
            return true;
        }
        var list = Units[category];
        var f = list.FirstOrDefault(u => u.Name == fromName);
        var t = list.FirstOrDefault(u => u.Name == toName);
        if (f == null || t == null) return false;
        result = amount * f.Factor / t.Factor;
        return true;
    }

    private static string Format(double v, bool currency)
    {
        if (double.IsNaN(v) || double.IsInfinity(v)) return "-";
        if (currency) return v.ToString("#,##0.00##", CultureInfo.InvariantCulture);
        var a = Math.Abs(v);
        if (a != 0 && (a < 0.0001 || a >= 1e12)) return v.ToString("0.#####E+0", CultureInfo.InvariantCulture);
        return v.ToString("#,##0.######", CultureInfo.InvariantCulture);
    }

    public override FrameworkElement CreateView()
    {
        var category = "Currency";
        var busy = false; // true while the boxes are being refilled
        var lastCopy = "";

        var amountBox = new TextBox { Tag = "Amount", Text = "1", Width = 110 };
        var fromBox = new ComboBox { Width = 100, Margin = new Thickness(8, 0, 0, 0) };
        var toBox = new ComboBox { Width = 100 };
        var chips = new WrapPanel { Margin = new Thickness(0, 0, 0, 8) };

        var result = Text("", "Body", 30);
        result.FontWeight = FontWeights.SemiBold;
        result.TextWrapping = TextWrapping.Wrap;
        var note = Text("", "Body", 11);
        note.Opacity = 0.6;
        note.TextWrapping = TextWrapping.Wrap;

        var swapBtn = IconButton("\uE8AB", "Swap", (s, e) =>
        {
            var a = fromBox.SelectedItem;
            var b = toBox.SelectedItem;
            busy = true;
            fromBox.SelectedItem = b;
            toBox.SelectedItem = a;
            busy = false;
            Recalc();
        });
        var copyBtn = IconButton(Glyphs.Copy, "Copy result", (s, e) =>
        {
            if (lastCopy.Length > 0) Notch.Clipboard.SetTextSilently(lastCopy);
        });
        var refreshBtn = IconButton("\uE72C", "Update rates now", (s, e) => { _ = RefreshRatesAsync(); });

        void Recalc()
        {
            var fromName = fromBox.SelectedItem as string;
            var toName = toBox.SelectedItem as string;
            double amount;
            var raw = (amountBox.Text ?? "").Replace(",", "").Trim();
            if (fromName == null || toName == null ||
                !double.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out amount) ||
                !TryConvert(category, amount, fromName, toName, out var r))
            {
                result.Text = "-";
                lastCopy = "";
                return;
            }
            result.Text = Format(r, category == "Currency") + " " + toName;
            lastCopy = r.ToString("0.######", CultureInfo.InvariantCulture);
        }

        void UpdateNote()
        {
            if (category != "Currency")
            {
                note.Text = "";
                refreshBtn.Visibility = Visibility.Collapsed;
                return;
            }
            refreshBtn.Visibility = Visibility.Visible;
            var parts = new List<string>();
            if (!string.IsNullOrEmpty(_status)) parts.Add(_status);
            if (_cache.Rates.Count > 0) parts.Add("Updated " + _cache.FetchedUtc.ToLocalTime().ToString("MMM d, HH:mm", CultureInfo.InvariantCulture));
            parts.Add("Rates by exchangerate-api.com");
            note.Text = string.Join("  ·  ", parts);
        }

        void FillUnits(bool keep)
        {
            var oldFrom = fromBox.SelectedItem as string;
            var oldTo = toBox.SelectedItem as string;
            var names = UnitNames(category);
            busy = true;
            fromBox.ItemsSource = names;
            toBox.ItemsSource = names;
            var d = Defaults[category];
            var wantFrom = keep && oldFrom != null && names.Contains(oldFrom) ? oldFrom : d.From;
            var wantTo = keep && oldTo != null && names.Contains(oldTo) ? oldTo : d.To;
            fromBox.SelectedItem = names.Contains(wantFrom) ? wantFrom : names.FirstOrDefault();
            toBox.SelectedItem = names.Contains(wantTo) ? wantTo : names.FirstOrDefault();
            busy = false;
            Recalc();
            UpdateNote();
        }

        void BuildChips()
        {
            chips.Children.Clear();
            foreach (var name in Categories)
            {
                var n = name;
                chips.Children.Add(Chip(n, (s, e) =>
                {
                    category = n;
                    BuildChips();
                    FillUnits(false);
                }, null, n == category));
            }
        }

        amountBox.TextChanged += (s, e) => Recalc();
        fromBox.SelectionChanged += (s, e) => { if (!busy) Recalc(); };
        toBox.SelectionChanged += (s, e) => { if (!busy) Recalc(); };

        var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 8) };
        row.Children.Add(amountBox);
        row.Children.Add(fromBox);
        row.Children.Add(swapBtn);
        row.Children.Add(toBox);

        var actions = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 6, 0, 0) };
        actions.Children.Add(copyBtn);
        actions.Children.Add(refreshBtn);

        var resultPanel = new StackPanel();
        resultPanel.Children.Add(result);
        resultPanel.Children.Add(note);
        resultPanel.Children.Add(actions);

        var root = new StackPanel();
        root.Children.Add(chips);
        root.Children.Add(row);
        root.Children.Add(Card(resultPanel));

        // When fresh rates arrive, refill the boxes but keep what the user picked.
        void OnRates() => root.Dispatcher.BeginInvoke(new Action(() => FillUnits(true)));
        root.Loaded += (s, e) => { RatesChanged += OnRates; };
        root.Unloaded += (s, e) => { RatesChanged -= OnRates; };

        BuildChips();
        FillUnits(false);
        return Scroll(root);
    }

    public override IEnumerable<PaletteCommand> Commands => new[]
    {
        new PaletteCommand("Converter: units and currency (NPR)", Glyph, () => Notch.Shell.OpenTab(Id), null, "convert currency rupee npr units length mass"),
    };
}