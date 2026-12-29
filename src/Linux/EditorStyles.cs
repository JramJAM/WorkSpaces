// Copyright (C) 2026 JramJAM
// SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0

namespace Jam;

internal sealed partial class VisualEditor
{
    internal const string EditorStyles = """
        .page.editing { padding: 0 12px; font-size: 95%; }
        .editing viewport { background: transparent; }
        .editor-header { padding: 10px 0; border-bottom: 1px solid alpha(currentColor, .15); }
        .editor-header .heading { font-size: 125%; padding-right: 6px; margin-right: 4px;
            border-right: 1px solid alpha(currentColor, .15); }
        .workspaces .editor-header button, .workspaces .editor-header entry,
        .workspaces .editor-body button, .workspaces .editor-footer button {
            min-height: 22px; padding: 3px 8px; border-radius: 5px; }
        .workspaces .editor-header button.editor-symbol { padding-left: 5px; padding-right: 5px; }
        .editor-body .editor-board { font-size: 91%; }
        .editor-body .editor-field, .editor-body .description, .editor-footer .dim-label,
        .editor-body .window-heading .dim-label { font-size: 91%; }
        .editor-body .coordinates { font-family: monospace; font-size: 90%; }
        .editor-body .editor-windows { padding: 0 6px 6px; border-radius: 5px; box-shadow: none; }
        .editor-windows .window-heading { padding: 9px 6px; }
        .editor-window { padding-left: 4px; border-left: 3px solid transparent; border-radius: 4px; }
        .editor-window.chosen { background-color: alpha(currentColor, .09);
            border-left-color: @theme_selected_bg_color; }
        .workspaces .editor-window button.flat { padding: 6px 2px; }
        .editor-window checkbutton label { margin: 0; padding: 0; }
        .editor-window .description { font-size: 88%; }
        .editor-window .section { font-size: 100%; }
        .editor-footer { padding: 7px 0; border-top: 1px solid alpha(currentColor, .15); }
        .editor-footer .editor-delete { color: mix(@error_color, currentColor, .45); }
        """;
}
