using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Threading;
using System.Threading.Tasks;
using System.Diagnostics;
using System.Linq;
using Notchify.Core;
using Notchify.Views;
using static Notchify.Views.ViewKit;
using RelayCommand = Notchify.Core.RelayCommand;

namespace Notchify.Modules;

/// <summary>Security tab: VPN connections and payload management.</summary>
public sealed class SecurityModule : NotchModule
{
    /// <summary>Payload data loaded from payloads.json.</summary>
    public class PayloadCategory
    {
        public string Category { get; }
        public string Title { get; }
        public List<string> Payloads { get; }

        public PayloadCategory(string category, string title, List<string> payloads)
        {
            Category = category;
            Title = title;
            Payloads = payloads;
        }
    }

    // Payloads data and state — loaded on a background thread, never blocks the UI thread
    public List<PayloadCategory>? PayloadCategories { get; private set; }
    private List<string> _allPayloads = new();
    private string _activeCategory = "All";
    private string _searchFilter = "";
    private bool _isPlaceholderMode = true;
    private string _activeSection = "VPN";
    private bool _showCategoryGrid = true;

    // UI element references for async rebuild when payloads finish loading
    private StackPanel? _contentContainer;
    private WrapPanel? _categoryChipsPanel;
    private ListBox? _payloadsList;
    private TextBox? _searchBox;
    private TextBlock? _debugText;
    private TextBlock? _countText;
    private Action? _buildContentAction;
    private WrapPanel? _tabChipsPanel;

    public override string Id => "security";
    public override string Title => "Security";
    public override string Glyph => Glyphs.Shield;
    public override string Description => "VPN connections and payload management.";

