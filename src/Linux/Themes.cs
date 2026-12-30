// Copyright (C) 2026 JramJAM
// SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0

using System.Runtime.InteropServices;
using static Jam.Gtk;

namespace Jam;

internal sealed partial class MainWindow
{
    [DllImport(LIB)] static extern void gtk_box_set_homogeneous(nint box, bool homogeneous);
    [DllImport(LIB)] static extern void gtk_widget_set_halign(nint widget, int alignment);
    [DllImport(LIB)] static extern void gtk_widget_set_no_show_all(nint widget, bool noShowAll);
    [DllImport(LIB)] static extern void gtk_overlay_set_overlay_pass_through(nint overlay, nint child, bool pass);
    [DllImport(LIB)] static extern void gtk_window_set_modal(nint window, bool modal);
    [DllImport(LIB)] static extern void gtk_window_set_transient_for(nint window, nint parent);
    [DllImport(LIB)] static extern void gtk_window_set_destroy_with_parent(nint window, bool destroy);
    [DllImport(LIB)] static extern void gtk_window_resize(nint window, int width, int height);
    [DllImport(LIB)] static extern nint gtk_widget_get_window(nint widget);
    [DllImport(Gdk)] static extern int gdk_screen_get_monitor_at_window(nint screen, nint window);
    [DllImport(Gdk)] static extern void gdk_screen_get_monitor_workarea(nint screen, int monitor, out Allocation rect);
    [DllImport(LIB)] static extern nint gtk_grid_new();
    [DllImport(LIB)] static extern void gtk_grid_set_column_homogeneous(nint grid, bool homogeneous);
    [DllImport(LIB)] static extern void gtk_grid_set_row_spacing(nint grid, uint spacing);
    [DllImport(LIB)] static extern void gtk_grid_set_column_spacing(nint grid, uint spacing);
    [DllImport(LIB)] static extern void gtk_grid_attach(nint grid, nint child, int col, int row, int width, int height);
    [DllImport(LIB)] static extern void gtk_container_child_set(nint parent, nint child, string name, int value, nint end);
    [DllImport(LIB)] static extern nint gtk_size_group_new(int mode);
    [DllImport(LIB)] static extern void gtk_size_group_add_widget(nint group, nint widget);
    [DllImport(LIB)] static extern nint gtk_toggle_button_new();
    [DllImport(LIB)] static extern void gtk_widget_queue_draw(nint widget);
    [DllImport(LIB)] static extern void gtk_widget_get_allocation(nint widget, out Allocation rect);
    [DllImport(LIB)] static extern nint gtk_scrolled_window_get_vadjustment(nint scroll);
    [DllImport(LIB)] static extern void gtk_adjustment_clamp_page(nint adjustment, double lower, double upper);
    [DllImport(LIB)] static extern nint gtk_widget_create_pango_layout(nint widget, string text);
    [DllImport("libpango-1.0.so.0")] static extern void pango_layout_get_pixel_size(nint layout, out int width, out int height);

    internal PalettePicker? Picker { get; private set; }
    internal nint ThemesDone => Picker?.Done ?? 0;
    internal nint PaletteControl { get; private set; }
    readonly Dictionary<nint, nint> shades = [];

    nint PaletteButton()
    {
        PaletteControl = ContentButton(VisualEditor.PaletteIcon(), "Color themes", Themes);
        Style(PaletteControl, "editor-symbol");
        gtk_widget_set_valign(PaletteControl, 3);
        On(PaletteControl, "destroy", () => PaletteControl = 0);
        return PaletteControl;
    }

    internal void Themes()
    {
        if (Busy) return;
        if (Picker == null)
        {
            Picker = new PalettePicker(this);
            On(Picker.Window, "destroy", () =>
            {
                Picker = null;
                if (!Closed && PaletteControl != 0) Focus(PaletteControl);
                UpdateIndicator();
            });
            UpdateIndicator();
        }
        gtk_window_present(Picker.Manager?.Window ?? Picker.Window);
    }

    void AddShade(nint overlay, nint window)
    {
        var shade = Gtk.Box(true, 0);
        shades.Add(window, shade);
        Style(shade, "modal-shade");
        gtk_widget_set_no_show_all(shade, true);
        gtk_overlay_add_overlay(overlay, shade);
        gtk_overlay_set_overlay_pass_through(overlay, shade, true);
        On(window, "destroy", () => shades.Remove(window));
    }

