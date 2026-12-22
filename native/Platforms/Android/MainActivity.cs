using Android.App;
using Android.Content;
using Android.Content.PM;
using Android.OS;
using Android.Provider;
using AndroidX.Core.Content;

namespace MediaHubly;

[Activity(Theme = "@style/Maui.SplashTheme", MainLauncher = true, LaunchMode = LaunchMode.SingleTop, ConfigurationChanges = ConfigChanges.ScreenSize | ConfigChanges.Orientation | ConfigChanges.UiMode | ConfigChanges.ScreenLayout | ConfigChanges.SmallestScreenSize | ConfigChanges.Density)]
public class MainActivity : MauiAppCompatActivity
{
    private const int UnknownSources = 4882;
    private string? pendingApk;
    internal static void InstallUpdate(string file)
    {
        if (Microsoft.Maui.ApplicationModel.Platform.CurrentActivity is not MainActivity activity)
            throw new InvalidOperationException("Abra o MediaHubly para iniciar a instalação.");
        activity.pendingApk = file;
        if (!activity.PackageManager!.CanRequestPackageInstalls())
        {
            var settings = new Intent(Settings.ActionManageUnknownAppSources, Android.Net.Uri.Parse("package:" + activity.PackageName));
            activity.StartActivityForResult(settings, UnknownSources);
            return;
        }
        activity.OpenInstaller();
    }
    protected override void OnActivityResult(int requestCode, Result resultCode, Intent? data)
    {
        base.OnActivityResult(requestCode, resultCode, data);
        if (requestCode == UnknownSources && PackageManager!.CanRequestPackageInstalls() && pendingApk != null) OpenInstaller();
    }
    private void OpenInstaller()
    {
        if (pendingApk == null) return;
        var uri = AndroidX.Core.Content.FileProvider.GetUriForFile(this, PackageName + ".updates", new Java.IO.File(pendingApk));
        var intent = new Intent(Intent.ActionView);
        intent.SetDataAndType(uri, "application/vnd.android.package-archive");
        intent.AddFlags(ActivityFlags.GrantReadUriPermission);
        StartActivity(intent);
        pendingApk = null;
    }
}
