// Copyright (C) 2026 JramJAM
// SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0

using System.Windows;
using System.Windows.Data;

namespace Jam;

public partial class LicenseWindow : Window
{
    internal LicenseWindow(MainWindow owner)
    {
        InitializeComponent();
        Owner = owner;
        Title = AppLicense.Title;
        Resources.MergedDictionaries.Add(owner.Resources);
        SetBinding(FontSizeProperty, new Binding(nameof(FontSize)) { Source = owner });
        Terms.Text = AppLicense.Text;
        Dismiss.Click += (_, _) => Close();
        Loaded += (_, _) => { Terms.Focus(); Terms.ScrollToHome(); };
    }
}