    void Shade(nint window, bool visible)
    {
        if (shades.TryGetValue(window, out var shade)) gtk_widget_set_visible(shade, visible);
    }

    int RunDialog(nint owner, nint dialog)
    {
        Shade(owner, true);
        try { return gtk_dialog_run(dialog); }
        finally { Shade(owner, false); }
    }

    nint ThemeDialog(nint owner, string title, nint layout)
    {
        var window = gtk_window_new(0);
        gtk_window_set_title(window, title);
        gtk_window_set_transient_for(window, owner);
        gtk_window_set_modal(window, true);
        gtk_window_set_destroy_with_parent(window, true);
        gtk_window_set_position(window, 4);
        Style(window, "palette-dialog");
        var overlay = gtk_overlay_new();
        Add(window, overlay);
        Margin(layout, 20);
        Add(overlay, layout);
        AddShade(overlay, window);
        On(window, "map", () => Shade(owner, true));
        On(window, "unmap", () => Shade(owner, false));
        return window;
    }

    static void Feedback(nint label, string message)
    {
        Tip(label, message);
        Text(label, message.ReplaceLineEndings(" "));
    }

    internal sealed class PalettePicker
    {
        readonly MainWindow owner;
        readonly AppearanceController appearance;
        PaletteLibrary Library => appearance.Library;
        readonly nint grid = gtk_grid_new(), hint = Line(""), scroll;
        internal readonly nint Status = Line(""), Window, Manage, Done;
        internal PaletteManager? Manager { get; private set; }
        internal int Columns { get; private set; } = 1;
        internal sealed record Card(nint Cell, nint Button, PalettePreview? Preview, nint Check,
            nint Variant, nint Sample, Action Render);
        internal readonly List<Card> Cards = [];
        IReadOnlyList<AppPalette>? catalog;
        bool compact, marking, closed;

        internal PalettePicker(MainWindow owner)
        {
            this.owner = owner;
            appearance = owner.Appearance;
            Library.Reload();
            var layout = Gtk.Box(true, 14);
            Window = owner.ThemeDialog(owner.Window, "Color themes", layout);
            compact = Library.Themes.Count == 0;
            SetSize();
            var heading = Gtk.Box(false, 14);
            Pack(heading, Label("Color themes", "palette-title"));
            Pack(heading, hint, true);
            Pack(layout, heading);
            gtk_grid_set_column_homogeneous(grid, true);
            gtk_grid_set_column_spacing(grid, 14);
            gtk_grid_set_row_spacing(grid, 14);
            gtk_widget_set_valign(grid, 1);
            gtk_widget_set_margin_end(grid, 6);
            Name(grid, "Color themes");
            scroll = Scroll(grid);
            gtk_scrolled_window_set_policy(scroll, 2, 1);
            Size(scroll, -1, 90);
            Pack(layout, scroll, true);
            var footer = Gtk.Box(false);
            Pack(footer, Status, true);
            var commands = Gtk.Box(false);
            gtk_widget_set_halign(commands, 2);
            Pack(commands, Manage = Button("Add/remove themes", ShowManager));
            Done = Button("Done", () => gtk_widget_destroy(Window), "suggested-action");
            Size(Done, 84, -1);
            Pack(commands, Done);
            Pack(footer, commands);
            Pack(layout, footer);
            int Em()
            {
                var font = gtk_widget_create_pango_layout(grid, "M");
                pango_layout_get_pixel_size(font, out int width, out _);
                g_object_unref(font);
                return width;
            }
            bool Narrow(int width) => width < Math.Max(540, Em() * 46);
            StackWhen(Window, heading, Narrow);
            StackWhen(Window, footer, Narrow);
            OnResize(Window, (width, _) =>
            {
                int count = Math.Clamp((width - 40) / Math.Max(300, Em() * 20), 1, 3);
                if (Columns == count) return;
                Columns = count;
                PositionCards();
            });
            On(gtk_scrolled_window_get_vadjustment(scroll), "changed", RevealFocusedCard);
            Connect(Window, "key-press-event", new Event((_, ev, _) =>
                gdk_event_get_keyval(ev, out var key) && Key(key) ? 1 : 0));
            appearance.Changed += Update;
            On(Window, "destroy", () => { closed = true; appearance.Changed -= Update; });
            Update();
            Show(Window);
            Focus(Cards.FirstOrDefault(c => Active(c.Button))?.Button ?? Cards[0].Button);
            RevealFocusedCard();
        }

