using System.Windows;
using AefAccount.Localization;
using AefAccount.Models;

namespace AefAccount.Views;

public partial class AchievementWindow : Window
{
    private readonly AchievementModel _achievement;

    public AchievementWindow(AchievementModel achievement)
    {
        _achievement = achievement;
        InitializeComponent();
        DataContext = achievement;
        UpdateTitle();
        LocalizationService.Instance.LanguageChanged += OnLanguageChanged;
        Closed += (_, _) => LocalizationService.Instance.LanguageChanged -= OnLanguageChanged;
    }

    private void OnLanguageChanged(object? sender, EventArgs e)
    {
        DataContext = null;
        DataContext = _achievement;
        UpdateTitle();
    }

    private void UpdateTitle() => Title = $"{_achievement.DisplayName} · AK:EF";

    private void Close_Click(object sender, RoutedEventArgs e) => Close();
}
