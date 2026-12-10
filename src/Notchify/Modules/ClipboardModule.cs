using System.Windows;
using Notchify.Core;
using Notchify.Services;
using Notchify.Views;

namespace Notchify.Modules;

/// <summary>Clipboard history with pins, smart actions (links, colours, emails), OCR search and auto-paste.</summary>
public sealed class ClipboardModule : NotchModule
{
    public override string Id => "clipboard";
    public override string Title => "Clipboard";
    public override string Glyph => Glyphs.Clipboard;
    public override string Description => "Every copy in a searchable history. Pins survive the cap and Clear. Images are OCR'd on-device.";

    public ClipboardService Service => Notch.Clipboard;

    protected override void Start()
    {
        SettingsStore.Current.Clipboard.Enabled = true;
        Notch.Clipboard.Captured += OnCaptured;
    }

    protected override void Stop()
    {
        SettingsStore.Current.Clipboard.Enabled = false;
        Notch.Clipboard.Captured -= OnCaptured;
    }

    private static void OnCaptured(ClipItem item)
    {
        // The notch is already open and you're looking at it, so no pop-up is needed.
        if (Notch.Shell.IsExpanded) return;

        string what = item.Kind switch
        {
            ClipKind.Image => "Image copied",
            ClipKind.Files => "Files copied",
            _ when item.IsColor => "Colour copied",
            _ when item.IsUrl => "Link copied",
            _ when item.IsEmail => "Email copied",
            _ => "Text copied",
        };

        var title = item.Kind == ClipKind.Text
            ? (item.Text ?? "").Trim().Replace("\r", "").Replace("\n", " ")
            : item.Preview;
        if (title.Length > 40) title = title[..40] + "…";

        var app = string.IsNullOrWhiteSpace(item.SourceApp) ? "Unknown app" : item.SourceApp;

        Notch.Hub.Show(new Island
        {
            Key = "copied",
            Glyph = item.KindGlyph,
            Title = title,
            Message = what + " · " + app,
            Accent = item.IsColor ? (item.ColorSwatch ?? Ui.Accent) : Ui.Accent,
            Priority = IslandPriority.Low,
            Duration = TimeSpan.FromSeconds(3),
        });
    }

    public override FrameworkElement CreateView() => new ClipboardView();

    public override IEnumerable<PaletteCommand> Commands
    {
        get
        {
            yield return new PaletteCommand("Clear clipboard history (keeps pins)", Glyphs.Delete, Notch.Clipboard.Clear, null, "clipboard");
            foreach (var item in Notch.Clipboard.Items.Where(i => i.Pinned).Take(20))
            {
                var it = item;
                yield return new PaletteCommand("Paste pinned: " + it.Preview, Glyphs.Pin, () => Notch.Clipboard.Paste(it), null, "clip");
            }
        }
    }
}