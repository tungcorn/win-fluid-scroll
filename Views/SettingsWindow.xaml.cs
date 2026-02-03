using System.Windows;
using WinFluidScroll.Core;

namespace WinFluidScroll.Views;

public partial class SettingsWindow : Window
{
    private readonly ScrollEngine _scrollEngine;
    private readonly Models.Settings _settings;

    public SettingsWindow(ScrollEngine scrollEngine)
    {
        InitializeComponent();
        _scrollEngine = scrollEngine;
        _settings = Models.Settings.Load();
        LoadSettings();
    }

    private void LoadSettings()
    {
        StepSizeSlider.Value = _settings.StepSize;
        AnimationTimeSlider.Value = _settings.AnimationTime;
        AccelerationDeltaSlider.Value = _settings.AccelerationDelta;
        AccelerationMaxSlider.Value = _settings.AccelerationMax;
        UseEasingCheckBox.IsChecked = _settings.UseEasing;
        SmoothHorizontalCheckBox.IsChecked = _settings.SmoothHorizontal;
        ReverseDirectionCheckBox.IsChecked = _settings.ReverseDirection;
    }

    private void SaveSettings()
    {
        _settings.StepSize = (int)StepSizeSlider.Value;
        _settings.AnimationTime = (int)AnimationTimeSlider.Value;
        _settings.AccelerationDelta = (int)AccelerationDeltaSlider.Value;
        _settings.AccelerationMax = (int)AccelerationMaxSlider.Value;
        _settings.UseEasing = UseEasingCheckBox.IsChecked ?? true;
        _settings.SmoothHorizontal = SmoothHorizontalCheckBox.IsChecked ?? true;
        _settings.ReverseDirection = ReverseDirectionCheckBox.IsChecked ?? false;
        _settings.ShowSettingsOnStartup = false;
        _settings.Save();

        // Apply to running engine
        _scrollEngine.UpdateSettings(_settings);
    }

    private void OnSaveClick(object sender, RoutedEventArgs e)
    {
        SaveSettings();
        Close();
    }

    private void OnResetClick(object sender, RoutedEventArgs e)
    {
        _settings.Reset();
        LoadSettings();
    }
}
