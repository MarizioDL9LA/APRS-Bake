using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;

namespace AprsBake
{
    public partial class App : Application
    {
        public override void Initialize() { AvaloniaXamlLoader.Load(this); }

        public override void OnFrameworkInitializationCompleted()
        {
            var leben = ApplicationLifetime as IClassicDesktopStyleApplicationLifetime;
            if (leben != null)
            {
                var f = new Fenster(() => leben.Shutdown());
                if (!Programm.Still) f.Show();
                var mac = this.TryGetFeature(typeof(IActivatableLifetime)) as IActivatableLifetime;
                if (mac != null) mac.Activated += (o, e) => { if (e.Kind == ActivationKind.Reopen) f.Zeigen(); };      // Klick im Dock
            }
            base.OnFrameworkInitializationCompleted();
        }
    }
}
