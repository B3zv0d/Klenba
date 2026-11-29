using System.Collections.Specialized;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Zalohovac.ViewModels;

namespace Zalohovac.Views;

public partial class DependencyExplorerView : UserControl
{
    private DependencyExplorerViewModel? _vm;

    public DependencyExplorerView()
    {
        InitializeComponent();
        AttachedToVisualTree += (_, _) => ScrollTreeToTop();
    }

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        if (_vm is not null)
            _vm.Groups.CollectionChanged -= OnGroupsChanged;
        _vm = DataContext as DependencyExplorerViewModel;
        if (_vm is not null)
            _vm.Groups.CollectionChanged += OnGroupsChanged;
    }

    private void OnGroupsChanged(object? sender, NotifyCollectionChangedEventArgs e) => ScrollTreeToTop();

    /// <summary>Rozbalene skupiny si pri vytvoreni vyzadaji BringIntoView - strom proto vratime na zacatek.</summary>
    private void ScrollTreeToTop() =>
        Dispatcher.UIThread.Post(() => Tree.FindDescendantOfType<ScrollViewer>()?.ScrollToHome(), DispatcherPriority.Background);
}
