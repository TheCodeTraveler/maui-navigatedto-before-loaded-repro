#if IOS || MACCATALYST
using Microsoft.Maui.Controls.Handlers.Compatibility;
#endif

namespace NavigationOrderRepro;

public static class MauiProgram
{
	public const string VariantEnvironmentVariable = "C22_VARIANT";
	public const string LegacyRendererVariant = "legacy-renderer";

	public static string Variant
	{
		get
		{
			var variant = Environment.GetEnvironmentVariable(VariantEnvironmentVariable);
			return string.IsNullOrEmpty(variant) ? "default" : variant;
		}
	}

	public static MauiApp CreateMauiApp()
	{
		var builder = MauiApp.CreateBuilder();
		builder.UseMauiApp<App>();

#if IOS || MACCATALYST
		// The fix leg: MAUI 11 still ships the MAUI 10 renderer, and registering it brings back MAUI 10's event order.
		if (Variant == LegacyRendererVariant)
		{
			builder.ConfigureMauiHandlers(handlers => handlers.AddHandler<NavigationPage, NavigationRenderer>());
		}
#endif

		return builder.Build();
	}
}