    public override FrameworkElement CreateView()
    {
        // Store a reference to BuildContent so async thread can call it when payloads finish loading
        _buildContentAction = () => BuildContent();

        _contentContainer = new StackPanel { Margin = new Thickness(0, 4, 0, 0) };

        // Category chips panel
        _categoryChipsPanel = new WrapPanel { Margin = new Thickness(0, 0, 0, 12) };

        // Debug: show loaded data count at top of Payloads section
        _debugText = new TextBlock
        {
            FontSize = 12,
            FontWeight = FontWeights.Normal,
            Margin = new Thickness(0, 0, 0, 8),
            Foreground = new SolidColorBrush(Colors.YellowGreen)
        };

        // Count display
        _countText = new TextBlock
        {
            FontSize = 11,
            Margin = new Thickness(0, 0, 0, 8)
        };

        // Virtualized payloads ListBox — MaxHeight constrains the viewport so
        // virtualization actually kicks in (otherwise StackPanel gives it infinite height)
        _payloadsList = new ListBox
        {
            Margin = new Thickness(0, 4, 0, 0),
            MinHeight = 80,
            MaxHeight = 500,
            SelectionMode = SelectionMode.Single
        };

        // Create ItemTemplate with copy button for each payload string
        // Using a Grid to ensure proper spacing between text and button
        // The Border provides visual separation between items
        // Button has white Foreground on blue (#FF0A84FF) Background for visibility
        var itemTemplate = (DataTemplate)XamlReader.Parse(
            "<DataTemplate xmlns=\"http://schemas.microsoft.com/winfx/2006/xaml/presentation\">" +
            "<Border Margin=\"4,2\" Padding=\"8,4\" Background=\"#33FFFFFF\" CornerRadius=\"4\">" +
            "<Grid><Grid.ColumnDefinitions><ColumnDefinition Width=\"*\"/><ColumnDefinition Width=\"Auto\"/></Grid.ColumnDefinitions>" +
            "<TextBlock Grid.Column=\"0\" Text=\"{Binding}\" Margin=\"0,0,12,0\" VerticalAlignment=\"Center\" TextWrapping=\"Wrap\" Foreground=\"White\"/>" +
            "<Button Grid.Column=\"1\" Content=\"Copy\" Width=\"60\" Height=\"24\" VerticalAlignment=\"Center\" Foreground=\"White\" Background=\"#FF0A84FF\" FontWeight=\"SemiBold\"/>" +
            "</Grid></Border></DataTemplate>");

        _payloadsList.ItemTemplate = itemTemplate;

        // Handle copy via PreviewMouseLeftButtonDown on the ListBox itself.
        // With virtualization, button instances are created/destroyed dynamically.
        // Using PreviewMouseLeftButtonDown (tunneling event) on the parent container
        // allows us to intercept clicks before they reach the button, then use
        // FindAncestor to locate the button in the visual tree and get its
        // DataContext (the bound payload string).
        // NOTE: We check Content="Copy" instead of Name since Name doesn't persist
        // properly through XamlReader.Parse dynamic templates.
        _payloadsList.PreviewMouseLeftButtonDown += (_, e) =>
        {
            var source = e.OriginalSource as DependencyObject;
            var button = FindAncestor<Button>(source);
            if (button != null && (string?)(button.Content as string) == "Copy")
            {
                var payload = button.DataContext as string;
                if (payload != null)
                {
                    Notch.Clipboard.SetTextSilently(payload);
                    button.Content = "Copied!";
                    Notch.Hub.Notify(Glyphs.Copy, "Payload copied", null, Ui.Green, IslandPriority.Low, 1.2);
                    e.Handled = true;

                    // Reset button content after 1 second
                    var timer = new DispatcherTimer
                    {
                        Interval = TimeSpan.FromMilliseconds(1000)
                    };
                    timer.Tick += (s, _) =>
                    {
                        button.Content = "Copy";
                        timer.Stop();
                    };
                    timer.Start();
                }
            }
        };

        // Search box
        _searchBox = new TextBox
        {
            Margin = new Thickness(0, 0, 0, 8),
            Text = ""
        };
        _searchBox.Tag = "Search payloads...";

        // Selection handler
        _payloadsList.SelectionChanged += (_, _) => { };

        void BuildCategoryGrid()
        {
            _categoryChipsPanel.Children.Clear();

            if (PayloadCategories != null)
            {
                foreach (var payloadCat in PayloadCategories)
                {
                    var cat = payloadCat; // capture loop variable
                    var tile = Chip(cat.Title, (_, _) =>
                    {
                        _activeCategory = cat.Category;
                        _searchFilter = "";
                        _showCategoryGrid = false;
                        BuildContent();
                    }, null, false);
                    tile.Padding = new Thickness(16, 12, 16, 12);
                    tile.Margin = new Thickness(0, 0, 8, 8);
                    _categoryChipsPanel.Children.Add(tile);
                }
            }

            var allTile = Chip("All", (_, _) =>
            {
                _activeCategory = "All";
                _searchFilter = "";
                _showCategoryGrid = false;
                BuildContent();
            }, null, false);
            allTile.Padding = new Thickness(16, 12, 16, 12);
            allTile.Margin = new Thickness(0, 0, 8, 8);
            _categoryChipsPanel.Children.Add(allTile);
        }

        void BuildContent()
        {
            try
            {
                _contentContainer.Children.Clear();

                if (PayloadCategories == null || PayloadCategories.Count == 0)
                {
                    // Still loading — show a loading state
                    _contentContainer.Children.Add(Text("Loading payloads...", "Title", 16));
                    return;
                }

                if (_activeSection == "VPN")
                {
                    var vpnCard = new StackPanel();

                    var statusHeader = Text("Not connected", "Title", 16);
                    statusHeader.Margin = new Thickness(0, 0, 0, 8);
                    vpnCard.Children.Add(statusHeader);

                    var importBtn = Chip("Import config", (_, _) =>
                    {
                        Notch.Hub.Notify(Glyphs.Info, "Import config", "Coming soon", Ui.Orange, IslandPriority.Low, 1.2);
                    }, Glyphs.Settings);
                    importBtn.Margin = new Thickness(0, 0, 0, 12);
                    vpnCard.Children.Add(importBtn);

                    var vpnList = new ListBox
                    {
                        Margin = new Thickness(0, 4, 0, 0),
                        MinHeight = 80
                    };
                    vpnCard.Children.Add(vpnList);

                    _contentContainer.Children.Add(Card(vpnCard));
                }
                else if (_showCategoryGrid)
                {
                    BuildCategoryGrid();
                    if (_categoryChipsPanel.Parent is Border oldCard) oldCard.Child = null;
                    _contentContainer.Children.Add(Card(_categoryChipsPanel));
                }
                else
                {
                    var backRow = Chip("Back", (_, _) =>
                    {
                        _showCategoryGrid = true;
                        BuildContent();
                    }, null, false);
                    backRow.Margin = new Thickness(0, 0, 0, 8);

                    var categoryTitle = _activeCategory == "All"
                        ? "All"
                        : (PayloadCategories.FirstOrDefault(p => p.Category == _activeCategory)?.Title ?? _activeCategory);

                    _debugText.Text = $"Loaded {PayloadCategories.Count} categories, {_allPayloads.Count} total payloads";

                    (_debugText.Parent as Panel)?.Children.Clear();

                    var payloadsCard = new StackPanel();
                    payloadsCard.Children.Add(backRow);
                    payloadsCard.Children.Add(Text(categoryTitle, "Title", 16));
                    payloadsCard.Children.Add(_debugText);
                    payloadsCard.Children.Add(_searchBox);
                    payloadsCard.Children.Add(_countText);
                    payloadsCard.Children.Add(_payloadsList);

                    _contentContainer.Children.Add(Card(payloadsCard));
                }

                UpdatePayloadsList();
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"BuildContent EXCEPTION: {ex.Message}");
                Debug.WriteLine($"BuildContent StackTrace: {ex.StackTrace}");
                var errorText = Text($"Error: {ex.Message}", "Title", 16);
                errorText.Foreground = Ui.Red;
                _contentContainer.Children.Add(errorText);
            }
        }

