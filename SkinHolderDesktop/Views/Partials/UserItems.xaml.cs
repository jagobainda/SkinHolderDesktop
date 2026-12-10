using SkinHolderDesktop.ViewModels;
using System.Windows.Controls;
using System.Windows.Media;

namespace SkinHolderDesktop.Views.Partials;

public partial class UserItems : UserControl
{
    public UserItems(UserItemsViewModel viewModel)
    {
        InitializeComponent();

        DataContext = viewModel;
    }

    private void SearchBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (VisualTreeHelper.GetChildrenCount(FilteredItemsList) > 0 && VisualTreeHelper.GetChild(FilteredItemsList, 0) is Decorator { Child: ScrollViewer scrollViewer })
            scrollViewer.ScrollToTop();
    }
}