        void SetSize()
        {
            var screen = gdk_screen_get_default();
            var monitor = gdk_screen_get_monitor_at_window(screen, gtk_widget_get_window(owner.Window));
            gdk_screen_get_monitor_workarea(screen, monitor, out var area);
            int width = Math.Min(compact ? 660 : 1040, (int)(area.Width * .95));
            int height = Math.Min(compact ? 238 : 680, (int)(area.Height * .9));
            if (gtk_widget_get_mapped(Window)) gtk_window_resize(Window, width, height);
            else gtk_window_set_default_size(Window, width, height);
        }

        void ShowManager()
        {
            if (Manager == null)
            {
                Manager = new PaletteManager(owner, Window);
                On(Manager.Window, "destroy", () => { Manager = null; if (!closed) Focus(Manage); });
            }
            gtk_window_present(Manager.Window);
        }

        void Update()
        {
            if (catalog != Library.Themes)
            {
                catalog = Library.Themes;
                if (compact && catalog.Count > 0) { compact = false; SetSize(); }
                var previews = Library.CreatePreviews(appearance.Dark, Cards.Select(c => c.Preview));
                Feedback(hint, catalog.Count == 0 ? "Use Add/remove themes to import a JSON theme or collection." :
                    previews.Any(p => p.Alternate != null) ? "Use the sun or moon to preview. Select a card to apply it." :
                    "Choose a theme to apply it immediately.");
                Clear(grid);
                Cards.Clear();
                AddCard(null);
                foreach (var preview in previews) AddCard(preview);
                Show(grid);
            }
            bool renamed = false;
            foreach (var card in Cards)
            {
                if (card.Preview?.FollowMode(appearance.Dark) == true)
                {
                    renamed |= card.Preview.ChangesName;
                    card.Render();
                }
                Mark(card);
            }
            if (renamed) PositionCards();
            Feedback(Status, Library.Warning ?? (Library.SelectionLabel + " selected." +
                (appearance.Contrast ? " High contrast takes priority." : "")));
        }

        void Mark(Card card)
        {
            bool selected = Library.Selected == card.Preview?.Current && Library.Mode == AppAppearance.System;
            Text(card.Check, selected ? "✓" : "");
            // GtkToggleButton emits clicked even on a programmatic change.
            marking = true;
            Active(card.Button, selected);
            marking = false;
            if (card.Sample != 0) gtk_widget_set_visible(card.Sample, !appearance.Contrast);
        }

        static void MatchSize(nint first, nint second, int mode)
        {
            var group = gtk_size_group_new(mode);
            gtk_size_group_add_widget(group, first);
            gtk_size_group_add_widget(group, second);
            g_object_unref(group);
        }

