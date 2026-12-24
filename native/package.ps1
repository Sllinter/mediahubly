param(
    [string]$KeyStore = "$env:LOCALAPPDATA\MediaHubly\Signing\release.p12",
    [string]$MakeNsis = 'makensis.exe'
)
$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $true
$project = Join-Path $PSScriptRoot 'MediaHubly.csproj'
$version = ([xml](Get-Content $project -Raw)).Project.PropertyGroup[0].ApplicationDisplayVersion
$out = Join-Path (Split-Path $PSScriptRoot) 'dist\native'
$build = Join-Path $PSScriptRoot ('obj\package-' + [guid]::NewGuid())
$android = Join-Path $build 'android'
$windows = Join-Path $build 'windows'
$tools = Join-Path $env:ANDROID_HOME 'build-tools\36.0.0'
$java = Join-Path $env:JAVA_HOME 'bin\java.exe'
$signer = Join-Path $tools 'lib\apksigner.jar'
$apk = Join-Path $build 'MediaHubly-Android.apk'
$previous = $env:MH_KEY_PASSWORD
try {
    if (!$previous) {
        $secret = Get-Content ([IO.Path]::ChangeExtension($KeyStore, 'dpapi')) | ConvertTo-SecureString
        $env:MH_KEY_PASSWORD = [Net.NetworkCredential]::new('mediahubly', $secret).Password
    }
    dotnet publish $project -c Release -f net10.0-android -o $android "-p:AndroidSdkDirectory=$env:ANDROID_HOME" "-p:JavaSdkDirectory=$env:JAVA_HOME"
    & "$tools\zipalign.exe" -f -P 16 4 "$android\com.mediahubly.nativeapp.apk" "$build\aligned.apk"
    & $java -jar $signer sign --ks $KeyStore --ks-key-alias mediahubly --ks-pass env:MH_KEY_PASSWORD --v4-signing-enabled false --out $apk "$build\aligned.apk"
    & $java -jar $signer verify --print-certs $apk
} finally {
    $env:MH_KEY_PASSWORD = $previous
}
dotnet publish $project -c Release -f net10.0-windows10.0.19041.0 -o $windows
$builtVersion = [Reflection.AssemblyName]::GetAssemblyName("$windows\MediaHubly.dll").Version.ToString(3)
if ($builtVersion -ne $version) { throw "Versão do aplicativo ($builtVersion) diferente da versão do instalador ($version)." }
& $MakeNsis /V2 "/DSOURCE=$windows" "/DDEST=$build" "/DVERSION=$version" "$PSScriptRoot\Windows.nsi"
New-Item -ItemType Directory -Force $out | Out-Null
Copy-Item -LiteralPath $apk, "$build\MediaHubly-Windows-x64-Setup.exe" -Destination $out -Force
Get-FileHash "$out\MediaHubly-*"
