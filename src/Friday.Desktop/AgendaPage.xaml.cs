using System.Windows.Controls;

namespace Friday.Desktop;

public partial class AgendaPage : UserControl
{
    public AgendaPage()
    {
        InitializeComponent();
        // Kutu boşken "Ekle"ye basılırsa imleç kutuya gelir (bkz. PanelViewModel.AddAgendaItem).
        DataContextChanged += (_, _) =>
        {
            if (DataContext is PanelViewModel model)
            {
                model.AgendaInputRequested += (_, _) => AgendaInput.Focus();
            }
        };
    }
}
