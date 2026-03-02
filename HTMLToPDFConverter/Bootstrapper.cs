using System.Windows;
using HTMLToPDFConverter.Views;
using Prism.DryIoc;
using Prism.Ioc;
using Prism.Regions;

namespace HTMLToPDFConverter
{
    public class Bootstrapper : PrismBootstrapper
    {
        protected override DependencyObject CreateShell()
        {
            return Container.Resolve<MainWindow>();
        }

        protected override void RegisterTypes(IContainerRegistry containerRegistry)
        {
            containerRegistry.RegisterForNavigation<ConverterView>();
        }

        protected override void InitializeShell(DependencyObject shell)
        {
            base.InitializeShell(shell);
            var regionManager = Container.Resolve<IRegionManager>();
            regionManager.RequestNavigate("ContentRegion", nameof(ConverterView));
        }
    }
}
