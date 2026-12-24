using System.Windows;
using System.Windows.Controls;
using Notchify.Core;
using Notchify.Views;
using static Notchify.Views.ViewKit;

namespace Notchify.Modules;

/// <summary>Security tab: VPN connections and payload management.</summary>
public sealed class SecurityModule : NotchModule
{
    public override string Id => "security";
    public override string Title => "Security";
    public override string Glyph => Glyphs.Shield;
    public override string Description => "VPN connections and payload management.";

    public override FrameworkElement CreateView()
    {
        var activeSection = "VPN"; // Default section

        var chipsPanel = new WrapPanel { Margin = new Thickness(0, 0, 0, 12) };

        var contentContainer = new StackPanel { Margin = new Thickness(0, 4, 0, 0) };

        void BuildView()
        {
            chipsPanel.Children.Clear();
            chipsPanel.Children.Add(Chip("Payloads", (_, _) =>
            {
                activeSection = "Payloads";
                BuildView();
            }, Glyphs.Document, activeSection == "Payloads"));

            chipsPanel.Children.Add(Chip("VPN", (_, _) =>
            {
                activeSection = "VPN";
                BuildView();
            }, Glyphs.Lock, activeSection == "VPN"));

            contentContainer.Children.Clear();

            if (activeSection == "VPN")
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

                var emptyList = new ListBox
                {
                    Margin = new Thickness(0, 4, 0, 0),
                    MinHeight = 80
                };
                vpnCard.Children.Add(emptyList);

                contentContainer.Children.Add(Card(vpnCard));
            }
            else
            {
                var payloadsCard = new StackPanel();
                payloadsCard.Children.Add(Text("Payloads section", "Title", 16));
                payloadsCard.Children.Add(Text("Coming soon", "Caption"));
                contentContainer.Children.Add(Card(payloadsCard));
            }
        }

        BuildView();

        var root = new StackPanel();
        root.Children.Add(chipsPanel);
        root.Children.Add(contentContainer);

        return Scroll(root);
    }

    public override IEnumerable<PaletteCommand> Commands => new PaletteCommand[]
    {
        new PaletteCommand("Open Security", Glyph, () => Notch.Shell.OpenTab(Id), null, "security vpn payload")
    };
}