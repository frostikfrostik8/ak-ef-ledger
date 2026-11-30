using System.Windows;
using System.Windows.Controls;
using AefAccount.Models;
using AefAccount.ViewModels;

namespace AefAccount.Views;

public partial class AchievementsView : UserControl
{
    public AchievementsView()
    {
        InitializeComponent();
        Loaded += (_, _) => ViewModel?.ActivateAchievements();
        Unloaded += (_, _) => ViewModel?.DeactivateAchievements();
    }

    private MainViewModel? ViewModel => DataContext as MainViewModel;

    private void AchievementCard_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { DataContext: AchievementModel achievement }) return;
        var window = new AchievementWindow(achievement) { Owner = Window.GetWindow(this) };
        window.ShowDialog();
    }
}
