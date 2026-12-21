using System.IO;
using System.Windows;
using LazygitLauncher.Core.Services;
using LazygitLauncher.Services;
using Microsoft.Win32;

namespace LazygitLauncher.Views;

public partial class RepoEditDialog : Window
{
    public string RepoName { get; private set; } = string.Empty;
    public string RepoPath { get; private set; } = string.Empty;

    public RepoEditDialog(string? initialName = null, string? initialPath = null, bool isEdit = false)
    {
        InitializeComponent();

        DialogTitleText.Text = LocalizationService.Get(
            isEdit ? "Str_DialogEditTitle" : "Str_DialogAddTitle",
            isEdit ? "Edit Repository" : "Add Repository");
        SaveButton.Content = LocalizationService.Get(
            isEdit ? "Str_DialogSaveEdit" : "Str_DialogSaveAdd",
            isEdit ? "Save" : "Add");

        NameTextBox.Text = initialName ?? string.Empty;
        PathTextBox.Text = initialPath ?? string.Empty;

        Loaded += (_, _) =>
        {
            if (string.IsNullOrWhiteSpace(PathTextBox.Text))
            {
                PathTextBox.Focus();
            }
            else
            {
                NameTextBox.Focus();
                NameTextBox.SelectAll();
            }
        };
    }

    private void BrowseButton_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFolderDialog
        {
            Title = LocalizationService.Get("Str_DialogBrowseTitle", "Select local Git repository folder"),
            Multiselect = false
        };

        var current = PathNormalizer.Normalize(PathTextBox.Text);
        if (!string.IsNullOrEmpty(current) && Directory.Exists(current))
        {
            dialog.InitialDirectory = current;
        }

        if (dialog.ShowDialog(this) == true)
        {
            var selected = PathNormalizer.Normalize(dialog.FolderName);
            PathTextBox.Text = selected;
            if (string.IsNullOrWhiteSpace(NameTextBox.Text))
            {
                NameTextBox.Text = PathNormalizer.GetDefaultDisplayName(selected);
            }

            ValidationText.Visibility = Visibility.Collapsed;
        }
    }

    private void SaveButton_Click(object sender, RoutedEventArgs e)
    {
        var path = PathNormalizer.Normalize(PathTextBox.Text);
        if (string.IsNullOrEmpty(path))
        {
            ValidationText.Text = LocalizationService.Get("Str_DialogPathRequired", "Please choose a local folder path.");
            ValidationText.Visibility = Visibility.Visible;
            PathTextBox.Focus();
            return;
        }

        var name = string.IsNullOrWhiteSpace(NameTextBox.Text)
            ? PathNormalizer.GetDefaultDisplayName(path)
            : NameTextBox.Text.Trim();

        RepoName = name;
        RepoPath = path;
        DialogResult = true;
        Close();
    }

    private void CancelButton_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
        Close();
    }
}
