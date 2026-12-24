package org.hutbstudy.papers.local;

import android.app.Activity;
import android.content.Intent;
import android.webkit.JavascriptInterface;
import android.content.res.AssetManager;
import android.graphics.Insets;
import android.net.Uri;
import android.os.Build;
import android.os.Bundle;
import android.view.Window;
import android.view.WindowInsets;
import android.view.WindowInsetsController;
import android.webkit.WebChromeClient;
import android.webkit.WebResourceRequest;
import android.webkit.WebResourceResponse;
import android.webkit.WebSettings;
import android.webkit.WebView;
import android.webkit.WebViewClient;
import android.widget.FrameLayout;
import android.window.OnBackInvokedDispatcher;

import java.io.ByteArrayInputStream;
import java.io.IOException;
import java.util.Collections;
import java.util.Locale;

@SuppressWarnings("deprecation") // Compatibility paths for Android 6-12.
public final class MainActivity extends Activity {
    private static final String HOST = "appassets.androidplatform.net";
    private static final String START = "https://" + HOST + "/index.html";
    private static final int PAPER = 0xfff5f1e9;
    private WebView browser;
    private FrameLayout frame;

    @Override protected void onCreate(Bundle savedState) {
        super.onCreate(savedState);
        String retiredFolder=getPreferences(MODE_PRIVATE).getString("paperFolder","");
        if(!retiredFolder.isEmpty()){
            try{getContentResolver().releasePersistableUriPermission(Uri.parse(retiredFolder),Intent.FLAG_GRANT_READ_URI_PERMISSION);}catch(RuntimeException ignored){}
            getPreferences(MODE_PRIVATE).edit().remove("paperFolder").apply();
        }
        frame = new FrameLayout(this);
        frame.setBackgroundColor(PAPER);
        // PhoneWindow needs its decor view before getInsetsController() on API 30+.
        setContentView(frame);
        if (Build.VERSION.SDK_INT >= 30) {
            Api30.fitWindow(getWindow(), frame);
        } else if (Build.VERSION.SDK_INT >= 26) {
            // Before Android 8, only light navigation icons were available.
            getWindow().setNavigationBarColor(PAPER);
            getWindow().getDecorView().setSystemUiVisibility(
                android.view.View.SYSTEM_UI_FLAG_LIGHT_STATUS_BAR |
                android.view.View.SYSTEM_UI_FLAG_LIGHT_NAVIGATION_BAR);
        }

        browser = new WebView(this);
        browser.setBackgroundColor(PAPER);
        WebSettings settings = browser.getSettings();
        settings.setJavaScriptEnabled(true);
        settings.setDomStorageEnabled(true);
        settings.setAllowContentAccess(false);
        settings.setAllowFileAccess(false);
        settings.setMixedContentMode(WebSettings.MIXED_CONTENT_NEVER_ALLOW);
        settings.setBlockNetworkLoads(true);
        browser.addJavascriptInterface(new PaperBridge(),"HutbFiles");
        browser.setWebViewClient(new LocalAssets(getAssets()));
        browser.setWebChromeClient(new WebChromeClient());
        frame.addView(browser, FrameLayout.LayoutParams.MATCH_PARENT,
            FrameLayout.LayoutParams.MATCH_PARENT);
        if (Build.VERSION.SDK_INT >= 33) Api33.registerBack(this);
        browser.loadUrl(START);
    }


    private final class PaperBridge {
        @JavascriptInterface public String imageData(String digest) {
            if(digest==null || !digest.matches("[a-f0-9]{64}"))return "";
            try (java.io.InputStream in=getAssets().open("question-images/"+digest+".png",AssetManager.ACCESS_STREAMING)) {
                java.io.ByteArrayOutputStream out=new java.io.ByteArrayOutputStream();
                byte[] buffer=new byte[32768]; int n; long total=0;
                while((n=in.read(buffer))!=-1) {
                    total+=n; if(total>32L*1024*1024)return "";
                    out.write(buffer,0,n);
                }
                return "data:image/png;base64,"+android.util.Base64.encodeToString(out.toByteArray(),android.util.Base64.NO_WRAP);
            } catch (IOException ignored) { return ""; }
        }

    }

