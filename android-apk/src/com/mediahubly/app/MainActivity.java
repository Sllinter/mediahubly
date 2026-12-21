package com.mediahubly.app;

import android.app.Activity;
import android.app.DownloadManager;
import android.content.BroadcastReceiver;
import android.content.Context;
import android.content.Intent;
import android.content.IntentFilter;
import android.database.Cursor;
import android.graphics.Color;
import android.net.Uri;
import android.os.Build;
import android.os.Bundle;
import android.os.Environment;
import android.provider.Settings;
import android.view.ViewGroup;
import android.webkit.CookieManager;
import android.webkit.JavascriptInterface;
import android.webkit.ValueCallback;
import android.webkit.WebChromeClient;
import android.webkit.WebResourceRequest;
import android.webkit.WebSettings;
import android.webkit.WebView;
import android.webkit.WebViewClient;
import android.widget.Toast;

public class MainActivity extends Activity {
    private static final String APP_URL = "https://mediahubly.vercel.app/";
    private static final String APP_VERSION = "1.2.0";
    private static final int FILE_CHOOSER_REQUEST = 1001;

    private WebView webView;
    private ValueCallback<Uri[]> filePathCallback;
    private long updateDownloadId = -1;
    private boolean pendingInstall = false;

    private final BroadcastReceiver downloadReceiver = new BroadcastReceiver() {
        @Override
        public void onReceive(Context context, Intent intent) {
            long id = intent.getLongExtra(DownloadManager.EXTRA_DOWNLOAD_ID, -1);
            if (id != updateDownloadId) return;
            DownloadManager dm = (DownloadManager) getSystemService(DOWNLOAD_SERVICE);
            try (Cursor cursor = dm.query(new DownloadManager.Query().setFilterById(id))) {
                if (cursor != null && cursor.moveToFirst()) {
                    int status = cursor.getInt(
                            cursor.getColumnIndexOrThrow(DownloadManager.COLUMN_STATUS));
                    if (status == DownloadManager.STATUS_SUCCESSFUL) {
                        installDownloadedApk(id);
                        return;
                    }
                }
            } catch (Exception ignored) {
            }
            toast("Não consegui baixar a atualização. Tente de novo.");
        }
    };

    /** Ponte chamada pela web: window.MediaTracklyNative.update(apkUrl) */
    public class NativeBridge {
        @JavascriptInterface
        public String version() {
            return APP_VERSION;
        }

        @JavascriptInterface
        public void update(final String apkUrl) {
            runOnUiThread(() -> startUpdateDownload(apkUrl));
        }
    }

    @Override
    protected void onCreate(Bundle savedInstanceState) {
        super.onCreate(savedInstanceState);

        IntentFilter filter = new IntentFilter(DownloadManager.ACTION_DOWNLOAD_COMPLETE);
        if (Build.VERSION.SDK_INT >= 33) {
            registerReceiver(downloadReceiver, filter, Context.RECEIVER_EXPORTED);
        } else {
            registerReceiver(downloadReceiver, filter);
        }

        webView = new WebView(this);
        webView.setLayoutParams(new ViewGroup.LayoutParams(
                ViewGroup.LayoutParams.MATCH_PARENT,
                ViewGroup.LayoutParams.MATCH_PARENT));
        webView.setBackgroundColor(Color.parseColor("#0f1115"));

        WebSettings settings = webView.getSettings();
        settings.setJavaScriptEnabled(true);
        settings.setDomStorageEnabled(true);
        settings.setDatabaseEnabled(true);
        settings.setLoadWithOverviewMode(true);
        settings.setUseWideViewPort(true);
        settings.setSupportZoom(false);
        settings.setMediaPlaybackRequiresUserGesture(false);
        settings.setUserAgentString(settings.getUserAgentString() + " MediaTracklyApp/" + APP_VERSION);

        CookieManager.getInstance().setAcceptCookie(true);
        CookieManager.getInstance().setAcceptThirdPartyCookies(webView, true);

        webView.addJavascriptInterface(new NativeBridge(), "MediaTracklyNative");

        webView.setWebViewClient(new WebViewClient() {
            @Override
            public boolean shouldOverrideUrlLoading(WebView view, WebResourceRequest request) {
                String url = request.getUrl().toString();
                if (isApkUrl(url)) {
                    startUpdateDownload(url);
                    return true;
                }
                if (url.startsWith("https://mediahubly.vercel.app")
                        || url.contains(".supabase.co")) {
                    return false;
                }
                try {
                    startActivity(new Intent(Intent.ACTION_VIEW, Uri.parse(url)));
                } catch (Exception ignored) {
                }
                return true;
            }
        });

        webView.setWebChromeClient(new WebChromeClient() {
            @Override
            public boolean onShowFileChooser(WebView view, ValueCallback<Uri[]> callback,
                                             FileChooserParams params) {
                if (filePathCallback != null) {
                    filePathCallback.onReceiveValue(null);
                }
                filePathCallback = callback;
                Intent intent = params.createIntent();
                try {
                    startActivityForResult(intent, FILE_CHOOSER_REQUEST);
                } catch (Exception e) {
                    filePathCallback = null;
                    return false;
                }
                return true;
            }
        });

        webView.setDownloadListener((url, userAgent, contentDisposition, mimeType, contentLength) -> {
            if (isApkUrl(url) || "application/vnd.android.package-archive".equals(mimeType)) {
                startUpdateDownload(url);
            } else {
                try {
                    startActivity(new Intent(Intent.ACTION_VIEW, Uri.parse(url)));
                } catch (Exception ignored) {
                }
            }
        });

        setContentView(webView);

        if (savedInstanceState != null) {
            webView.restoreState(savedInstanceState);
        } else {
            webView.loadUrl(APP_URL);
        }
    }

