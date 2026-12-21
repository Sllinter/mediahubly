# MediaTrackly APK (Android)

APK nativo leve (WebView) que abre a versão publicada do app
(https://mediahubly.vercel.app) em tela cheia. Android 8+ (minSdk 26).

O APK pronto para instalar fica nos assets da release mais recente
deste repositório. Como ele carrega a versão publicada, atualizações
do app web aparecem automaticamente, sem reinstalar.

## Recompilando

Requer JDK 17+ e Android SDK (platform 35, build-tools 35+):

```bash
javac -cp $ANDROID_HOME/platforms/android-35/android.jar \
  -d build/classes src/com/mediahubly/app/MainActivity.java
$ANDROID_HOME/build-tools/35.0.0/d8 --min-api 26 \
  --output build/dex build/classes/com/mediahubly/app/*.class
$ANDROID_HOME/build-tools/35.0.0/aapt2 compile --dir res -o build/res.zip
$ANDROID_HOME/build-tools/35.0.0/aapt2 link -o build/unsigned.apk \
  -I $ANDROID_HOME/platforms/android-35/android.jar \
  --manifest AndroidManifest.xml build/res.zip
# adicionar classes.dex ao APK, zipalign e assinar com apksigner
```
