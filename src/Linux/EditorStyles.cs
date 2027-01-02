// Copyright (C) 2026 JramJAM
// SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0

namespace Jam;

internal sealed partial class VisualEditor
{
    internal const string EditorStyles = """
        .page.editing { padding: 0; font-size: 95%; }
        .editing viewport { background: transparent; }
        .editor-header { padding: 7px 12px; border-bottom: 1px solid alpha(currentColor, .17); }
        .editor-header .heading { font-size: 125%; padding-right: 10px; margin-right: 5px;
            border-right: 1px solid alpha(currentColor, .17); }
        .workspaces .editor-header button, .workspaces .editor-header entry,
        .workspaces .editor-body button {
            min-height: 22px; padding: 3px 8px; border-radius: 5px; }
        .workspaces .editor-header button.editor-symbol { padding-left: 5px; padding-right: 5px; }
        .editor-body .editor-board { font-size: 95%; }
        .editor-toolbar, .window-heading { padding: 7px 12px; border-bottom: 1px solid alpha(currentColor,.17); }
        .editor-toolbar .editor-delete { color: mix(@error_color, currentColor, .35); }
        .canvas-header { padding: 5px 12px; background: alpha(currentColor, .055); }
        .canvas-detached { background: alpha(currentColor, .055); padding: 16px; }
        .property-heading { padding: 10px 14px; border-top: 1px solid alpha(currentColor,.17);
            border-bottom: 1px solid alpha(currentColor,.17); }
        .properties { padding: 12px 14px; }
        .editor-body .editor-field, .editor-body .description, .editor-footer .dim-label,
        .editor-body .window-heading .dim-label { font-size: 91%; }
        .editor-body .coordinates { font-family: monospace; font-size: 92%; }
        .editor-windows { border: 0 solid alpha(currentColor,.18); border-left-width: 1px; }
        .editor-windows.first { border-width: 0 1px 0 0; }
        .editor-windows.stacked { border-width: 1px 0 0; }
        .editor-windows.stacked.first { border-width: 0 0 1px; }
        .other-windows { font-size: 94%; font-weight: bold; padding: 14px; }
        .editor-window { padding: 2px 6px 2px 10px; border-left: 3px solid transparent; }
        .editor-window.chosen { background-color: alpha(@theme_selected_bg_color, .13);
            border-left-color: @theme_selected_bg_color; }
        .workspaces .editor-window button.flat { padding: 8px 2px; }
        .editor-window checkbutton label { margin: 0; padding: 0; }
        .editor-window .description { font-size: 90%; }
        .editor-window .section { font-size: 100%; }
        .editor-footer { padding: 9px 14px; border-top: 1px solid alpha(currentColor, .17); }
        """;
}
