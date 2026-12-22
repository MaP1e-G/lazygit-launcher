using System.IO;
using LazygitLauncher.Core.Models;

namespace LazygitLauncher.ViewModels;

public sealed class RepoItemViewModel : ObservableObject
{
    private readonly Action<RepoItemViewModel> _onCheckChanged;
    private string _name;
    private string _path;
    private bool _isChecked;
    private bool _isHighlighted;
    private bool _pathExists;

    public RepoItemViewModel(RepoEntry entry, Action<RepoItemViewModel> onCheckChanged)
    {
        Model = entry;
        _onCheckChanged = onCheckChanged;
        _name = entry.Name;
        _path = entry.Path;
        _isChecked = entry.IsChecked;
        _pathExists = Directory.Exists(entry.Path);
    }

    public RepoEntry Model { get; }
    public string Id => Model.Id;

    public string Name
    {
        get => _name;
        set
        {
            if (SetProperty(ref _name, value))
            {
                Model.Name = value;
            }
        }
    }

    public string Path
    {
        get => _path;
        set
        {
            if (SetProperty(ref _path, value))
            {
                Model.Path = value;
                RefreshPathExists();
            }
        }
    }

    public bool IsChecked
    {
        get => _isChecked;
        set
        {
            if (SetProperty(ref _isChecked, value))
            {
                Model.IsChecked = value;
                _onCheckChanged(this);
            }
        }
    }

    public bool IsHighlighted
    {
        get => _isHighlighted;
        set => SetProperty(ref _isHighlighted, value);
    }

    public bool PathExists
    {
        get => _pathExists;
        private set => SetProperty(ref _pathExists, value);
    }

    public void SetCheckedSilent(bool value)
    {
        Model.IsChecked = value;
        SetProperty(ref _isChecked, value, nameof(IsChecked));
    }

    public void RefreshPathExists()
    {
        PathExists = Directory.Exists(_path);
    }
}

public sealed class ScanCandidateViewModel : ObservableObject
{
    private bool _isSelected;

    public ScanCandidateViewModel(string name, string path, bool alreadyExists)
    {
        Name = name;
        Path = path;
        AlreadyExists = alreadyExists;
        _isSelected = !alreadyExists;
    }

    public string Name { get; }
    public string Path { get; }
    public bool AlreadyExists { get; }

    public bool IsSelected
    {
        get => _isSelected;
        set
        {
            if (!AlreadyExists)
            {
                SetProperty(ref _isSelected, value);
            }
        }
    }
}

public sealed class AccentPresetViewModel : ObservableObject
{
    private string _name;
    private bool _isSelected;

    public AccentPresetViewModel(string name, string hex)
    {
        _name = name;
        Hex = hex;
    }

    public string Name
    {
        get => _name;
        set => SetProperty(ref _name, value);
    }

    public string Hex { get; }

    public bool IsSelected
    {
        get => _isSelected;
        set => SetProperty(ref _isSelected, value);
    }
}

/// <summary>
/// 列表/卡片复用槽位：排序或筛选时原地切换 Item 引用，避免 WPF 销毁并重建整棵行/卡片控件树。
/// </summary>
public sealed class RepoItemSlot : ObservableObject
{
    private RepoItemViewModel _item;

    public RepoItemSlot(RepoItemViewModel item)
    {
        _item = item;
    }

    public RepoItemViewModel Item
    {
        get => _item;
        set => SetProperty(ref _item, value);
    }
}

public sealed class DoubleClickOptionViewModel : ObservableObject
{
    private string _label;

    public DoubleClickOptionViewModel(RepoDoubleClickBehavior value, string label)
    {
        Value = value;
        _label = label;
    }

    public RepoDoubleClickBehavior Value { get; }

    public string Label
    {
        get => _label;
        set => SetProperty(ref _label, value);
    }
}
