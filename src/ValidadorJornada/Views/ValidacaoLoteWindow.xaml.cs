using System.Windows;
using ValidadorJornada.Core.Services;
using ValidadorJornada.ViewModels;

namespace ValidadorJornada.Views
{
    public partial class ValidacaoLoteWindow : Window
    {
        public ValidacaoLoteWindow(ConfigService configService, CodigoService codigoService)
        {
            InitializeComponent();
            DataContext = new ValidacaoLoteViewModel(configService, codigoService);
        }
    }
}