        void UpdatePayloadsList()
        {
            var visible = GetVisiblePayloads();
            int total = _activeCategory == "All" ? _allPayloads.Count :
                PayloadCategories?.FirstOrDefault(p => p.Category == _activeCategory)?.Payloads.Count ?? 0;
            _countText.Text = $"{visible.Count} of {total} payloads visible";
            _payloadsList.ItemsSource = visible;
        }

        List<string> GetVisiblePayloads()
        {
            string category = _activeCategory;

            if (category == "All")
            {
                return _allPayloads.Where(p => string.IsNullOrEmpty(_searchFilter) ||
                    p.IndexOf(_searchFilter, System.StringComparison.OrdinalIgnoreCase) >= 0).ToList();
            }
            else
            {
                var cat = PayloadCategories?.FirstOrDefault(p => p.Category == category);
                if (cat == null) return new List<string>();
                return cat.Payloads.Where(p => string.IsNullOrEmpty(_searchFilter) ||
                    p.IndexOf(_searchFilter, System.StringComparison.OrdinalIgnoreCase) >= 0).ToList();
            }
        }

        void SwitchSection(string section)
        {
            _activeSection = section;
            BuildContent();
            BuildTabChips();
        }

        void BuildTabChips()
        {
            _tabChipsPanel?.Children.Clear();
            if (_tabChipsPanel == null) return;

            _tabChipsPanel.Children.Add(Chip("Payloads", (_, _) => SwitchSection("Payloads"),
                Glyphs.Document, _activeSection == "Payloads"));

            _tabChipsPanel.Children.Add(Chip("VPN", (_, _) => SwitchSection("VPN"),
                Glyphs.Lock, _activeSection == "VPN"));
        }

