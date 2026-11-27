using UIKit;

namespace NavigationOrderRepro;

public static class Program
{
	static void Main(string[] args) => UIApplication.Main(args, null, typeof(AppDelegate));
}

[Foundation.Register(nameof(AppDelegate))]
public class AppDelegate : MauiUIApplicationDelegate
{
	protected override MauiApp CreateMauiApp() => MauiProgram.CreateMauiApp();
}

// Named by UISceneDelegateClassName in Info.plist; the iOS 27 SDK terminates apps that do not adopt the UIScene life cycle.
[Foundation.Register(nameof(SceneDelegate))]
public class SceneDelegate : MauiUISceneDelegate
{
}