        void AddCard(PalettePreview? preview)
        {
            var button = gtk_toggle_button_new();
            Style(button, "palette-card");
            On(button, "clicked", () => { if (!marking) Choose(preview?.Current); });
            nint cell = button, variant = 0, sample = 0;
            var content = Gtk.Box(true, 6);
            Add(button, content);
            if (preview != null)
            {
                sample = VisualEditor.PaletteSample(preview);
                gtk_widget_set_no_show_all(sample, true);
                Pack(content, sample);
            }
            var title = Gtk.Box(false);
            Pack(content, title);
            var name = Line("", "palette-name");
            var caption = Line("");
            var check = Label("", "palette-check");
            gtk_widget_set_valign(check, 3);
            gtk_label_set_xalign(check, .5f);
            if (preview == null)
            {
                Pack(title, gtk_image_new_from_icon_name("video-display-symbolic", 1));
                Pack(title, name);
                Pack(title, caption, true);
                Pack(title, check);
            }
            else
            {
                Pack(title, name, true);
                if (preview.Alternate == null) Pack(title, Label(preview.Current.Mode, "palette-badge"));
                Pack(title, check);
                Pack(content, caption);
                if (preview.Alternate != null)
                {
                    // Sibling buttons keep preview and apply independent for pointer and keyboard users.
                    cell = gtk_overlay_new();
                    Add(cell, button);
                    variant = Button("", () => { }, "palette-variant");
                    var slot = Gtk.Box(false);
                    MatchSize(slot, variant, 3);
                    Pack(title, slot);
                    var controls = Gtk.Box(true, 6);
                    gtk_widget_set_halign(controls, 2);
                    gtk_widget_set_valign(controls, 2);
                    Margin(controls, 11);
                    Pack(controls, variant);
                    var spacer = Gtk.Box(false);
                    MatchSize(spacer, caption, 2);
                    Pack(controls, spacer);
                    gtk_overlay_add_overlay(cell, controls);
                }
            }

            void Render()
            {
                var theme = preview?.Current;
                string label = theme?.Name ?? "System Default";
                string description = theme?.Description ?? "Follow desktop colors and appearance.";
                Text(name, label.ReplaceLineEndings(" "));
                Text(caption, description.ReplaceLineEndings(" "));
                string tip = $"{label} ({theme?.Mode ?? "Automatic"})" + (description.Length > 0 ? "\n" + description : "");
                Tip(button, tip);
                Name(button, tip);
                if (theme == null) return;
                gtk_widget_queue_draw(sample);
                if (variant == 0) return;
                Clear(variant);
                var badge = Gtk.Box(false, 5);
                Pack(badge, gtk_image_new_from_icon_name(theme.Dark ? "weather-clear-night-symbolic" : "weather-clear-symbolic", 1));
                Pack(badge, Label(theme.Mode));
                Add(variant, badge);
                Show(badge);
                Tip(variant, preview!.ToggleHelp);
                Name(variant, preview.ToggleHelp);
            }
            var card = new Card(cell, button, preview, check, variant, sample, Render);
            if (variant != 0) On(variant, "clicked", () =>
            {
                preview!.Toggle();
                Render();
                Mark(card);
                if (preview.ChangesName) PositionCards();
            });
            Render();
            int i = Cards.Count;
            Cards.Add(card);
            if (i == 0) gtk_grid_attach(grid, cell, 0, 0, Columns, 1);
            else gtk_grid_attach(grid, cell, (i - 1) % Columns, 1 + (i - 1) / Columns, 1, 1);
        }

        void PositionCards()
        {
            Cards.Sort((a, b) => PalettePreview.Compare(a.Preview, b.Preview));
            gtk_container_child_set(grid, Cards[0].Cell, "width", Columns, 0);
            for (int i = 1; i < Cards.Count; i++)
            {
                gtk_container_child_set(grid, Cards[i].Cell, "left-attach", (i - 1) % Columns, 0);
                gtk_container_child_set(grid, Cards[i].Cell, "top-attach", 1 + (i - 1) / Columns, 0);
            }
            RevealFocusedCard();
        }

        void RevealFocusedCard() => new GtkContext().Post(_ =>
        {
            if (closed) return;
            var focus = gtk_window_get_focus(Window);
            if (focus == 0 || Cards.Find(c => c.Button == focus || c.Variant == focus) is not { } card) return;
            gtk_widget_get_allocation(card.Cell, out var area);
            gtk_adjustment_clamp_page(gtk_scrolled_window_get_vadjustment(scroll), area.Y, area.Y + area.Height);
        }, null);

        void Choose(AppPalette? theme)
        {
            if (theme == null) Library.Switch(AppAppearance.System);
            else Library.Select(theme.Id);
        }

        internal bool Key(uint key)
        {
            if (key == 0xff1b) { gtk_widget_destroy(Window); return true; }
            int i = Cards.FindIndex(c => c.Button == gtk_window_get_focus(Window));
            if (i < 0) return false;
            int last = Cards.Count - 1;
            int next = key switch
            {
                0xff50 => 0, 0xff57 => last, // Home, End
                0xff51 => i - 1, 0xff53 => i + 1,
                0xff52 => i - Columns,
                0xff54 when i == 0 => 1,
                0xff54 => (i - 1) / Columns == (last - 1) / Columns ? i : i + Columns,
                0x20 or 0xff0d or 0xff8d => i,
                _ => int.MinValue
            };
            if (next == int.MinValue) return false;
            var card = Cards[Math.Clamp(next, 0, last)];
            Focus(card.Button);
            Choose(card.Preview?.Current);
            RevealFocusedCard();
            return true;
        }
    }
}