        // Tab chips panel - VPN and Payloads sections
        _tabChipsPanel = new WrapPanel { Margin = new Thickness(0, 0, 0, 12) };
        BuildTabChips();
        BuildContent();

        var root = new StackPanel();
        root.Children.Add(_tabChipsPanel);
        root.Children.Add(_contentContainer);

        return Scroll(root);
    }

    public override IEnumerable<PaletteCommand> Commands => new PaletteCommand[]
    {
        new PaletteCommand("Open Security", Glyph, () => Notch.Shell.OpenTab(Id), null, "security vpn payload")
    };

    private void BuildContentIfViewBuilt()
    {
        if (_contentContainer != null && _buildContentAction != null)
            _buildContentAction();
    }

    public SecurityModule()
    {
        // Kick off payloads.json load on a background thread immediately.
        // CreateView() never blocks waiting for this — it shows a loading state instead.
        _ = Task.Run(async () =>
        {
            var loaded = LoadPayloads(); // synchronous parse on background thread
            if (Application.Current != null)
            {
                await Application.Current.Dispatcher.InvokeAsync(() =>
                {
                    PayloadCategories = loaded;
                    _allPayloads = loaded.SelectMany(c => c.Payloads).ToList();
                    BuildContentIfViewBuilt();
                });
            }
            else
            {
                // Application not ready yet; store directly — CreateViewCore will pick it up on UI thread
                PayloadCategories = loaded;
                _allPayloads = loaded.SelectMany(c => c.Payloads).ToList();
            }
        });
    }

    private static List<PayloadCategory> LoadPayloads()
    {
        var result = new List<PayloadCategory>();
        try
        {
            // Try multiple possible locations for payloads.json
            var possiblePaths = new[]
            {
                Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "payloads.json"),
                Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Data", "payloads.json"),
                Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "..", "Data", "payloads.json"),
                Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "..", "..", "Data", "payloads.json"),
                Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "..", "..", "..", "Data", "payloads.json")
            };

            string? path = null;
            foreach (var p in possiblePaths)
            {
                if (File.Exists(p))
                {
                    path = p;
                    break;
                }
            }

            if (path == null || !File.Exists(path))
            {
                System.Diagnostics.Debug.WriteLine($"payloads.json not found in any expected location");
                System.Diagnostics.Debug.WriteLine($"Current dir: {AppDomain.CurrentDomain.BaseDirectory}");
                return result;
            }

            System.Diagnostics.Debug.WriteLine($"Loading payloads from: {path}");

            string json = File.ReadAllText(path);
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;

            if (root.ValueKind == JsonValueKind.Array)
            {
                foreach (var element in root.EnumerateArray())
                {
                    string category = "";
                    string title = "";
                    var payloadsList = new List<string>();

                    if (element.TryGetProperty("category", out var catProp))
                        category = catProp.GetString() ?? "";

                    if (element.TryGetProperty("title", out var titleProp))
                        title = titleProp.GetString() ?? category;
                    else
                        title = category;

                    if (element.TryGetProperty("payloads", out var payloadsProp) && payloadsProp.ValueKind == JsonValueKind.Array)
                    {
                        foreach (var item in payloadsProp.EnumerateArray())
                        {
                            var payload = item.GetString();
                            if (payload != null)
                                payloadsList.Add(payload);
                        }
                    }

                    result.Add(new PayloadCategory(category, title, payloadsList));
                }
            }

            System.Diagnostics.Debug.WriteLine($"Loaded {result.Count} categories successfully");
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Failed to load payloads.json: {ex}");
        }
        return result;
    }

    // Helper to find ancestor elements in the visual tree
    private static T? FindAncestor<T>(DependencyObject? current) where T : DependencyObject
    {
        do
        {
            if (current == null) return null;
            if (current is T) return (T)current;
            current = VisualTreeHelper.GetParent(current);
        } while (current != null);
        return null;
    }
}