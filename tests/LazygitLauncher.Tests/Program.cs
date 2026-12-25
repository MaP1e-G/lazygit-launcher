using LazygitLauncher.Core.Models;
using LazygitLauncher.Core.Services;

var passed = 0;
var failed = 0;

void RunTest(string name, Action body)
{
    try
    {
        body();
        Console.WriteLine($"[PASS] {name}");
        passed++;
    }
    catch (Exception ex)
    {
        Console.WriteLine($"[FAIL] {name}: {ex.Message}");
        failed++;
    }
}

void AssertEqual<T>(T expected, T actual, string? msg = null)
{
    if (!EqualityComparer<T>.Default.Equals(expected, actual))
    {
        throw new InvalidOperationException(msg ?? $"Expected '{expected}', got '{actual}'.");
    }
}

void AssertTrue(bool condition, string message)
{
    if (!condition)
    {
        throw new InvalidOperationException(message);
    }
}

// 1. 选取反白：无拖选高亮时，默认翻转当前可见全部项目，且不影响被筛选隐藏的项目
RunTest("SelectionService.Invert_NoHighlight_InvertsAllVisibleOnly", () =>
{
    var repos = new List<RepoEntry>
    {
        new() { Id = "1", Name = "core-lib", Path = @"D:\Projects\core-lib", IsChecked = true },
        new() { Id = "2", Name = "api-001", Path = @"D:\Work\api-001", IsChecked = true },
        new() { Id = "3", Name = "api-002", Path = @"D:\Work\api-002", IsChecked = false },
    };

    var visible = SelectionService.Filter(repos, "api-");
    var result = SelectionService.Invert(visible, new HashSet<string>());

    AssertEqual(2, result.AffectedCount);
    AssertEqual(false, result.UsedHighlightedSubset);
    AssertEqual(true, repos[0].IsChecked, "Hidden repo core-lib should remain checked");
    AssertEqual(false, repos[1].IsChecked, "Visible api-001 should flip to unchecked");
    AssertEqual(true, repos[2].IsChecked, "Visible api-002 should flip to checked");
});

// 2. 选取反白：拖选高亮了部分项目，则仅翻转高亮子集
RunTest("SelectionService.Invert_WithHighlight_InvertsHighlightedSubsetOnly", () =>
{
    var repos = new List<RepoEntry>
    {
        new() { Id = "1", Name = "A", Path = @"D:\A", IsChecked = true },
        new() { Id = "2", Name = "B", Path = @"D:\B", IsChecked = false },
        new() { Id = "3", Name = "C", Path = @"D:\C", IsChecked = true },
        new() { Id = "4", Name = "D", Path = @"D:\D", IsChecked = false },
    };

    var highlighted = new HashSet<string> { "2", "3" };
    var result = SelectionService.Invert(repos, highlighted);

    AssertEqual(2, result.AffectedCount);
    AssertEqual(true, result.UsedHighlightedSubset);
    AssertEqual(true, repos[0].IsChecked);
    AssertEqual(true, repos[1].IsChecked);
    AssertEqual(false, repos[2].IsChecked);
    AssertEqual(false, repos[3].IsChecked);
});

// 3. 选取反白：高亮 ID 被当前筛选藏起后，降级为翻转当前可见全部项目
RunTest("SelectionService.Invert_HighlightFilteredOut_FallsBackToAllVisible", () =>
{
    var repos = new List<RepoEntry>
    {
        new() { Id = "1", Name = "core-lib", Path = @"D:\core-lib", IsChecked = true },
        new() { Id = "2", Name = "api-001", Path = @"D:\api-001", IsChecked = false },
    };

    var visible = SelectionService.Filter(repos, "api-");
    var highlighted = new HashSet<string> { "1" }; // core-lib 不在当前可见列表中
    var result = SelectionService.Invert(visible, highlighted);

    AssertEqual(1, result.AffectedCount);
    AssertEqual(false, result.UsedHighlightedSubset);
    AssertEqual(true, repos[0].IsChecked);
    AssertEqual(true, repos[1].IsChecked);
});

// 4. 全选 / 全不选仅作用于可见筛选集
RunTest("SelectionService.SelectAndDeselectAll_RespectsFilter", () =>
{
    var repos = new List<RepoEntry>
    {
        new() { Id = "1", Name = "core-lib", Path = @"D:\core-lib", IsChecked = true },
        new() { Id = "2", Name = "api-1", Path = @"D:\api-1", IsChecked = false },
        new() { Id = "3", Name = "api-2", Path = @"D:\api-2", IsChecked = false },
    };

    var visible = SelectionService.Filter(repos, "api-");
    AssertEqual(2, SelectionService.SelectAll(visible));
    AssertTrue(repos.All(r => r.IsChecked), "All should now be checked");

    AssertEqual(2, SelectionService.DeselectAll(visible));
    AssertEqual(true, repos[0].IsChecked, "Hidden core-lib must stay checked");
    AssertEqual(false, repos[1].IsChecked);
    AssertEqual(false, repos[2].IsChecked);
});

