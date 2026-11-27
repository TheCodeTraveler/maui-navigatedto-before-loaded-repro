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
		// MAUI 11 still ships the renderer MAUI 10 used. It completes navigation through a dispatch, so Loaded comes first.
		if (Variant == LegacyRendererVariant)
		{
			builder.ConfigureMauiHandlers(handlers => handlers.AddHandler<NavigationPage, NavigationRenderer>());
		}
#endif

		return builder.Build();
	}
}
