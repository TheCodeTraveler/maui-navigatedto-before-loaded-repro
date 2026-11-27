using System.Reflection;

namespace NavigationOrderRepro;

static class OrderProbe
{
	const string Prefix = "C22";
	static readonly TimeSpan settleTimeout = TimeSpan.FromSeconds(4);
	static readonly TimeSpan extraEventsWindow = TimeSpan.FromMilliseconds(500);
	static readonly TimeSpan watchdogTimeout = TimeSpan.FromSeconds(120);

	static bool hasStarted;

	public static async Task RunAsync(Window window)
	{
		if (hasStarted)
		{
			return;
		}
		hasStarted = true;

		// A hung navigation must fail the leg instead of hanging the job.
		_ = Task.Delay(watchdogTimeout).ContinueWith(_ =>
		{
			Console.WriteLine($"{Prefix} TIMEOUT");
			Environment.Exit(2);
		}, TaskScheduler.Default);

		var navigationPage = (NavigationPage)window.Page!;
		var mauiVersion = typeof(Application).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
		Console.WriteLine($"{Prefix} START platform={DeviceInfo.Platform} variant={MauiProgram.Variant} maui={mauiVersion} handler={navigationPage.Handler?.GetType().Name ?? "none"}");

		try
		{
			await RunPushRowAsync(navigationPage, "push-animated", animated: true);
			await RunPushRowAsync(navigationPage, "push-not-animated", animated: false);
			await RunPopBackRowAsync(navigationPage, "pop-back-animated", animated: true);
			await RunPopBackRowAsync(navigationPage, "pop-back-not-animated", animated: false);
			await RunModalRowAsync(navigationPage, "modal-push-not-animated");
			await RunShellRowAsync(window, "shell-push-not-animated");
			Console.WriteLine($"{Prefix} DONE");
		}
		catch (Exception exception)
		{
			Console.WriteLine($"{Prefix} ERROR {exception.GetType().Name}: {exception.Message}");
			Environment.Exit(3);
		}

		Environment.Exit(0);
	}

	static async Task RunPushRowAsync(NavigationPage navigationPage, string row, bool animated)
	{
		var target = new LoggedPage(row);

		await navigationPage.PushAsync(target.Page, animated);
		await target.SettleAsync();

		target.PrintRow(row);
		await navigationPage.PopToRootAsync(false);
	}

	// The pushed page is popped back to, which puts its view back into the window: Loaded and NavigatedTo both fire again.
	static async Task RunPopBackRowAsync(NavigationPage navigationPage, string row, bool animated)
	{
		var target = new LoggedPage(row);
		var covering = new LoggedPage($"{row}-covering");

		await navigationPage.PushAsync(target.Page, true);
		await target.SettleAsync();
		await navigationPage.PushAsync(covering.Page, true);
		await covering.SettleAsync();

		target.ClearEvents();
		await navigationPage.PopAsync(animated);
		await target.SettleAsync();

		target.PrintRow(row);
		await navigationPage.PopToRootAsync(false);
	}

	static async Task RunModalRowAsync(NavigationPage navigationPage, string row)
	{
		var target = new LoggedPage(row);

		await navigationPage.Navigation.PushModalAsync(target.Page, false);
		await target.SettleAsync();

		target.PrintRow(row);
		await navigationPage.Navigation.PopModalAsync(false);
	}

	static async Task RunShellRowAsync(Window window, string row)
	{
		var shellRoot = new LoggedPage($"{row}-root");
		window.Page = new Shell { Items = { new ShellContent { Content = shellRoot.Page } } };
		await shellRoot.SettleAsync();

		var target = new LoggedPage(row);
		await Shell.Current.Navigation.PushAsync(target.Page, false);
		await target.SettleAsync();

		target.PrintRow(row);
	}

	sealed class LoggedPage
	{
		readonly List<string> events = [];
		bool? isLoadedAtNavigatedTo;

		public LoggedPage(string title)
		{
			Page = new ContentPage { Title = title, Content = new Label { Text = title } };
			Page.Appearing += (_, _) => events.Add("appearing");
			Page.Loaded += (_, _) => events.Add("loaded");
			Page.NavigatedTo += (_, _) =>
			{
				events.Add("navigatedTo");
				isLoadedAtNavigatedTo = Page.IsLoaded;
			};
		}

		public ContentPage Page { get; }

		public void ClearEvents()
		{
			events.Clear();
			isLoadedAtNavigatedTo = null;
		}

		public async Task SettleAsync()
		{
			var deadline = DateTime.UtcNow + settleTimeout;
			while (DateTime.UtcNow < deadline && !(events.Contains("loaded") && events.Contains("navigatedTo")))
			{
				await Task.Delay(50);
			}

			await Task.Delay(extraEventsWindow);
		}

		public void PrintRow(string row)
		{
			var loadedIndex = events.IndexOf("loaded");
			var navigatedToIndex = events.IndexOf("navigatedTo");
			var loadedBeforeNavigatedTo = loadedIndex < 0 || navigatedToIndex < 0
				? "MISSING"
				: (loadedIndex < navigatedToIndex).ToString();

			Console.WriteLine($"{Prefix} ROW {row} order={string.Join('>', events)} loadedBeforeNavigatedTo={loadedBeforeNavigatedTo} isLoadedAtNavigatedTo={isLoadedAtNavigatedTo?.ToString() ?? "n/a"}");
		}
	}
}
