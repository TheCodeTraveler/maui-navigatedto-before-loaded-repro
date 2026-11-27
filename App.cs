namespace NavigationOrderRepro;

public class App : Application
{
	protected override Window CreateWindow(IActivationState? activationState)
	{
		var rootPage = new ContentPage { Title = "Root", Content = new Label { Text = "Root" } };
		var window = new Window(new NavigationPage(rootPage));

		// The probe needs a loaded window, so it starts from the root page's first Loaded.
		rootPage.Loaded += (_, _) => rootPage.Dispatcher.Dispatch(() => _ = OrderProbe.RunAsync(window));
		return window;
	}
}
