// Copyright (C) 2027 JramJAM
// SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0

using System.Runtime.InteropServices;
using G = Jam.Gtk;

namespace Jam;

internal sealed partial class VisualEditor
{
    readonly nint canvasHost = G.Box(true, 0);
    readonly nint canvasTitle = ShortLabel("");
    nint detachedTitle;
    internal nint CanvasWindow { get; private set; }
    internal nint PopOut { get; private set; }
    internal nint Board => board;

    internal void ToggleCanvas() => gtk_button_clicked(PopOut);

    const string PopTip = "Move the live canvas to a separate window · Ctrl+Shift+P";

    void AddCanvas(nint panel, MainWindow owner)
    {
        var header = G.Box(false, 12);
        G.Style(header, "canvas-header");
        G.Style(canvasTitle, "section");
        G.Pack(header, canvasTitle, true);
        G.Pack(header, G.Label("Draft only", "dim-label"));
        PopOut = G.Button("Pop Out", () =>
        {
            if (CanvasWindow == 0) Detach(owner);
            else G.gtk_widget_destroy(CanvasWindow);
        });
        G.Tip(PopOut, PopTip);
        G.Pack(header, PopOut);
        G.Pack(panel, header);
        G.Pack(canvasHost, board, true);
        G.Pack(panel, canvasHost, true);

        // The scrolled page inherits sensitivity during a refresh. A second
        // top-level window wouldn't, so block edits there for the same interval.
        G.Connect(Widget, "state-flags-changed", new G.Notification((_, _, _) =>
        {
            if (CanvasWindow != 0) G.Enable(CanvasWindow, gtk_widget_is_sensitive(Widget));
        }));
        void Redraw() => gtk_widget_queue_draw(board);
        owner.Appearance.Changed += Redraw;
        G.On(Widget, "destroy", () =>
        {
            owner.Appearance.Changed -= Redraw;
            var window = CanvasWindow;
            CanvasWindow = 0; // The page is going away, don't move the board back into it.
            if (window != 0) G.gtk_widget_destroy(window);
        });
    }

    void MoveBoard(nint from, nint to)
    {
        // Preserve the actual drawing area, event connections and one live
        // draft. GTK releases the old container's reference during removal.
        if (gesture != null) EndDrag();
        Cursor(null);
        g_object_ref(board);
        gtk_container_remove(from, board);
        G.Pack(to, board, true);
        G.g_object_unref(board);
    }

    void Detach(MainWindow owner)
    {
        // An ordinary non-modal toplevel can move between monitors without
        // asking the compositor for a position or forcing it above the editor.
        var window = CanvasWindow = G.gtk_window_new(0);
        G.gtk_window_set_title(window, "Visual Editor Canvas — JAM WorkSpaces");
        G.gtk_window_set_default_size(window, 960, 600);
        G.gtk_window_set_icon_from_file(window, MainWindow.Icon, 0);
        G.Style(window, "workspaces");
        var body = G.Box(true, 0);
        G.Style(body, "editor-body");
        G.Add(window, body);
        var header = G.Box(false, 10);
        G.Style(header, "canvas-header");
        detachedTitle = ShortLabel("");
        G.Style(detachedTitle, "section");
        G.Pack(header, detachedTitle, true);
        G.Pack(header, G.Label("Draft only", "dim-label"));
        var dock = G.Button("Dock", () => G.gtk_widget_destroy(window));
        G.Tip(dock, "Return the canvas to the editor · Esc");
        G.Pack(header, dock);
        G.Pack(body, header);
        MoveBoard(canvasHost, body);

        var notice = G.Box(true, 10);
        G.gtk_widget_set_valign(notice, 3);
        void Center(nint widget)
        {
            gtk_widget_set_halign(widget, 3);
            G.Pack(notice, widget);
        }
        Center(G.Label("Canvas in a separate window", "heading"));
        Center(G.Label("Changes here update the canvas as you edit.", "dim-label"));
        Center(G.Button("Show canvas", () => G.gtk_window_present(window)));
        G.Pack(canvasHost, notice, true);
        G.Style(canvasHost, "canvas-detached");
        G.Show(canvasHost);
        gtk_button_set_label(PopOut, "Dock");
        G.Tip(PopOut, "Return the canvas to the editor · Ctrl+Shift+P");
        ShowPlacement();

        G.Connect(window, "key-press-event", new G.Event((_, e, _) =>
        {
            if (gdk_event_get_keyval(e, out var key) == 0 || owner.Busy) return 0;
            gdk_event_get_state(e, out var modifiers);
            if (key == 0xff1b)
            {
                if (!CancelGesture()) G.gtk_widget_destroy(window);
                return 1;
            }
            if (!owner.EditorKey(key, modifiers)) return 0;
            if (!owner.Closed) G.gtk_window_present(owner.Window);
            return 1;
        }));
        // Both Dock buttons, the window manager's close action and Escape
        // converge here, before GTK destroys the window's children.
        G.On(window, "destroy", () =>
        {
            if (CanvasWindow == 0) return;
            CanvasWindow = detachedTitle = 0;
            G.gtk_widget_destroy(notice);
            G.Style(canvasHost, "canvas-detached", false);
            MoveBoard(body, canvasHost);
            gtk_button_set_label(PopOut, "Pop Out");
            G.Tip(PopOut, PopTip);
            G.Focus(Current == null ? PopOut : board);
        });
        G.Show(window);
        G.Focus(Current == null ? dock : board);
    }

    [DllImport(G.LIB)] static extern void gtk_button_clicked(nint button);
    [DllImport(G.LIB)] static extern void gtk_widget_set_halign(nint widget, int alignment);
    [DllImport(G.LIB)] static extern bool gtk_widget_is_sensitive(nint widget);
    [DllImport(G.Object)] static extern nint g_object_ref(nint widget);
    [DllImport(G.LIB)] static extern void gtk_container_remove(nint container, nint widget);
}