// 5. TerminalCommandBuilder：追加专属窗口、新开窗口、分号/引号/根目录转义与失效路径过滤
RunTest("TerminalCommandBuilder.BuildPlan_DedicatedAndEscaping", () =>
{
    var config = new AppConfig
    {
        LaunchMode = LaunchWindowMode.AppendDedicated,
        DedicatedWindowName = "lazygit-launcher",
        LazygitCommand = "lazygit",
        TabTitleTemplate = "{name} - Lazygit"
    };

    var repos = new List<RepoEntry>
    {
        new() { Name = "core-lib", Path = @"D:\Projects\core-lib\" },
        new() { Name = "Proj;A", Path = @"C:\" },
        new() { Name = "MissingRepo", Path = @"Z:\DoesNotExist" },
    };

    var plan = TerminalCommandBuilder.BuildPlan(
        repos,
        config,
        p => !p.StartsWith("Z:", StringComparison.OrdinalIgnoreCase));

    AssertEqual(2, plan.ValidRepos.Count);
    AssertEqual(1, plan.MissingRepos.Count);
    AssertEqual("wt.exe", plan.Executable);
    AssertTrue(plan.Arguments.StartsWith("-w \"lazygit-launcher\" new-tab --title \"core-lib - Lazygit\" --suppressApplicationTitle -d \"D:\\Projects\\core-lib\" lazygit ;"), $"Unexpected args: {plan.Arguments}");
    AssertTrue(plan.Arguments.Contains("--title \"Proj\\;A - Lazygit\""), $"Semicolon not escaped: {plan.Arguments}");
    AssertTrue(plan.Arguments.Contains("-d \"C:\\\\\""), $"Drive root trailing slash not escaped: {plan.Arguments}");
});

RunTest("TerminalCommandBuilder.BuildPlan_NewWindowAndQuotedCustomCommand", () =>
{
    var config = new AppConfig
    {
        LaunchMode = LaunchWindowMode.NewWindow,
        LazygitCommand = @"C:\My Tools\lazygit.exe"
    };

    var plan = TerminalCommandBuilder.BuildPlan(
        [new RepoEntry { Name = "Demo", Path = @"D:\Demo" }],
        config,
        _ => true);

    AssertTrue(plan.Arguments.StartsWith("-w new new-tab"), $"Expected -w new, got: {plan.Arguments}");
    AssertTrue(plan.Arguments.EndsWith("\"C:\\My Tools\\lazygit.exe\""), $"Expected quoted command, got: {plan.Arguments}");
});

// 6. RepoScannerService：扫描 .git 目录与 .git 文件（worktree），忽略 node_modules，去重已有路径
RunTest("RepoScannerService.Scan_FindsStandardAndWorktreeRepos_SkipsIgnoredAndNested", () =>
{
    var tempRoot = Path.Combine(Path.GetTempPath(), "lg_scan_test_" + Guid.NewGuid().ToString("N"));
    try
    {
        var repoA = Path.Combine(tempRoot, "RepoA");
        Directory.CreateDirectory(Path.Combine(repoA, ".git"));
        Directory.CreateDirectory(Path.Combine(repoA, "InnerSub", ".git")); // 仓库内子目录不应重复扫出

        var repoB = Path.Combine(tempRoot, "Group", "RepoB");
        Directory.CreateDirectory(repoB);
        File.WriteAllText(Path.Combine(repoB, ".git"), "gitdir: ../.git/worktrees/RepoB");

        var ignored = Path.Combine(tempRoot, "node_modules", "FakePkg");
        Directory.CreateDirectory(Path.Combine(ignored, ".git"));

        var tooDeep = Path.Combine(tempRoot, "L1", "L2", "L3", "DeepRepo");
        Directory.CreateDirectory(Path.Combine(tooDeep, ".git"));

        var found = RepoScannerService.Scan(tempRoot, maxDepth: 2, existingPaths: [repoA]);

        AssertEqual(2, found.Count, $"Expected 2 repos, found {found.Count}: {string.Join(", ", found.Select(f => f.Path))}");
        AssertTrue(found.Any(f => f.Name == "RepoA" && f.AlreadyExists), "RepoA should be marked AlreadyExists");
        AssertTrue(found.Any(f => f.Name == "RepoB" && !f.AlreadyExists), "RepoB should be discovered as new");
    }
    finally
    {
        if (Directory.Exists(tempRoot))
        {
            Directory.Delete(tempRoot, recursive: true);
        }
    }
});

// 7. AccentPaletteGenerator：标准色、短 Hex、高亮色自动深字对比度、非法色回退
RunTest("AccentPaletteGenerator.FromHex_ContrastAndFallback", () =>
{
    var sky = AccentPaletteGenerator.FromHex("#2d8cf0");
    AssertEqual("#2D8CF0", sky.PrimaryHex);
    AssertEqual("#FFFFFF", sky.OnPrimaryHex);

    var yellow = AccentPaletteGenerator.FromHex("#FACC15");
    AssertEqual("#0F172A", yellow.OnPrimaryHex, "Bright yellow accent must switch button foreground to dark");

    var shorthand = AccentPaletteGenerator.FromHex("#09f");
    AssertEqual("#0099FF", shorthand.PrimaryHex);

    var invalid = AccentPaletteGenerator.FromHex("not-a-color");
    AssertEqual(AccentPaletteGenerator.DefaultAccentHex, invalid.PrimaryHex);

    // 深色模式：暗色强调色（如石墨冷蓝）需自动提亮文字强调色，柔底需融入暗底而非纯白
    var darkSlate = AccentPaletteGenerator.FromHex("#3B526B", isDark: true);
    var lightSlate = AccentPaletteGenerator.FromHex("#3B526B", isDark: false);
    AssertTrue(darkSlate.SoftHex != lightSlate.SoftHex, "Dark soft tint must differ from light white-blended tint");
    AssertTrue(darkSlate.SoftHex.StartsWith("#2", StringComparison.OrdinalIgnoreCase), $"Expected dark soft surface tint, got {darkSlate.SoftHex}");
    AssertTrue(string.CompareOrdinal(darkSlate.DeepHex, lightSlate.DeepHex) > 0, $"Expected brighter dark text accent ({darkSlate.DeepHex}) than light ({lightSlate.DeepHex})");
});

// 8. ConfigStore：UTF-8 中文无转义保存、路径去重与损坏 JSON 自动备份恢复
RunTest("ConfigStore.SaveLoadAndCorruptRecovery", () =>
{
    var tempDir = Path.Combine(Path.GetTempPath(), "lg_cfg_test_" + Guid.NewGuid().ToString("N"));
    try
    {
        var cfgPath = Path.Combine(tempDir, "config.json");
        var store = new ConfigStore(cfgPath);

        var cfg = new AppConfig
        {
            Language = "en-US",
            ThemeMode = AppThemeMode.Dark,
            AccentColorHex = "#10B981",
            LaunchMode = LaunchWindowMode.NewWindow,
            CloseBehavior = CloseButtonBehavior.Exit,
            DoubleClickBehavior = RepoDoubleClickBehavior.LaunchRepo,
            SidebarCollapsed = true,
            ViewMode = RepoViewMode.Tree,
            SortField = RepoSortField.Path,
            SortDescending = true,
            Repositories =
            [
                new RepoEntry { Name = "标准库", Path = @"D:\Projects\core-lib\", IsChecked = true },
                new RepoEntry { Name = "重复项", Path = @"d:\projects\core-lib", IsChecked = false },
            ]
        };

        store.Save(cfg);
        var rawText = File.ReadAllText(cfgPath);
        AssertTrue(rawText.Contains("标准库"), "Chinese characters should not be unicode-escaped");

        var loaded = store.Load();
        AssertEqual("en-US", loaded.Language);
        AssertEqual(AppThemeMode.Dark, loaded.ThemeMode);
        AssertEqual("#10B981", loaded.AccentColorHex);
        AssertEqual(LaunchWindowMode.NewWindow, loaded.LaunchMode);
        AssertEqual(CloseButtonBehavior.Exit, loaded.CloseBehavior);
        AssertEqual(RepoDoubleClickBehavior.LaunchRepo, loaded.DoubleClickBehavior);
        AssertEqual(true, loaded.SidebarCollapsed);
        AssertEqual(RepoViewMode.Tree, loaded.ViewMode);
        AssertEqual(RepoSortField.Path, loaded.SortField);
        AssertEqual(true, loaded.SortDescending);
        AssertEqual(1, loaded.Repositories.Count, "Duplicate case-insensitive path should be deduplicated");
        AssertEqual(@"D:\Projects\core-lib", loaded.Repositories[0].Path);

        // 模拟损坏 JSON 恢复
        File.WriteAllText(cfgPath, "{ broken json !!!");
        var recovered = store.Load();
        AssertEqual("zh-CN", recovered.Language);
        AssertEqual(AccentPaletteGenerator.DefaultAccentHex, recovered.AccentColorHex);
        AssertTrue(File.Exists(cfgPath + ".bak"), "Corrupted config should be backed up to .bak");
    }
    finally
    {
        if (Directory.Exists(tempDir))
        {
            Directory.Delete(tempDir, recursive: true);
        }
    }
});

// 9. RepoSortService：名称/路径的自然升序与降序排序（api-2 排在 api-10 前）
RunTest("RepoSortService.ApplySort_NaturalOrderAscAndDesc", () =>
{
    var repos = new List<RepoEntry>
    {
        new() { Id = "1", Name = "api-10", Path = @"D:\B\api-10" },
        new() { Id = "2", Name = "api-2", Path = @"D:\A\api-2" },
        new() { Id = "3", Name = "core-lib", Path = @"D:\C\core-lib" },
    };

    var byNameAsc = RepoSortService.ApplySort(repos, RepoSortField.Name, false, r => r.Name, r => r.Path);
    AssertEqual("api-2", byNameAsc[0].Name);
    AssertEqual("api-10", byNameAsc[1].Name);
    AssertEqual("core-lib", byNameAsc[2].Name);

    var byNameDesc = RepoSortService.ApplySort(repos, RepoSortField.Name, true, r => r.Name, r => r.Path);
    AssertEqual("core-lib", byNameDesc[0].Name);
    AssertEqual("api-10", byNameDesc[1].Name);
    AssertEqual("api-2", byNameDesc[2].Name);

    var byPathDesc = RepoSortService.ApplySort(repos, RepoSortField.Path, true, r => r.Name, r => r.Path);
    AssertEqual(@"D:\C\core-lib", byPathDesc[0].Path);
    AssertEqual(@"D:\B\api-10", byPathDesc[1].Path);
    AssertEqual(@"D:\A\api-2", byPathDesc[2].Path);
});

// 10. RepoTreeBuilder：紧凑文件夹合并与多分支层次展开
RunTest("RepoTreeBuilder.Build_CompactsSingleChildChainsAndBranchesCleanly", () =>
{
    var repos = new List<RepoEntry>
    {
        new() { Id = "1", Name = "core-lib", Path = @"D:\Projects\Apps\core-lib" },
        new() { Id = "2", Name = "billing-pkg", Path = @"D:\Projects\Apps\billing-pkg" },
        new() { Id = "3", Name = "app-demo", Path = @"D:\Projects\Client\app-demo" },
        new() { Id = "4", Name = "ToolA", Path = @"C:\Tools\ToolA" },
    };

    var roots = RepoTreeBuilder.Build(repos, RepoSortField.Name, sortDescending: false);

    // 2 个顶层分支：C:\Tools 与 D:\Projects
    AssertEqual(2, roots.Count, $"Expected 2 roots, got {roots.Count}");
    AssertEqual(@"C:\Tools", roots[0].Label);
    AssertEqual(1, roots[0].Children.Count);
    AssertEqual("ToolA", roots[0].Children[0].Label);

    AssertEqual(@"D:\Projects", roots[1].Label);
    AssertEqual(2, roots[1].Children.Count);
    AssertEqual("Apps", roots[1].Children[0].Label);
    AssertEqual("Client", roots[1].Children[1].Label);
    AssertEqual("billing-pkg", roots[1].Children[0].Children[0].Label);
    AssertEqual("core-lib", roots[1].Children[0].Children[1].Label);
});

// 11. TerminalCommandBuilder 安全转义：控制字符、\" 反斜杠倍增、分号与引号命令注入防护、explorer 路径清理
RunTest("TerminalCommandBuilder.SecurityEscaping_HandlesBackslashQuoteControlAndSemicolon", () =>
{
    AssertEqual("\"a\\\\\\\"b\"", TerminalCommandBuilder.QuoteForWt("a\\\"b"));
    AssertEqual("\"C:\\\\\"", TerminalCommandBuilder.QuoteForWt(@"C:\"));
    AssertEqual("\"line1 line2\"", TerminalCommandBuilder.QuoteForWt("line1\r\n\0line2"));
    AssertEqual("\"Proj\\;A\"", TerminalCommandBuilder.QuoteForWt("Proj;A"));

    var config = new AppConfig
    {
        LaunchMode = LaunchWindowMode.NewWindow,
        LazygitCommand = "lazygit;calc"
    };
    var plan = TerminalCommandBuilder.BuildPlan(
        [new RepoEntry { Name = "Demo", Path = @"D:\Demo" }],
        config,
        _ => true);
    AssertTrue(plan.Arguments.EndsWith("\"lazygit\\;calc\""), $"Command semicolon not escaped: {plan.Arguments}");

    AssertEqual(@"D:\Projects\Demo", TerminalCommandBuilder.SanitizeExplorerPath("D:\\Projects\\\"Demo\r\n\0"));
});

Console.WriteLine($"--- Result: {passed} passed, {failed} failed ---");
return failed == 0 ? 0 : 1;