    private boolean isApkUrl(String url) {
        if (url == null) return false;
        String path = url.split("[?#]", 2)[0].toLowerCase();
        return path.endsWith(".apk");
    }

    /** Baixa o APK via DownloadManager e abre o instalador ao concluir. */
    private void startUpdateDownload(String apkUrl) {
        try {
            String url = apkUrl.startsWith("http")
                    ? apkUrl
                    : "https://mediahubly.vercel.app" + (apkUrl.startsWith("/") ? apkUrl : "/" + apkUrl);
            DownloadManager dm = (DownloadManager) getSystemService(DOWNLOAD_SERVICE);
            removePreviousDownloads(dm, url);
            DownloadManager.Request request = new DownloadManager.Request(Uri.parse(url));
            request.setTitle("MediaTrackly — atualização");
            request.setDescription("Baixando a nova versão do MediaTrackly");
            request.setMimeType("application/vnd.android.package-archive");
            request.setNotificationVisibility(
                    DownloadManager.Request.VISIBILITY_VISIBLE_NOTIFY_COMPLETED);
            request.setDestinationInExternalPublicDir(
                    Environment.DIRECTORY_DOWNLOADS, "MediaTrackly.apk");
            request.setAllowedOverMetered(true);
            request.setAllowedOverRoaming(true);
            updateDownloadId = dm.enqueue(request);
            pendingInstall = false;
            toast("Baixando atualização…");
        } catch (Exception e) {
            toast("Não consegui iniciar o download da atualização.");
        }
    }

    private void removePreviousDownloads(DownloadManager dm, String url) {
        try (Cursor cursor = dm.query(new DownloadManager.Query())) {
            if (cursor == null) return;
            int idCol = cursor.getColumnIndexOrThrow(DownloadManager.COLUMN_ID);
            int uriCol = cursor.getColumnIndexOrThrow(DownloadManager.COLUMN_URI);
            while (cursor.moveToNext()) {
                String uri = cursor.getString(uriCol);
                if (uri != null && uri.contains("MediaTrackly.apk")) {
                    dm.remove(cursor.getLong(idCol));
                }
            }
        } catch (Exception ignored) {
        }
    }

    private void installDownloadedApk(long downloadId) {
        if (Build.VERSION.SDK_INT >= 26
                && !getPackageManager().canRequestPackageInstalls()) {
            pendingInstall = true;
            toast("Permita instalar apps do MediaTrackly e volte — a instalação continua sozinha.");
            try {
                Intent intent = new Intent(Settings.ACTION_MANAGE_UNKNOWN_APP_SOURCES,
                        Uri.parse("package:" + getPackageName()));
                startActivity(intent);
            } catch (Exception ignored) {
            }
            return;
        }
        launchInstaller(downloadId);
    }

    private void launchInstaller(long downloadId) {
        try {
            DownloadManager dm = (DownloadManager) getSystemService(DOWNLOAD_SERVICE);
            Uri uri = dm.getUriForDownloadedFile(downloadId);
            if (uri == null) throw new IllegalStateException("sem arquivo");
            Intent intent = new Intent(Intent.ACTION_VIEW);
            intent.setDataAndType(uri, "application/vnd.android.package-archive");
            intent.addFlags(Intent.FLAG_ACTIVITY_NEW_TASK
                    | Intent.FLAG_GRANT_READ_URI_PERMISSION);
            startActivity(intent);
            pendingInstall = false;
        } catch (Exception e) {
            toast("Download concluído, mas não consegui abrir o instalador. Abra MediaTrackly.apk em Downloads.");
        }
    }

    private void toast(String message) {
        runOnUiThread(() -> Toast.makeText(this, message, Toast.LENGTH_LONG).show());
    }

    @Override
    protected void onActivityResult(int requestCode, int resultCode, Intent data) {
        super.onActivityResult(requestCode, resultCode, data);
        if (requestCode == FILE_CHOOSER_REQUEST && filePathCallback != null) {
            Uri[] results = null;
            if (resultCode == RESULT_OK && data != null && data.getData() != null) {
                results = new Uri[]{data.getData()};
            }
            filePathCallback.onReceiveValue(results);
            filePathCallback = null;
        }
    }

    @Override
    protected void onSaveInstanceState(Bundle outState) {
        super.onSaveInstanceState(outState);
        webView.saveState(outState);
    }

    @Override
    public void onBackPressed() {
        if (webView.canGoBack()) {
            webView.goBack();
        } else {
            super.onBackPressed();
        }
    }

    @Override
    protected void onPause() {
        webView.onPause();
        super.onPause();
    }

    @Override
    protected void onResume() {
        super.onResume();
        webView.onResume();
        if (pendingInstall && updateDownloadId != -1
                && getPackageManager().canRequestPackageInstalls()) {
            launchInstaller(updateDownloadId);
        }
    }

    @Override
    protected void onDestroy() {
        try {
            unregisterReceiver(downloadReceiver);
        } catch (Exception ignored) {
        }
        super.onDestroy();
    }
}