    // Keep newer platform types out of Android 6-10's class verification.
    private static final class Api30 {
        static void fitWindow(Window window, FrameLayout frame) {
            window.setDecorFitsSystemWindows(false);
            window.setNavigationBarColor(PAPER);
            window.setNavigationBarContrastEnforced(false);
            window.setStatusBarContrastEnforced(false);
            int bars = WindowInsetsController.APPEARANCE_LIGHT_STATUS_BARS
                    | WindowInsetsController.APPEARANCE_LIGHT_NAVIGATION_BARS;
            WindowInsetsController controller = window.getInsetsController();
            if (controller != null) controller.setSystemBarsAppearance(bars, bars);
            frame.setOnApplyWindowInsetsListener((view, insets) -> {
                Insets safe = insets.getInsets(WindowInsets.Type.systemBars()
                    | WindowInsets.Type.displayCutout() | WindowInsets.Type.ime());
                view.setPadding(safe.left, safe.top, safe.right, safe.bottom);
                return WindowInsets.CONSUMED;
            });
        }
    }

    private static final class Api33 {
        static void registerBack(MainActivity activity) {
            activity.getOnBackInvokedDispatcher().registerOnBackInvokedCallback(
                OnBackInvokedDispatcher.PRIORITY_DEFAULT, activity::handleBack);
        }
    }

    @Override public void onBackPressed() {
        handleBack();
    }

    private void handleBack() {
        if (browser == null || isFinishing()) return;
        browser.evaluateJavascript(
            "typeof window.mobileBack === 'function' && !!window.mobileBack()",
            result -> {
                if (browser != null && !"true".equals(result)) finish();
            });
    }

    @Override protected void onPause() {
        browser.onPause();
        super.onPause();
    }

    @Override protected void onResume() {
        super.onResume();
        browser.onResume();
    }

    @Override protected void onDestroy() {
        frame.removeView(browser);
        browser.destroy();
        browser = null;
        super.onDestroy();
    }

    // A stable origin gives DOM storage the same key after app upgrades. Resources
    // are served by AssetManager; no network or filesystem access is required.
    private static final class LocalAssets extends WebViewClient {
        private final AssetManager assets;

        LocalAssets(AssetManager assets) {
            this.assets = assets;
        }

        @Override public boolean shouldOverrideUrlLoading(WebView view, String url) {
            return !START.equals(url) && !url.startsWith(START + "#");
        }

        @Override public boolean shouldOverrideUrlLoading(WebView view, WebResourceRequest request) {
            return shouldOverrideUrlLoading(view,request.getUrl().toString());
        }
        @Override public WebResourceResponse shouldInterceptRequest(
                WebView view, WebResourceRequest request) {
            Uri uri = request.getUrl();
            String path = uri.getPath();
            if ("GET".equals(request.getMethod()) && "https".equals(uri.getScheme())
                    && HOST.equals(uri.getAuthority()) && path != null && path.startsWith("/")
                    && !path.contains("..") && !path.contains("//") && !path.contains("\\")) {
                String mime = mimeType(path);
                String encoding = mime.startsWith("text/") || mime.equals("application/json")
                    ? "UTF-8" : null;
                try {
                    return new WebResourceResponse(mime, encoding,
                        assets.open(path.substring(1), AssetManager.ACCESS_STREAMING));
                } catch (IOException ignored) {
                    // Never attempt a network fallback if a bundled asset is missing.
                }
            }
            return new WebResourceResponse("text/plain", "UTF-8", 404, "Not Found",
                Collections.emptyMap(), new ByteArrayInputStream(new byte[0]));
        }

        private static String mimeType(String path) {
            switch (path.substring(path.lastIndexOf('.') + 1).toLowerCase(Locale.US)) {
                case "html": return "text/html";
                case "css": return "text/css";
                case "mjs":
                case "js": return "text/javascript";
                case "json": return "application/json";
                case "svg": return "image/svg+xml";
                case "jpg":
                case "jpeg": return "image/jpeg";
                case "webp": return "image/webp";
                case "avif": return "image/avif";
                case "png": return "image/png";
                case "gif": return "image/gif";
                case "woff": return "font/woff";
                case "woff2": return "font/woff2";
                case "otf": return "font/otf";
                case "ttf": return "font/ttf";
                case "mp3": return "audio/mpeg";
                case "ogg": return "audio/ogg";
                case "wav": return "audio/wav";
                default: return "application/octet-stream";
            }
        }
    }
}
