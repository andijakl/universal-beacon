using UniversalBeacon.Sample.ViewModels;

namespace UniversalBeacon.Sample;

public partial class MainPage : ContentPage
{
    private readonly MainViewModel _viewModel;

    public MainPage(MainViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        BindingContext = viewModel;

        // Move the keyboard focus into the dialog.
        viewModel.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(MainViewModel.IsDialogOpen) && viewModel.IsDialogOpen)
            {
                Dispatcher.Dispatch(() => CloseButton.Focus());
            }
        };
#if WINDOWS
        // ... and keep it there while pressing Tab.
        DialogLayer.HandlerChanged += (_, _) =>
        {
            if (DialogLayer.Handler?.PlatformView is Microsoft.UI.Xaml.UIElement dialog)
            {
                dialog.TabFocusNavigation = Microsoft.UI.Xaml.Input.KeyboardNavigationMode.Cycle;
            }
        };
#endif
    }

    /// <summary>
    /// The back button of Android closes an open dialog instead of leaving the app.
    /// </summary>
    protected override bool OnBackButtonPressed()
    {
        if (!_viewModel.IsDialogOpen) return base.OnBackButtonPressed();
        _viewModel.CloseDialogCommand.Execute(null);
        return true;
    }

#if WINDOWS
    /// <summary>
    /// Close an open dialog with the Escape key.
    /// </summary>
    protected override void OnHandlerChanged()
    {
        base.OnHandlerChanged();
        if (Handler?.PlatformView is not Microsoft.UI.Xaml.UIElement element) return;

        var escape = new Microsoft.UI.Xaml.Input.KeyboardAccelerator { Key = Windows.System.VirtualKey.Escape };
        escape.Invoked += (_, args) =>
        {
            if (!_viewModel.IsDialogOpen) return;
            _viewModel.CloseDialogCommand.Execute(null);
            args.Handled = true;
        };
        element.KeyboardAcceleratorPlacementMode = Microsoft.UI.Xaml.Input.KeyboardAcceleratorPlacementMode.Hidden;
        element.KeyboardAccelerators.Add(escape);
    }
#endif
}
