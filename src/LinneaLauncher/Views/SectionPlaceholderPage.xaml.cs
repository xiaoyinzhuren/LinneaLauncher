using Microsoft.UI.Xaml.Controls;

namespace LinneaLauncher.Views;

public sealed partial class SectionPlaceholderPage : UserControl
{
    public SectionPlaceholderPage(string title, string headerSlotId)
    {
        InitializeComponent();
        TitleText.Text = title;
        HeaderSlot.SlotId = headerSlotId;
    }
}
