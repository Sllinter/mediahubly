# MediaTrackly APK (Android)

APK nativo leve (WebView) que abre a versão publicada do app
(https://mediahubly.vercel.app) em tela cheia. Android 8+ (minSdk 26).
Versão atual: **1.1.1** (versionCode 3, package `com.mediahubly.app`).

## Como funciona a atualização

O app anuncia `MediaTracklyApp/1.1.1` no User-Agent. Dentro do app, em
**Configurações → Atualização do app**, o botão **Atualizar** compara a
versão instalada com `apkVersion` de
https://mediahubly.vercel.app/version.json; se houver versão nova, o APK é
baixado no celular (o WebView tem um DownloadListener que entrega arquivos
`.apk` ao navegador/gerenciador de downloads do Android) e o usuário abre o
arquivo baixado para instalar por cima — mesma assinatura, sem perder conta
nem biblioteca. Na versão web não há botão de atualizar; lá Configurações
oferece **Baixar app Android (APK)** (`/MediaTrackly.apk`).

O APK pronto fica em https://mediahubly.vercel.app/MediaTrackly.apk e nos
assets das releases deste repositório.

## Recompilando

Requer JDK 17+ e Android SDK (platform 35, build-tools 35+). Ao subir a
versão, atualize `versionCode`/`versionName` no `AndroidManifest.xml` e o
User-Agent `MediaTracklyApp/<versão>` no `MainActivity.java`, e assine com a
mesma chave das versões anteriores para a instalação por cima funcionar.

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
