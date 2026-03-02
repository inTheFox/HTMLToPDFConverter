using Prism.Mvvm;

namespace HTMLToPDFConverter.ViewModels
{
    public class MainWindowViewModel : BindableBase
    {
        private string _title = "HTML to PDF Converter";
        public string Title
        {
            get { return _title; }
            set { SetProperty(ref _title, value); }
        }

        public MainWindowViewModel()
        {

        }
    }
}
