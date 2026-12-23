// Copyright (C) 2026 JramJAM
// SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0

using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Media;

namespace Jam;

internal sealed class Preview : Control
{
    readonly WorkspacePreview layout;

    internal Preview(WorkspacePreview layout)
    {
        this.layout = layout;
        Width = WorkspacePreview.Width;
        Height = WorkspacePreview.Height;
        VerticalAlignment = VerticalAlignment.Center;
        Margin = new(0, 0, 18, 0);
        Focusable = false;
        ClipToBounds = true;
        ToolTip = layout.Description;
        AutomationProperties.SetName(this, layout.Description);
        SetResourceReference(BackgroundProperty, "SolidBackgroundFillColorBaseBrush");
        SetResourceReference(BorderBrushProperty, "TextFillColorSecondaryBrush");
        SetResourceReference(ForegroundProperty, "AccentFillColorDefaultBrush");
    }

    protected override AutomationPeer OnCreateAutomationPeer() => new FrameworkElementAutomationPeer(this);

    protected override void OnPropertyChanged(DependencyPropertyChangedEventArgs e)
    {
        base.OnPropertyChanged(e);
        if (e.Property == BackgroundProperty || e.Property == ForegroundProperty || e.Property == BorderBrushProperty)
            InvalidateVisual();
    }

    protected override void OnRender(DrawingContext dc)
    {
        var outline = new Pen(BorderBrush, 1);
        foreach (var frame in layout.Frames)
            dc.DrawRoundedRectangle(Background, outline, Rect.Inflate(frame, 1.5, 1.5), 4, 4);
        foreach (var tile in layout.Tiles.Reverse())
        {
            var r = WorkspacePreview.InsetTile(tile);
            dc.DrawRoundedRectangle(Background, null, r, 2, 2);
            dc.PushOpacity(.35);
            dc.DrawRoundedRectangle(Foreground, null, r, 2, 2);
            dc.Pop();
            dc.DrawRoundedRectangle(null, outline, r, 2, 2);
            if (r.Width >= 7 && r.Height >= 8)
                dc.DrawRoundedRectangle(Foreground, null, new Rect(r.X + 1, r.Y + 1, r.Width - 2, 3), 1, 1);
        }
    }
}
